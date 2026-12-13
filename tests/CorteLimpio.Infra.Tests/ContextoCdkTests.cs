using Xunit;

namespace CorteLimpio.Infra.Tests;

public sealed class ContextoCdkTests
{
    private static Func<string, string?> Contexto(params (string Clave, string Valor)[] valores)
    {
        var datos = valores.ToDictionary(v => v.Clave, v => v.Valor, StringComparer.Ordinal);
        return clave => datos.GetValueOrDefault(clave);
    }

    [Fact]
    public void SinContexto_UsaLosValoresPredeterminados()
    {
        var configuracion = ContextoCdk.Configuracion(Contexto());

        Assert.Equal(ConfiguracionStack.ModeloPredeterminado, configuracion.BedrockModelId);
        Assert.Equal("/corte-limpio", configuracion.RutaParametros);
        Assert.Equal("0.16", configuracion.IvaTasa);
        Assert.Equal(30, configuracion.CuotaBorradoresPorHora);
        Assert.Null(configuracion.PrefijoDominioCognito);
        Assert.Equal(ConfiguracionStack.RutaCodigoPredeterminada, configuracion.RutaCodigoLambda);
        Assert.Equal(ContextoCdk.ConcurrenciaPredeterminada, configuracion.ConcurrenciaReservada);
        Assert.True(configuracion.ConservarDatos);
        Assert.Equal(["http://localhost:3000"], configuracion.CorsOrigins);
        Assert.Equal(["http://localhost:3000/api/auth/callback"], configuracion.UrlsCallback);
        Assert.Equal(["http://localhost:3000/sesion-cerrada"], configuracion.UrlsLogout);
        Assert.Equal(ContextoCdk.RepositorioPredeterminado, ContextoCdk.Repositorio(Contexto()));
        Assert.Equal("produccion", ContextoCdk.Entorno(Contexto()));
    }

    [Fact]
    public void ConContexto_TomaCadaValor()
    {
        var contexto = Contexto(
            ("bedrockModelId", "modelo"),
            ("corsOrigins", " https://a.example.com , ,https://b.example.com"),
            ("ssmPath", "/otra"),
            ("ivaTasa", "0.08"),
            ("quotaPerHour", "12"),
            ("callbackUrls", "https://a.example.com/api/auth/callback"),
            ("logoutUrls", "https://a.example.com/sesion-cerrada"),
            ("cognitoDomainPrefix", "prefijo"),
            ("lambdaCodePath", "ruta"),
            ("reservedConcurrency", "3"),
            ("githubRepo", "dueno/repo"),
            ("githubEnvironment", "staging"));

        var configuracion = ContextoCdk.Configuracion(contexto);

        Assert.Equal("modelo", configuracion.BedrockModelId);
        Assert.Equal(["https://a.example.com", "https://b.example.com"], configuracion.CorsOrigins);
        Assert.Equal("/otra", configuracion.RutaParametros);
        Assert.Equal("0.08", configuracion.IvaTasa);
        Assert.Equal(12, configuracion.CuotaBorradoresPorHora);
        Assert.Equal(["https://a.example.com/api/auth/callback"], configuracion.UrlsCallback);
        Assert.Equal(["https://a.example.com/sesion-cerrada"], configuracion.UrlsLogout);
        Assert.Equal("prefijo", configuracion.PrefijoDominioCognito);
        Assert.Equal("ruta", configuracion.RutaCodigoLambda);
        Assert.Equal(3, configuracion.ConcurrenciaReservada);
        Assert.Equal("dueno/repo", ContextoCdk.Repositorio(contexto));
        Assert.Equal("staging", ContextoCdk.Entorno(contexto));
    }

    [Theory]
    [InlineData(null, 5.0)]
    [InlineData("no-es-numero", 5.0)]
    [InlineData("0", null)]
    [InlineData("-1", null)]
    [InlineData("1", 1.0)]
    [InlineData("2.5", 2.5)]
    public void ConcurrenciaReservada_CeroONegativaNoReserva(string? valor, double? esperada) =>
        Assert.Equal(esperada, ContextoCdk.ConcurrenciaReservada(valor));

    [Fact]
    public void CuotaInvalida_UsaLaPredeterminada() =>
        Assert.Equal(30, ContextoCdk.Configuracion(Contexto(("quotaPerHour", "muchas"))).CuotaBorradoresPorHora);

    [Fact]
    public void ArgumentosNulos_Lanzan()
    {
        Assert.Throws<ArgumentNullException>(() => ContextoCdk.Configuracion(null!));
        Assert.Throws<ArgumentNullException>(() => ContextoCdk.Repositorio(null!));
        Assert.Throws<ArgumentNullException>(() => ContextoCdk.Entorno(null!));
        Assert.Throws<ArgumentNullException>(() => ContextoCdk.Lista(null!));
    }
}
