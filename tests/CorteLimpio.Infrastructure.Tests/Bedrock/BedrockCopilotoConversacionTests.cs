using System.Text.Json.Nodes;
using Amazon.BedrockRuntime;
using Amazon.BedrockRuntime.Model;
using Amazon.Runtime;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Conversacion;
using CorteLimpio.Domain.Cotizaciones;
using CorteLimpio.Infrastructure.Bedrock;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace CorteLimpio.Infrastructure.Tests.Bedrock;

public sealed class BedrockCopilotoConversacionTests
{
    private const string SoloRespuesta = """{"respuesta":"¿De qué color?","agregar":[],"actualizar":[],"eliminar":[]}""";

    private static readonly DateTimeOffset Fecha = new(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);

    private readonly IAmazonBedrockRuntime _bedrock = Substitute.For<IAmazonBedrockRuntime>();
    private readonly RelojManual _reloj = new(Fecha);
    private readonly List<ConverseRequest> _solicitudes = [];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private BedrockCopilotoConversacion Crear(string? guardrail = null) =>
        new(_bedrock, Datos.Opciones(guardrail), _reloj, NullLogger<BedrockCopilotoConversacion>.Instance);

    private static ConverseResponse Respuesta(string? json, StopReason? motivo = null, string nombre = PromptConversacion.NombreHerramienta) => new()
    {
        StopReason = motivo ?? StopReason.Tool_use,
        Usage = new TokenUsage { InputTokens = 100, OutputTokens = 20 },
        Output = new ConverseOutput
        {
            Message = new Message
            {
                Role = ConversationRole.Assistant,
                Content = json is null
                    ? [new ContentBlock { Text = "sin herramienta" }]
                    : [new ContentBlock { ToolUse = new ToolUseBlock { Name = nombre, ToolUseId = "uso-1", Input = ConversorDocumento.DesdeJson(JsonNode.Parse(json)) } }]
            }
        }
    };

    private void Responder(params Func<ConverseResponse>[] respuestas)
    {
        var cola = new Queue<Func<ConverseResponse>>(respuestas);
        _bedrock.ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>()).Returns(llamada =>
        {
            // Copia de la lista de mensajes: la solicitud se reutiliza en el reintento.
            var solicitud = llamada.Arg<ConverseRequest>();
            _solicitudes.Add(new ConverseRequest { Messages = [.. solicitud.Messages], GuardrailConfig = solicitud.GuardrailConfig });
            return cola.Dequeue()();
        });
    }

    private static Partida Partida() => CalculadoraCotizacion.CalcularPartida("P1", new EspecificacionPartida(
        TipoPieza.VentanaCorrediza, Medida.EnMilimetros(1500).Valor, Medida.EnMilimetros(1200).Valor, 2,
        "linea_2", "natural", "claro_6mm", null, []), Datos.Catalogo());

    private static ContextoTurno Contexto(
        IReadOnlyList<ImagenTurno>? imagenes = null,
        IReadOnlyList<Turno>? historial = null,
        Func<CambiosCotizacion, string?>? validar = null) => new(
        Datos.Catalogo(),
        historial ?? [new Turno(1, "2 ventanas", 0, "Generé el borrador con 1 partidas.", ResumenCambios.Vacio, Fecha), new Turno(2, "", 1, "", ResumenCambios.Vacio, Fecha)],
        [Partida()],
        "cámbiala a 1.8 m",
        imagenes ?? [],
        validar ?? (_ => null));

    [Fact]
    public async Task FR_008_08_SolicitudConHistorialEstadoMensajeYHerramientaForzada()
    {
        Responder(() => Respuesta(SoloRespuesta));
        ConverseRequest? completa = null;
        _bedrock.When(b => b.ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>())).Do(c => completa = c.Arg<ConverseRequest>());

        var resultado = await Crear().ContinuarAsync(Contexto(), Ct);

        Assert.True(resultado.EsExitoso);
        Assert.Equal("¿De qué color?", resultado.Valor.Respuesta);
        Assert.True(resultado.Valor.Cambios.EstaVacio);
        Assert.Equal(100, resultado.Valor.TokensEntrada);
        Assert.Equal(20, resultado.Valor.TokensSalida);

        Assert.Equal("us.anthropic.claude-haiku-4-5-20251001-v1:0", completa!.ModelId);
        Assert.Equal(3000, completa.InferenceConfig.MaxTokens);
        Assert.Equal(0f, completa.InferenceConfig.Temperature);
        Assert.Equal(PromptConversacion.NombreHerramienta, completa.ToolConfig.ToolChoice.Tool.Name);
        var herramienta = completa.ToolConfig.Tools.Single().ToolSpec;
        Assert.Equal(PromptConversacion.NombreHerramienta, herramienta.Name);
        Assert.Equal("Aplica los cambios pedidos a las partidas de la cotización y responde al usuario.", herramienta.Description);
        Assert.Equal(
            PromptConversacion.Esquema().ToJsonString(),
            ConversorDocumento.AJson(herramienta.InputSchema.Json)!.ToJsonString());
        Assert.Contains("aplicar_cambios", completa.System.Single().Text, StringComparison.Ordinal);
        Assert.Null(completa.GuardrailConfig);

        var mensajes = completa.Messages;
        Assert.Equal(
            [ConversationRole.User, ConversationRole.Assistant, ConversationRole.User, ConversationRole.Assistant, ConversationRole.User],
            mensajes.Select(m => m.Role));
        Assert.Equal("<mensaje>\n2 ventanas\n</mensaje>", mensajes[0].Content.Single().Text);
        Assert.Equal("Generé el borrador con 1 partidas.", mensajes[1].Content.Single().Text);
        Assert.Equal("<mensaje>\n(sin texto)\n</mensaje>\n(El usuario adjuntó 1 imágenes.)", mensajes[2].Content.Single().Text);
        Assert.Equal("(sin respuesta)", mensajes[3].Content.Single().Text);
        var ultimo = mensajes[4].Content;
        Assert.Equal(2, ultimo.Count);
        Assert.StartsWith("<estado_actual>", ultimo[0].Text, StringComparison.Ordinal);
        Assert.Contains("\"id\":\"P1\"", ultimo[0].Text, StringComparison.Ordinal);
        Assert.DoesNotContain("importe", ultimo[0].Text, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("<mensaje>\ncámbiala a 1.8 m\n</mensaje>", ultimo[1].Text);
    }

    [Fact]
    public async Task NFR_008_10_ConGuardrail_MensajeEImagenesJpegPngEnGuardContentYWebpComoImagen()
    {
        Responder(() => Respuesta(SoloRespuesta));
        ConverseRequest? completa = null;
        _bedrock.When(b => b.ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>())).Do(c => completa = c.Arg<ConverseRequest>());
        var imagenes = new[] { new ImagenTurno(FormatoImagen.Jpeg, [1]), new ImagenTurno(FormatoImagen.Png, [2]), new ImagenTurno(FormatoImagen.Webp, [3]) };

        Assert.True((await Crear("gr-1").ContinuarAsync(Contexto(imagenes), Ct)).EsExitoso);

        Assert.Equal("gr-1", completa!.GuardrailConfig.GuardrailIdentifier);
        Assert.Equal("1", completa.GuardrailConfig.GuardrailVersion);
        var ultimo = completa.Messages[^1].Content;
        Assert.Equal(5, ultimo.Count);
        Assert.NotNull(ultimo[0].Text);
        Assert.Equal("<mensaje>\ncámbiala a 1.8 m\n</mensaje>\n(El usuario adjuntó 3 imágenes.)", ultimo[1].GuardContent.Text.Text);
        Assert.Equal(GuardrailConverseImageFormat.Jpeg, ultimo[2].GuardContent.Image.Format);
        Assert.Equal([1], ultimo[2].GuardContent.Image.Source.Bytes.ToArray());
        Assert.False(ultimo[2].GuardContent.Image.Source.Bytes.CanWrite);
        Assert.Equal(GuardrailConverseImageFormat.Png, ultimo[3].GuardContent.Image.Format);
        Assert.Null(ultimo[4].GuardContent);
        Assert.Equal(ImageFormat.Webp, ultimo[4].Image.Format);
        Assert.Equal([3], ultimo[4].Image.Source.Bytes.ToArray());
    }

    [Theory]
    [InlineData(FormatoImagen.Jpeg, "jpeg")]
    [InlineData(FormatoImagen.Png, "png")]
    [InlineData(FormatoImagen.Webp, "webp")]
    public void SinGuardrail_TodasVanComoImagen(FormatoImagen formato, string esperado)
    {
        var bloque = BedrockCopilotoConversacion.Imagen(new ImagenTurno(formato, [7, 8]), false);

        Assert.Null(bloque.GuardContent);
        Assert.Equal(esperado, bloque.Image.Format.Value);
        Assert.Equal([7, 8], bloque.Image.Source.Bytes.ToArray());
        Assert.False(bloque.Image.Source.Bytes.CanWrite);
    }

    [Fact]
    public async Task CA_008_05_CambiosValidos_SeDevuelven()
    {
        Responder(() => Respuesta("""
            {"respuesta":"Cambié el ancho.","agregar":[],"actualizar":[{"partidaId":"P1","campos":{"ancho":{"valor":1.8,"unidad":"m"}}}],"eliminar":null}
            """));

        var resultado = await Crear().ContinuarAsync(Contexto(), Ct);

        var actualizacion = Assert.Single(resultado.Valor.Cambios.Actualizar);
        Assert.Equal("P1", actualizacion.PartidaId);
        Assert.Equal(1800, actualizacion.Ancho.Valor!.Value.Milimetros);
        Assert.Empty(resultado.Valor.Cambios.Eliminar);
    }

    [Fact]
    public async Task CA_008_06_SalidaInvalida_ReintentaConElErrorYLuegoAcepta()
    {
        Responder(
            () => Respuesta("""{"respuesta":"Quité la partida.","agregar":[],"actualizar":[],"eliminar":["P9"]}"""),
            () => Respuesta(SoloRespuesta));
        var validar = (CambiosCotizacion c) => c.Eliminar.Contains("P9") ? "La partida P9 no existe en el estado actual." : null;

        var resultado = await Crear().ContinuarAsync(Contexto(validar: validar), Ct);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(2, _solicitudes.Count);
        var reintento = _solicitudes[1].Messages;
        Assert.Equal(_solicitudes[0].Messages.Count + 2, reintento.Count);
        Assert.Equal(ConversationRole.Assistant, reintento[^2].Role);
        Assert.Equal("uso-1", reintento[^2].Content.Single().ToolUse.ToolUseId);
        var resultadoHerramienta = reintento[^1].Content.Single().ToolResult;
        Assert.Equal("uso-1", resultadoHerramienta.ToolUseId);
        Assert.Equal(ToolResultStatus.Error, resultadoHerramienta.Status);
        Assert.Equal(
            "Corrige y vuelve a llamar a aplicar_cambios: La partida P9 no existe en el estado actual.",
            resultadoHerramienta.Content.Single().Text);
    }

    [Fact]
    public async Task CA_008_11_DosSalidasInvalidas_CopilotoNoDisponible()
    {
        Responder(() => Respuesta("""{"respuesta":""}"""), () => Respuesta("""{"respuesta":"x","agregar":"no"}"""));

        var resultado = await Crear().ContinuarAsync(Contexto(), Ct);

        Assert.Equal("COPILOTO_NO_DISPONIBLE", resultado.Error!.Codigo);
        Assert.Equal(2, _solicitudes.Count);
        Assert.Contains("respuesta debe tener de 1 a 600 caracteres.", _solicitudes[1].Messages[^1].Content.Single().ToolResult.Content.Single().Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("otra_herramienta")]
    public async Task SinUsoDeLaHerramienta_NoReintenta(string? nombre)
    {
        Responder(() => nombre is null ? Respuesta(null) : Respuesta(SoloRespuesta, nombre: nombre));

        var resultado = await Crear().ContinuarAsync(Contexto(), Ct);

        Assert.Equal("COPILOTO_NO_DISPONIBLE", resultado.Error!.Codigo);
        Assert.Single(_solicitudes);
    }

    [Fact]
    public async Task SinTiempoParaReintentar_NoReintenta()
    {
        Responder(() =>
        {
            _reloj.Avanzar(TimeSpan.FromSeconds(4.5));
            return Respuesta("""{"respuesta":""}""");
        });

        var resultado = await Crear().ContinuarAsync(Contexto(), Ct);

        Assert.Equal("COPILOTO_NO_DISPONIBLE", resultado.Error!.Codigo);
        Assert.Single(_solicitudes);
    }

    [Fact]
    public async Task ConImagenes_HayMasTiempoParaReintentar()
    {
        Responder(
            () =>
            {
                _reloj.Avanzar(TimeSpan.FromSeconds(14));
                return Respuesta("""{"respuesta":""}""");
            },
            () => Respuesta(SoloRespuesta));

        var resultado = await Crear().ContinuarAsync(Contexto([new ImagenTurno(FormatoImagen.Png, [1])]), Ct);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(2, _solicitudes.Count);
        Assert.Equal(TimeSpan.FromSeconds(22), BedrockCopilotoConversacion.LimiteConImagenes);
        Assert.Equal(TimeSpan.FromSeconds(12), BedrockCopilotoConversacion.LimiteSinImagenes);
        Assert.Equal(TimeSpan.FromSeconds(8), BedrockCopilotoConversacion.MinimoParaReintentar);
    }

    [Fact]
    public async Task ReintentoJustoConOchoSegundos()
    {
        Responder(
            () =>
            {
                _reloj.Avanzar(TimeSpan.FromSeconds(4));
                return Respuesta("""{"respuesta":""}""");
            },
            () => Respuesta(SoloRespuesta));

        Assert.True((await Crear().ContinuarAsync(Contexto(), Ct)).EsExitoso);
    }

    [Fact]
    public async Task CA_008_18_GuardrailIntervino_ContenidoNoPermitido()
    {
        Responder(() => Respuesta(null, StopReason.Guardrail_intervened));

        var resultado = await Crear("gr-1").ContinuarAsync(Contexto(), Ct);

        Assert.Equal("CONTENIDO_NO_PERMITIDO", resultado.Error!.Codigo);
        Assert.Single(_solicitudes);
    }

    [Fact]
    public async Task ErrorTransitorio_ReintentaUnaVez()
    {
        var llamadas = 0;
        _bedrock.ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>()).Returns(_ =>
            ++llamadas == 1 ? throw new ThrottlingException("lento") : Respuesta(SoloRespuesta));

        Assert.True((await Crear().ContinuarAsync(Contexto(), Ct)).EsExitoso);
        Assert.Equal(2, llamadas);
    }

    public static TheoryData<Exception> ErroresDefinitivos => new()
    {
        new ValidationException("x"),
        new AccessDeniedException("x"),
        new ResourceNotFoundException("x"),
    };

    [Theory]
    [MemberData(nameof(ErroresDefinitivos), DisableDiscoveryEnumeration = true)]
    public async Task ErrorDefinitivo_NoReintenta(Exception error)
    {
        _bedrock.ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>()).ThrowsAsync(error);

        Assert.Equal("COPILOTO_NO_DISPONIBLE", (await Crear().ContinuarAsync(Contexto(), Ct)).Error!.Codigo);
        await _bedrock.Received(1).ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ErroresDeRedEnAmbosIntentos_CopilotoNoDisponible()
    {
        var llamadas = 0;
        _bedrock.ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>()).Returns<ConverseResponse>(_ =>
            ++llamadas == 1 ? throw new HttpRequestException("red") : throw new AmazonClientException("cliente"));

        Assert.Equal("COPILOTO_NO_DISPONIBLE", (await Crear().ContinuarAsync(Contexto(), Ct)).Error!.Codigo);
        await _bedrock.Received(2).ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TiempoAgotado_NoReintenta()
    {
        _bedrock.ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>()).ThrowsAsync(new TaskCanceledException("tiempo"));

        Assert.Equal("COPILOTO_NO_DISPONIBLE", (await Crear().ContinuarAsync(Contexto(), Ct)).Error!.Codigo);
        await _bedrock.Received(1).ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CancelacionDelCliente_SePropaga()
    {
        using var cancelacion = new CancellationTokenSource();
        await cancelacion.CancelAsync();
        _bedrock.ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>()).ThrowsAsync(new OperationCanceledException());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Crear().ContinuarAsync(Contexto(), cancelacion.Token));
        await Assert.ThrowsAsync<ArgumentNullException>(() => Crear().ContinuarAsync(null!, Ct));
    }
}
