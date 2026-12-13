using Amazon;
using Amazon.BedrockRuntime;
using Amazon.DynamoDBv2;
using Amazon.Extensions.NETCore.Setup;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Infrastructure.Bedrock;
using CorteLimpio.Infrastructure.Comun;
using CorteLimpio.Infrastructure.Configuracion;
using CorteLimpio.Infrastructure.Persistencia;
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

        services.AddScoped<ICatalogoRepository, DynamoCatalogoRepository>();
        services.AddScoped<ICotizacionRepository, DynamoCotizacionRepository>();
        services.AddScoped<ICopilotoCotizacion, BedrockCopilotoCotizacion>();
        services.AddScoped<IAlmacenIdempotencia, DynamoAlmacenIdempotencia>();
        services.AddScoped<IControlCuotas, DynamoControlCuotas>();

        return services;
    }
}
