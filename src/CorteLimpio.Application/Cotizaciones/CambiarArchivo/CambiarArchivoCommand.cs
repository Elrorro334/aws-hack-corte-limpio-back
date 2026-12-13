using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Cotizaciones.Comun;

namespace CorteLimpio.Application.Cotizaciones.CambiarArchivo;

public sealed record CambiarArchivoCommand(
    string Id,
    bool Archivada,
    string? SolicitudId = null) : ICommand<CotizacionDto>;
