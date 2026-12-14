using System.Globalization;
using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Domain.Compartir;
using CorteLimpio.Infrastructure.Configuracion;
using Microsoft.Extensions.Options;

namespace CorteLimpio.Infrastructure.Persistencia;

/// <summary>Perfil del taller en <c>PK=USR#&lt;hash&gt;</c>, <c>SK=PERFIL</c> (plan 007, sección 3).</summary>
internal sealed class DynamoPerfilTallerRepository(
    IAmazonDynamoDB dynamo,
    IOptions<OpcionesCorteLimpio> opciones) : IPerfilTallerRepository
{
    public async Task<PerfilTaller?> ObtenerAsync(string propietarioId, CancellationToken cancellationToken)
    {
        var respuesta = await dynamo.GetItemAsync(
            new GetItemRequest
            {
                TableName = opciones.Value.TableName,
                Key = Llave(propietarioId),
                ConsistentRead = true
            },
            cancellationToken).ConfigureAwait(false);

        return respuesta.Item is { Count: > 0 } item ? MapeoCompartir.APerfil(item) : null;
    }

    public async Task GuardarAsync(string propietarioId, PerfilTaller perfil, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(perfil);

        var item = MapeoCompartir.AItem(perfil);
        foreach (var (clave, valor) in Llave(propietarioId))
        {
            item[clave] = valor;
        }

        await dynamo.PutItemAsync(
            new PutItemRequest { TableName = opciones.Value.TableName, Item = item },
            cancellationToken).ConfigureAwait(false);
    }

    private static Dictionary<string, AttributeValue> Llave(string propietarioId) => new()
    {
        [ClavesTabla.Pk] = new AttributeValue { S = ClavesTabla.PkUsuario(propietarioId) },
        [ClavesTabla.Sk] = new AttributeValue { S = ClavesTabla.SkPerfil }
    };
}
