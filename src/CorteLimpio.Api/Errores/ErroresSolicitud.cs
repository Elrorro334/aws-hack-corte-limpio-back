using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Domain.Comun;

namespace CorteLimpio.Api.Errores;

public static class ErroresSolicitud
{
    public static Error ParaRuta(HttpContext contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);

        var ruta = contexto.Request.Path.Value;
        if (EsCatalogo(ruta)
            || ruta?.EndsWith("/archivo", StringComparison.OrdinalIgnoreCase) == true
            || ruta?.EndsWith("/busquedas", StringComparison.OrdinalIgnoreCase) == true)
        {
            return ErroresAplicacion.ParametrosInvalidos("Los parámetros enviados no tienen el formato esperado.");
        }

        return ruta?.EndsWith("/partidas", StringComparison.OrdinalIgnoreCase) == true
            ? ErroresAplicacion.PartidasInvalidas("Las partidas enviadas no tienen el formato esperado.")
            : ErroresAplicacion.DescripcionInvalida;
    }

    public static bool EsCatalogo(string? ruta) =>
        ruta is not null
        && (ruta.EndsWith("/v1/catalogo", StringComparison.OrdinalIgnoreCase)
            || ruta.Contains("/v1/catalogo/", StringComparison.OrdinalIgnoreCase));
}
