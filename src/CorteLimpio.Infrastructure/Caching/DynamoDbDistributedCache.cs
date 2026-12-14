using System.Globalization;
using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using Amazon.Runtime;
using CorteLimpio.Infrastructure.Configuracion;
using CorteLimpio.Infrastructure.Persistencia;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CorteLimpio.Infrastructure.Caching;

/// <summary>
/// L2 de la caché sobre la tabla de caché de DynamoDB (on-demand, cifrada con KMS, con TTL nativo).
/// Una falla de DynamoDB se trata como ausencia de valor: la caché nunca es fuente de verdad.
/// </summary>
internal sealed partial class DynamoDbDistributedCache(
    IAmazonDynamoDB dynamo,
    IOptions<OpcionesCorteLimpio> opciones,
    TimeProvider reloj,
    ILogger<DynamoDbDistributedCache> logger) : IDistributedCache
{
    public const string Prefijo = "CACHE#";
    public const string Valor = "valor";
    public static readonly TimeSpan VigenciaMaxima = TimeSpan.FromHours(24);

    public byte[]? Get(string key) => throw Sincrono();

    public void Set(string key, byte[] value, DistributedCacheEntryOptions options) => throw Sincrono();

    public void Refresh(string key) => throw Sincrono();

    public void Remove(string key) => throw Sincrono();

    public async Task<byte[]?> GetAsync(string key, CancellationToken token = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        try
        {
            var respuesta = await dynamo.GetItemAsync(
                new GetItemRequest
                {
                    TableName = opciones.Value.CacheTableName,
                    Key = Clave(key),
                    ProjectionExpression = "#valor, #expira",
                    ExpressionAttributeNames = new() { ["#valor"] = Valor, ["#expira"] = ClavesTabla.ExpiraEn }
                },
                token).ConfigureAwait(false);

            var item = respuesta.Item;
            if (item is null
                || !item.TryGetValue(Valor, out var valor) || valor.B is null
                || !item.TryGetValue(ClavesTabla.ExpiraEn, out var expira)
                || long.Parse(expira.N, CultureInfo.InvariantCulture) <= reloj.GetUtcNow().ToUnixTimeSeconds())
            {
                return null;
            }

            return valor.B.ToArray();
        }
        catch (Exception ex) when (ex is AmazonServiceException or AmazonClientException)
        {
            Fallo(logger, "leer", ex.GetType().Name);
            return null;
        }
    }

    public async Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(options);

        var expira = Expiracion(options, reloj.GetUtcNow());

        try
        {
            var item = Clave(key);
            item[Valor] = new AttributeValue { B = new MemoryStream(value, writable: false) };
            item[ClavesTabla.ExpiraEn] = new AttributeValue { N = expira.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture) };

            await dynamo.PutItemAsync(new PutItemRequest { TableName = opciones.Value.CacheTableName, Item = item }, token)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is AmazonServiceException or AmazonClientException)
        {
            Fallo(logger, "guardar", ex.GetType().Name);
        }
    }

    public Task RefreshAsync(string key, CancellationToken token = default) => Task.CompletedTask;

    public async Task RemoveAsync(string key, CancellationToken token = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        try
        {
            await dynamo.DeleteItemAsync(new DeleteItemRequest { TableName = opciones.Value.CacheTableName, Key = Clave(key) }, token)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is AmazonServiceException or AmazonClientException)
        {
            Fallo(logger, "eliminar", ex.GetType().Name);
        }
    }

    public static DateTimeOffset Expiracion(DistributedCacheEntryOptions options, DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(options);

        var maxima = ahora + VigenciaMaxima;
        var pedida = options.AbsoluteExpiration
            ?? ahora + (options.AbsoluteExpirationRelativeToNow ?? options.SlidingExpiration ?? VigenciaMaxima);

        return pedida < maxima ? pedida : maxima;
    }

    private static Dictionary<string, AttributeValue> Clave(string key) =>
        new() { [ClavesTabla.Pk] = new AttributeValue { S = Prefijo + key } };

    private static NotSupportedException Sincrono() =>
        new("La caché distribuida en DynamoDB solo admite operaciones asíncronas.");

    [LoggerMessage(Level = LogLevel.Warning, Message = "Caché L2 no disponible al {Operacion}: {Tipo}. Se consulta el origen.")]
    private static partial void Fallo(ILogger logger, string operacion, string tipo);
}
