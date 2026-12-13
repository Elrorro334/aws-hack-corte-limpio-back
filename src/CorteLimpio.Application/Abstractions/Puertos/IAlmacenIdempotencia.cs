namespace CorteLimpio.Application.Abstractions.Puertos;

public interface IAlmacenIdempotencia
{
    Task<RegistroIdempotencia?> ReservarAsync(
        string propietarioId,
        string clave,
        string huella,
        CancellationToken cancellationToken);

    Task CompletarAsync(string propietarioId, string clave, string cotizacionId, CancellationToken cancellationToken);

    Task LiberarAsync(string propietarioId, string clave, CancellationToken cancellationToken);
}

public sealed record RegistroIdempotencia(string Huella, string? CotizacionId);
