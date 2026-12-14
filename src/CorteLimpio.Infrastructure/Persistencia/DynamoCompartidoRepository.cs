using System.Text.RegularExpressions;
using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Domain.Compartir;
using CorteLimpio.Infrastructure.Configuracion;
using Microsoft.Extensions.Options;

namespace CorteLimpio.Infrastructure.Persistencia;

/// <summary>
/// Enlace público: bloque <c>compartido</c> en el ítem <c>COT#</c> del dueño e ítem <c>COMP#&lt;sha256(token)&gt;</c>,
/// siempre en una sola transacción con condición (NFR-007-01, 05 a 07).
/// </summary>
internal sealed partial class DynamoCompartidoRepository(
    IAmazonDynamoDB dynamo,
    IOptions<OpcionesCorteLimpio> opciones) : ICompartidoRepository
{
    private string Tabla => opciones.Value.TableName ?? throw new InvalidOperationException("Falta el nombre de la tabla.");

    public async Task<EnlacePublico?> ObtenerAsync(string tokenHash, CancellationToken cancellationToken)
    {
        var respuesta = await dynamo.GetItemAsync(
            new GetItemRequest { TableName = Tabla, Key = LlavePublica(tokenHash), ConsistentRead = true },
            cancellationToken).ConfigureAwait(false);

        return respuesta.Item is { Count: > 0 } item ? MapeoCompartir.APublico(item, tokenHash) : null;
    }

    public Task<bool> CrearAsync(
        string propietarioId,
        string cotizacionId,
        DateTimeOffset? actualizadaLeida,
        EnlaceCompartido enlace,
        InstantaneaPublica instantanea,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(enlace);
        var (condicion, valores) = Leida(actualizadaLeida);
        valores[":c"] = MapeoCompartir.AMapa(enlace);

        return Transaccion(
            [
                new TransactWriteItem
                {
                    Update = new Update
                    {
                        TableName = Tabla,
                        Key = LlaveCotizacion(propietarioId, cotizacionId),
                        UpdateExpression = "SET #comp = :c",
                        ConditionExpression = $"attribute_exists(#pk) AND attribute_not_exists(#comp) AND {condicion}",
                        ExpressionAttributeNames = Nombres(),
                        ExpressionAttributeValues = valores
                    }
                },
                PonerPublico(propietarioId, cotizacionId, enlace, instantanea)
            ],
            cancellationToken);
    }

    public Task<bool> ActualizarAsync(
        string propietarioId,
        string cotizacionId,
        DateTimeOffset? actualizadaLeida,
        EnlaceCompartido enlace,
        InstantaneaPublica instantanea,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(enlace);
        var (condicion, valores) = Leida(actualizadaLeida);
        valores[":h"] = new AttributeValue { S = enlace.TokenHash };
        valores[":ie"] = new AttributeValue { S = MapeoCompartir.Fecha(enlace.InstantaneaEn) };
        valores[":ex"] = new AttributeValue { S = MapeoCompartir.Fecha(enlace.ExpiraEn) };

        return Transaccion(
            [
                new TransactWriteItem
                {
                    Update = new Update
                    {
                        TableName = Tabla,
                        Key = LlaveCotizacion(propietarioId, cotizacionId),
                        UpdateExpression = "SET #comp.#ie = :ie, #comp.#ex = :ex",
                        ConditionExpression = $"attribute_exists(#pk) AND #comp.#th = :h AND {condicion}",
                        ExpressionAttributeNames = Nombres(),
                        ExpressionAttributeValues = valores
                    }
                },
                new TransactWriteItem
                {
                    Update = new Update
                    {
                        TableName = Tabla,
                        Key = LlavePublica(enlace.TokenHash),
                        UpdateExpression = "SET #inst = :inst, #ie = :ie, #ex = :ex",
                        ConditionExpression = "attribute_exists(#pk) AND attribute_not_exists(#rev)",
                        ExpressionAttributeNames = new()
                        {
                            ["#pk"] = ClavesTabla.Pk,
                            ["#inst"] = "instantanea",
                            ["#ie"] = "instantaneaEn",
                            ["#ex"] = ClavesTabla.ExpiraEn,
                            ["#rev"] = "revocadoEn"
                        },
                        ExpressionAttributeValues = new()
                        {
                            [":inst"] = MapeoCompartir.AInstantanea(instantanea),
                            [":ie"] = new AttributeValue { S = MapeoCompartir.Fecha(enlace.InstantaneaEn) },
                            [":ex"] = MapeoCompartir.Epoca(enlace.ExpiraEn)
                        }
                    }
                }
            ],
            cancellationToken);
    }

    public Task<bool> ReemplazarAsync(
        string propietarioId,
        string cotizacionId,
        DateTimeOffset? actualizadaLeida,
        string tokenHashAnterior,
        EnlaceCompartido enlace,
        InstantaneaPublica instantanea,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(enlace);
        var (condicion, valores) = Leida(actualizadaLeida);
        valores[":c"] = MapeoCompartir.AMapa(enlace);
        valores[":h"] = new AttributeValue { S = tokenHashAnterior };

        return Transaccion(
            [
                new TransactWriteItem
                {
                    Update = new Update
                    {
                        TableName = Tabla,
                        Key = LlaveCotizacion(propietarioId, cotizacionId),
                        UpdateExpression = "SET #comp = :c",
                        ConditionExpression = $"attribute_exists(#pk) AND #comp.#th = :h AND {condicion}",
                        ExpressionAttributeNames = Nombres(),
                        ExpressionAttributeValues = valores
                    }
                },
                new TransactWriteItem { Delete = new Delete { TableName = Tabla, Key = LlavePublica(tokenHashAnterior) } },
                PonerPublico(propietarioId, cotizacionId, enlace, instantanea)
            ],
            cancellationToken);
    }

    public Task<bool> ArchivarConEnlaceAsync(
        string propietarioId,
        string cotizacionId,
        DateTimeOffset archivadaEn,
        string tokenHash,
        CancellationToken cancellationToken)
    {
        var fecha = new AttributeValue { S = MapeoCompartir.Fecha(archivadaEn) };
        return Transaccion(
            [
                new TransactWriteItem
                {
                    Update = new Update
                    {
                        TableName = Tabla,
                        Key = LlaveCotizacion(propietarioId, cotizacionId),
                        UpdateExpression = "SET #act = :f, #arch = :f REMOVE #comp",
                        ConditionExpression = "attribute_exists(#pk) AND #comp.#th = :h",
                        ExpressionAttributeNames = Nombres(),
                        ExpressionAttributeValues = new() { [":f"] = fecha, [":h"] = new AttributeValue { S = tokenHash } }
                    }
                },
                new TransactWriteItem { Delete = new Delete { TableName = Tabla, Key = LlavePublica(tokenHash) } }
            ],
            cancellationToken);
    }

    public Task<bool> RevocarAsync(string propietarioId, string cotizacionId, string tokenHash, CancellationToken cancellationToken) =>
        Transaccion(
            [
                new TransactWriteItem
                {
                    Update = new Update
                    {
                        TableName = Tabla,
                        Key = LlaveCotizacion(propietarioId, cotizacionId),
                        UpdateExpression = "REMOVE #comp",
                        ConditionExpression = "attribute_exists(#pk) AND #comp.#th = :h",
                        ExpressionAttributeNames = Nombres(),
                        ExpressionAttributeValues = new() { [":h"] = new AttributeValue { S = tokenHash } }
                    }
                },
                new TransactWriteItem { Delete = new Delete { TableName = Tabla, Key = LlavePublica(tokenHash) } }
            ],
            cancellationToken);

    public async Task RegistrarVistaAsync(string tokenHash, DateTimeOffset ahora, CancellationToken cancellationToken)
    {
        try
        {
            await dynamo.UpdateItemAsync(
                new UpdateItemRequest
                {
                    TableName = Tabla,
                    Key = LlavePublica(tokenHash),
                    UpdateExpression = "ADD #vistas :uno SET #ultima = :ahora",
                    ConditionExpression = "attribute_exists(#pk) AND attribute_not_exists(#rev)",
                    ExpressionAttributeNames = new()
                    {
                        ["#pk"] = ClavesTabla.Pk,
                        ["#vistas"] = "vistas",
                        ["#ultima"] = "ultimaVistaEn",
                        ["#rev"] = "revocadoEn"
                    },
                    ExpressionAttributeValues = new()
                    {
                        [":uno"] = new AttributeValue { N = "1" },
                        [":ahora"] = new AttributeValue { S = MapeoCompartir.Fecha(ahora) }
                    }
                },
                cancellationToken).ConfigureAwait(false);
        }
        catch (ConditionalCheckFailedException)
        {
            // El enlace se revocó entre la lectura y el contador: no hay vista que sumar.
        }
    }

    /// <summary>Condición optimista sobre <c>actualizadaEn</c> tal como se leyó.</summary>
    internal static (string Condicion, Dictionary<string, AttributeValue> Valores) Leida(DateTimeOffset? actualizadaLeida) =>
        actualizadaLeida is { } leida
            ? ("#act = :leida", new() { [":leida"] = new AttributeValue { S = MapeoCompartir.Fecha(leida) } })
            : ("attribute_not_exists(#act)", []);

    private TransactWriteItem PonerPublico(string propietarioId, string cotizacionId, EnlaceCompartido enlace, InstantaneaPublica instantanea) =>
        new()
        {
            Put = new Put
            {
                TableName = Tabla,
                Item = MapeoCompartir.AItemPublico(propietarioId, cotizacionId, enlace, instantanea),
                ConditionExpression = "attribute_not_exists(#pk)",
                ExpressionAttributeNames = new() { ["#pk"] = ClavesTabla.Pk }
            }
        };

    private async Task<bool> Transaccion(List<TransactWriteItem> items, CancellationToken cancellationToken)
    {
        try
        {
            foreach (var item in items)
            {
                if (item.Update is { } update)
                {
                    update.ExpressionAttributeNames = SoloUsados(update.ExpressionAttributeNames, update.UpdateExpression, update.ConditionExpression);
                }
            }

            await dynamo.TransactWriteItemsAsync(new TransactWriteItemsRequest { TransactItems = items }, cancellationToken)
                .ConfigureAwait(false);
            return true;
        }
        catch (TransactionCanceledException)
        {
            return false;
        }
    }

    /// <summary>DynamoDB rechaza nombres de atributo declarados que la expresión no usa.</summary>
    internal static Dictionary<string, string>? SoloUsados(Dictionary<string, string>? nombres, params string?[] expresiones)
    {
        var usados = new HashSet<string>(
            expresiones.Where(e => e is not null).SelectMany(e => NombreAtributo().Matches(e!).Select(m => m.Value)),
            StringComparer.Ordinal);
        var filtrados = (nombres ?? []).Where(n => usados.Contains(n.Key)).ToDictionary(n => n.Key, n => n.Value, StringComparer.Ordinal);
        return filtrados.Count == 0 ? null : filtrados;
    }

    [GeneratedRegex("#[A-Za-z0-9_]+", RegexOptions.CultureInvariant, 100)]
    private static partial Regex NombreAtributo();

    private static Dictionary<string, string> Nombres() => new()
    {
        ["#pk"] = ClavesTabla.Pk,
        ["#comp"] = MapeoCompartir.Compartido,
        ["#act"] = "actualizadaEn",
        ["#arch"] = "archivadaEn",
        ["#th"] = "tokenHash",
        ["#ie"] = "instantaneaEn",
        ["#ex"] = "expiraEn"
    };

    private static Dictionary<string, AttributeValue> LlaveCotizacion(string propietarioId, string cotizacionId) => new()
    {
        [ClavesTabla.Pk] = new AttributeValue { S = ClavesTabla.PkUsuario(propietarioId) },
        [ClavesTabla.Sk] = new AttributeValue { S = ClavesTabla.SkCotizacion(cotizacionId) }
    };

    private static Dictionary<string, AttributeValue> LlavePublica(string tokenHash) => new()
    {
        [ClavesTabla.Pk] = new AttributeValue { S = ClavesTabla.PkPublico(tokenHash) },
        [ClavesTabla.Sk] = new AttributeValue { S = MapeoCompartir.SkPublico }
    };
}
