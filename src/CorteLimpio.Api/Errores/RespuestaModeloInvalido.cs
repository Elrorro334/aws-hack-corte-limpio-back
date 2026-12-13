using CorteLimpio.Application.Cotizaciones.Comun;
using Microsoft.AspNetCore.Mvc;

namespace CorteLimpio.Api.Errores;

public static class RespuestaModeloInvalido
{
    public static IActionResult Crear(ActionContext contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);

        var esPartidas = contexto.HttpContext.Request.Path.Value?.EndsWith("/partidas", StringComparison.OrdinalIgnoreCase) == true;
        var error = esPartidas
            ? ErroresAplicacion.PartidasInvalidas("Las partidas enviadas no tienen el formato esperado.")
            : ErroresAplicacion.DescripcionInvalida;

        return contexto.HttpContext.Problema(error);
    }
}
