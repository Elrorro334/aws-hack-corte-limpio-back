using CorteLimpio.Application.Abstractions.Puertos;
using Microsoft.Extensions.Caching.Hybrid;

namespace CorteLimpio.Infrastructure.Caching;

/// <summary>
/// Implementa <see cref="ICache"/> con <see cref="HybridCache"/>: L1 en memoria de la instancia y
/// L2 en <see cref="DynamoDbDistributedCache"/>.
/// </summary>
internal sealed class CacheHibrida(HybridCache cache) : ICache
{
    public async ValueTask<T?> ObtenerOCrearAsync<T>(
        string clave,
        Func<CancellationToken, ValueTask<T?>> fabrica,
        PoliticaCache politica,
        CancellationToken cancellationToken)
        where T : class
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clave);
        ArgumentNullException.ThrowIfNull(fabrica);
        ArgumentNullException.ThrowIfNull(politica);

        var opciones = new HybridCacheEntryOptions
        {
            LocalCacheExpiration = politica.Memoria,
            Expiration = politica.Distribuida
        };

        try
        {
            return await cache.GetOrCreateAsync<Func<CancellationToken, ValueTask<T?>>, T>(
                clave,
                fabrica,
                static async (crear, ct) => await crear(ct).ConfigureAwait(false) ?? throw new SinValor(),
                opciones,
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }
        catch (SinValor)
        {
            return null;
        }
    }

    /// <summary>La fábrica no produjo valor: no se guarda nada en caché.</summary>
    private sealed class SinValor : Exception;
}
