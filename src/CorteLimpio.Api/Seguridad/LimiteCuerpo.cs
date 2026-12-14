using CorteLimpio.Api.Errores;
using Microsoft.AspNetCore.Http.Features;

namespace CorteLimpio.Api.Seguridad;

public static class LimiteCuerpo
{
    public const int LimiteCuerpoArchivoBytes = 1024;
    public const int LimiteCuerpoBusquedaBytes = 2048;
    public const int LimiteCuerpoCatalogoBytes = 2048;
    public const int LimiteCuerpoCompartirBytes = 1024;
    public const int LimiteCuerpoPerfilBytes = 4096;
    public const int LimiteCuerpoCargasBytes = 1024;

    public static IApplicationBuilder UseLimiteCuerpo(this IApplicationBuilder app, long limiteBytes) =>
        app.Use(async (contexto, siguiente) =>
        {
            var limiteEfectivo = LimiteParaRuta(contexto, limiteBytes);
            if (contexto.Request.ContentLength > limiteEfectivo)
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
                caracteristica.MaxRequestBodySize = limiteEfectivo;
            }

            await siguiente(contexto).ConfigureAwait(false);
        });

    private static long LimiteParaRuta(HttpContext contexto, long limitePorDefecto)
    {
        var ruta = contexto.Request.Path.Value;
        if (ruta?.EndsWith("/archivo", StringComparison.OrdinalIgnoreCase) == true)
        {
            return Math.Min(limitePorDefecto, LimiteCuerpoArchivoBytes);
        }

        if (ErroresSolicitud.EsCompartir(ruta))
        {
            return Math.Min(limitePorDefecto, LimiteCuerpoCompartirBytes);
        }

        if (ruta?.EndsWith("/v1/cargas/imagenes", StringComparison.OrdinalIgnoreCase) == true)
        {
            return Math.Min(limitePorDefecto, LimiteCuerpoCargasBytes);
        }

        if (ErroresSolicitud.EsPerfil(ruta))
        {
            return Math.Min(limitePorDefecto, LimiteCuerpoPerfilBytes);
        }

        if (ErroresSolicitud.EsCatalogo(ruta))
        {
            return Math.Min(limitePorDefecto, LimiteCuerpoCatalogoBytes);
        }

        return ruta?.EndsWith("/busquedas", StringComparison.OrdinalIgnoreCase) == true
            ? Math.Min(limitePorDefecto, LimiteCuerpoBusquedaBytes)
            : limitePorDefecto;
    }
}
