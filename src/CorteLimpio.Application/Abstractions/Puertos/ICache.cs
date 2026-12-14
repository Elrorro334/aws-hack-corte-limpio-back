namespace CorteLimpio.Application.Abstractions.Puertos;

/// <summary>
/// Caché de dos niveles (ADR-0005). Nunca es fuente de verdad: si falla, se consulta el origen.
/// </summary>
public interface ICache
{
    /// <summary>
    /// Devuelve el valor en caché o lo crea con <paramref name="fabrica"/>. Si la fábrica devuelve
    /// <see langword="null"/>, el resultado no se guarda y se devuelve <see langword="null"/>.
    /// </summary>
    ValueTask<T?> ObtenerOCrearAsync<T>(
        string clave,
        Func<CancellationToken, ValueTask<T?>> fabrica,
        PoliticaCache politica,
        CancellationToken cancellationToken)
        where T : class;
}

public sealed record PoliticaCache(TimeSpan Memoria, TimeSpan Distribuida);
