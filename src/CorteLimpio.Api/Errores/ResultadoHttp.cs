using CorteLimpio.Domain.Comun;
using Microsoft.AspNetCore.Mvc;

namespace CorteLimpio.Api.Errores;

public static class ResultadoHttp
{
    public static int Estado(TipoError tipo) => tipo switch
    {
        TipoError.Validacion => StatusCodes.Status400BadRequest,
        TipoError.NoAutenticado => StatusCodes.Status401Unauthorized,
        TipoError.NoEncontrado => StatusCodes.Status404NotFound,
        TipoError.Conflicto => StatusCodes.Status409Conflict,
        TipoError.ContenidoNoPermitido => StatusCodes.Status422UnprocessableEntity,
        TipoError.LimiteExcedido => StatusCodes.Status429TooManyRequests,
        TipoError.NoDisponible => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status500InternalServerError
    };

    public static ObjectResult Problema(this HttpContext contexto, Error error)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        ArgumentNullException.ThrowIfNull(error);

        if (error.ReintentarEnSegundos is { } segundos)
        {
            contexto.Response.Headers.RetryAfter = segundos.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        return new ObjectResult(new RespuestaError(error.Codigo, error.Mensaje, contexto.TraceIdentifier))
        {
            StatusCode = Estado(error.Tipo)
        };
    }
}
