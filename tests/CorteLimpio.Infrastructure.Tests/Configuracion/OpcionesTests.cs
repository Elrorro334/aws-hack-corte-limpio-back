using CorteLimpio.Infrastructure.Configuracion;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Xunit;

namespace CorteLimpio.Infrastructure.Tests.Configuracion;

public sealed class OpcionesTests
{
    private static OpcionesCorteLimpio Leer(Dictionary<string, string?> valores)
    {
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(valores).Build();
        var opciones = new OpcionesCorteLimpio();
        LectorOpcionesCorteLimpio.Leer(configuracion, opciones);
        return opciones;
    }

    private static Dictionary<string, string?> Validos() => new()
    {
        ["BEDROCK_MODEL_ID"] = " modelo ",
        ["TABLE_NAME"] = "tabla",
        ["IVA_TASA"] = "0.16",
        ["CORS_ORIGINS"] = "https://a.example.com, http://localhost:3000 ,"
    };

    [Fact]
    public void Leer_TomaVariablesDeEntorno()
    {
        var opciones = Leer(Validos());

        Assert.Equal("modelo", opciones.BedrockModelId);
        Assert.Equal("tabla", opciones.TableName);
        Assert.Equal(0.16m, opciones.IvaTasa);
        Assert.Equal(["https://a.example.com", "http://localhost:3000"], opciones.CorsOrigins);
        Assert.Null(opciones.GuardrailId);
        Assert.True(new ValidadorOpcionesCorteLimpio().Validate(null, opciones).Succeeded);
    }

    [Fact]
    public void Leer_IvaInvalido_QuedaNulo()
    {
        var valores = Validos();
        valores["IVA_TASA"] = "dieciseis";

        Assert.Null(Leer(valores).IvaTasa);
    }

    [Theory]
    [InlineData("BEDROCK_MODEL_ID", null, "BEDROCK_MODEL_ID")]
    [InlineData("TABLE_NAME", " ", "TABLE_NAME")]
    [InlineData("IVA_TASA", "1.5", "IVA_TASA")]
    [InlineData("IVA_TASA", "-0.1", "IVA_TASA")]
    [InlineData("IVA_TASA", null, "IVA_TASA")]
    [InlineData("CORS_ORIGINS", null, "CORS_ORIGINS")]
    [InlineData("CORS_ORIGINS", "*", "CORS_ORIGINS")]
    [InlineData("CORS_ORIGINS", "https://a.example.com/", "CORS_ORIGINS")]
    [InlineData("CORS_ORIGINS", "https://a.example.com/ruta", "CORS_ORIGINS")]
    [InlineData("CORS_ORIGINS", "https://a.example.com?x=1", "CORS_ORIGINS")]
    [InlineData("CORS_ORIGINS", "ftp://a.example.com", "CORS_ORIGINS")]
    [InlineData("BEDROCK_GUARDRAIL_ID", "gr-1", "BEDROCK_GUARDRAIL_VERSION")]
    public void Validar_FallaConMensajeClaro(string clave, string? valor, string mensajeEsperado)
    {
        var valores = Validos();
        valores[clave] = valor;

        var resultado = new ValidadorOpcionesCorteLimpio().Validate(null, Leer(valores));

        Assert.True(resultado.Failed);
        Assert.Contains(mensajeEsperado, resultado.FailureMessage, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("1")]
    public void Validar_LimitesDeIva_SonValidos(string iva)
    {
        var valores = Validos();
        valores["IVA_TASA"] = iva;

        Assert.True(new ValidadorOpcionesCorteLimpio().Validate(null, Leer(valores)).Succeeded);
    }

    [Fact]
    public void Validar_GuardrailCompleto_EsValido()
    {
        var valores = Validos();
        valores["BEDROCK_GUARDRAIL_ID"] = "gr-1";
        valores["BEDROCK_GUARDRAIL_VERSION"] = "1";

        var opciones = Leer(valores);

        Assert.Equal("gr-1", opciones.GuardrailId);
        Assert.Equal("1", opciones.GuardrailVersion);
        Assert.True(new ValidadorOpcionesCorteLimpio().Validate(null, opciones).Succeeded);
    }

    [Fact]
    public void ParametrosCotizacion_ExponeIva()
    {
        Assert.Equal(0.16m, new ParametrosCotizacion(Datos.Opciones()).IvaTasa);
        Assert.Throws<InvalidOperationException>(
            () => new ParametrosCotizacion(Options.Create(new OpcionesCorteLimpio())).IvaTasa);
    }
}
