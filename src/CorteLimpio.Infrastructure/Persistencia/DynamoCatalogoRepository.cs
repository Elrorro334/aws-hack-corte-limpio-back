using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Infrastructure.Configuracion;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CorteLimpio.Infrastructure.Persistencia;

internal sealed partial class DynamoCatalogoRepository(
    IAmazonDynamoDB dynamo,
    IOptions<OpcionesCorteLimpio> opciones,
    ILogger<DynamoCatalogoRepository> logger) : ICatalogoRepository
{
    public async Task<CatalogoPrecios> ObtenerAsync(CancellationToken cancellationToken)
    {
        var materiales = new List<Material>();
        Dictionary<string, AttributeValue>? inicio = null;

        do
        {
            var respuesta = await dynamo.QueryAsync(
                new QueryRequest
                {
                    TableName = opciones.Value.TableName,
                    KeyConditionExpression = "#pk = :pk AND begins_with(#sk, :sk)",
                    ExpressionAttributeNames = new() { ["#pk"] = ClavesTabla.Pk, ["#sk"] = ClavesTabla.Sk },
                    ExpressionAttributeValues = new()
                    {
                        [":pk"] = new AttributeValue { S = ClavesTabla.PkCatalogo },
                        [":sk"] = new AttributeValue { S = ClavesTabla.PrefijoMaterial }
                    },
                    ExclusiveStartKey = inicio
                },
                cancellationToken).ConfigureAwait(false);

            foreach (var item in respuesta.Items ?? [])
            {
                var material = MapeoCatalogo.AMaterial(item);
                if (material is null)
                {
                    LogMaterialInvalido(item.TryGetValue(ClavesTabla.Sk, out var sk) ? sk.S : "desconocido");
                    continue;
                }

                materiales.Add(material);
            }

            inicio = respuesta.LastEvaluatedKey is { Count: > 0 } ? respuesta.LastEvaluatedKey : null;
        }
        while (inicio is not null);

        return new CatalogoPrecios(materiales);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Material del catálogo con formato inválido: {Sk}")]
    private partial void LogMaterialInvalido(string sk);
}
