using CorteLimpio.Domain.Comun;

namespace CorteLimpio.Domain.Cotizaciones;

public static class ErroresCotizacion
{
    public static readonly Error MedidaInvalida = new(
        "PARTIDAS_INVALIDAS",
        $"Las medidas deben estar entre 1 y {Medida.MaximoMm} milímetros.",
        TipoError.Validacion);

    public static readonly Error NoEditable = new(
        "COTIZACION_NO_EDITABLE",
        "Solo se pueden editar cotizaciones en estado borrador.",
        TipoError.Conflicto);

    public static readonly Error ClienteInvalido = new(
        "PARAMETROS_INVALIDOS",
        "El cliente debe tener de 1 a 120 caracteres, sin caracteres de control.",
        TipoError.Validacion);

    public static readonly Error NoEncontrada = new(
        "COTIZACION_NO_ENCONTRADA",
        "No existe una cotización con ese identificador.",
        TipoError.NoEncontrado);
}
