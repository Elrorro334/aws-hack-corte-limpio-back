using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Cotizaciones;
using Xunit;

namespace CorteLimpio.Domain.Tests.Cotizaciones;

public sealed class CalculadoraCotizacionTests
{
    private readonly CatalogoPrecios _catalogo = CatalogoPrueba.Crear();

    [Fact]
    public void CA_001_01_PartidaCompleta_CalculaAreaPerfilEImporte()
    {
        var partida = CalculadoraCotizacion.CalcularPartida("P1", EspecificacionPruebas.Corrediza(), _catalogo);

        Assert.Equal(EstadoPartida.Completa, partida.Estado);
        Assert.Equal("P1", partida.Id);
        Assert.Equal(3.60m, partida.AreaVidrioM2);
        Assert.Equal(21.60m, partida.MetrosLinealesPerfil);
        Assert.Equal(6708m, partida.Importe!.Value.Monto);
        Assert.Empty(partida.MaterialesFaltantes);
        Assert.Empty(partida.Preguntas);
    }

    [Fact]
    public void CA_001_02_FaltaAlto_PartidaIncompletaConPregunta()
    {
        var especificacion = EspecificacionPruebas.Corrediza(altoMm: null, cantidad: 1);

        var partida = CalculadoraCotizacion.CalcularPartida("P1", especificacion, _catalogo);

        Assert.Equal(EstadoPartida.Incompleta, partida.Estado);
        Assert.Null(partida.Especificacion.Alto);
        Assert.Null(partida.Importe);
        Assert.Null(partida.AreaVidrioM2);
        var pregunta = Assert.Single(partida.Preguntas);
        Assert.Contains("alto", pregunta, StringComparison.Ordinal);
    }

    [Fact]
    public void Incompleta_SinDatos_GeneraUnaPreguntaPorCampo()
    {
        var especificacion = EspecificacionPruebas.Corrediza(null, null, 1, null, " ", null);

        var partida = CalculadoraCotizacion.CalcularPartida("P1", especificacion, _catalogo);

        Assert.Equal(5, partida.Preguntas.Count);
        Assert.Contains(partida.Preguntas, p => p.Contains("ancho", StringComparison.Ordinal));
        Assert.Contains(partida.Preguntas, p => p.Contains("línea", StringComparison.Ordinal));
        Assert.Contains(partida.Preguntas, p => p.Contains("acabado", StringComparison.Ordinal));
        Assert.Contains(partida.Preguntas, p => p.Contains("vidrio", StringComparison.Ordinal));
    }

    [Fact]
    public void Incompleta_ConPreguntasSuficientesDelModelo_LasConserva()
    {
        var especificacion = EspecificacionPruebas.Corrediza(altoMm: null, preguntas: ["¿Qué altura tiene el vano?"]);

        var partida = CalculadoraCotizacion.CalcularPartida("P1", especificacion, _catalogo);

        Assert.Equal(["¿Qué altura tiene el vano?"], partida.Preguntas);
    }

    [Fact]
    public void Incompleta_ConMenosPreguntasDelModelo_UsaLasGeneradas()
    {
        var especificacion = EspecificacionPruebas.Corrediza(anchoMm: null, altoMm: null, preguntas: ["¿Medidas?"]);

        var partida = CalculadoraCotizacion.CalcularPartida("P1", especificacion, _catalogo);

        Assert.Equal(2, partida.Preguntas.Count);
        Assert.DoesNotContain("¿Medidas?", partida.Preguntas);
    }

    [Fact]
    public void CA_001_03_MaterialInexistente_SinPrecioYNombraElMaterial()
    {
        var especificacion = EspecificacionPruebas.Corrediza(vidrio: "templado_10mm");

        var partida = CalculadoraCotizacion.CalcularPartida("P1", especificacion, _catalogo);

        Assert.Equal(EstadoPartida.SinPrecio, partida.Estado);
        Assert.Equal(["vidrio:templado_10mm"], partida.MaterialesFaltantes);
        Assert.Null(partida.Importe);
        Assert.Equal(3.60m, partida.AreaVidrioM2);
        Assert.Equal(21.60m, partida.MetrosLinealesPerfil);
    }

    [Fact]
    public void SinPrecio_ReportaPerfilYManoDeObraFaltantes()
    {
        var especificacion = new EspecificacionPartida(
            TipoPieza.Vitrina,
            Medida.EnMilimetros(1000).Valor,
            Medida.EnMilimetros(500).Valor,
            1,
            "linea_3",
            "negro",
            "claro_6mm",
            null,
            []);

        var partida = CalculadoraCotizacion.CalcularPartida("P1", especificacion, _catalogo);

        Assert.Equal(["perfil:linea_3_negro", "mano_obra:vitrina"], partida.MaterialesFaltantes);
        Assert.Equal(0.5m, partida.AreaVidrioM2);
        Assert.Equal(4.5m, partida.MetrosLinealesPerfil);
    }

    [Fact]
    public void CA_001_04_Totales_IvaDel16PorCiento()
    {
        var totales = Totales.Calcular(Dinero.Mxn(1000m), 0.16m);

        Assert.Equal(1000m, totales.Subtotal.Monto);
        Assert.Equal(0.16m, totales.IvaTasa);
        Assert.Equal(160m, totales.Iva.Monto);
        Assert.Equal(1160m, totales.Total.Monto);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1.01)]
    public void Totales_TasaFueraDeRango_Lanza(decimal tasa)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Totales.Calcular(Dinero.Cero, tasa));
    }

    [Fact]
    public void CalcularTotales_SoloSumaPartidasCompletas()
    {
        var completa = CalculadoraCotizacion.CalcularPartida("P1", EspecificacionPruebas.Corrediza(), _catalogo);
        var incompleta = CalculadoraCotizacion.CalcularPartida("P2", EspecificacionPruebas.Corrediza(altoMm: null), _catalogo);
        var sinPrecio = CalculadoraCotizacion.CalcularPartida("P3", EspecificacionPruebas.Corrediza(vidrio: "x"), _catalogo);

        var totales = CalculadoraCotizacion.CalcularTotales([completa, incompleta, sinPrecio], 0.16m);

        Assert.Equal(6708m, totales.Subtotal.Monto);
        Assert.Equal(1073.28m, totales.Iva.Monto);
        Assert.Equal(7781.28m, totales.Total.Monto);
    }

    [Fact]
    public void CalcularTotales_SinPartidas_EsCero()
    {
        var totales = CalculadoraCotizacion.CalcularTotales([], 0.16m);

        Assert.Equal(0m, totales.Total.Monto);
    }

    [Fact]
    public void Argumentos_Nulos_Lanzan()
    {
        Assert.ThrowsAny<ArgumentException>(() => CalculadoraCotizacion.CalcularPartida(" ", EspecificacionPruebas.Corrediza(), _catalogo));
        Assert.Throws<ArgumentNullException>(() => CalculadoraCotizacion.CalcularPartida("P", null!, _catalogo));
        Assert.Throws<ArgumentNullException>(() => CalculadoraCotizacion.CalcularPartida("P", EspecificacionPruebas.Corrediza(), null!));
        Assert.Throws<ArgumentNullException>(() => CalculadoraCotizacion.CalcularTotales(null!, 0.16m));
    }

    [Fact]
    public void Especificacion_CantidadMenorAUno_Lanza()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => EspecificacionPruebas.Corrediza(cantidad: 0));
    }
}
