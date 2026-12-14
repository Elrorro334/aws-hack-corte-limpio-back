using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Cotizaciones.Comun;

namespace CorteLimpio.Application.Cotizaciones.GenerarBorrador;

public sealed record GenerarBorradorCommand(
    string? Descripcion,
    string? Cliente,
    string? ClaveIdempotencia = null,
    string? SolicitudId = null,
    IReadOnlyList<string>? Imagenes = null) : ICommand<CotizacionDto>;
