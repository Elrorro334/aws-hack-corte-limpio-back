using CorteLimpio.Domain.Catalogo;

namespace CorteLimpio.Application.Abstractions.Puertos;

public interface ICatalogoRepository
{
    Task<CatalogoPrecios> ObtenerAsync(CancellationToken cancellationToken);
}
