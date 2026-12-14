using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Domain.Cotizaciones;

namespace CorteLimpio.Application.Cotizaciones.ObtenerResumen;

public sealed record ObtenerResumenQuery : IQuery<ResumenCotizaciones>;
