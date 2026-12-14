using System.Globalization;
using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Infrastructure.Configuracion;
using Microsoft.Extensions.Options;

namespace CorteLimpio.Infrastructure.Persistencia;

/// <summary>
/// Cuota por hora con un contador atómico en la tabla de caché. Los borradores y mensajes consumen una unidad más una
/// por imagen; las cargas tienen su propio tope (NFR-008-13).
/// </summary>
internal sealed class DynamoControlCuotas(
    IAmazonDynamoDB dynamo,
    IOptions<OpcionesCorteLimpio> opciones,
    TimeProvider reloj) : IControlCuotas
{
    private const string Conteo = "conteo";

    public async Task<ResultadoCuota> ConsumirAsync(
        string propietarioId,
        int unidades,
        AmbitoCuota ambito,
        CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(unidades, 1);

        var ahora = reloj.GetUtcNow();
        var inicio = new DateTimeOffset(ahora.Year, ahora.Month, ahora.Day, ahora.Hour, 0, 0, TimeSpan.Zero);
        var fin = inicio.AddHours(1);
        var (pk, limite) = ambito == AmbitoCuota.Cargas
            ? (ClavesTabla.PkCuotaCargas(propietarioId, inicio), OpcionesCorteLimpio.CuotaCargasPorHora)
            : (ClavesTabla.PkCuota(propietarioId, inicio), opciones.Value.CuotaBorradoresPorHora ?? OpcionesCorteLimpio.CuotaPredeterminada);

        if (unidades > limite)
        {
            return new ResultadoCuota(false, fin - ahora);
        }

        try
        {
            await dynamo.UpdateItemAsync(
                new UpdateItemRequest
                {
                    TableName = opciones.Value.CacheTableName,
                    Key = new() { [ClavesTabla.Pk] = new AttributeValue { S = pk } },
                    UpdateExpression = "ADD #conteo :unidades SET #expira = if_not_exists(#expira, :expira)",
                    ConditionExpression = "attribute_not_exists(#conteo) OR #conteo <= :maximo",
                    ExpressionAttributeNames = new() { ["#conteo"] = Conteo, ["#expira"] = ClavesTabla.ExpiraEn },
                    ExpressionAttributeValues = new()
                    {
                        [":unidades"] = Numero(unidades),
                        [":maximo"] = Numero(limite - unidades),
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
