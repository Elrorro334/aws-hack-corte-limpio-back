using System.Text.Json.Nodes;
using Amazon.BedrockRuntime;
using Amazon.BedrockRuntime.Model;
using Amazon.Runtime;
using CorteLimpio.Infrastructure.Bedrock;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace CorteLimpio.Infrastructure.Tests.Bedrock;

public sealed class BedrockCopilotoCotizacionTests
{
    private const string Valida = """
        {"partidas":[{"tipoPieza":"ventana_corrediza","cantidad":2,"ancho":{"valor":1.5,"unidad":"m"},
          "alto":{"valor":1.2,"unidad":"m"},"lineaAluminio":"linea_2","acabado":"natural","vidrio":"claro_6mm","preguntas":[]}]}
        """;

    private readonly IAmazonBedrockRuntime _bedrock = Substitute.For<IAmazonBedrockRuntime>();

    private BedrockCopilotoCotizacion Crear(string? guardrail = null) => new(
        _bedrock, Datos.Opciones(guardrail), TimeProvider.System, NullLogger<BedrockCopilotoCotizacion>.Instance);

    private static ConverseResponse Respuesta(string? json, string nombre = PromptCopiloto.NombreHerramienta, StopReason? motivo = null) => new()
    {
        StopReason = motivo ?? StopReason.Tool_use,
        Usage = new TokenUsage { InputTokens = 10, OutputTokens = 20 },
        Output = new ConverseOutput
        {
            Message = new Message
            {
                Role = ConversationRole.Assistant,
                Content = json is null
                    ? [new ContentBlock { Text = "sin herramienta" }]
                    : [new ContentBlock { ToolUse = new ToolUseBlock { Name = nombre, ToolUseId = "t1", Input = ConversorDocumento.DesdeJson(JsonNode.Parse(json)) } }]
            }
        }
    };

    private Task<CorteLimpio.Domain.Comun.Result<IReadOnlyList<CorteLimpio.Domain.Cotizaciones.EspecificacionPartida>>> Interpretar(
        BedrockCopilotoCotizacion? copiloto = null,
        CancellationToken? token = null) =>
        (copiloto ?? Crear()).InterpretarAsync("2 ventanas", Datos.Catalogo(), token ?? TestContext.Current.CancellationToken);

    [Fact]
    public async Task RespuestaValida_DevuelvePartidasYConfiguraLaSolicitud()
    {
        _bedrock.ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>()).Returns(Respuesta(Valida));

        var resultado = await Interpretar();

        Assert.True(resultado.EsExitoso);
        Assert.Equal(1500, Assert.Single(resultado.Valor).Ancho!.Value.Milimetros);
        await _bedrock.Received(1).ConverseAsync(
            Arg.Is<ConverseRequest>(r => r.ModelId == "us.anthropic.claude-haiku-4-5-20251001-v1:0"
                && r.ToolConfig.ToolChoice.Tool.Name == PromptCopiloto.NombreHerramienta
                && r.ToolConfig.Tools[0].ToolSpec.Name == PromptCopiloto.NombreHerramienta
                && r.InferenceConfig.MaxTokens == BedrockCopilotoCotizacion.MaximoTokens
                && r.Messages[0].Content[0].Text.Contains("2 ventanas")
                && r.System[0].Text.Contains("claro_6mm")
                && r.GuardrailConfig == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConGuardrail_LoEnviaEnLaSolicitud()
    {
        _bedrock.ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>()).Returns(Respuesta(Valida));

        await Interpretar(Crear("gr-1"));

        await _bedrock.Received(1).ConverseAsync(
            Arg.Is<ConverseRequest>(r => r.GuardrailConfig.GuardrailIdentifier == "gr-1" && r.GuardrailConfig.GuardrailVersion == "1"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CA_001_19_GuardrailIntervino_ContenidoNoPermitido()
    {
        _bedrock.ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>())
            .Returns(Respuesta(null, motivo: StopReason.Guardrail_intervened));

        var resultado = await Interpretar();

        Assert.Equal("CONTENIDO_NO_PERMITIDO", resultado.Error!.Codigo);
        await _bedrock.Received(1).ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SalidaInvalida_ReintentaUnaVezYLuegoCopilotoNoDisponible()
    {
        _bedrock.ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>())
            .Returns(Respuesta("""{"partidas":[]}"""), Respuesta(null));

        var resultado = await Interpretar();

        Assert.Equal("COPILOTO_NO_DISPONIBLE", resultado.Error!.Codigo);
        await _bedrock.Received(2).ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SalidaInvalidaLuegoValida_Exito()
    {
        _bedrock.ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>())
            .Returns(Respuesta(Valida, nombre: "otra"), Respuesta(Valida));

        var resultado = await Interpretar();

        Assert.True(resultado.EsExitoso);
        await _bedrock.Received(2).ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RespuestaSinMensaje_CopilotoNoDisponible()
    {
        _bedrock.ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ConverseResponse(), new ConverseResponse { Output = new ConverseOutput() });

        var resultado = await Interpretar();

        Assert.Equal("COPILOTO_NO_DISPONIBLE", resultado.Error!.Codigo);
    }

    [Fact]
    public async Task CA_001_10_ModeloInvalido_NoReintentaYCopilotoNoDisponible()
    {
        _bedrock.ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new ValidationException("modelo inválido"));

        var resultado = await Interpretar();

        Assert.Equal("COPILOTO_NO_DISPONIBLE", resultado.Error!.Codigo);
        await _bedrock.Received(1).ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(typeof(AccessDeniedException))]
    [InlineData(typeof(ResourceNotFoundException))]
    public async Task ErroresPermanentes_NoReintentan(Type tipo)
    {
        _bedrock.ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync((Exception)Activator.CreateInstance(tipo, "x")!);

        var resultado = await Interpretar();

        Assert.Equal("COPILOTO_NO_DISPONIBLE", resultado.Error!.Codigo);
        await _bedrock.Received(1).ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ErrorTransitorio_ReintentaYRecupera()
    {
        _bedrock.ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>())
            .Returns(
                _ => Task.FromException<ConverseResponse>(new ThrottlingException("lento")),
                _ => Task.FromResult(Respuesta(Valida)));

        var resultado = await Interpretar();

        Assert.True(resultado.EsExitoso);
        await _bedrock.Received(2).ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ErroresDeRed_CopilotoNoDisponibleTrasDosIntentos()
    {
        _bedrock.ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>())
            .Returns(
                _ => Task.FromException<ConverseResponse>(new HttpRequestException("red")),
                _ => Task.FromException<ConverseResponse>(new AmazonClientException("cliente")));

        var resultado = await Interpretar();

        Assert.Equal("COPILOTO_NO_DISPONIBLE", resultado.Error!.Codigo);
        await _bedrock.Received(2).ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TiempoAgotado_NoReintenta()
    {
        _bedrock.ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new TaskCanceledException("timeout"));

        var resultado = await Interpretar();

        Assert.Equal("COPILOTO_NO_DISPONIBLE", resultado.Error!.Codigo);
        await _bedrock.Received(1).ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CancelacionDelCliente_SePropaga()
    {
        using var cancelacion = new CancellationTokenSource();
        await cancelacion.CancelAsync();
        _bedrock.ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new OperationCanceledException());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Interpretar(token: cancelacion.Token));
    }

    [Fact]
    public async Task OtrasExcepciones_SePropagan()
    {
        _bedrock.ConverseAsync(Arg.Any<ConverseRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException());

        await Assert.ThrowsAsync<InvalidOperationException>(() => Interpretar());
    }

    [Fact]
    public async Task ArgumentosInvalidos_Lanzan()
    {
        var copiloto = Crear();

        await Assert.ThrowsAnyAsync<ArgumentException>(
            () => copiloto.InterpretarAsync(" ", Datos.Catalogo(), TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => copiloto.InterpretarAsync("x", null!, TestContext.Current.CancellationToken));
    }
}
