using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Cotizaciones;

namespace CorteLimpio.Application.Cotizaciones.ObtenerResumen;

public sealed class ObtenerResumenHandler(
    ICotizacionRepository cotizacionRepository,
    IUsuarioActual usuarioActual,
    IReloj reloj,
    LimitesRecorrido limites) : IQueryHandler<ObtenerResumenQuery, ResumenCotizaciones>
{
    public async Task<Result<ResumenCotizaciones>> Handle(ObtenerResumenQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var acumulador = new AcumuladorResumen(reloj.Ahora, ZonaHoraria.CiudadMexico);
        string? idDesde = null;

        for (var lectura = 0; lectura < limites.MaximoLecturas; lectura++)
        {
            var pagina = await cotizacionRepository
                .LeerAsync(usuarioActual.Id, null, idDesde, limites.TamanoResumen, cancellationToken)
                .ConfigureAwait(false);

            foreach (var cotizacion in pagina.Elementos)
            {
                acumulador.Agregar(cotizacion);
            }

            idDesde = pagina.UltimoIdEvaluado;
            if (idDesde is null)
            {
                return acumulador.Resultado(completo: true);
            }
        }

        return acumulador.Resultado(completo: false);
    }
}
