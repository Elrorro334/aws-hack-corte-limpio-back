using Amazon.Extensions.Configuration.SystemsManager;
using CorteLimpio.Api.Configuracion;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace CorteLimpio.Api.IntegrationTests;

public sealed class ConfiguracionSsmTests
{
    private static IConfiguration Con(string? ruta) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { [ConfiguracionSsm.ClaveRuta] = ruta })
        .Build();

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void SinRuta_NoAgregaFuente(string? ruta)
    {
        var builder = new ConfigurationBuilder();

        builder.AgregarParametrosSsm(Con(ruta));

        Assert.Empty(builder.Sources);
    }

    [Fact]
    public void ConRuta_AgregaFuenteObligatoria()
    {
        var builder = new ConfigurationBuilder();

        builder.AgregarParametrosSsm(Con(" /corte-limpio "));

        var fuente = Assert.IsType<SystemsManagerConfigurationSource>(Assert.Single(builder.Sources));
        Assert.Equal("/corte-limpio", fuente.Path);
        Assert.False(fuente.Optional);
    }

    [Theory]
    [InlineData("corte-limpio")]
    [InlineData("/corte-limpio/")]
    [InlineData("/corte//limpio")]
    public void RutaInvalida_Lanza(string ruta)
    {
        var error = Assert.Throws<InvalidOperationException>(() => new ConfigurationBuilder().AgregarParametrosSsm(Con(ruta)));

        Assert.Contains(ConfiguracionSsm.ClaveRuta, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ArgumentosNulos_Lanzan()
    {
        Assert.Throws<ArgumentNullException>(() => ConfiguracionSsm.AgregarParametrosSsm(null!, Con(null)));
        Assert.Throws<ArgumentNullException>(() => new ConfigurationBuilder().AgregarParametrosSsm(null!));
    }

    [Theory]
    [InlineData("/corte-limpio/BEDROCK_MODEL_ID", "BEDROCK_MODEL_ID")]
    [InlineData("/corte-limpio/COGNITO_CLIENT_ID", "COGNITO_CLIENT_ID")]
    public void NombresDeParametro_CoincidenConLasClavesDeConfiguracion(string nombre, string clave)
    {
        var procesador = new DefaultParameterProcessor();
        var valores = procesador.ProcessParameters(
            [new Amazon.SimpleSystemsManagement.Model.Parameter { Name = nombre, Value = "v", Type = "String" }],
            "/corte-limpio");

        Assert.Equal("v", Assert.Single(valores, v => v.Key == clave).Value);
    }
}
