using CorteLimpio.Api.Catalogo;
using CorteLimpio.Api.Errores;
using CorteLimpio.Api.Seguridad;
using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Compartir;
using CorteLimpio.Domain.Compartir;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CorteLimpio.Api.Compartir;

/// <summary>Única ruta sin autenticación además de la salud: solo prueba la posesión del token (FR-007-17, 18).</summary>
[ApiController]
[AllowAnonymous]
[Route("v1/publico/cotizaciones")]
public sealed class PublicoController : ControllerBase
{
    public const string RobotsTag = "noindex, nofollow, noarchive";
    public const string PoliticaReferente = "no-referrer";

    [HttpGet("{token}")]
    [ParametrosConsultaPermitidos]
    [ProducesResponseType(typeof(CotizacionPublicaRespuesta), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Leer(
        string token,
        [FromServices] IQueryHandler<LeerPublicaQuery, InstantaneaPublica> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        Response.Headers.CacheControl = CatalogoController.CachePrivada;
        Response.Headers["X-Robots-Tag"] = RobotsTag;
        Response.Headers["Referrer-Policy"] = PoliticaReferente;

        var resultado = await handler.Handle(new LeerPublicaQuery(token), cancellationToken).ConfigureAwait(false);
        return resultado.EsExitoso
            ? Ok(CotizacionPublicaRespuesta.Desde(resultado.Valor))
            : HttpContext.Problema(resultado.Error!);
    }
}
