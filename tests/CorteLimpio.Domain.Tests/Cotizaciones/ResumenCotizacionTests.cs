using System.Globalization;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Cotizaciones;
using Xunit;

namespace CorteLimpio.Domain.Tests.Cotizaciones;

public sealed class ResumenCotizacionTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void CA_004_03_Desde_CuentaPartidasPendientesYTomaTotalGuardadoSinRecalcular()
    {
        var catalogo = CatalogoPrueba.Crear();
        var completa = CalculadoraCotizacion.CalcularPartida("P1", EspecificacionPruebas.Corrediza(), catalogo);
        var incompleta = CalculadoraCotizacion.CalcularPartida("P2", EspecificacionPruebas.Corrediza(altoMm: null), catalogo);
        var sinPrecio = CalculadoraCotizacion.CalcularPartida("P3", EspecificacionPruebas.Corrediza(vidrio: "vidrio_inexistente"), catalogo);

        var totalesGuardados = new Totales(Dinero.Mxn(3152m), 0.16m, Dinero.Mxn(504.32m), Dinero.Mxn(3656.32m));
        var cotizacion = Cotizacion.Rehidratar(
            "01JF0000000000000000000001", "usuario-a", EstadoCotizacion.Borrador, "Sra. López",
            "2 ventanas corredizas", [completa, incompleta, sinPrecio], totalesGuardados, Ahora, Ahora.AddHours(1), Ahora.AddHours(2));

        var resumen = ResumenCotizacion.Desde(cotizacion);

        Assert.Equal("01JF0000000000000000000001", resumen.Id);
        Assert.Equal("Sra. López", resumen.Cliente);
        Assert.Equal("2 ventanas corredizas", resumen.DescripcionCorta);
        Assert.Equal(EstadoCotizacion.Borrador, resumen.Estado);
        Assert.True(resumen.Archivada);
        Assert.Equal(3, resumen.NumeroPartidas);
        Assert.Equal(2, resumen.PartidasPendientes);
        Assert.Equal(3656.32m, resumen.Total);
        Assert.Equal(Dinero.MonedaMxn, resumen.Moneda);
        Assert.Equal(Ahora, resumen.CreadaEn);
        Assert.Equal(Ahora.AddHours(1), resumen.ActualizadaEn);
    }

    [Fact]
    public void Desde_CeroYUnaPartidaPendiente()
    {
        var catalogo = CatalogoPrueba.Crear();
        var completa = CalculadoraCotizacion.CalcularPartida("P1", EspecificacionPruebas.Corrediza(), catalogo);
        var sinPrecio = CalculadoraCotizacion.CalcularPartida("P2", EspecificacionPruebas.Corrediza(vidrio: "desconocido"), catalogo);

        var sinPendientes = Cotizacion.CrearBorrador(
            "01JF0000000000000000000002", "usuario-a", null, "Solo completas",
            [completa], CalculadoraCotizacion.CalcularTotales([completa], 0.16m), Ahora);
        var conUnaPendiente = Cotizacion.CrearBorrador(
            "01JF0000000000000000000003", "usuario-a", null, "Una pendiente",
            [completa, sinPrecio], CalculadoraCotizacion.CalcularTotales([completa, sinPrecio], 0.16m), Ahora);

        var resumenCero = ResumenCotizacion.Desde(sinPendientes);
        Assert.False(resumenCero.Archivada);
        Assert.Equal(1, resumenCero.NumeroPartidas);
        Assert.Equal(0, resumenCero.PartidasPendientes);
        Assert.Null(resumenCero.Cliente);
        Assert.Null(resumenCero.ActualizadaEn);

        var resumenUna = ResumenCotizacion.Desde(conUnaPendiente);
        Assert.Equal(2, resumenUna.NumeroPartidas);
        Assert.Equal(1, resumenUna.PartidasPendientes);
    }

    [Fact]
    public void RecortarDescripcion_Respeta139_140_141YNoParteEmojis()
    {
        var d139 = new string('a', 139);
        var d140 = new string('b', 140);
        var d141 = new string('c', 141);
        var conEmojiEnLimite = new string('x', 139) + "🪟" + "z";

        Assert.Equal(d139, ResumenCotizacion.RecortarDescripcion($" {d139} "));
        Assert.Equal(d140, ResumenCotizacion.RecortarDescripcion(d140));
        Assert.Equal(new string('c', 140), ResumenCotizacion.RecortarDescripcion(d141));

        var recortadaEmoji = ResumenCotizacion.RecortarDescripcion(conEmojiEnLimite);
        Assert.Equal(140, new StringInfo(recortadaEmoji).LengthInTextElements);
        Assert.EndsWith("🪟", recortadaEmoji, StringComparison.Ordinal);
        Assert.False(char.IsHighSurrogate(recortadaEmoji[^1]));
    }

    [Fact]
    public void ArgumentosNulos_Lanzan()
    {
        Assert.Throws<ArgumentNullException>(() => ResumenCotizacion.Desde(null!));
        Assert.Throws<ArgumentNullException>(() => ResumenCotizacion.RecortarDescripcion(null!));
    }
}
