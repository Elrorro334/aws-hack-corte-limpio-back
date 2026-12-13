namespace CorteLimpio.Api.Seguridad;

public static class EncabezadosSeguridad
{
    public const int LimiteCuerpoBytes = 16 * 1024;

    public static IApplicationBuilder UseEncabezadosSeguridad(this IApplicationBuilder app) =>
        app.Use(async (contexto, siguiente) =>
        {
            var encabezados = contexto.Response.Headers;
            encabezados.XContentTypeOptions = "nosniff";
            encabezados.XFrameOptions = "DENY";
            encabezados.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
            encabezados.StrictTransportSecurity = "max-age=31536000; includeSubDomains";
            encabezados.CacheControl = "no-store";
            encabezados["Referrer-Policy"] = "no-referrer";
            encabezados["Cross-Origin-Resource-Policy"] = "same-origin";
            await siguiente(contexto).ConfigureAwait(false);
        });
}
