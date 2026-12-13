using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Domain.Comun;

namespace CorteLimpio.Api.Errores;

public static class ErroresSolicitud
{
    public static Error ParaRuta(HttpContext contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);

        return contexto.Request.Path.Value?.EndsWith("/partidas", StringComparison.OrdinalIgnoreCase) == true
            ? ErroresAplicacion.PartidasInvalidas("Las partidas enviadas no tienen el formato esperado.")
            : ErroresAplicacion.DescripcionInvalida;
    }
}
