using CorteLimpio.Domain.Comun;

namespace CorteLimpio.Domain.Compartir;

public static class ErroresCompartir
{
    public static Error Perfil(string detalle) => new("PARAMETROS_INVALIDOS", detalle, TipoError.Validacion);

    public static readonly Error PerfilNoEncontrado = new(
        "PERFIL_NO_ENCONTRADO",
        "Todavía no guardas los datos de tu taller.",
        TipoError.NoEncontrado);

    public static readonly Error EnlaceNoEncontrado = new(
        "ENLACE_NO_ENCONTRADO",
        "Esta cotización no tiene un enlace activo.",
        TipoError.NoEncontrado);

    public static readonly Error EnlaceNoDisponible = new(
        "ENLACE_NO_DISPONIBLE",
        "Este enlace no existe, venció o fue desactivado. Pide uno nuevo a tu taller.",
        TipoError.NoEncontrado);

    public static readonly Error CotizacionArchivada = new(
        "COTIZACION_ARCHIVADA",
        "La cotización está archivada. Restáurala para compartirla.",
        TipoError.Conflicto);

    public static readonly Error CotizacionEnConflicto = new(
        "COTIZACION_EN_CONFLICTO",
        "La cotización cambió mientras la compartías. Vuelve a intentarlo.",
        TipoError.Conflicto);

    public static readonly Error CotizacionDemasiadoGrande = new(
        "COTIZACION_DEMASIADO_GRANDE",
        "La cotización es demasiado grande para compartirla. Divídela en cotizaciones de hasta 50 partidas.",
        TipoError.Conflicto);

    public static Error CotizacionIncompleta(IReadOnlyList<Pendiente> pendientes) => new(
        "COTIZACION_INCOMPLETA",
        "Completa los pendientes antes de compartir la cotización.",
        TipoError.Conflicto)
    {
        Pendientes = pendientes
    };
}
