using System.Globalization;
using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Infrastructure.Configuracion;
using Microsoft.Extensions.Options;

namespace CorteLimpio.Infrastructure.Persistencia;

internal sealed class DynamoControlCuotas(
    IAmazonDynamoDB dynamo,
    IOptions<OpcionesCorteLimpio> opciones,
    TimeProvider reloj) : IControlCuotas
{
    private const string Conteo = "conteo";

    public async Task<ResultadoCuota> ConsumirAsync(string propietarioId, CancellationToken cancellationToken)
    {
        var ahora = reloj.GetUtcNow();
        var inicio = new DateTimeOffset(ahora.Year, ahora.Month, ahora.Day, ahora.Hour, 0, 0, TimeSpan.Zero);
        var fin = inicio.AddHours(1);
        var limite = opciones.Value.CuotaBorradoresPorHora ?? OpcionesCorteLimpio.CuotaPredeterminada;

        try
        {
            await dynamo.UpdateItemAsync(
                new UpdateItemRequest
                {
                    TableName = opciones.Value.CacheTableName,
                    Key = new() { [ClavesTabla.Pk] = new AttributeValue { S = ClavesTabla.PkCuota(propietarioId, inicio) } },
                    UpdateExpression = "ADD #conteo :uno SET #expira = if_not_exists(#expira, :expira)",
                    ConditionExpression = "attribute_not_exists(#conteo) OR #conteo < :limite",
                    ExpressionAttributeNames = new() { ["#conteo"] = Conteo, ["#expira"] = ClavesTabla.ExpiraEn },
                    ExpressionAttributeValues = new()
                    {
                        [":uno"] = Numero(1),
                        [":limite"] = Numero(limite),
                        [":expira"] = Numero(fin.AddHours(1).ToUnixTimeSeconds())
                    }
                },
                cancellationToken).ConfigureAwait(false);
            return new ResultadoCuota(true, TimeSpan.Zero);
        }
        catch (ConditionalCheckFailedException)
        {
            return new ResultadoCuota(false, fin - ahora);
        }
    }

    private static AttributeValue Numero(long valor) => new() { N = valor.ToString(CultureInfo.InvariantCulture) };
}
