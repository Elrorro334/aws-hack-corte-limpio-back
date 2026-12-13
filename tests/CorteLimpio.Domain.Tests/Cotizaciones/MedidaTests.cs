using CorteLimpio.Domain.Cotizaciones;
using Xunit;

namespace CorteLimpio.Domain.Tests.Cotizaciones;

public sealed class MedidaTests
{
    [Theory]
    [InlineData(1.5, UnidadMedida.Metros, 1500)]
    [InlineData(120, UnidadMedida.Centimetros, 1200)]
    [InlineData(48, UnidadMedida.Pulgadas, 1219)]
    [InlineData(900, UnidadMedida.Milimetros, 900)]
    [InlineData(0.0005, UnidadMedida.Metros, 1)]
    public void Desde_NormalizaAMilimetrosEnteros(decimal valor, UnidadMedida unidad, int esperado)
    {
        var medida = Medida.Desde(valor, unidad);

        Assert.True(medida.EsExitoso);
        Assert.Equal(esperado, medida.Valor.Milimetros);
    }

    [Theory]
    [InlineData(0, UnidadMedida.Milimetros)]
    [InlineData(-1, UnidadMedida.Metros)]
    [InlineData(20.001, UnidadMedida.Metros)]
    [InlineData(5, (UnidadMedida)99)]
    public void Desde_FueraDeRango_Falla(decimal valor, UnidadMedida unidad)
    {
        var medida = Medida.Desde(valor, unidad);

        Assert.True(medida.EsFallido);
        Assert.Equal("PARTIDAS_INVALIDAS", medida.Error!.Codigo);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(20000, true)]
    [InlineData(20001, false)]
    [InlineData(0, false)]
    [InlineData(10.5, false)]
    public void EnMilimetros_ValidaRangoYEnteros(decimal milimetros, bool valido)
    {
        Assert.Equal(valido, Medida.EnMilimetros(milimetros).EsExitoso);
    }

    [Fact]
    public void Metros_ConvierteDesdeMilimetros()
    {
        Assert.Equal(1.25m, Medida.EnMilimetros(1250).Valor.Metros);
    }
}
