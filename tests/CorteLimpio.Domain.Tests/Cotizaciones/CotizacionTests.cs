using CorteLimpio.Domain.Cotizaciones;
using Xunit;

namespace CorteLimpio.Domain.Tests.Cotizaciones;

public sealed class CotizacionTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 13, 10, 0, 0, TimeSpan.Zero);

    private static Cotizacion Crear(string? cliente = " Sra. López ")
    {
        var catalogo = CatalogoPrueba.Crear();
        var partida = CalculadoraCotizacion.CalcularPartida("P1", EspecificacionPruebas.Corrediza(altoMm: null), catalogo);
        return Cotizacion.CrearBorrador(
            "C1", "usuario-a", cliente, "descripción", [partida],
            CalculadoraCotizacion.CalcularTotales([partida], 0.16m), Ahora);
    }

    [Fact]
    public void CrearBorrador_EstadoBorradorYSinActualizacion()
    {
        var cotizacion = Crear();

        Assert.Equal("C1", cotizacion.Id);
        Assert.Equal(EstadoCotizacion.Borrador, cotizacion.Estado);
        Assert.Equal("Sra. López", cotizacion.Cliente);
        Assert.Equal("descripción", cotizacion.Descripcion);
        Assert.Equal(Ahora, cotizacion.CreadaEn);
        Assert.Null(cotizacion.ActualizadaEn);
        Assert.Single(cotizacion.Partidas);
    }

    [Fact]
    public void CrearBorrador_ClienteVacio_QuedaNulo()
    {
        Assert.Null(Crear(" ").Cliente);
        Assert.Null(Crear(null).Cliente);
    }

    [Fact]
    public void PerteneceA_ComparaPropietario()
    {
        var cotizacion = Crear();

        Assert.True(cotizacion.PerteneceA("usuario-a"));
        Assert.False(cotizacion.PerteneceA("usuario-b"));
        Assert.False(cotizacion.PerteneceA("USUARIO-A"));
    }

    [Fact]
    public void CA_001_07_ReemplazarPartidas_RecalculaYFechaDeActualizacion()
    {
        var cotizacion = Crear();
        var catalogo = CatalogoPrueba.Crear();
        var corregida = CalculadoraCotizacion.CalcularPartida("P1", EspecificacionPruebas.Corrediza(), catalogo);
        var totales = CalculadoraCotizacion.CalcularTotales([corregida], 0.16m);

        var resultado = cotizacion.ReemplazarPartidas([corregida], totales, Ahora.AddHours(1));

        Assert.True(resultado.EsExitoso);
        Assert.Equal(EstadoPartida.Completa, Assert.Single(cotizacion.Partidas).Estado);
        Assert.Same(totales, cotizacion.Totales);
        Assert.Equal(Ahora.AddHours(1), cotizacion.ActualizadaEn);
    }

    [Fact]
    public void ReemplazarPartidas_NoBorrador_Falla()
    {
        var original = Crear();
        var cotizacion = Cotizacion.Rehidratar(
            original.Id, original.PropietarioId, (EstadoCotizacion)1, original.Cliente, original.Descripcion,
            original.Partidas, original.Totales, original.CreadaEn, null);

        var resultado = cotizacion.ReemplazarPartidas([], original.Totales, Ahora);

        Assert.Equal("COTIZACION_NO_EDITABLE", resultado.Error!.Codigo);
        Assert.Same(original.Partidas, cotizacion.Partidas);
        Assert.Null(cotizacion.ActualizadaEn);
    }

    [Fact]
    public void Rehidratar_ConservaTodosLosCampos()
    {
        var original = Crear();

        var cotizacion = Cotizacion.Rehidratar(
            original.Id, original.PropietarioId, original.Estado, original.Cliente, original.Descripcion,
            original.Partidas, original.Totales, original.CreadaEn, Ahora.AddDays(1));

        Assert.Equal(original.Id, cotizacion.Id);
        Assert.Equal(Ahora.AddDays(1), cotizacion.ActualizadaEn);
    }

    [Fact]
    public void Argumentos_Invalidos_Lanzan()
    {
        var original = Crear();

        Assert.ThrowsAny<ArgumentException>(() => Cotizacion.CrearBorrador(" ", "u", null, "d", [], original.Totales, Ahora));
        Assert.ThrowsAny<ArgumentException>(() => Cotizacion.CrearBorrador("c", " ", null, "d", [], original.Totales, Ahora));
        Assert.ThrowsAny<ArgumentException>(() => Cotizacion.CrearBorrador("c", "u", null, " ", [], original.Totales, Ahora));
        Assert.Throws<ArgumentNullException>(() => Cotizacion.CrearBorrador("c", "u", null, "d", null!, original.Totales, Ahora));
        Assert.Throws<ArgumentNullException>(() => Cotizacion.CrearBorrador("c", "u", null, "d", [], null!, Ahora));
        Assert.Throws<ArgumentNullException>(() => original.ReemplazarPartidas(null!, original.Totales, Ahora));
        Assert.Throws<ArgumentNullException>(() => original.ReemplazarPartidas([], null!, Ahora));
    }
}
