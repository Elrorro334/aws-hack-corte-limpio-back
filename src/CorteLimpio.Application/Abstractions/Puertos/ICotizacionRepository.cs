using CorteLimpio.Domain.Cotizaciones;

namespace CorteLimpio.Application.Abstractions.Puertos;

public sealed record PaginaCotizaciones(
    IReadOnlyList<ResumenCotizacion> Elementos,
    string? UltimoIdEvaluado,
    bool HayMas);

public sealed record LecturaCotizaciones(
    IReadOnlyList<Cotizacion> Elementos,
    string? UltimoIdEvaluado);

public interface ICotizacionRepository
{
    Task<Cotizacion?> ObtenerAsync(string propietarioId, string id, CancellationToken cancellationToken);

    Task AgregarAsync(Cotizacion cotizacion, CancellationToken cancellationToken);

    Task ActualizarAsync(Cotizacion cotizacion, CancellationToken cancellationToken);

    Task<PaginaCotizaciones> ListarAsync(
        string propietarioId,
        bool archivadas,
        int limite,
        string? idDesde,
        CancellationToken cancellationToken);

    Task<bool> GuardarArchivoAsync(
        string propietarioId,
        string id,
        DateTimeOffset? archivadaEn,
        DateTimeOffset actualizadaEn,
        CancellationToken cancellationToken);

    Task<LecturaCotizaciones> LeerAsync(
        string propietarioId,
        RangoUlid? rango,
        string? idDesde,
        int tamano,
        CancellationToken cancellationToken);
}
