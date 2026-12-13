using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Infrastructure.Comun;
using Xunit;

namespace CorteLimpio.Infrastructure.Tests.Comun;

public sealed class ComunTests
{
    private static readonly DateTimeOffset Fecha = DateTimeOffset.FromUnixTimeMilliseconds(1469918176385);

    [Fact]
    public void Reloj_UsaTimeProvider()
    {
        Assert.Equal(Fecha, new RelojSistema(new RelojPrueba(Fecha)).Ahora);
    }

    [Fact]
    public void Ulid_CodificaTiempoSegunEspecificacion()
    {
        var id = UlidGeneradorId.Codificar(1469918176385, new byte[10]);

        Assert.Equal("01ARYZ6S410000000000000000", id);
    }

    [Fact]
    public void Ulid_CodificaParteAleatoria()
    {
        var maximo = UlidGeneradorId.Codificar(0, Enumerable.Repeat((byte)0xFF, 10).ToArray());
        var mixto = UlidGeneradorId.Codificar(0, [0, 0, 0, 0, 1, 0, 0, 0, 0, 31]);

        Assert.Equal("0000000000ZZZZZZZZZZZZZZZZ", maximo);
        Assert.Equal("0000000000000000010000000Z", mixto);
    }

    [Fact]
    public void Ulid_Nuevo_EsValidoUnicoYOrdenable()
    {
        var generador = new UlidGeneradorId(new RelojPrueba(Fecha));

        var ids = Enumerable.Range(0, 100).Select(_ => generador.Nuevo()).ToList();

        Assert.All(ids, id => Assert.True(IdentificadorCotizacion.EsValido(id)));
        Assert.All(ids, id => Assert.StartsWith("01ARYZ6S41", id, StringComparison.Ordinal));
        Assert.Equal(100, ids.Distinct().Count());
    }

    [Fact]
    public void Ulid_ArgumentosInvalidos_Lanzan()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => UlidGeneradorId.Codificar(-1, new byte[10]));
        Assert.Throws<ArgumentOutOfRangeException>(() => UlidGeneradorId.Codificar(0x1_0000_0000_0000, new byte[10]));
        Assert.Throws<ArgumentException>(() => UlidGeneradorId.Codificar(0, new byte[9]));
        Assert.Equal("7ZZZZZZZZZ", UlidGeneradorId.Codificar(0xFFFF_FFFF_FFFF, new byte[10])[..10]);
    }
}
