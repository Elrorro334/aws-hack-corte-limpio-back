using CorteLimpio.Api.Seguridad;
using CorteLimpio.Domain.Comun;
using Microsoft.AspNetCore.Diagnostics;

namespace CorteLimpio.Api.Errores;

public sealed partial class ManejadorExcepciones(ILogger<ManejadorExcepciones> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(exception);

        Error error;
        if (exception is UsuarioNoAutenticadoException)
        {
            error = ErroresApi.NoAutenticado;
        }
        else if (exception is BadHttpRequestException)
        {
            error = ErroresSolicitud.ParaRuta(httpContext);
        }
        else
        {
            var tipo = exception.GetType().Name;
            LogExcepcion(tipo, httpContext.TraceIdentifier);
            error = ErroresApi.Interno;
        }

        httpContext.Response.StatusCode = ResultadoHttp.Estado(error.Tipo);
        await httpContext.Response.WriteAsJsonAsync(
            new RespuestaError(error.Codigo, error.Mensaje, httpContext.TraceIdentifier),
            cancellationToken).ConfigureAwait(false);
        return true;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Excepción no controlada {Tipo} en la solicitud {SolicitudId}")]
    private partial void LogExcepcion(string tipo, string solicitudId);
}
