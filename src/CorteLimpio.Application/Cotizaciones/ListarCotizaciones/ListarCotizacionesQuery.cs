using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Cotizaciones.Comun;

namespace CorteLimpio.Application.Cotizaciones.ListarCotizaciones;

public sealed record ListarCotizacionesQuery(
    int Limite = ListarCotizacionesHandler.LimitePorDefecto,
    string? Cursor = null,
    bool Archivadas = false) : IQuery<ListaCotizacionesDto>;
