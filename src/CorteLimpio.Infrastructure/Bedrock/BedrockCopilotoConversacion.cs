using System.Diagnostics;
using Amazon.BedrockRuntime;
using Amazon.BedrockRuntime.Model;
using Amazon.Runtime;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Conversacion;
using CorteLimpio.Infrastructure.Configuracion;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CorteLimpio.Infrastructure.Bedrock;

/// <summary>
/// Turno de conversación con Haiku 4.5 por Converse (spec 008): historial en texto, estado actual, mensaje nuevo con
/// hasta 3 imágenes, herramienta <c>aplicar_cambios</c> forzada y un reintento con el error descrito (FR-008-08).
/// </summary>
internal sealed partial class BedrockCopilotoConversacion(
    IAmazonBedrockRuntime bedrock,
    IOptions<OpcionesCorteLimpio> opciones,
    TimeProvider timeProvider,
    ILogger<BedrockCopilotoConversacion> logger) : ICopilotoConversacion
{
    public static TimeSpan LimiteConImagenes => TimeSpan.FromSeconds(22);

    public static TimeSpan LimiteSinImagenes => TimeSpan.FromSeconds(12);

    public static TimeSpan MinimoParaReintentar => TimeSpan.FromSeconds(8);

    public const int Intentos = 2;
    public const int MaximoTokens = 3000;

    public async Task<Result<SalidaTurno>> ContinuarAsync(ContextoTurno contexto, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(contexto);

        var limite = contexto.Imagenes.Count > 0 ? LimiteConImagenes : LimiteSinImagenes;
        var inicioTurno = timeProvider.GetTimestamp();
        using var tiempo = new CancellationTokenSource(limite, timeProvider);
        using var combinado = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, tiempo.Token);
        var solicitud = CrearSolicitud(contexto);

        for (var intento = 1; intento <= Intentos; intento++)
        {
            var inicio = Stopwatch.GetTimestamp();
            ConverseResponse respuesta;
            try
            {
                respuesta = await bedrock.ConverseAsync(solicitud, combinado.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                var latenciaTiempo = Latencia(inicio);
                LogResultado(intento, latenciaTiempo, "timeout", null, null);
                break;
            }
            catch (Exception ex) when (ex is AmazonServiceException or AmazonClientException or HttpRequestException)
            {
                var latenciaFalla = Latencia(inicio);
                var codigo = (ex as AmazonServiceException)?.ErrorCode ?? ex.GetType().Name;
                LogFalla(intento, latenciaFalla, codigo);
                if (ex is ValidationException or AccessDeniedException or ResourceNotFoundException)
                {
                    break;
                }

                continue;
            }

            var latencia = Latencia(inicio);
            var tokensEntrada = respuesta.Usage?.InputTokens;
            var tokensSalida = respuesta.Usage?.OutputTokens;
            if (respuesta.StopReason == StopReason.Guardrail_intervened)
            {
                LogResultado(intento, latencia, "guardrail", tokensEntrada, tokensSalida);
                return ErroresAplicacion.ContenidoNoPermitido;
            }

            var uso = respuesta.Output?.Message?.Content?.FirstOrDefault(b => b.ToolUse?.Name == PromptConversacion.NombreHerramienta)?.ToolUse;
            InterpretacionCambios? valida = null;
            string? error = null;
            if (uso is not null)
            {
                valida = InterpreteCambios.Interpretar(ConversorDocumento.AJson(uso.Input), out error);
                if (valida is not null && contexto.Validar(valida.Cambios) is { } motivo)
                {
                    error = motivo;
                    valida = null;
                }
            }

            if (valida is not null)
            {
                LogResultado(intento, latencia, "ok", tokensEntrada, tokensSalida);
                return new SalidaTurno(valida.Respuesta, valida.Cambios, tokensEntrada, tokensSalida);
            }

            LogResultado(intento, latencia, "cambios_invalidos", tokensEntrada, tokensSalida);
            var restante = limite - timeProvider.GetElapsedTime(inicioTurno);
            if (uso is null || restante < MinimoParaReintentar)
            {
                break;
            }

            AgregarCorreccion(solicitud, respuesta.Output!.Message, uso.ToolUseId, error!);
        }

        return ErroresAplicacion.CopilotoNoDisponible;
    }

    /// <summary>Devuelve al modelo su intento con el error para que lo corrija (FR-008-08).</summary>
    internal static void AgregarCorreccion(ConverseRequest solicitud, Message intento, string toolUseId, string error)
    {
        solicitud.Messages.Add(intento);
        solicitud.Messages.Add(new Message
        {
            Role = ConversationRole.User,
            Content =
            [
                new ContentBlock
                {
                    ToolResult = new ToolResultBlock
                    {
                        ToolUseId = toolUseId,
                        Status = ToolResultStatus.Error,
                        Content = [new ToolResultContentBlock { Text = $"Corrige y vuelve a llamar a aplicar_cambios: {error}" }]
                    }
                }
            ]
        });
    }

    internal ConverseRequest CrearSolicitud(ContextoTurno contexto)
    {
        var configuracion = opciones.Value;
        var conGuardrail = !string.IsNullOrWhiteSpace(configuracion.GuardrailId);
        var mensajes = new List<Message>();
        foreach (var turno in contexto.Historial)
        {
            mensajes.Add(Texto(ConversationRole.User, PromptConversacion.Historial(turno)));
            mensajes.Add(Texto(ConversationRole.Assistant, turno.Respuesta.Length == 0 ? "(sin respuesta)" : turno.Respuesta));
        }

        var mensaje = PromptConversacion.Mensaje(contexto.Texto, contexto.Imagenes.Count);
        var contenido = new List<ContentBlock>
        {
            new() { Text = PromptConversacion.Estado(contexto.Partidas) },
            conGuardrail
                ? new ContentBlock { GuardContent = new GuardrailConverseContentBlock { Text = new GuardrailConverseTextBlock { Text = mensaje } } }
                : new ContentBlock { Text = mensaje }
        };
        contenido.AddRange(contexto.Imagenes.Select(imagen => Imagen(imagen, conGuardrail)));
        mensajes.Add(new Message { Role = ConversationRole.User, Content = contenido });

        var solicitud = new ConverseRequest
        {
            ModelId = configuracion.BedrockModelId,
            System = [new SystemContentBlock { Text = PromptConversacion.Sistema(contexto.Catalogo) }],
            Messages = mensajes,
            InferenceConfig = new InferenceConfiguration { MaxTokens = MaximoTokens, Temperature = 0f },
            ToolConfig = new ToolConfiguration
            {
                Tools =
                [
                    new Tool
                    {
                        ToolSpec = new ToolSpecification
                        {
                            Name = PromptConversacion.NombreHerramienta,
                            Description = "Aplica los cambios pedidos a las partidas de la cotización y responde al usuario.",
                            InputSchema = new ToolInputSchema { Json = ConversorDocumento.DesdeJson(PromptConversacion.Esquema()) }
                        }
                    }
                ],
                ToolChoice = new ToolChoice { Tool = new SpecificToolChoice { Name = PromptConversacion.NombreHerramienta } }
            }
        };

        if (conGuardrail)
        {
            solicitud.GuardrailConfig = new GuardrailConfiguration
            {
                GuardrailIdentifier = configuracion.GuardrailId,
                GuardrailVersion = configuracion.GuardrailVersion
            };
        }

        return solicitud;
    }

    /// <summary>
    /// El Guardrail evalúa imágenes JPEG y PNG dentro de <c>guardContent</c> (NFR-008-10). WebP no está soportado por
    /// el Guardrail y va como bloque de imagen normal; lo cubren el esquema sin precios y la calculadora (ADR-0014).
    /// </summary>
    internal static ContentBlock Imagen(ImagenTurno imagen, bool conGuardrail)
    {
        if (conGuardrail && imagen.Formato != FormatoImagen.Webp)
        {
            return new ContentBlock
            {
                GuardContent = new GuardrailConverseContentBlock
                {
                    Image = new GuardrailConverseImageBlock
                    {
                        Format = imagen.Formato == FormatoImagen.Png ? GuardrailConverseImageFormat.Png : GuardrailConverseImageFormat.Jpeg,
                        Source = new GuardrailConverseImageSource { Bytes = new MemoryStream(imagen.Datos, false) }
                    }
                }
            };
        }

        return new ContentBlock
        {
            Image = new ImageBlock
            {
                Format = imagen.Formato switch
                {
                    FormatoImagen.Png => ImageFormat.Png,
                    FormatoImagen.Webp => ImageFormat.Webp,
                    _ => ImageFormat.Jpeg
                },
                Source = new ImageSource { Bytes = new MemoryStream(imagen.Datos, false) }
            }
        };
    }

    private static Message Texto(ConversationRole rol, string texto) => new() { Role = rol, Content = [new ContentBlock { Text = texto }] };

    private static double Latencia(long inicio) => Stopwatch.GetElapsedTime(inicio).TotalMilliseconds;

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Bedrock turno intento {Intento}: {Resultado} en {LatenciaMs} ms (tokens entrada {TokensEntrada}, salida {TokensSalida}, prompt " + PromptConversacion.Version + ")")]
    private partial void LogResultado(int intento, double latenciaMs, string resultado, int? tokensEntrada, int? tokensSalida);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Bedrock turno intento {Intento} falló en {LatenciaMs} ms con {CodigoError}")]
    private partial void LogFalla(int intento, double latenciaMs, string codigoError);
}
