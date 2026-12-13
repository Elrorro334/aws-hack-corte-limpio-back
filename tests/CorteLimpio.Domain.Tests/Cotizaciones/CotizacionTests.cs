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
        var archivada = Ahora.AddDays(2);

        var cotizacion = Cotizacion.Rehidratar(
            original.Id, original.PropietarioId, original.Estado, original.Cliente, original.Descripcion,
            original.Partidas, original.Totales, original.CreadaEn, Ahora.AddDays(1), archivada);

        Assert.Equal(original.Id, cotizacion.Id);
        Assert.Equal(Ahora.AddDays(1), cotizacion.ActualizadaEn);
        Assert.Equal(archivada, cotizacion.ArchivadaEn);
        Assert.True(cotizacion.EstaArchivada);
    }

    [Fact]
    public void Archivar_FijaFechaEnUtcYEsIdempotente()
    {
        var cotizacion = Crear();
        var local = new DateTimeOffset(2026, 12, 13, 12, 0, 0, TimeSpan.FromHours(-6));
        var esperadoUtc = local.ToUniversalTime();

        Assert.False(cotizacion.EstaArchivada);
        Assert.Null(cotizacion.ArchivadaEn);

        Assert.True(cotizacion.Archivar(local));
        Assert.True(cotizacion.EstaArchivada);
        Assert.Equal(esperadoUtc, cotizacion.ArchivadaEn);
        Assert.Equal(TimeSpan.Zero, cotizacion.ArchivadaEn!.Value.Offset);
        Assert.Equal(esperadoUtc, cotizacion.ActualizadaEn);

        Assert.False(cotizacion.Archivar(esperadoUtc.AddHours(2)));
        Assert.Equal(esperadoUtc, cotizacion.ArchivadaEn);
        Assert.Equal(esperadoUtc, cotizacion.ActualizadaEn);
    }

    [Fact]
    public void Restaurar_LimpiaArchivadaEnYEsIdempotente()
    {
        var cotizacion = Crear();
        Assert.False(cotizacion.Restaurar(Ahora.AddMinutes(5)));
        Assert.Null(cotizacion.ActualizadaEn);

        var momentoArchivo = Ahora.AddHours(1);
        var momentoRestauracion = new DateTimeOffset(2026, 12, 13, 14, 0, 0, TimeSpan.FromHours(-6));
        cotizacion.Archivar(momentoArchivo);

        Assert.True(cotizacion.Restaurar(momentoRestauracion));
        Assert.False(cotizacion.EstaArchivada);
        Assert.Null(cotizacion.ArchivadaEn);
        Assert.Equal(momentoRestauracion.ToUniversalTime(), cotizacion.ActualizadaEn);
        Assert.Equal(TimeSpan.Zero, cotizacion.ActualizadaEn!.Value.Offset);

        Assert.False(cotizacion.Restaurar(momentoRestauracion.AddHours(3)));
        Assert.Equal(momentoRestauracion.ToUniversalTime(), cotizacion.ActualizadaEn);
    }

    [Fact]
    public void CA_004_06_ReemplazarPartidas_Archivada_FallaNoEditable()
    {
        var cotizacion = Crear();
        var momentoArchivo = Ahora.AddHours(1);
        cotizacion.Archivar(momentoArchivo);

        var resultado = cotizacion.ReemplazarPartidas(cotizacion.Partidas, cotizacion.Totales, Ahora.AddHours(2));

        Assert.False(resultado.EsExitoso);
        Assert.Equal("COTIZACION_NO_EDITABLE", resultado.Error!.Codigo);
        Assert.Equal(momentoArchivo, cotizacion.ActualizadaEn);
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
