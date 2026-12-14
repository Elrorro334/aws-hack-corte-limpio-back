using CorteLimpio.Application.Abstractions.Puertos;
using Xunit;

namespace CorteLimpio.Infrastructure.Tests.Caching;

public sealed class CacheHibridaTests
{
    private static readonly PoliticaCache Politica = new(TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SegundaLectura_NoInvocaLaFabrica()
    {
        using var proveedor = CacheReal.Proveedor();
        var cache = CacheReal.Cache(proveedor);
        var llamadas = 0;

        ValueTask<Valor?> Fabrica(CancellationToken _)
        {
            llamadas++;
            return ValueTask.FromResult<Valor?>(new Valor("uno"));
        }

        var primero = await cache.ObtenerOCrearAsync("clave", Fabrica, Politica, Ct);
        var segundo = await cache.ObtenerOCrearAsync("clave", Fabrica, Politica, Ct);

        Assert.Equal(1, llamadas);
        Assert.Equal("uno", primero?.Texto);
        Assert.Equal("uno", segundo?.Texto);
    }

    [Fact]
    public async Task FabricaSinValor_NoSeGuardaYSeVuelveAIntentar()
    {
        using var proveedor = CacheReal.Proveedor();
        var cache = CacheReal.Cache(proveedor);
        var llamadas = 0;

        ValueTask<Valor?> Fabrica(CancellationToken _)
        {
            llamadas++;
            return ValueTask.FromResult<Valor?>(llamadas == 1 ? null : new Valor("dos"));
        }

        var primero = await cache.ObtenerOCrearAsync("clave", Fabrica, Politica, Ct);
        var segundo = await cache.ObtenerOCrearAsync("clave", Fabrica, Politica, Ct);

        Assert.Null(primero);
        Assert.Equal("dos", segundo?.Texto);
        Assert.Equal(2, llamadas);
    }

    [Fact]
    public async Task ClavesDistintas_NoComparten()
    {
        using var proveedor = CacheReal.Proveedor();
        var cache = CacheReal.Cache(proveedor);

        var a = await cache.ObtenerOCrearAsync("a", _ => ValueTask.FromResult<Valor?>(new Valor("a")), Politica, Ct);
        var b = await cache.ObtenerOCrearAsync("b", _ => ValueTask.FromResult<Valor?>(new Valor("b")), Politica, Ct);

        Assert.Equal("a", a?.Texto);
        Assert.Equal("b", b?.Texto);
    }

    [Fact]
    public async Task ErrorDeLaFabrica_SePropaga()
    {
        using var proveedor = CacheReal.Proveedor();
        var cache = CacheReal.Cache(proveedor);

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await cache.ObtenerOCrearAsync<Valor>("clave", _ => throw new InvalidOperationException("origen"), Politica, Ct));
    }

    [Fact]
    public async Task ArgumentosInvalidos_Fallan()
    {
        using var proveedor = CacheReal.Proveedor();
        var cache = CacheReal.Cache(proveedor);

        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await cache.ObtenerOCrearAsync(" ", _ => ValueTask.FromResult<Valor?>(null), Politica, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(async () =>
            await cache.ObtenerOCrearAsync<Valor>("clave", null!, Politica, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(async () =>
            await cache.ObtenerOCrearAsync("clave", _ => ValueTask.FromResult<Valor?>(null), null!, Ct));
    }

    public sealed record Valor(string Texto);
}
