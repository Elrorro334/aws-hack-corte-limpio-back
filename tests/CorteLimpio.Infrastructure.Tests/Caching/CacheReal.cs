using Amazon.DynamoDBv2;
using CorteLimpio.Infrastructure.Caching;
using CorteLimpio.Infrastructure.Configuracion;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CorteLimpio.Infrastructure.Tests.Caching;

/// <summary>Construye la caché real (HybridCache), con o sin L2 en DynamoDB.</summary>
internal static class CacheReal
{
    public static ServiceProvider Proveedor(IAmazonDynamoDB? dynamo = null, string? tabla = null, TimeProvider? reloj = null)
    {
        var servicios = new ServiceCollection();
        servicios.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        servicios.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        if (dynamo is not null)
        {
            var opciones = Datos.Opciones().Value;
            opciones.CacheTableName = tabla;
            servicios.AddSingleton<IDistributedCache>(new DynamoDbDistributedCache(
                dynamo,
                Options.Create(opciones),
                reloj ?? TimeProvider.System,
                NullLogger<DynamoDbDistributedCache>.Instance));
        }

        servicios.AddHybridCache();
        return servicios.BuildServiceProvider();
    }

    public static CacheHibrida Cache(ServiceProvider proveedor) => new(proveedor.GetRequiredService<HybridCache>());
}
