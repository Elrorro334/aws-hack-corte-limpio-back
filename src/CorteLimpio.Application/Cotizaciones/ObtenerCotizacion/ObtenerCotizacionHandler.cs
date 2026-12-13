using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Cotizaciones;

namespace CorteLimpio.Application.Cotizaciones.ObtenerCotizacion;

public sealed class ObtenerCotizacionHandler(
    ICotizacionRepository cotizacionRepository,
    IUsuarioActual usuarioActual) : IQueryHandler<ObtenerCotizacionQuery, CotizacionDto>
{
    public async Task<Result<CotizacionDto>> Handle(ObtenerCotizacionQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (!IdentificadorCotizacion.EsValido(query.Id))
        {
            return ErroresCotizacion.NoEncontrada;
        }

        var cotizacion = await cotizacionRepository
            .ObtenerAsync(usuarioActual.Id, query.Id, cancellationToken)
            .ConfigureAwait(false);

        if (cotizacion is null || !cotizacion.PerteneceA(usuarioActual.Id))
        {
            return ErroresCotizacion.NoEncontrada;
        }

        return cotizacion.ADto();
    }
}
