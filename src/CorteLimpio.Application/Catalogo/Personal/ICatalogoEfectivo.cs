using CorteLimpio.Domain.Catalogo.Personal;

namespace CorteLimpio.Application.Catalogo.Personal;

/// <summary>Catálogo del usuario actual: base cacheado + su capa personal sin caché (NFR-006-05).</summary>
public interface ICatalogoEfectivo
{
    Task<CatalogoCombinado> ObtenerAsync(CancellationToken cancellationToken);
}
