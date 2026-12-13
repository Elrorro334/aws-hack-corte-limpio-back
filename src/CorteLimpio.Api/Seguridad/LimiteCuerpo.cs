using CorteLimpio.Api.Errores;
using Microsoft.AspNetCore.Http.Features;

namespace CorteLimpio.Api.Seguridad;

public static class LimiteCuerpo
{
    public static IApplicationBuilder UseLimiteCuerpo(this IApplicationBuilder app, long limiteBytes) =>
        app.Use(async (contexto, siguiente) =>
        {
            if (contexto.Request.ContentLength > limiteBytes)
            {
                var error = ErroresSolicitud.ParaRuta(contexto);
                contexto.Response.StatusCode = ResultadoHttp.Estado(error.Tipo);
                await contexto.Response.WriteAsJsonAsync(
                    new RespuestaError(error.Codigo, error.Mensaje, contexto.TraceIdentifier),
                    contexto.RequestAborted).ConfigureAwait(false);
                return;
            }

            var caracteristica = contexto.Features.Get<IHttpMaxRequestBodySizeFeature>();
            if (caracteristica is { IsReadOnly: false })
            {
                caracteristica.MaxRequestBodySize = limiteBytes;
            }

            await siguiente(contexto).ConfigureAwait(false);
        });
}
