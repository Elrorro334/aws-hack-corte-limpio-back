using CorteLimpio.Domain.Cotizaciones;

namespace CorteLimpio.Application.Abstractions.Puertos;

public interface ICotizacionRepository
{
    Task<Cotizacion?> ObtenerAsync(string propietarioId, string id, CancellationToken cancellationToken);

    Task AgregarAsync(Cotizacion cotizacion, CancellationToken cancellationToken);

    Task ActualizarAsync(Cotizacion cotizacion, CancellationToken cancellationToken);
}
