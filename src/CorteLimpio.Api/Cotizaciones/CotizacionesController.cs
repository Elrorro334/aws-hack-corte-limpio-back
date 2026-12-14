using System.Globalization;
using CorteLimpio.Api.Compartir;
using CorteLimpio.Api.Errores;
using CorteLimpio.Api.Seguridad;
using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Compartir;
using CorteLimpio.Application.Conversacion;
using CorteLimpio.Application.Cotizaciones.ActualizarPartidas;
using CorteLimpio.Application.Cotizaciones.BuscarCotizaciones;
using CorteLimpio.Application.Cotizaciones.CambiarArchivo;
using CorteLimpio.Application.Cotizaciones.CambiarCliente;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Application.Cotizaciones.GenerarBorrador;
using CorteLimpio.Application.Cotizaciones.ListarCotizaciones;
using CorteLimpio.Application.Cotizaciones.ObtenerCotizacion;
using CorteLimpio.Application.Cotizaciones.ObtenerResumen;
using CorteLimpio.Domain.Cotizaciones;
using Microsoft.AspNetCore.Mvc;

namespace CorteLimpio.Api.Cotizaciones;

[ApiController]
[Route("v1/cotizaciones")]
public sealed class CotizacionesController : ControllerBase
{
    private const string CachePrivada = "private, no-store";

    [HttpGet]
    [ParametrosConsultaPermitidos("limite", "cursor", "archivadas")]
    [ProducesResponseType(typeof(ListaCotizacionesRespuesta), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Listar(
        [FromServices] IQueryHandler<ListarCotizacionesQuery, ListaCotizacionesDto> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);

        var limite = ListarCotizacionesHandler.LimitePorDefecto;
        if (Request.Query.TryGetValue("limite", out var rawLimite)
            && !int.TryParse(rawLimite.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out limite))
        {
            return HttpContext.Problema(
                ErroresAplicacion.ParametrosInvalidos("El parámetro limite debe ser un entero entre 1 y 50."));
        }

        var archivadas = false;
        if (Request.Query.TryGetValue("archivadas", out var rawArchivadas))
        {
            var texto = rawArchivadas.ToString();
            if (string.Equals(texto, "true", StringComparison.Ordinal))
            {
                archivadas = true;
            }
            else if (!string.Equals(texto, "false", StringComparison.Ordinal))
            {
                return HttpContext.Problema(
                    ErroresAplicacion.ParametrosInvalidos("El parámetro archivadas debe ser true o false."));
            }
        }

        var cursor = Request.Query.TryGetValue("cursor", out var rawCursor) ? rawCursor.ToString() : null;

        var resultado = await handler
            .Handle(new ListarCotizacionesQuery(limite, cursor, archivadas), cancellationToken)
            .ConfigureAwait(false);

        return resultado.EsExitoso
            ? Ok(ListaCotizacionesRespuesta.Desde(resultado.Valor))
            : HttpContext.Problema(resultado.Error!);
    }

    [HttpPost("busquedas")]
    [ParametrosConsultaPermitidos]
    [ProducesResponseType(typeof(ResultadoBusquedaRespuesta), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Buscar(
        [FromBody] BuscarCotizacionesSolicitud solicitud,
        [FromServices] IQueryHandler<BuscarCotizacionesQuery, ResultadoBusquedaDto> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        ArgumentNullException.ThrowIfNull(handler);

        var resultado = await handler
            .Handle(
                new BuscarCotizacionesQuery(
                    solicitud.Q,
                    solicitud.Estado,
                    solicitud.Desde,
                    solicitud.Hasta,
                    solicitud.Archivadas ?? false,
                    solicitud.Limite ?? BuscarCotizacionesHandler.LimitePorDefecto,
                    solicitud.Cursor,
                    HttpContext.TraceIdentifier),
                cancellationToken)
            .ConfigureAwait(false);

        if (!resultado.EsExitoso)
        {
            return HttpContext.Problema(resultado.Error!);
        }

        Response.Headers.CacheControl = CachePrivada;
        return Ok(ResultadoBusquedaRespuesta.Desde(resultado.Valor));
    }

    [HttpGet("resumen")]
    [ParametrosConsultaPermitidos]
    [ProducesResponseType(typeof(ResumenCotizacionesRespuesta), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Resumen(
        [FromServices] IQueryHandler<ObtenerResumenQuery, ResumenCotizaciones> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);

        var resultado = await handler.Handle(new ObtenerResumenQuery(), cancellationToken).ConfigureAwait(false);
        if (!resultado.EsExitoso)
        {
            return HttpContext.Problema(resultado.Error!);
        }

        Response.Headers.CacheControl = CachePrivada;
        return Ok(ResumenCotizacionesRespuesta.Desde(resultado.Valor));
    }

    [HttpPost("borradores")]
    [ProducesResponseType(typeof(CotizacionDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GenerarBorrador(
        [FromBody] GenerarBorradorSolicitud solicitud,
        [FromHeader(Name = "Idempotency-Key")] string? claveIdempotencia,
        [FromServices] ICommandHandler<GenerarBorradorCommand, CotizacionDto> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        ArgumentNullException.ThrowIfNull(handler);

        var resultado = await handler
            .Handle(new GenerarBorradorCommand(solicitud.Descripcion, solicitud.Cliente, claveIdempotencia, HttpContext.TraceIdentifier, solicitud.Imagenes), cancellationToken)
            .ConfigureAwait(false);

        return resultado.EsExitoso
            ? Created(new Uri($"/v1/cotizaciones/{resultado.Valor.Id}", UriKind.Relative), resultado.Valor)
            : HttpContext.Problema(resultado.Error!);
    }

    [HttpPost("{id}/mensajes")]
    [ProducesResponseType(typeof(ResultadoMensajeDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> EnviarMensaje(
        string id,
        [FromBody] EnviarMensajeSolicitud solicitud,
        [FromHeader(Name = "Idempotency-Key")] string? claveIdempotencia,
        [FromServices] ICommandHandler<EnviarMensajeCommand, ResultadoMensajeDto> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        ArgumentNullException.ThrowIfNull(handler);

        var resultado = await handler
            .Handle(
                new EnviarMensajeCommand(id, solicitud.Texto, solicitud.Imagenes, claveIdempotencia, HttpContext.TraceIdentifier),
                cancellationToken)
            .ConfigureAwait(false);

        Response.Headers.CacheControl = CachePrivada;
        return resultado.EsExitoso ? Ok(resultado.Valor) : HttpContext.Problema(resultado.Error!);
    }

    [HttpGet("{id}/mensajes")]
    [ParametrosConsultaPermitidos]
    [ProducesResponseType(typeof(ConversacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ListarMensajes(
        string id,
        [FromServices] IQueryHandler<ListarMensajesQuery, ConversacionDto> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);

        var resultado = await handler.Handle(new ListarMensajesQuery(id), cancellationToken).ConfigureAwait(false);
        Response.Headers.CacheControl = CachePrivada;
        return resultado.EsExitoso ? Ok(resultado.Valor) : HttpContext.Problema(resultado.Error!);
    }

    [HttpGet("{id}")]
    [ProducesResponseType(typeof(CotizacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Obtener(
        string id,
        [FromServices] IQueryHandler<ObtenerCotizacionQuery, CotizacionDto> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);

        var resultado = await handler.Handle(new ObtenerCotizacionQuery(id), cancellationToken).ConfigureAwait(false);
        return resultado.EsExitoso ? Ok(resultado.Valor) : HttpContext.Problema(resultado.Error!);
    }

    [HttpPut("{id}/partidas")]
    [ProducesResponseType(typeof(CotizacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ActualizarPartidas(
        string id,
        [FromBody] ActualizarPartidasSolicitud solicitud,
        [FromServices] ICommandHandler<ActualizarPartidasCommand, CotizacionDto> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        ArgumentNullException.ThrowIfNull(handler);

        var resultado = await handler
            .Handle(new ActualizarPartidasCommand(id, solicitud.Partidas, HttpContext.TraceIdentifier), cancellationToken)
            .ConfigureAwait(false);

        return resultado.EsExitoso ? Ok(resultado.Valor) : HttpContext.Problema(resultado.Error!);
    }

    [HttpPut("{id}/archivo")]
    [ProducesResponseType(typeof(CotizacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CambiarArchivo(
        string id,
        [FromBody] CambiarArchivoSolicitud solicitud,
        [FromServices] ICommandHandler<CambiarArchivoCommand, CotizacionDto> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        ArgumentNullException.ThrowIfNull(handler);

        var resultado = await handler
            .Handle(new CambiarArchivoCommand(id, solicitud.Archivada, HttpContext.TraceIdentifier), cancellationToken)
            .ConfigureAwait(false);

        return resultado.EsExitoso ? Ok(resultado.Valor) : HttpContext.Problema(resultado.Error!);
    }

    [HttpPut("{id}/cliente")]
    [ParametrosConsultaPermitidos]
    [ProducesResponseType(typeof(CotizacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CambiarCliente(
        string id,
        [FromBody] CambiarClienteSolicitud solicitud,
        [FromServices] ICommandHandler<CambiarClienteCommand, CotizacionDto> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        ArgumentNullException.ThrowIfNull(handler);

        var resultado = await handler.Handle(new CambiarClienteCommand(id, solicitud.Cliente), cancellationToken).ConfigureAwait(false);
        return resultado.EsExitoso ? Ok(resultado.Valor) : HttpContext.Problema(resultado.Error!);
    }

    [HttpGet("{id}/compartido")]
    [ParametrosConsultaPermitidos]
    [ProducesResponseType(typeof(CompartidoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ObtenerCompartido(
        string id,
        [FromServices] IQueryHandler<ObtenerCompartidoQuery, CompartidoDto> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        Response.Headers.CacheControl = CachePrivada;

        var resultado = await handler.Handle(new ObtenerCompartidoQuery(id), cancellationToken).ConfigureAwait(false);
        return resultado.EsExitoso ? Ok(resultado.Valor) : HttpContext.Problema(resultado.Error!);
    }

    [HttpPut("{id}/compartido")]
    [ParametrosConsultaPermitidos]
    [ProducesResponseType(typeof(CompartidoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Compartir(
        string id,
        [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] CompartirSolicitud? solicitud,
        [FromServices] ICommandHandler<CompartirCommand, CompartidoDto> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        Response.Headers.CacheControl = CachePrivada;

        var resultado = await handler
            .Handle(
                new CompartirCommand(id, solicitud?.VigenciaDias, solicitud?.NuevoEnlace == true, HttpContext.TraceIdentifier),
                cancellationToken)
            .ConfigureAwait(false);
        return resultado.EsExitoso ? Ok(resultado.Valor) : HttpContext.Problema(resultado.Error!);
    }

    [HttpDelete("{id}/compartido")]
    [ParametrosConsultaPermitidos]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RevocarCompartido(
        string id,
        [FromServices] ICommandHandler<RevocarCompartidoCommand, Revocado> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        Response.Headers.CacheControl = CachePrivada;

        var resultado = await handler
            .Handle(new RevocarCompartidoCommand(id, HttpContext.TraceIdentifier), cancellationToken)
            .ConfigureAwait(false);
        return resultado.EsExitoso ? NoContent() : HttpContext.Problema(resultado.Error!);
    }
}
