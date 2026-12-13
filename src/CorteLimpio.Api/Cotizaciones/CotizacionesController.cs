using CorteLimpio.Api.Errores;
using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Cotizaciones.ActualizarPartidas;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Application.Cotizaciones.GenerarBorrador;
using CorteLimpio.Application.Cotizaciones.ObtenerCotizacion;
using Microsoft.AspNetCore.Mvc;

namespace CorteLimpio.Api.Cotizaciones;

[ApiController]
[Route("v1/cotizaciones")]
public sealed class CotizacionesController : ControllerBase
{
    [HttpPost("borradores")]
    public async Task<IActionResult> GenerarBorrador(
        [FromBody] GenerarBorradorSolicitud solicitud,
        [FromHeader(Name = "Idempotency-Key")] string? claveIdempotencia,
        [FromServices] ICommandHandler<GenerarBorradorCommand, CotizacionDto> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        ArgumentNullException.ThrowIfNull(handler);

        var resultado = await handler
            .Handle(new GenerarBorradorCommand(solicitud.Descripcion, solicitud.Cliente, claveIdempotencia), cancellationToken)
            .ConfigureAwait(false);

        return resultado.EsExitoso
            ? Created(new Uri($"/v1/cotizaciones/{resultado.Valor.Id}", UriKind.Relative), resultado.Valor)
            : HttpContext.Problema(resultado.Error!);
    }

    [HttpGet("{id}")]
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
    public async Task<IActionResult> ActualizarPartidas(
        string id,
        [FromBody] ActualizarPartidasSolicitud solicitud,
        [FromServices] ICommandHandler<ActualizarPartidasCommand, CotizacionDto> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        ArgumentNullException.ThrowIfNull(handler);

        var resultado = await handler
            .Handle(new ActualizarPartidasCommand(id, solicitud.Partidas), cancellationToken)
            .ConfigureAwait(false);

        return resultado.EsExitoso ? Ok(resultado.Valor) : HttpContext.Problema(resultado.Error!);
    }
}
