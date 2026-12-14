using CorteLimpio.Api.Errores;
using CorteLimpio.Api.Seguridad;
using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Conversacion;
using Microsoft.AspNetCore.Mvc;

namespace CorteLimpio.Api.Cargas;

public sealed record CargaImagenSolicitud(string? Tipo, long Bytes);

public sealed record SolicitarCargasSolicitud(IReadOnlyList<CargaImagenSolicitud>? Imagenes);

public sealed record SolicitarCargasRespuesta(IReadOnlyList<CargaDto> Cargas);

/// <summary>POST prefirmados de S3 para subir imágenes sin pasar por API Gateway (spec 008, FR-008-01, NFR-008-16).</summary>
[ApiController]
[Route("v1/cargas")]
public sealed class CargasController : ControllerBase
{
    [HttpPost("imagenes")]
    [ParametrosConsultaPermitidos]
    [ProducesResponseType(typeof(SolicitarCargasRespuesta), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(RespuestaError), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> SolicitarImagenes(
        [FromBody] SolicitarCargasSolicitud solicitud,
        [FromServices] ICommandHandler<SolicitarCargasCommand, IReadOnlyList<CargaDto>> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        ArgumentNullException.ThrowIfNull(handler);

        var resultado = await handler
            .Handle(
                new SolicitarCargasCommand(solicitud.Imagenes?.Select(i => new CargaSolicitada(i?.Tipo, i?.Bytes ?? 0)).ToList()),
                cancellationToken)
            .ConfigureAwait(false);

        Response.Headers.CacheControl = "private, no-store";
        return resultado.EsExitoso
            ? StatusCode(StatusCodes.Status201Created, new SolicitarCargasRespuesta(resultado.Valor))
            : HttpContext.Problema(resultado.Error!);
    }
}
