using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Cotizaciones;

namespace CorteLimpio.Application.Abstractions.Puertos;

public interface ICopilotoCotizacion
{
    Task<Result<IReadOnlyList<EspecificacionPartida>>> InterpretarAsync(
        string descripcion,
        CatalogoPrecios catalogo,
        CancellationToken cancellationToken);
}
