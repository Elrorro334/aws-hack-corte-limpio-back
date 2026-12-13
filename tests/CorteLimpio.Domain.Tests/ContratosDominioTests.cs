using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Cotizaciones;
using CorteLimpio.Domain.Tests.Cotizaciones;
using Xunit;

namespace CorteLimpio.Domain.Tests;

public sealed class ContratosDominioTests
{
    [Fact]
    public void TiposPieza_ClavesDelContrato()
    {
        Assert.Equal("ventana_corrediza", TipoPieza.VentanaCorrediza.Clave());
        Assert.Equal("ventana_fija", TipoPieza.VentanaFija.Clave());
        Assert.Equal("puerta_abatible", TipoPieza.PuertaAbatible.Clave());
        Assert.Equal("cancel_bano", TipoPieza.CancelBano.Clave());
        Assert.Equal("vitrina", TipoPieza.Vitrina.Clave());
    }

    [Fact]
    public void ErroresCotizacion_CodigosYMensajesDelContrato()
    {
        Assert.Equal(
            new Error("PARTIDAS_INVALIDAS", $"Las medidas deben estar entre 1 y {Medida.MaximoMm} milímetros.", TipoError.Validacion),
            ErroresCotizacion.MedidaInvalida);
        Assert.Equal(
            new Error("COTIZACION_NO_EDITABLE", "Solo se pueden editar cotizaciones en estado borrador.", TipoError.Conflicto),
            ErroresCotizacion.NoEditable);
        Assert.Equal(
            new Error("COTIZACION_NO_ENCONTRADA", "No existe una cotización con ese identificador.", TipoError.NoEncontrado),
            ErroresCotizacion.NoEncontrada);
    }

    [Fact]
    public void Result_ValorDeUnFallo_LanzaConMensaje()
    {
        var fallo = Medida.EnMilimetros(0);

        var error = Assert.Throws<InvalidOperationException>(() => fallo.Valor);
        Assert.Equal("Un resultado fallido no tiene valor.", error.Message);
    }

    [Fact]
    public void Especificacion_CantidadInvalida_LanzaConMensaje()
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => EspecificacionPruebas.Corrediza(cantidad: 0));

        Assert.StartsWith("La cantidad debe ser al menos 1.", error.Message, StringComparison.Ordinal);
        Assert.Equal("Cantidad", error.ParamName);
    }

    [Fact]
    public void Material_UnidadIncorrecta_LanzaConMensaje()
    {
        var error = Assert.Throws<ArgumentException>(
            () => Material.Crear("claro", "Vidrio", CategoriaMaterial.Vidrio, Unidad.Ml, Dinero.Mxn(1m)));

        Assert.StartsWith("La categoría Vidrio se cotiza en M2.", error.Message, StringComparison.Ordinal);
        Assert.Equal("unidad", error.ParamName);
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("")]
    public void ClaveNormalizada_Vacia_Lanza(string clave) =>
        Assert.Throws<ArgumentException>(() => Material.ClaveNormalizada(clave));

    [Fact]
    public void Material_ClaveVacia_Lanza() =>
        Assert.Throws<ArgumentException>(
            () => Material.Crear(" ", "Vidrio", CategoriaMaterial.Vidrio, Unidad.M2, Dinero.Mxn(1m)));

    [Fact]
    public void Argumentos_Nulos_Lanzan()
    {
        Assert.Throws<ArgumentNullException>(() => new CatalogoPrecios(null!));
        Assert.Throws<ArgumentNullException>(() => CalculadoraCotizacion.CalcularTotales(null!, 0.16m));
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1.01)]
    public void Totales_TasaFueraDeRango_Lanza(double tasa) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Totales.Calcular(Dinero.Mxn(100m), (decimal)tasa));

    [Fact]
    public void PartidaIncompleta_SinMaterialesFaltantes()
    {
        var partida = CalculadoraCotizacion.CalcularPartida("P1", EspecificacionPruebas.Corrediza(altoMm: null), CatalogoPrueba.Crear());

        Assert.Equal(EstadoPartida.Incompleta, partida.Estado);
        Assert.Empty(partida.MaterialesFaltantes);
    }

    [Fact]
    public void Totales_SoloSumanPartidasCompletas()
    {
        var especificacion = EspecificacionPruebas.Corrediza();
        Partida Con(EstadoPartida estado, decimal? importe) => new()
        {
            Id = estado.ToString(),
            Especificacion = especificacion,
            Estado = estado,
            Preguntas = [],
            MaterialesFaltantes = [],
            Importe = importe is null ? null : Dinero.Mxn(importe.Value)
        };

        var totales = CalculadoraCotizacion.CalcularTotales(
            [Con(EstadoPartida.Completa, 100m), Con(EstadoPartida.SinPrecio, 50m), Con(EstadoPartida.Completa, null)],
            0m);

        Assert.Equal(Dinero.Mxn(100m), totales.Subtotal);
    }
}
