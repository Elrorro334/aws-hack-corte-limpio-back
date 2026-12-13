using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Cotizaciones;

namespace CorteLimpio.Application.Cotizaciones.Comun;

public static class ErroresAplicacion
{
    public static readonly Error DescripcionInvalida = new(
        "DESCRIPCION_INVALIDA",
        $"La descripción debe tener entre 1 y {Cotizacion.LongitudMaximaDescripcion} caracteres.",
        TipoError.Validacion);

    public static readonly Error ClienteInvalido = new(
        "DESCRIPCION_INVALIDA",
        $"El cliente debe tener como máximo {Cotizacion.LongitudMaximaCliente} caracteres.",
        TipoError.Validacion);

    public static Error PartidasInvalidas(string detalle) => new(
        "PARTIDAS_INVALIDAS",
        detalle,
        TipoError.Validacion);

    public static Error ParametrosInvalidos(string detalle) => new(
        "PARAMETROS_INVALIDOS",
        detalle,
        TipoError.Validacion);

    public static readonly Error CopilotoNoDisponible = new(
        "COPILOTO_NO_DISPONIBLE",
        "El copiloto no está disponible en este momento. Intenta de nuevo.",
        TipoError.NoDisponible);

    public static readonly Error ClaveIdempotenciaInvalida = new(
        "DESCRIPCION_INVALIDA",
        "El encabezado Idempotency-Key es obligatorio y debe ser un UUID.",
        TipoError.Validacion);

    public static readonly Error IdempotenciaEnConflicto = new(
        "IDEMPOTENCIA_EN_CONFLICTO",
        "Esta clave de idempotencia ya se usó con otra solicitud o sigue en proceso.",
        TipoError.Conflicto);

    public static Error LimiteExcedido(TimeSpan reintentarEn) => new(
        "LIMITE_EXCEDIDO",
        "Demasiadas solicitudes. Intenta más tarde.",
        TipoError.LimiteExcedido)
    {
        ReintentarEnSegundos = Math.Max(1, (int)Math.Ceiling(reintentarEn.TotalSeconds))
    };

    public static readonly Error ContenidoNoPermitido = new(
        "CONTENIDO_NO_PERMITIDO",
        "La descripción contiene contenido no permitido.",
        TipoError.ContenidoNoPermitido);
}
