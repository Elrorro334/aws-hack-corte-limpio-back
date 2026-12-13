using CorteLimpio.Application.Abstractions.Mensajeria;

namespace CorteLimpio.Application.Cotizaciones.BuscarCotizaciones;

public sealed record BuscarCotizacionesQuery(
    string? Q = null,
    string? Estado = null,
    string? Desde = null,
    string? Hasta = null,
    bool Archivadas = false,
    int Limite = BuscarCotizacionesHandler.LimitePorDefecto,
    string? Cursor = null,
    string? SolicitudId = null) : IQuery<ResultadoBusquedaDto>;

public sealed record ResultadoBusquedaDto(
    IReadOnlyList<Comun.ResumenCotizacionDto> Cotizaciones,
    string? SiguienteCursor,
    bool RevisionCompleta);
