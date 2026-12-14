using CorteLimpio.Api.Errores;
using CorteLimpio.Api.Seguridad;
using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Catalogo.ObtenerCatalogo;
using CorteLimpio.Application.Catalogo.Personal;
using Microsoft.AspNetCore.Mvc;

namespace CorteLimpio.Api.Catalogo;

/// <summary>
/// Catálogo efectivo y administración del catálogo personal (spec 006). Todas las respuestas
/// dependen del usuario, así que nunca se guardan en cachés compartidas (NFR-006-11).
/// </summary>
[ApiController]
[Route("v1/catalogo")]
[ProducesResponseType(typeof(RespuestaError), StatusCodes.Status401Unauthorized)]
public sealed class CatalogoController : ControllerBase
{
    public const string CachePrivada = "private, no-store";

    [HttpGet]
    [ParametrosConsultaPermitidos]
    [ProducesResponseType(typeof(CatalogoDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Obtener(
        [FromServices] IQueryHandler<ObtenerCatalogoQuery, CatalogoDto> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        Privada();

        var resultado = await handler.Handle(new ObtenerCatalogoQuery(), cancellationToken).ConfigureAwait(false);
        return resultado.EsExitoso ? Ok(resultado.Valor) : HttpContext.Problema(resultado.Error!);
    }

    [HttpGet("personal")]
    [ParametrosConsultaPermitidos]
    [ProducesResponseType(typeof(CatalogoPersonalRespuesta), StatusCodes.Status200OK)]
    public async Task<IActionResult> ObtenerPersonal(
        [FromServices] IQueryHandler<ObtenerCatalogoPersonalQuery, CatalogoPersonalDto> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        Privada();

        var resultado = await handler.Handle(new ObtenerCatalogoPersonalQuery(), cancellationToken).ConfigureAwait(false);
        return resultado.EsExitoso ? Ok(CatalogoPersonalRespuesta.Desde(resultado.Valor)) : HttpContext.Problema(resultado.Error!);
    }

    [HttpPost("materiales")]
    [ParametrosConsultaPermitidos]
    [ProducesResponseType(typeof(MaterialPersonalRespuesta), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Crear(
        [FromBody] CrearMaterialSolicitud solicitud,
        [FromServices] ICommandHandler<CrearMaterialCommand, MaterialPersonalDto> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        ArgumentNullException.ThrowIfNull(handler);
        Privada();

        var resultado = await handler.Handle(
            new CrearMaterialCommand(
                solicitud.Categoria,
                solicitud.Nombre,
                solicitud.Linea,
                solicitud.Acabado,
                solicitud.PrecioUnitario,
                HttpContext.TraceIdentifier),
            cancellationToken).ConfigureAwait(false);

        if (!resultado.EsExitoso)
        {
            return HttpContext.Problema(resultado.Error!);
        }

        var material = resultado.Valor;
        return Created(
            new Uri($"/v1/catalogo/materiales/{material.Categoria}/{material.Clave}", UriKind.Relative),
            MaterialPersonalRespuesta.Desde(material));
    }

    [HttpPut("materiales/{categoria}/{clave}")]
    [ParametrosConsultaPermitidos]
    [ProducesResponseType(typeof(MaterialPersonalRespuesta), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Actualizar(
        string categoria,
        string clave,
        [FromBody] ActualizarMaterialSolicitud solicitud,
        [FromServices] ICommandHandler<ActualizarMaterialCommand, MaterialPersonalDto> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        ArgumentNullException.ThrowIfNull(handler);
        Privada();

        var resultado = await handler.Handle(
            new ActualizarMaterialCommand(
                categoria,
                clave,
                solicitud.PrecioUnitario,
                solicitud.Activo,
                solicitud.Nombre,
                HttpContext.TraceIdentifier)
            {
                Linea = solicitud.Linea,
                Acabado = solicitud.Acabado
            },
            cancellationToken).ConfigureAwait(false);

        return resultado.EsExitoso
            ? Ok(MaterialPersonalRespuesta.Desde(resultado.Valor))
            : HttpContext.Problema(resultado.Error!);
    }

    [HttpDelete("materiales/{categoria}/{clave}")]
    [ParametrosConsultaPermitidos]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Borrar(
        string categoria,
        string clave,
        [FromServices] ICommandHandler<BorrarMaterialCommand, Borrado> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        Privada();

        var resultado = await handler
            .Handle(new BorrarMaterialCommand(categoria, clave, HttpContext.TraceIdentifier), cancellationToken)
            .ConfigureAwait(false);

        return resultado.EsExitoso ? NoContent() : HttpContext.Problema(resultado.Error!);
    }

    [HttpPost("ajustes-masivos")]
    [ParametrosConsultaPermitidos]
    [ProducesResponseType(typeof(AjusteMasivoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> AjusteMasivo(
        [FromBody] AjusteMasivoSolicitud solicitud,
        [FromHeader(Name = "Idempotency-Key")] string? claveIdempotencia,
        [FromServices] ICommandHandler<AplicarAjusteMasivoCommand, AjusteMasivoDto> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        ArgumentNullException.ThrowIfNull(handler);
        Privada();

        var resultado = await handler.Handle(
            new AplicarAjusteMasivoCommand(solicitud.Categoria, solicitud.Porcentaje, claveIdempotencia, HttpContext.TraceIdentifier),
            cancellationToken).ConfigureAwait(false);

        return resultado.EsExitoso ? Ok(resultado.Valor) : HttpContext.Problema(resultado.Error!);
    }

    private void Privada() => Response.Headers.CacheControl = CachePrivada;
}
