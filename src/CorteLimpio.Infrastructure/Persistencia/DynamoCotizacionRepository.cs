using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Domain.Cotizaciones;
using CorteLimpio.Infrastructure.Configuracion;
using Microsoft.Extensions.Options;

namespace CorteLimpio.Infrastructure.Persistencia;

internal sealed class DynamoCotizacionRepository(
    IAmazonDynamoDB dynamo,
    IOptions<OpcionesCorteLimpio> opciones) : ICotizacionRepository
{
    public async Task<Cotizacion?> ObtenerAsync(string propietarioId, string id, CancellationToken cancellationToken)
    {
        var respuesta = await dynamo.GetItemAsync(
            new GetItemRequest
            {
                TableName = opciones.Value.TableName,
                Key = new()
                {
                    [ClavesTabla.Pk] = new AttributeValue { S = ClavesTabla.PkUsuario(propietarioId) },
                    [ClavesTabla.Sk] = new AttributeValue { S = ClavesTabla.SkCotizacion(id) }
                },
                ConsistentRead = true
            },
            cancellationToken).ConfigureAwait(false);

        return respuesta.Item is { Count: > 0 } item ? MapeoCotizacion.ACotizacion(item, propietarioId) : null;
    }

    public Task AgregarAsync(Cotizacion cotizacion, CancellationToken cancellationToken) =>
        Guardar(cotizacion, "attribute_not_exists(#pk)", cancellationToken);

    public Task ActualizarAsync(Cotizacion cotizacion, CancellationToken cancellationToken) =>
        Guardar(cotizacion, "attribute_exists(#pk)", cancellationToken);

    public Task<PaginaCotizaciones> ListarAsync(
        string propietarioId,
        bool archivadas,
        int limite,
        string? idDesde,
        CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public Task<bool> GuardarArchivoAsync(
        string propietarioId,
        string id,
        DateTimeOffset? archivadaEn,
        DateTimeOffset actualizadaEn,
        CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    private async Task Guardar(Cotizacion cotizacion, string condicion, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cotizacion);

        await dynamo.PutItemAsync(
            new PutItemRequest
            {
                TableName = opciones.Value.TableName,
                Item = MapeoCotizacion.AItem(cotizacion),
                ConditionExpression = condicion,
                ExpressionAttributeNames = new() { ["#pk"] = ClavesTabla.Pk }
            },
            cancellationToken).ConfigureAwait(false);
    }
}
