using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Catalogo.Personal;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Catalogo.Personal;
using CorteLimpio.Infrastructure.Configuracion;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CorteLimpio.Infrastructure.Persistencia;

/// <summary>
/// Capa personal del catálogo en <c>PK=USR#&lt;hash&gt;</c>, <c>SK=MAT#&lt;categoria&gt;#&lt;clave&gt;</c>
/// (NFR-006-01, 05, 09). Nunca escribe en <c>PK=CATALOGO</c>.
/// </summary>
internal sealed partial class DynamoCatalogoPersonalRepository(
    IAmazonDynamoDB dynamo,
    IOptions<OpcionesCorteLimpio> opciones,
    ILogger<DynamoCatalogoPersonalRepository> logger) : ICatalogoPersonalRepository
{
    public const int MaximoPaginas = 2;
    public const int TamanoLote = 25;
    public const int MaximoReintentos = 3;

    /// <summary>Espera base del reintento exponencial; las pruebas la acortan.</summary>
    internal TimeSpan EsperaBase { get; init; } = TimeSpan.FromMilliseconds(50);

    public async Task<IReadOnlyList<RegistroPersonal>> ObtenerAsync(string propietarioId, CancellationToken cancellationToken)
    {
        var registros = new List<RegistroPersonal>();
        Dictionary<string, AttributeValue>? inicio = null;
        var paginas = 0;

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
                        [":pk"] = new AttributeValue { S = ClavesTabla.PkUsuario(propietarioId) },
                        [":sk"] = new AttributeValue { S = ClavesTabla.PrefijoMaterial }
                    },
                    ExclusiveStartKey = inicio
                },
                cancellationToken).ConfigureAwait(false);
            paginas++;

            foreach (var item in respuesta.Items ?? [])
            {
                if (MapeoCatalogoPersonal.ARegistro(item) is { } registro)
                {
                    registros.Add(registro);
                }
                else
                {
                    LogRegistroInvalido();
                }
            }

            inicio = respuesta.LastEvaluatedKey is { Count: > 0 } ? respuesta.LastEvaluatedKey : null;
        }
        while (inicio is not null && paginas < MaximoPaginas);

        if (inicio is not null)
        {
            LogCapaTruncada(MaximoPaginas);
        }

        return registros;
    }

    public async Task<bool> CrearAsync(string propietarioId, RegistroPersonal registro, CancellationToken cancellationToken)
    {
        try
        {
            await dynamo.PutItemAsync(
                new PutItemRequest
                {
                    TableName = opciones.Value.TableName,
                    Item = MapeoCatalogoPersonal.AItem(propietarioId, registro),
                    ConditionExpression = "attribute_not_exists(#sk)",
                    ExpressionAttributeNames = new() { ["#sk"] = ClavesTabla.Sk }
                },
                cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (ConditionalCheckFailedException)
        {
            return false;
        }
    }

    public Task GuardarAsync(string propietarioId, RegistroPersonal registro, CancellationToken cancellationToken) =>
        dynamo.PutItemAsync(
            new PutItemRequest
            {
                TableName = opciones.Value.TableName,
                Item = MapeoCatalogoPersonal.AItem(propietarioId, registro)
            },
            cancellationToken);

    public async Task<bool> BorrarAsync(
        string propietarioId,
        CategoriaMaterial categoria,
        string clave,
        CancellationToken cancellationToken)
    {
        try
        {
            await dynamo.DeleteItemAsync(
                new DeleteItemRequest
                {
                    TableName = opciones.Value.TableName,
                    Key = MapeoCatalogoPersonal.Llave(propietarioId, categoria, clave),
                    ConditionExpression = "attribute_exists(#sk)",
                    ExpressionAttributeNames = new() { ["#sk"] = ClavesTabla.Sk }
                },
                cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (ConditionalCheckFailedException)
        {
            return false;
        }
    }

    public async Task<bool> RenombrarAsync(
        string propietarioId,
        string claveAnterior,
        RegistroPersonal nuevo,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(nuevo);

        var tabla = opciones.Value.TableName;
        try
        {
            await dynamo.TransactWriteItemsAsync(
                new TransactWriteItemsRequest
                {
                    TransactItems =
                    [
                        new TransactWriteItem
                        {
                            Put = new Put
                            {
                                TableName = tabla,
                                Item = MapeoCatalogoPersonal.AItem(propietarioId, nuevo),
                                ConditionExpression = "attribute_not_exists(#sk)",
                                ExpressionAttributeNames = new() { ["#sk"] = ClavesTabla.Sk }
                            }
                        },
                        new TransactWriteItem
                        {
                            Delete = new Delete
                            {
                                TableName = tabla,
                                Key = MapeoCatalogoPersonal.Llave(propietarioId, nuevo.Categoria, claveAnterior),
                                ConditionExpression = "attribute_exists(#sk)",
                                ExpressionAttributeNames = new() { ["#sk"] = ClavesTabla.Sk }
                            }
                        }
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

    public async Task<IReadOnlyList<OperacionLote>> EscribirLoteAsync(
        string propietarioId,
        IReadOnlyList<OperacionLote> operaciones,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operaciones);

        var tabla = opciones.Value.TableName ?? throw new InvalidOperationException("Falta TABLE_NAME.");
        var pendientes = new List<OperacionLote>();
        foreach (var grupo in operaciones.Chunk(TamanoLote))
        {
            var porSk = grupo.ToDictionary(o => ClavesTabla.SkMaterial(CategoriasCatalogo.Clave(o.Categoria), o.Clave));
            var solicitudes = grupo.Select(o => Solicitud(propietarioId, o)).ToList();

            for (var intento = 0; solicitudes.Count > 0 && intento <= MaximoReintentos; intento++)
            {
                if (intento > 0)
                {
                    await Task.Delay(EsperaBase * (1 << (intento - 1)), cancellationToken).ConfigureAwait(false);
                }

                var respuesta = await dynamo.BatchWriteItemAsync(
                    new BatchWriteItemRequest { RequestItems = new() { [tabla] = solicitudes } },
                    cancellationToken).ConfigureAwait(false);

                solicitudes = respuesta.UnprocessedItems is { } sinProcesar && sinProcesar.TryGetValue(tabla, out var resto)
                    ? resto
                    : [];
            }

            pendientes.AddRange(solicitudes.Select(s => porSk[Sk(s)]));
        }

        if (pendientes.Count > 0)
        {
            LogLoteIncompleto(pendientes.Count);
        }

        return pendientes;
    }

    private static WriteRequest Solicitud(string propietarioId, OperacionLote operacion) => operacion.Guardar is { } registro
        ? new WriteRequest { PutRequest = new PutRequest { Item = MapeoCatalogoPersonal.AItem(propietarioId, registro) } }
        : new WriteRequest
        {
            DeleteRequest = new DeleteRequest
            {
                Key = MapeoCatalogoPersonal.Llave(propietarioId, operacion.Categoria, operacion.Clave)
            }
        };

    private static string Sk(WriteRequest solicitud) =>
        (solicitud.PutRequest?.Item ?? solicitud.DeleteRequest.Key)[ClavesTabla.Sk].S;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Ítem del catálogo personal con formato inválido; se ignora.")]
    private partial void LogRegistroInvalido();

    [LoggerMessage(Level = LogLevel.Warning, Message = "La capa personal superó {Paginas} páginas; se usa lo leído.")]
    private partial void LogCapaTruncada(int paginas);

    [LoggerMessage(Level = LogLevel.Error, Message = "Lote del catálogo personal incompleto: {Pendientes} escrituras sin procesar.")]
    private partial void LogLoteIncompleto(int pendientes);
}
