using System.Globalization;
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
    public const int MaximoLecturasListado = 5;

    private const string ProyeccionResumen =
        "id, cliente, descripcion, estado, partidas, totales, creadaEn, actualizadaEn, archivadaEn";

    private static readonly string[] AtributosOpcionales = ["cliente", "actualizadaEn", "archivadaEn"];

    private const string FiltroActivas = "attribute_not_exists(#arch) OR #arch = :nulo";
    private const string FiltroArchivadas = "attribute_exists(#arch) AND #arch <> :nulo";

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

    /// <summary>
    /// Reescribe los atributos de la cotización con <c>UpdateItem</c> y no con <c>PutItem</c>: así no borra el bloque
    /// <c>compartido</c>, que escriben las transacciones del enlace público (spec 007).
    /// </summary>
    public async Task ActualizarAsync(Cotizacion cotizacion, CancellationToken cancellationToken)
    {
        var actualizacion = Actualizacion(cotizacion);
        await dynamo.UpdateItemAsync(
            new UpdateItemRequest
            {
                TableName = opciones.Value.TableName,
                Key = actualizacion.Clave,
                UpdateExpression = actualizacion.Expresion,
                ConditionExpression = "attribute_exists(#pk)",
                ExpressionAttributeNames = actualizacion.Nombres,
                ExpressionAttributeValues = actualizacion.Valores
            },
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// <c>SET</c> de todos los atributos de la cotización y <c>REMOVE</c> de los opcionales vacíos. No toca
    /// <c>compartido</c> (spec 007) ni <c>turnos</c> (spec 008), que tienen sus propias escrituras.
    /// </summary>
    internal static ActualizacionCotizacion Actualizacion(Cotizacion cotizacion)
    {
        ArgumentNullException.ThrowIfNull(cotizacion);

        var item = MapeoCotizacion.AItem(cotizacion);
        var nombres = new Dictionary<string, string>(StringComparer.Ordinal) { ["#pk"] = ClavesTabla.Pk };
        var valores = new Dictionary<string, AttributeValue>(StringComparer.Ordinal);
        var asignaciones = new List<string>();
        var indice = 0;
        foreach (var (atributo, valor) in item.Where(a => a.Key is not ClavesTabla.Pk and not ClavesTabla.Sk).OrderBy(a => a.Key, StringComparer.Ordinal))
        {
            nombres[$"#a{indice}"] = atributo;
            valores[$":a{indice}"] = valor;
            asignaciones.Add($"#a{indice} = :a{indice}");
            indice++;
        }

        var quitar = new List<string>();
        foreach (var opcional in AtributosOpcionales.Where(a => !item.ContainsKey(a)))
        {
            nombres[$"#a{indice}"] = opcional;
            quitar.Add($"#a{indice}");
            indice++;
        }

        return new ActualizacionCotizacion(
            new()
            {
                [ClavesTabla.Pk] = item[ClavesTabla.Pk],
                [ClavesTabla.Sk] = item[ClavesTabla.Sk]
            },
            "SET " + string.Join(", ", asignaciones) + (quitar.Count > 0 ? " REMOVE " + string.Join(", ", quitar) : string.Empty),
            nombres,
            valores);
    }

    public async Task<PaginaCotizaciones> ListarAsync(
        string propietarioId,
        bool archivadas,
        int limite,
        string? idDesde,
        CancellationToken cancellationToken)
    {
        var pk = ClavesTabla.PkUsuario(propietarioId);
        Dictionary<string, AttributeValue>? claveInicio = idDesde is null
            ? null
            : new()
            {
                [ClavesTabla.Pk] = new AttributeValue { S = pk },
                [ClavesTabla.Sk] = new AttributeValue { S = ClavesTabla.SkCotizacion(idDesde) }
            };

        var objetivo = limite + 1;
        var resumenes = new List<ResumenCotizacion>(objetivo);
        var filtro = archivadas ? FiltroArchivadas : FiltroActivas;

        for (var lectura = 0; lectura < MaximoLecturasListado && resumenes.Count < objetivo; lectura++)
        {
            var solicitud = new QueryRequest
            {
                TableName = opciones.Value.TableName,
                KeyConditionExpression = "#pk = :pk AND begins_with(#sk, :cot)",
                FilterExpression = filtro,
                ProjectionExpression = ProyeccionResumen,
                ExpressionAttributeNames = new()
                {
                    ["#pk"] = ClavesTabla.Pk,
                    ["#sk"] = ClavesTabla.Sk,
                    ["#arch"] = "archivadaEn"
                },
                ExpressionAttributeValues = new()
                {
                    [":pk"] = new AttributeValue { S = pk },
                    [":cot"] = new AttributeValue { S = ClavesTabla.PrefijoCotizacion },
                    [":nulo"] = new AttributeValue { NULL = true }
                },
                ScanIndexForward = false,
                Limit = objetivo,
                ExclusiveStartKey = claveInicio
            };

            var respuesta = await dynamo.QueryAsync(solicitud, cancellationToken).ConfigureAwait(false);

            if (respuesta.Items is { Count: > 0 })
            {
                foreach (var item in respuesta.Items)
                {
                    resumenes.Add(ResumenCotizacion.Desde(MapeoCotizacion.ACotizacion(item, propietarioId)));
                    if (resumenes.Count >= objetivo)
                    {
                        break;
                    }
                }
            }

            claveInicio = respuesta.LastEvaluatedKey is { Count: > 0 } ? respuesta.LastEvaluatedKey : null;
            if (claveInicio is null)
            {
                break;
            }
        }

        if (resumenes.Count > limite)
        {
            var pagina = resumenes.GetRange(0, limite);
            return new PaginaCotizaciones(pagina, pagina[^1].Id, HayMas: true);
        }

        if (claveInicio is not null)
        {
            var ultimoId = resumenes.Count > 0 ? resumenes[^1].Id : ExtraerIdDeSk(claveInicio);
            return new PaginaCotizaciones(resumenes, ultimoId, HayMas: ultimoId is not null);
        }

        return new PaginaCotizaciones(resumenes, UltimoIdEvaluado: null, HayMas: false);
    }

    public async Task<LecturaCotizaciones> LeerAsync(
        string propietarioId,
        RangoUlid? rango,
        string? idDesde,
        int tamano,
        CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(tamano);

        var pk = ClavesTabla.PkUsuario(propietarioId);
        var valores = new Dictionary<string, AttributeValue> { [":pk"] = new AttributeValue { S = pk } };
        string condicion;
        if (rango is null)
        {
            condicion = "#pk = :pk AND begins_with(#sk, :cot)";
            valores[":cot"] = new AttributeValue { S = ClavesTabla.PrefijoCotizacion };
        }
        else
        {
            condicion = "#pk = :pk AND #sk BETWEEN :min AND :max";
            valores[":min"] = new AttributeValue { S = ClavesTabla.SkCotizacion(rango.Minimo) };
            valores[":max"] = new AttributeValue { S = ClavesTabla.SkCotizacion(rango.Maximo) };
        }

        var respuesta = await dynamo.QueryAsync(
            new QueryRequest
            {
                TableName = opciones.Value.TableName,
                KeyConditionExpression = condicion,
                ProjectionExpression = ProyeccionResumen,
                ExpressionAttributeNames = new() { ["#pk"] = ClavesTabla.Pk, ["#sk"] = ClavesTabla.Sk },
                ExpressionAttributeValues = valores,
                ScanIndexForward = false,
                Limit = tamano,
                ExclusiveStartKey = idDesde is null
                    ? null
                    : new()
                    {
                        [ClavesTabla.Pk] = new AttributeValue { S = pk },
                        [ClavesTabla.Sk] = new AttributeValue { S = ClavesTabla.SkCotizacion(idDesde) }
                    }
            },
            cancellationToken).ConfigureAwait(false);

        var elementos = respuesta.Items is { Count: > 0 }
            ? respuesta.Items.Select(item => MapeoCotizacion.ACotizacion(item, propietarioId)).ToList()
            : [];

        var siguiente = respuesta.LastEvaluatedKey is { Count: > 0 } ? ExtraerIdDeSk(respuesta.LastEvaluatedKey) : null;
        return new LecturaCotizaciones(elementos, siguiente);
    }

    public async Task<bool> GuardarArchivoAsync(
        string propietarioId,
        string id,
        DateTimeOffset? archivadaEn,
        DateTimeOffset actualizadaEn,
        CancellationToken cancellationToken)
    {
        var valores = new Dictionary<string, AttributeValue>
        {
            [":act"] = new AttributeValue
            {
                S = actualizadaEn.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture)
            }
        };

        string expresion;
        var condicion = "attribute_exists(#pk)";
        if (archivadaEn is not null)
        {
            // Con enlace activo se archiva con ICompartidoRepository.ArchivarConEnlaceAsync (FR-007-08).
            expresion = "SET #act = :act, #arch = :arch";
            condicion += " AND attribute_not_exists(#comp)";
            valores[":arch"] = new AttributeValue
            {
                S = archivadaEn.Value.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture)
            };
        }
        else
        {
            expresion = "SET #act = :act REMOVE #arch";
        }

        try
        {
            await dynamo.UpdateItemAsync(
                new UpdateItemRequest
                {
                    TableName = opciones.Value.TableName,
                    Key = new()
                    {
                        [ClavesTabla.Pk] = new AttributeValue { S = ClavesTabla.PkUsuario(propietarioId) },
                        [ClavesTabla.Sk] = new AttributeValue { S = ClavesTabla.SkCotizacion(id) }
                    },
                    UpdateExpression = expresion,
                    ConditionExpression = condicion,
                    ExpressionAttributeNames = archivadaEn is null
                        ? new() { ["#pk"] = ClavesTabla.Pk, ["#act"] = "actualizadaEn", ["#arch"] = "archivadaEn" }
                        : new()
                        {
                            ["#pk"] = ClavesTabla.Pk,
                            ["#act"] = "actualizadaEn",
                            ["#arch"] = "archivadaEn",
                            ["#comp"] = MapeoCompartir.Compartido
                        },
                    ExpressionAttributeValues = valores
                },
                cancellationToken).ConfigureAwait(false);

            return true;
        }
        catch (ConditionalCheckFailedException)
        {
            return false;
        }
    }

    private static string? ExtraerIdDeSk(Dictionary<string, AttributeValue> clave) =>
        clave.TryGetValue(ClavesTabla.Sk, out var sk)
        && sk.S is not null
        && sk.S.StartsWith(ClavesTabla.PrefijoCotizacion, StringComparison.Ordinal)
            ? sk.S[ClavesTabla.PrefijoCotizacion.Length..]
            : null;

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

internal sealed record ActualizacionCotizacion(
    Dictionary<string, AttributeValue> Clave,
    string Expresion,
    Dictionary<string, string> Nombres,
    Dictionary<string, AttributeValue> Valores);
