using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Domain.Cotizaciones;
using Xunit;

namespace CorteLimpio.Application.Tests.Cotizaciones;

public sealed class MapeoCotizacionTests
{
    [Fact]
    public void ClavesDeEstado()
    {
        Assert.Equal("borrador", MapeoCotizacion.ClaveEstado(EstadoCotizacion.Borrador));
        Assert.Equal("completa", MapeoCotizacion.ClaveEstado(EstadoPartida.Completa));
        Assert.Equal("incompleta", MapeoCotizacion.ClaveEstado(EstadoPartida.Incompleta));
        Assert.Equal("sin_precio", MapeoCotizacion.ClaveEstado(EstadoPartida.SinPrecio));
        Assert.Throws<ArgumentOutOfRangeException>(() => MapeoCotizacion.ClaveEstado((EstadoCotizacion)9));
        Assert.Throws<ArgumentOutOfRangeException>(() => MapeoCotizacion.ClaveEstado((EstadoPartida)9));
    }

    [Fact]
    public void Nulos_Lanzan()
    {
        Cotizacion cotizacion = null!;
        Partida partida = null!;
        Assert.Throws<ArgumentNullException>(() => cotizacion.ADto());
        Assert.Throws<ArgumentNullException>(() => partida.ADto());
    }

    [Theory]
    [InlineData("01JF0000000000000000000001", true)]
    [InlineData("01JF000000000000000000000I", false)]
    [InlineData("01JF00000000000000000000001", false)]
    [InlineData(null, false)]
    public void IdentificadorCotizacion_ValidaUlid(string? id, bool valido)
    {
        Assert.Equal(valido, IdentificadorCotizacion.EsValido(id));
    }
}
