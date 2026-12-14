using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Domain.Comun;

namespace CorteLimpio.Api.Errores;

public static class ErroresSolicitud
{
    public static Error ParaRuta(HttpContext contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);

        var ruta = contexto.Request.Path.Value;
        if (EsCatalogo(ruta)
            || EsCompartir(ruta)
            || EsPerfil(ruta)
            || EsConversacion(ruta)
            || ruta?.EndsWith("/archivo", StringComparison.OrdinalIgnoreCase) == true
            || ruta?.EndsWith("/busquedas", StringComparison.OrdinalIgnoreCase) == true)
        {
            return ErroresAplicacion.ParametrosInvalidos("Los parámetros enviados no tienen el formato esperado.");
        }

        return ruta?.EndsWith("/partidas", StringComparison.OrdinalIgnoreCase) == true
            ? ErroresAplicacion.PartidasInvalidas("Las partidas enviadas no tienen el formato esperado.")
            : ErroresAplicacion.DescripcionInvalida;
    }

    public static bool EsCatalogo(string? ruta) =>
        ruta is not null
        && (ruta.EndsWith("/v1/catalogo", StringComparison.OrdinalIgnoreCase)
            || ruta.Contains("/v1/catalogo/", StringComparison.OrdinalIgnoreCase));

    /// <summary>Rutas de la spec 007 con cuerpo pequeño: cliente, compartido y la lectura pública.</summary>
    public static bool EsCompartir(string? ruta) =>
        ruta is not null
        && (ruta.EndsWith("/cliente", StringComparison.OrdinalIgnoreCase)
            || ruta.EndsWith("/compartido", StringComparison.OrdinalIgnoreCase)
            || ruta.Contains("/v1/publico/", StringComparison.OrdinalIgnoreCase));

    /// <summary>Rutas de la spec 008: cargas de imágenes y mensajes.</summary>
    public static bool EsConversacion(string? ruta) =>
        ruta is not null
        && (ruta.EndsWith("/v1/cargas/imagenes", StringComparison.OrdinalIgnoreCase)
            || ruta.EndsWith("/mensajes", StringComparison.OrdinalIgnoreCase));

    public static bool EsPerfil(string? ruta) =>
        ruta?.EndsWith("/v1/perfil", StringComparison.OrdinalIgnoreCase) == true;
}
