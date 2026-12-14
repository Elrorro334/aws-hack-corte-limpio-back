using Amazon;
using Amazon.BedrockRuntime;
using Amazon.S3;
using Amazon.DynamoDBv2;
using Amazon.Extensions.NETCore.Setup;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Catalogo.Cache;
using CorteLimpio.Infrastructure.Bedrock;
using CorteLimpio.Infrastructure.Cargas;
using CorteLimpio.Infrastructure.Caching;
using CorteLimpio.Infrastructure.Comun;
using CorteLimpio.Infrastructure.Configuracion;
using CorteLimpio.Infrastructure.Persistencia;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace CorteLimpio.Infrastructure;

public static class DependencyInjection
{
    public const string RegionPredeterminada = "us-east-2";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<OpcionesCorteLimpio>()
            .Configure(opciones => LectorOpcionesCorteLimpio.Leer(configuration, opciones))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<OpcionesCorteLimpio>, ValidadorOpcionesCorteLimpio>();

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IReloj, RelojSistema>();
        services.AddSingleton<IGeneradorId, UlidGeneradorId>();
        services.AddSingleton<IParametrosCotizacion, ParametrosCotizacion>();

        var region = configuration["AWS_REGION"];
        services.AddDefaultAWSOptions(new AWSOptions
        {
            Region = RegionEndpoint.GetBySystemName(string.IsNullOrWhiteSpace(region) ? RegionPredeterminada : region)
        });
        services.TryAddAWSService<IAmazonDynamoDB>();
        services.TryAddAWSService<IAmazonBedrockRuntime>();
        services.TryAddAWSService<IAmazonS3>();

        services.AddSingleton<IDistributedCache, DynamoDbDistributedCache>();
        services.AddHybridCache();
        services.AddSingleton<ICache, CacheHibrida>();

        services.AddScoped<DynamoCatalogoRepository>();
        services.AddScoped<ICatalogoRepository>(sp => new CatalogoEnCache(
            sp.GetRequiredService<DynamoCatalogoRepository>(),
            sp.GetRequiredService<ICache>()));
        services.AddScoped<ICatalogoPersonalRepository, DynamoCatalogoPersonalRepository>();
        services.AddScoped<ICotizacionRepository, DynamoCotizacionRepository>();
        services.AddScoped<IPerfilTallerRepository, DynamoPerfilTallerRepository>();
        services.AddScoped<ICompartidoRepository, DynamoCompartidoRepository>();
        services.AddSingleton<IGeneradorToken, GeneradorTokenSeguro>();
        services.AddScoped<BedrockCopilotoCotizacion>();
        services.AddScoped<ICopilotoCotizacion>(sp => new CopilotoEnCache(
            sp.GetRequiredService<BedrockCopilotoCotizacion>(),
            sp.GetRequiredService<ICache>(),
            sp.GetRequiredService<IUsuarioActual>(),
            sp.GetRequiredService<IOptions<OpcionesCorteLimpio>>()));
        services.AddScoped<IAlmacenIdempotencia, DynamoAlmacenIdempotencia>();
        services.AddScoped<IControlCuotas, DynamoControlCuotas>();
        services.AddScoped<IAlmacenCargas, S3AlmacenCargas>();
        services.AddScoped<IRegistroCargas, DynamoRegistroCargas>();
        services.AddScoped<IConversacionRepository, DynamoConversacionRepository>();
        services.AddScoped<ICopilotoConversacion, BedrockCopilotoConversacion>();

        return services;
    }
}
