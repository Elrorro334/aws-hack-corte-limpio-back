using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Cotizaciones.Comun;

namespace CorteLimpio.Application.Cotizaciones.ActualizarPartidas;

public sealed record ActualizarPartidasCommand(string Id, IReadOnlyList<PartidaEntradaDto>? Partidas, string? SolicitudId = null)
    : ICommand<CotizacionDto>;

public sealed record PartidaEntradaDto(
    string? Id,
    string? TipoPieza,
    int? AnchoMm,
    int? AltoMm,
    int Cantidad,
    string? LineaAluminio,
    string? Acabado,
    string? Vidrio,
    string? Notas);
