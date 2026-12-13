using Microsoft.AspNetCore.Mvc;

namespace CorteLimpio.Api.Errores;

public static class RespuestaModeloInvalido
{
    public static IActionResult Crear(ActionContext contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        return contexto.HttpContext.Problema(ErroresSolicitud.ParaRuta(contexto.HttpContext));
    }
}
