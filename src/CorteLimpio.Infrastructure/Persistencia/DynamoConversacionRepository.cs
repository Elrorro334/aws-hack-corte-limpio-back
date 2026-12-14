using System.Globalization;
using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Domain.Conversacion;
using CorteLimpio.Domain.Cotizaciones;
using CorteLimpio.Infrastructure.Configuracion;
using Microsoft.Extensions.Options;

namespace CorteLimpio.Infrastructure.Persistencia;

/// <summary>
/// Turnos en <c>PK=USR#&lt;hash&gt;</c>, <c>SK=CONV#&lt;id&gt;#&lt;turno&gt;</c>. Cada turno se escribe junto con la
/// cotización en una <c>TransactWriteItems</c> condicionada al número de turnos leído (NFR-008-07).
/// </summary>
internal sealed class DynamoConversacionRepository(
    IAmazonDynamoDB dynamo,
    IOptions<OpcionesCorteLimpio> opciones) : IConversacionRepository
{
    public async Task<IReadOnlyList<Turno>> ListarAsync(string propietarioId, string cotizacionId, CancellationToken cancellationToken)
    {
        var turnos = new List<Turno>();
        Dictionary<string, AttributeValue>? inicio = null;
        do
        {
            var respuesta = await dynamo.QueryAsync(
                new QueryRequest
                {
                    TableName = opciones.Value.TableName,
                    KeyConditionExpression = "#pk = :pk AND begins_with(#sk, :prefijo)",
                    ExpressionAttributeNames = new() { ["#pk"] = ClavesTabla.Pk, ["#sk"] = ClavesTabla.Sk },
                    ExpressionAttributeValues = new()
                    {
                        [":pk"] = new AttributeValue { S = ClavesTabla.PkUsuario(propietarioId) },
                        [":prefijo"] = new AttributeValue { S = ClavesTabla.PrefijoTurnos(cotizacionId) }
                    },
                    ConsistentRead = true,
                    ExclusiveStartKey = inicio
                },
                cancellationToken).ConfigureAwait(false);

            turnos.AddRange((respuesta.Items ?? []).Select(MapeoTurno.ATurno));
            inicio = respuesta.LastEvaluatedKey is { Count: > 0 } siguiente ? siguiente : null;
        }
        while (inicio is not null);

        return [.. turnos.OrderBy(t => t.Numero)];
    }

    public async Task CrearAsync(Cotizacion cotizacion, Turno primero, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cotizacion);
        ArgumentNullException.ThrowIfNull(primero);

        var item = MapeoCotizacion.AItem(cotizacion);
        item[MapeoCotizacion.Turnos] = Numero(primero.Numero);
        await dynamo.TransactWriteItemsAsync(
            new TransactWriteItemsRequest
            {
                TransactItems =
                [
                    new TransactWriteItem { Put = Nuevo(item) },
                    new TransactWriteItem { Put = Nuevo(MapeoTurno.AItem(cotizacion, primero)) }
                ]
            },
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> GuardarTurnoAsync(
        Cotizacion cotizacion,
        Turno turno,
        int turnosLeidos,
        bool partidasCambiadas,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cotizacion);
        ArgumentNullException.ThrowIfNull(turno);

        var actualizacion = partidasCambiadas
            ? DynamoCotizacionRepository.Actualizacion(cotizacion)
            : new ActualizacionCotizacion(
                new()
                {
                    [ClavesTabla.Pk] = new AttributeValue { S = ClavesTabla.PkUsuario(cotizacion.PropietarioId) },
                    [ClavesTabla.Sk] = new AttributeValue { S = ClavesTabla.SkCotizacion(cotizacion.Id) }
                },
                "SET",
                new(StringComparer.Ordinal) { ["#pk"] = ClavesTabla.Pk },
                new(StringComparer.Ordinal));

        actualizacion.Nombres["#turnos"] = MapeoCotizacion.Turnos;
        actualizacion.Valores[":turnos"] = Numero(turno.Numero);
        var expresion = AgregarAsignacion(actualizacion.Expresion, "#turnos = :turnos");

        string condicion;
        if (turnosLeidos == 0)
        {
            condicion = "attribute_exists(#pk) AND attribute_not_exists(#turnos)";
        }
        else
        {
            condicion = "attribute_exists(#pk) AND #turnos = :leidos";
            actualizacion.Valores[":leidos"] = Numero(turnosLeidos);
        }

        try
        {
            await dynamo.TransactWriteItemsAsync(
                new TransactWriteItemsRequest
                {
                    TransactItems =
                    [
                        new TransactWriteItem
                        {
                            Update = new Update
                            {
                                TableName = opciones.Value.TableName,
                                Key = actualizacion.Clave,
                                UpdateExpression = expresion,
                                ConditionExpression = condicion,
                                ExpressionAttributeNames = actualizacion.Nombres,
                                ExpressionAttributeValues = actualizacion.Valores
                            }
                        },
                        new TransactWriteItem { Put = Nuevo(MapeoTurno.AItem(cotizacion, turno)) }
                    ]
                },
                cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (TransactionCanceledException)
        {
            return false;
        }
    }

    /// <summary>Agrega una asignación al <c>SET</c>, antes del <c>REMOVE</c> si lo hay.</summary>
    internal static string AgregarAsignacion(string expresion, string asignacion)
    {
        if (expresion == "SET")
        {
            return "SET " + asignacion;
        }

        var remove = expresion.IndexOf(" REMOVE ", StringComparison.Ordinal);
        return remove < 0
            ? $"{expresion}, {asignacion}"
            : $"{expresion[..remove]}, {asignacion}{expresion[remove..]}";
    }

    private Put Nuevo(Dictionary<string, AttributeValue> item) => new()
    {
        TableName = opciones.Value.TableName,
        Item = item,
        ConditionExpression = "attribute_not_exists(#pk)",
        ExpressionAttributeNames = new() { ["#pk"] = ClavesTabla.Pk }
    };

    private static AttributeValue Numero(int valor) => new() { N = valor.ToString(CultureInfo.InvariantCulture) };
}

internal static class MapeoTurno
{
    public static Dictionary<string, AttributeValue> AItem(Cotizacion cotizacion, Turno turno) => new()
    {
        [ClavesTabla.Pk] = new AttributeValue { S = ClavesTabla.PkUsuario(cotizacion.PropietarioId) },
        [ClavesTabla.Sk] = new AttributeValue { S = ClavesTabla.SkTurno(cotizacion.Id, turno.Numero) },
        ["tipo"] = new AttributeValue { S = "turno" },
        ["turno"] = new AttributeValue { N = turno.Numero.ToString(CultureInfo.InvariantCulture) },
        ["texto"] = new AttributeValue { S = turno.Texto },
        ["imagenes"] = new AttributeValue { N = turno.Imagenes.ToString(CultureInfo.InvariantCulture) },
        ["respuesta"] = new AttributeValue { S = turno.Respuesta },
        ["agregadas"] = Lista(turno.Cambios.Agregadas),
        ["actualizadas"] = Lista(turno.Cambios.Actualizadas),
        ["eliminadas"] = Lista(turno.Cambios.Eliminadas),
        ["creadoEn"] = new AttributeValue { S = turno.CreadoEn.ToString("O", CultureInfo.InvariantCulture) },
        ["tokensEntrada"] = new AttributeValue { N = (turno.TokensEntrada ?? 0).ToString(CultureInfo.InvariantCulture) },
        ["tokensSalida"] = new AttributeValue { N = (turno.TokensSalida ?? 0).ToString(CultureInfo.InvariantCulture) }
    };

    public static Turno ATurno(Dictionary<string, AttributeValue> item) => new(
        int.Parse(item["turno"].N, CultureInfo.InvariantCulture),
        item["texto"].S,
        int.Parse(item["imagenes"].N, CultureInfo.InvariantCulture),
        item["respuesta"].S,
        new ResumenCambios(Ids(item, "agregadas"), Ids(item, "actualizadas"), Ids(item, "eliminadas")),
        DateTimeOffset.Parse(item["creadoEn"].S, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind));

    private static AttributeValue Lista(IReadOnlyList<string> ids) => new() { L = [.. ids.Select(id => new AttributeValue { S = id })] };

    private static string[] Ids(Dictionary<string, AttributeValue> item, string atributo) =>
        item.TryGetValue(atributo, out var valor) && valor.L is { } lista ? [.. lista.Select(v => v.S)] : [];
}
