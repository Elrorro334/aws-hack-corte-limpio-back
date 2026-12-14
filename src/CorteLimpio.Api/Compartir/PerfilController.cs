using CorteLimpio.Api.Catalogo;
using CorteLimpio.Api.Errores;
using CorteLimpio.Api.Seguridad;
using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Compartir;
using Microsoft.AspNetCore.Mvc;

namespace CorteLimpio.Api.Compartir;

[ApiController]
[Route("v1/perfil")]
public sealed class PerfilController : ControllerBase
{
    [HttpGet]
    [ParametrosConsultaPermitidos]
    [ProducesResponseType(typeof(PerfilTallerRespuesta), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Obtener(
        [FromServices] IQueryHandler<ObtenerPerfilQuery, PerfilTallerDto> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        Response.Headers.CacheControl = CatalogoController.CachePrivada;

        var resultado = await handler.Handle(new ObtenerPerfilQuery(), cancellationToken).ConfigureAwait(false);
        return resultado.EsExitoso ? Ok(PerfilTallerRespuesta.Desde(resultado.Valor)) : HttpContext.Problema(resultado.Error!);
    }

    [HttpPut]
    [ParametrosConsultaPermitidos]
    [ProducesResponseType(typeof(PerfilTallerRespuesta), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Guardar(
        [FromBody] GuardarPerfilSolicitud solicitud,
        [FromServices] ICommandHandler<GuardarPerfilCommand, PerfilTallerDto> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        ArgumentNullException.ThrowIfNull(handler);
        Response.Headers.CacheControl = CatalogoController.CachePrivada;

        var resultado = await handler.Handle(
            new GuardarPerfilCommand(
                solicitud.NombreTaller,
                solicitud.Telefono,
                solicitud.Correo,
                solicitud.Ciudad,
                solicitud.VigenciaDias,
                solicitud.Condiciones,
                solicitud.PlantillaMensaje),
            cancellationToken).ConfigureAwait(false);
        return resultado.EsExitoso ? Ok(PerfilTallerRespuesta.Desde(resultado.Valor)) : HttpContext.Problema(resultado.Error!);
    }
}
