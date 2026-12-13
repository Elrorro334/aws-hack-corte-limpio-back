using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Cotizaciones;
using CorteLimpio.Infrastructure.Configuracion;
using Microsoft.Extensions.Options;

namespace CorteLimpio.Infrastructure.Tests;

internal static class Datos
{
    public static IOptions<OpcionesCorteLimpio> Opciones(string? guardrail = null) => Options.Create(new OpcionesCorteLimpio
    {
        BedrockModelId = "us.anthropic.claude-haiku-4-5-20251001-v1:0",
        TableName = "tabla",
        CacheTableName = "cache",
        CuotaBorradoresPorHora = 3,
        IvaTasa = 0.16m,
        CorsOrigins = ["http://localhost:3000"],
        GuardrailId = guardrail,
        GuardrailVersion = guardrail is null ? null : "1"
    });

    public static CatalogoPrecios Catalogo() => new(
    [
        Material.Crear("claro_6mm", "Vidrio claro 6 mm", CategoriaMaterial.Vidrio, Unidad.M2, Dinero.Mxn(450m)),
        Material.Crear("linea_2_natural", "Perfil línea 2 natural", CategoriaMaterial.Perfil, Unidad.Ml, Dinero.Mxn(180m)),
        Material.Crear("ventana_corrediza", "Mano de obra", CategoriaMaterial.ManoObra, Unidad.Pieza, Dinero.Mxn(600m))
    ]);

    public static Cotizacion Cotizacion(DateTimeOffset? actualizada = null, string? cliente = "Sra. López")
    {
        var catalogo = Catalogo();
        var completa = CalculadoraCotizacion.CalcularPartida("P1", new EspecificacionPartida(
            TipoPieza.VentanaCorrediza, Medida.EnMilimetros(1500).Valor, Medida.EnMilimetros(1200).Valor, 2,
            "linea_2", "natural", "claro_6mm", "con mosquitero", []), catalogo);
        var incompleta = CalculadoraCotizacion.CalcularPartida("P2", new EspecificacionPartida(
            TipoPieza.CancelBano, Medida.EnMilimetros(1200).Valor, null, 1, null, null, null, null, []), catalogo);
        var partidas = new[] { completa, incompleta };
        var cotizacion = CorteLimpio.Domain.Cotizaciones.Cotizacion.CrearBorrador(
            "01JF0000000000000000000001", "sub-123", cliente, "2 ventanas", partidas,
            CalculadoraCotizacion.CalcularTotales(partidas, 0.16m),
            new DateTimeOffset(2026, 12, 13, 10, 0, 0, TimeSpan.Zero));

        if (actualizada is not null)
        {
            cotizacion.ReemplazarPartidas(partidas, cotizacion.Totales, actualizada.Value);
        }

        return cotizacion;
    }
}

internal sealed class RelojPrueba(DateTimeOffset ahora) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => ahora;
}
