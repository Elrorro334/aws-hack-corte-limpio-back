using CorteLimpio.Domain.Cotizaciones;
using Xunit;

namespace CorteLimpio.Domain.Tests.Cotizaciones;

public sealed class TiposPiezaTests
{
    [Theory]
    [InlineData(TipoPieza.VentanaCorrediza, "ventana_corrediza", 2)]
    [InlineData(TipoPieza.VentanaFija, "ventana_fija", 1)]
    [InlineData(TipoPieza.PuertaAbatible, "puerta_abatible", 2)]
    [InlineData(TipoPieza.CancelBano, "cancel_bano", 2)]
    [InlineData(TipoPieza.Vitrina, "vitrina", 1.5)]
    public void ClaveYFactor_PorTipo(TipoPieza tipo, string clave, decimal factor)
    {
        Assert.Equal(clave, tipo.Clave());
        Assert.Equal(factor, tipo.FactorPerfil());
        Assert.True(TiposPieza.TryParse($" {clave.ToUpperInvariant()} ", out var leido));
        Assert.Equal(tipo, leido);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("domo")]
    public void TryParse_Desconocido_Falla(string? clave)
    {
        Assert.False(TiposPieza.TryParse(clave, out var tipo));
        Assert.Equal(default, tipo);
    }

    [Fact]
    public void Todas_TieneLosCincoTipos()
    {
        Assert.Equal(5, TiposPieza.Todas.Count);
    }
}
