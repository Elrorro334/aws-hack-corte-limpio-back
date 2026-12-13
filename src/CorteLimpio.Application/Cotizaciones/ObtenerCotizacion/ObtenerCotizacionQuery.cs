using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Cotizaciones.Comun;

namespace CorteLimpio.Application.Cotizaciones.ObtenerCotizacion;

public sealed record ObtenerCotizacionQuery(string Id) : IQuery<CotizacionDto>;
