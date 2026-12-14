using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Domain.Catalogo;

namespace CorteLimpio.Application.Catalogo.Cache;

/// <summary>
/// Sirve el catálogo de precios desde la caché de dos niveles (NFR-001-14). Los importes se
/// calculan siempre en el dominio con este catálogo; la caché solo evita releerlo.
/// </summary>
public sealed class CatalogoEnCache(ICatalogoRepository origen, ICache cache) : ICatalogoRepository
{
    public const string Clave = "catalogo:v1";

    public static readonly PoliticaCache Politica = new(TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(30));

    public async Task<CatalogoPrecios> ObtenerAsync(CancellationToken cancellationToken)
    {
        var copia = await cache.ObtenerOCrearAsync(
            Clave,
            async ct => CopiaCatalogo.Desde(await origen.ObtenerAsync(ct).ConfigureAwait(false)),
            Politica,
            cancellationToken).ConfigureAwait(false);

        return copia is null
            ? await origen.ObtenerAsync(cancellationToken).ConfigureAwait(false)
            : copia.ACatalogo();
    }
}

public sealed record CopiaCatalogo(IReadOnlyList<CopiaMaterial> Materiales)
{
    public static CopiaCatalogo Desde(CatalogoPrecios catalogo)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        return new([.. catalogo.Materiales.Select(m => new CopiaMaterial(m.Clave, m.Nombre, m.Categoria, m.Unidad, m.PrecioUnitario.Monto))]);
    }

    public CatalogoPrecios ACatalogo() =>
        new(Materiales.Select(m => Material.Crear(m.Clave, m.Nombre, m.Categoria, m.Unidad, Dinero.Mxn(m.Precio))));
}

public sealed record CopiaMaterial(string Clave, string Nombre, CategoriaMaterial Categoria, Unidad Unidad, decimal Precio);
