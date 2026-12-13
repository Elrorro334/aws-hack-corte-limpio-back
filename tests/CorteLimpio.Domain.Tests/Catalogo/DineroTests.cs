using CorteLimpio.Domain.Catalogo;
using Xunit;

namespace CorteLimpio.Domain.Tests.Catalogo;

public sealed class DineroTests
{
    [Theory]
    [InlineData(10.005, 10.01)]
    [InlineData(10.004, 10.00)]
    [InlineData(0, 0)]
    public void Mxn_RedondeaADosDecimales(decimal monto, decimal esperado)
    {
        Assert.Equal(esperado, Dinero.Mxn(monto).Monto);
    }

    [Fact]
    public void Mxn_Negativo_Lanza()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Dinero.Mxn(-0.01m));
    }

    [Fact]
    public void Operaciones_SumanYMultiplican()
    {
        var precio = Dinero.Mxn(100m);

        Assert.Equal(250.50m, (precio + Dinero.Mxn(150.50m)).Monto);
        Assert.Equal(250.50m, Dinero.Add(precio, Dinero.Mxn(150.50m)).Monto);
        Assert.Equal(333.33m, (precio * 3.33333m).Monto);
        Assert.Equal(333.33m, Dinero.Multiply(precio, 3.33333m).Monto);
        Assert.Equal(0m, Dinero.Cero.Monto);
        Assert.Equal("MXN", Dinero.MonedaMxn);
    }

    [Fact]
    public void Multiplicar_FactorNegativo_Lanza()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Dinero.Mxn(1m) * -1m);
    }
}
