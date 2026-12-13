using System.Diagnostics;
using Amazon.BedrockRuntime;
using Amazon.Runtime;
using Amazon.BedrockRuntime.Model;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Cotizaciones;
using CorteLimpio.Infrastructure.Configuracion;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CorteLimpio.Infrastructure.Bedrock;

internal sealed partial class BedrockCopilotoCotizacion(
    IAmazonBedrockRuntime bedrock,
    IOptions<OpcionesCorteLimpio> opciones,
    TimeProvider timeProvider,
    ILogger<BedrockCopilotoCotizacion> logger) : ICopilotoCotizacion
{
    public static readonly TimeSpan TiempoMaximo = TimeSpan.FromSeconds(12);
    public const int Intentos = 2;
    public const int MaximoTokens = 2000;

    public async Task<Result<IReadOnlyList<EspecificacionPartida>>> InterpretarAsync(
        string descripcion,
        CatalogoPrecios catalogo,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(descripcion);
        ArgumentNullException.ThrowIfNull(catalogo);

        using var limite = new CancellationTokenSource(TiempoMaximo, timeProvider);
        using var combinado = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limite.Token);
        var solicitud = CrearSolicitud(descripcion, catalogo);

        for (var intento = 1; intento <= Intentos; intento++)
        {
            var inicio = Stopwatch.GetTimestamp();
            try
            {
                var respuesta = await bedrock.ConverseAsync(solicitud, combinado.Token).ConfigureAwait(false);
                var latencia = Stopwatch.GetElapsedTime(inicio).TotalMilliseconds;

                if (respuesta.StopReason == StopReason.Guardrail_intervened)
                {
                    LogResultado(intento, latencia, "guardrail", respuesta.Usage?.InputTokens, respuesta.Usage?.OutputTokens);
                    return ErroresAplicacion.ContenidoNoPermitido;
                }

                var entrada = respuesta.Output?.Message?.Content?
                    .FirstOrDefault(bloque => bloque.ToolUse?.Name == PromptCopiloto.NombreHerramienta)?
                    .ToolUse.Input;

                var partidas = entrada is null ? null : InterpreteRespuesta.Interpretar(ConversorDocumento.AJson(entrada.Value));
                if (partidas is not null)
                {
                    LogResultado(intento, latencia, "ok", respuesta.Usage?.InputTokens, respuesta.Usage?.OutputTokens);
                    return Result.Exito(partidas);
                }

                LogResultado(intento, latencia, "esquema_invalido", respuesta.Usage?.InputTokens, respuesta.Usage?.OutputTokens);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                var latencia = Stopwatch.GetElapsedTime(inicio).TotalMilliseconds;
                LogResultado(intento, latencia, "timeout", null, null);
                break;
            }
            catch (Exception ex) when (ex is AmazonServiceException or AmazonClientException or HttpRequestException)
            {
                var latencia = Stopwatch.GetElapsedTime(inicio).TotalMilliseconds;
                var codigo = (ex as AmazonServiceException)?.ErrorCode ?? ex.GetType().Name;
                LogFalla(intento, latencia, codigo);
                if (ex is ValidationException or AccessDeniedException or ResourceNotFoundException)
                {
                    break;
                }
            }
        }

        return ErroresAplicacion.CopilotoNoDisponible;
    }

    private ConverseRequest CrearSolicitud(string descripcion, CatalogoPrecios catalogo)
    {
        var configuracion = opciones.Value;
        var solicitud = new ConverseRequest
        {
            ModelId = configuracion.BedrockModelId,
            System = [new SystemContentBlock { Text = PromptCopiloto.Sistema(catalogo) }],
            Messages =
            [
                new Message
                {
                    Role = ConversationRole.User,
                    Content = [new ContentBlock { Text = PromptCopiloto.Usuario(descripcion) }]
                }
            ],
            InferenceConfig = new InferenceConfiguration { MaxTokens = MaximoTokens, Temperature = 0f },
            ToolConfig = new ToolConfiguration
            {
                Tools =
                [
                    new Tool
                    {
                        ToolSpec = new ToolSpecification
                        {
                            Name = PromptCopiloto.NombreHerramienta,
                            Description = "Registra las partidas interpretadas de la descripción del usuario.",
                            InputSchema = new ToolInputSchema { Json = ConversorDocumento.DesdeJson(PromptCopiloto.Esquema()) }
                        }
                    }
                ],
                ToolChoice = new ToolChoice { Tool = new SpecificToolChoice { Name = PromptCopiloto.NombreHerramienta } }
            }
        };

        if (!string.IsNullOrWhiteSpace(configuracion.GuardrailId))
        {
            solicitud.GuardrailConfig = new GuardrailConfiguration
            {
                GuardrailIdentifier = configuracion.GuardrailId,
                GuardrailVersion = configuracion.GuardrailVersion
            };
        }

        return solicitud;
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Bedrock intento {Intento}: {Resultado} en {LatenciaMs} ms (tokens entrada {TokensEntrada}, salida {TokensSalida}, prompt " + PromptCopiloto.Version + ")")]
    private partial void LogResultado(int intento, double latenciaMs, string resultado, int? tokensEntrada, int? tokensSalida);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Bedrock intento {Intento} falló en {LatenciaMs} ms con {CodigoError}")]
    private partial void LogFalla(int intento, double latenciaMs, string codigoError);
}
