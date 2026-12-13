using CorteLimpio.Application.Cotizaciones.ActualizarPartidas;

namespace CorteLimpio.Api.Cotizaciones;

public sealed record GenerarBorradorSolicitud(string? Descripcion, string? Cliente);

public sealed record ActualizarPartidasSolicitud(IReadOnlyList<PartidaEntradaDto>? Partidas);
