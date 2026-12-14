using System.Globalization;
using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Infrastructure.Configuracion;
using Microsoft.Extensions.Options;

namespace CorteLimpio.Infrastructure.Persistencia;

internal sealed class DynamoAlmacenIdempotencia(
    IAmazonDynamoDB dynamo,
    IOptions<OpcionesCorteLimpio> opciones,
    TimeProvider reloj) : IAlmacenIdempotencia
{
    public static readonly TimeSpan Vigencia = TimeSpan.FromHours(24);
    private const string Huella = "huella";
    private const string CotizacionId = "cotizacionId";

    public async Task<RegistroIdempotencia?> ReservarAsync(
        string propietarioId,
        string clave,
        string huella,
        CancellationToken cancellationToken)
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
                        [ClavesTabla.Pk] = new AttributeValue { S = ClavesTabla.PkIdempotencia(propietarioId, clave) },
                        [Huella] = new AttributeValue { S = huella },
                        [ClavesTabla.ExpiraEn] = Numero(ahora.Add(Vigencia).ToUnixTimeSeconds())
                    },
                    ConditionExpression = "attribute_not_exists(#pk) OR #expira < :ahora",
                    ExpressionAttributeNames = new() { ["#pk"] = ClavesTabla.Pk, ["#expira"] = ClavesTabla.ExpiraEn },
                    ExpressionAttributeValues = new() { [":ahora"] = Numero(ahora.ToUnixTimeSeconds()) },
                    ReturnValuesOnConditionCheckFailure = ReturnValuesOnConditionCheckFailure.ALL_OLD
                },
                cancellationToken).ConfigureAwait(false);
            return null;
        }
        catch (ConditionalCheckFailedException ex)
        {
            var previo = ex.Item ?? [];
            return new RegistroIdempotencia(
                previo.TryGetValue(Huella, out var h) ? h.S ?? string.Empty : string.Empty,
                previo.TryGetValue(CotizacionId, out var id) ? id.S : null);
        }
    }

    public Task CompletarAsync(string propietarioId, string clave, string cotizacionId, CancellationToken cancellationToken) =>
        dynamo.UpdateItemAsync(
            new UpdateItemRequest
            {
                TableName = opciones.Value.CacheTableName,
                Key = Llave(propietarioId, clave),
                UpdateExpression = "SET #cot = :cot",
                ConditionExpression = "attribute_exists(#pk)",
                ExpressionAttributeNames = new() { ["#cot"] = CotizacionId, ["#pk"] = ClavesTabla.Pk },
                ExpressionAttributeValues = new() { [":cot"] = new AttributeValue { S = cotizacionId } }
            },
            cancellationToken);

    public async Task LiberarAsync(string propietarioId, string clave, CancellationToken cancellationToken)
    {
        try
        {
            await dynamo.DeleteItemAsync(
                new DeleteItemRequest
                {
                    TableName = opciones.Value.CacheTableName,
                    Key = Llave(propietarioId, clave),
                    ConditionExpression = "attribute_not_exists(#cot)",
                    ExpressionAttributeNames = new() { ["#cot"] = CotizacionId }
                },
                cancellationToken).ConfigureAwait(false);
        }
        catch (ConditionalCheckFailedException)
        {
            // La clave ya quedó ligada a una cotización: no se libera.
            return;
        }
    }

    private static Dictionary<string, AttributeValue> Llave(string propietarioId, string clave) => new()
    {
        [ClavesTabla.Pk] = new AttributeValue { S = ClavesTabla.PkIdempotencia(propietarioId, clave) }
    };

    private static AttributeValue Numero(long valor) => new() { N = valor.ToString(CultureInfo.InvariantCulture) };
}
