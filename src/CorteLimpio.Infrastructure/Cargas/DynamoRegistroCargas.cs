using System.Globalization;
using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Infrastructure.Configuracion;
using CorteLimpio.Infrastructure.Persistencia;
using Microsoft.Extensions.Options;

namespace CorteLimpio.Infrastructure.Cargas;

/// <summary>Marca cada carga como usada una sola vez, con TTL de 24 h en la tabla de caché (NFR-008-05).</summary>
internal sealed class DynamoRegistroCargas(
    IAmazonDynamoDB dynamo,
    IOptions<OpcionesCorteLimpio> opciones,
    TimeProvider reloj) : IRegistroCargas
{
    public static TimeSpan Retencion => TimeSpan.FromHours(24);

    public async Task<bool> MarcarUsadaAsync(string propietarioId, string idCarga, CancellationToken cancellationToken)
    {
        var ahora = reloj.GetUtcNow();
        try
        {
            await dynamo.PutItemAsync(
                new PutItemRequest
                {
                    TableName = opciones.Value.CacheTableName,
                    Item = new()
                    {
                        [ClavesTabla.Pk] = new AttributeValue { S = ClavesTabla.PkCarga(propietarioId, idCarga) },
                        ["usadaEn"] = new AttributeValue { S = ahora.ToString("O", CultureInfo.InvariantCulture) },
                        [ClavesTabla.ExpiraEn] = new AttributeValue
                        {
                            N = ahora.Add(Retencion).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)
                        }
                    },
                    ConditionExpression = "attribute_not_exists(#pk)",
                    ExpressionAttributeNames = new() { ["#pk"] = ClavesTabla.Pk }
                },
                cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (ConditionalCheckFailedException)
        {
            return false;
        }
    }
}
