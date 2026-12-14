using Amazon.BedrockRuntime;
using Amazon.DynamoDBv2;
using Amazon.Extensions.NETCore.Setup;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Catalogo.Cache;
using CorteLimpio.Infrastructure.Bedrock;
using CorteLimpio.Infrastructure.Caching;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace CorteLimpio.Infrastructure.Tests;

public sealed class DependencyInjectionTests
{
    private static ServiceProvider Construir(Dictionary<string, string?> valores)
    {
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(valores).Build();
        var servicios = new ServiceCollection();
        servicios.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        servicios.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        servicios.AddSingleton(Substitute.For<IAmazonDynamoDB>());
        servicios.AddSingleton(Substitute.For<IAmazonBedrockRuntime>());
        servicios.AddSingleton(Substitute.For<Amazon.S3.IAmazonS3>());
        servicios.AddScoped(_ => Substitute.For<IUsuarioActual>());
        servicios.AddInfrastructure(configuracion);
        return servicios.BuildServiceProvider();
    }

    [Fact]
    public void ConfiguracionValida_ResuelveLosPuertos()
    {
        using var proveedor = Construir(new()
        {
            ["BEDROCK_MODEL_ID"] = "modelo",
            ["TABLE_NAME"] = "tabla",
            ["CACHE_TABLE_NAME"] = "cache",
            ["IVA_TASA"] = "0.16",
            ["CORS_ORIGINS"] = "http://localhost:3000",
            ["AWS_REGION"] = "us-east-2"
        });
        using var alcance = proveedor.CreateScope();

        Assert.IsType<CatalogoEnCache>(alcance.ServiceProvider.GetRequiredService<ICatalogoRepository>());
        Assert.NotNull(alcance.ServiceProvider.GetRequiredService<ICotizacionRepository>());
        Assert.IsType<CopilotoEnCache>(alcance.ServiceProvider.GetRequiredService<ICopilotoCotizacion>());
        Assert.IsType<CacheHibrida>(alcance.ServiceProvider.GetRequiredService<ICache>());
        Assert.IsType<DynamoDbDistributedCache>(alcance.ServiceProvider.GetRequiredService<IDistributedCache>());
        Assert.NotNull(alcance.ServiceProvider.GetRequiredService<IGeneradorId>());
        Assert.NotNull(alcance.ServiceProvider.GetRequiredService<IReloj>());
        Assert.NotNull(alcance.ServiceProvider.GetRequiredService<IAlmacenIdempotencia>());
        Assert.NotNull(alcance.ServiceProvider.GetRequiredService<IControlCuotas>());
        Assert.Equal(0.16m, alcance.ServiceProvider.GetRequiredService<IParametrosCotizacion>().IvaTasa);
        Assert.Equal("us-east-2", alcance.ServiceProvider.GetRequiredService<AWSOptions>().Region.SystemName);
        Assert.IsType<CorteLimpio.Infrastructure.Cargas.S3AlmacenCargas>(alcance.ServiceProvider.GetRequiredService<IAlmacenCargas>());
        Assert.IsType<CorteLimpio.Infrastructure.Cargas.DynamoRegistroCargas>(alcance.ServiceProvider.GetRequiredService<IRegistroCargas>());
        Assert.IsType<CorteLimpio.Infrastructure.Persistencia.DynamoConversacionRepository>(alcance.ServiceProvider.GetRequiredService<IConversacionRepository>());
        Assert.IsType<BedrockCopilotoConversacion>(alcance.ServiceProvider.GetRequiredService<ICopilotoConversacion>());
        Assert.NotNull(alcance.ServiceProvider.GetRequiredService<Amazon.S3.IAmazonS3>());
    }

    [Fact]
    public void SinRegion_UsaUsEast2()
    {
        using var proveedor = Construir(new());

        Assert.Equal("us-east-2", proveedor.GetRequiredService<AWSOptions>().Region.SystemName);
    }

    [Fact]
    public void RegionConfigurada_SeRespeta()
    {
        using var proveedor = Construir(new() { ["AWS_REGION"] = "us-west-2" });

        Assert.Equal("us-west-2", proveedor.GetRequiredService<AWSOptions>().Region.SystemName);
    }

    [Fact]
    public void ConfiguracionIncompleta_FallaConMensajeClaro()
    {
        using var proveedor = Construir(new());

        var error = Assert.Throws<OptionsValidationException>(
            () => proveedor.GetRequiredService<IOptions<CorteLimpio.Infrastructure.Configuracion.OpcionesCorteLimpio>>().Value);
        Assert.Contains("BEDROCK_MODEL_ID", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ConfiguracionNula_Lanza()
    {
        Assert.Throws<ArgumentNullException>(() => new ServiceCollection().AddInfrastructure(null!));
    }

    [Fact]
    public void RegistraLosClientesDeAws()
    {
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>()).Build();
        var servicios = new ServiceCollection();

        servicios.AddInfrastructure(configuracion);

        Assert.Contains(servicios, d => d.ServiceType == typeof(Amazon.S3.IAmazonS3));
        Assert.Contains(servicios, d => d.ServiceType == typeof(IAmazonDynamoDB));
        Assert.Contains(servicios, d => d.ServiceType == typeof(IAmazonBedrockRuntime));
        Assert.Contains(servicios, d => d.ServiceType == typeof(TimeProvider));
    }
}
