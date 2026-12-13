using CorteLimpio.Domain.Cotizaciones;

namespace CorteLimpio.Domain.Tests.Cotizaciones;

internal static class EspecificacionPruebas
{
    public static EspecificacionPartida Corrediza(
        int? anchoMm = 1500,
        int? altoMm = 1200,
        int cantidad = 2,
        string? linea = "linea_2",
        string? acabado = "natural",
        string? vidrio = "claro_6mm",
        IReadOnlyList<string>? preguntas = null) =>
        new(
            TipoPieza.VentanaCorrediza,
            anchoMm is null ? null : Medida.EnMilimetros(anchoMm.Value).Valor,
            altoMm is null ? null : Medida.EnMilimetros(altoMm.Value).Valor,
            cantidad,
            linea,
            acabado,
            vidrio,
            null,
            preguntas ?? []);
}
