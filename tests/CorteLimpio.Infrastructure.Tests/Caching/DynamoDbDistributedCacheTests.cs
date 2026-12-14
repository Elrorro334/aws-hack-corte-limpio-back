using System.Text;
using Amazon.DynamoDBv2.Model;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Infrastructure.Caching;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace CorteLimpio.Infrastructure.Tests.Caching;

public sealed class DynamoDbDistributedCacheTests(TablaCacheLocal local) : IClassFixture<TablaCacheLocal>
{
    private const string MotivoOmision = "Define DYNAMODB_LOCAL_URL para correr contra DynamoDB Local (en CI es obligatorio).";

    private static readonly DateTimeOffset Ahora = new(2026, 12, 13, 18, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private DynamoDbDistributedCache Cache(TimeProvider reloj, string? tabla = null)
    {
        Assert.SkipUnless(local.Disponible, MotivoOmision);
        var opciones = Datos.Opciones().Value;
        opciones.CacheTableName = tabla ?? local.Tabla;
        return new DynamoDbDistributedCache(local.Cliente!, Options.Create(opciones), reloj, NullLogger<DynamoDbDistributedCache>.Instance);
    }

    private static string Clave() => $"prueba:{Guid.NewGuid():N}";

    [Fact]
    public async Task GuardaLeeYEliminaConPrefijoYExpiracion()
    {
        var reloj = new RelojManual(Ahora);
        var cache = Cache(reloj);
        var clave = Clave();

        await cache.SetAsync(clave, Encoding.UTF8.GetBytes("hola"), new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10) }, Ct);

        Assert.Equal("hola", Encoding.UTF8.GetString((await cache.GetAsync(clave, Ct))!));
        var item = (await local.Cliente!.GetItemAsync(local.Tabla, new() { ["PK"] = new AttributeValue { S = "CACHE#" + clave } }, Ct)).Item;
        Assert.Equal(Ahora.AddMinutes(10).ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture), item["expiraEn"].N);

        await cache.RemoveAsync(clave, Ct);
        Assert.Null(await cache.GetAsync(clave, Ct));
    }

    [Fact]
    public async Task ElementoVencido_NoSeDevuelveAunqueElTtlNoLoHayaBorrado()
    {
        var reloj = new RelojManual(Ahora);
        var cache = Cache(reloj);
        var clave = Clave();
        await cache.SetAsync(clave, [1, 2, 3], new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(1) }, Ct);

        reloj.Advance(TimeSpan.FromSeconds(59));
        Assert.NotNull(await cache.GetAsync(clave, Ct));
        reloj.Advance(TimeSpan.FromSeconds(1));
        Assert.Null(await cache.GetAsync(clave, Ct));
    }

    [Fact]
    public async Task ClaveInexistente_DevuelveNulo() =>
        Assert.Null(await Cache(TimeProvider.System).GetAsync(Clave(), Ct));

    [Fact]
    public async Task ElementoSinValorOSinExpiracion_DevuelveNulo()
    {
        var cache = Cache(TimeProvider.System);
        var sinValor = Clave();
        var sinExpiracion = Clave();
        await local.Cliente!.PutItemAsync(local.Tabla, new() { ["PK"] = new AttributeValue { S = "CACHE#" + sinValor }, ["expiraEn"] = new AttributeValue { N = "9999999999" } }, Ct);
        await local.Cliente!.PutItemAsync(local.Tabla, new() { ["PK"] = new AttributeValue { S = "CACHE#" + sinExpiracion }, ["valor"] = new AttributeValue { B = new MemoryStream([1]) } }, Ct);

        Assert.Null(await cache.GetAsync(sinValor, Ct));
        Assert.Null(await cache.GetAsync(sinExpiracion, Ct));
    }

    [Fact]
    public async Task TablaInexistente_SeTrataComoAusenciaSinRomper()
    {
        var cache = Cache(TimeProvider.System, "no-existe");
        var clave = Clave();

        await cache.SetAsync(clave, [1], new DistributedCacheEntryOptions(), Ct);
        Assert.Null(await cache.GetAsync(clave, Ct));
        await cache.RemoveAsync(clave, Ct);
    }

    [Fact]
    public async Task OtraInstancia_LeeDeL2SinInvocarElOrigen()
    {
        Assert.SkipUnless(local.Disponible, MotivoOmision);
        var politica = new PoliticaCache(TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5));
        var clave = Clave();
        var llamadas = 0;

        ValueTask<Valor?> Origen(CancellationToken _)
        {
            llamadas++;
            return ValueTask.FromResult<Valor?>(new Valor("compartido", 3));
        }

        using (var instanciaA = CacheReal.Proveedor(local.Cliente, local.Tabla))
        {
            _ = await CacheReal.Cache(instanciaA).ObtenerOCrearAsync(clave, Origen, politica, Ct);
        }

        Assert.True(await EsperarEnL2(clave), "La instancia A no escribió el valor en la L2 de DynamoDB.");

        using var instanciaB = CacheReal.Proveedor(local.Cliente, local.Tabla);
        var leido = await CacheReal.Cache(instanciaB).ObtenerOCrearAsync(clave, Origen, politica, Ct);

        Assert.Equal(1, llamadas);
        Assert.Equal(new Valor("compartido", 3), leido);
    }

    [Fact]
    public async Task RefreshNoHaceNada() =>
        await new DynamoDbDistributedCache(null!, Options.Create(Datos.Opciones().Value), TimeProvider.System, NullLogger<DynamoDbDistributedCache>.Instance)
            .RefreshAsync("clave", Ct);

    [Fact]
    public void OperacionesSincronas_NoSeAdmiten()
    {
        var cache = new DynamoDbDistributedCache(null!, Options.Create(Datos.Opciones().Value), TimeProvider.System, NullLogger<DynamoDbDistributedCache>.Instance);

        Assert.Throws<NotSupportedException>(() => cache.Get("c"));
        Assert.Throws<NotSupportedException>(() => cache.Set("c", [1], new DistributedCacheEntryOptions()));
        Assert.Throws<NotSupportedException>(() => cache.Refresh("c"));
        Assert.Throws<NotSupportedException>(() => cache.Remove("c"));
    }

    [Fact]
    public async Task ArgumentosInvalidos_Fallan()
    {
        var cache = new DynamoDbDistributedCache(null!, Options.Create(Datos.Opciones().Value), TimeProvider.System, NullLogger<DynamoDbDistributedCache>.Instance);

        await Assert.ThrowsAsync<ArgumentException>(() => cache.GetAsync(" ", Ct));
        await Assert.ThrowsAsync<ArgumentException>(() => cache.SetAsync(" ", [1], new DistributedCacheEntryOptions(), Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => cache.SetAsync("c", null!, new DistributedCacheEntryOptions(), Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => cache.SetAsync("c", [1], null!, Ct));
        await Assert.ThrowsAsync<ArgumentException>(() => cache.RemoveAsync(" ", Ct));
        Assert.Throws<ArgumentNullException>(() => DynamoDbDistributedCache.Expiracion(null!, Ahora));
    }

    public static TheoryData<DistributedCacheEntryOptions, double> Expiraciones => new()
    {
        { new DistributedCacheEntryOptions(), 24 * 60 },
        { new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(30) }, 30 },
        { new DistributedCacheEntryOptions { SlidingExpiration = TimeSpan.FromMinutes(7) }, 7 },
        { new DistributedCacheEntryOptions { AbsoluteExpiration = Ahora.AddMinutes(45), AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5) }, 45 },
        { new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(3) }, 24 * 60 },
        { new DistributedCacheEntryOptions { AbsoluteExpiration = Ahora.AddDays(3) }, 24 * 60 }
    };

    [Theory]
    [MemberData(nameof(Expiraciones))]
    public void Expiracion_RespetaLaPedidaConTopeDeVeinticuatroHoras(DistributedCacheEntryOptions opciones, double minutos) =>
        Assert.Equal(Ahora.AddMinutes(minutos), DynamoDbDistributedCache.Expiracion(opciones, Ahora));

    public sealed record Valor(string Texto, int Numero);

    // HybridCache puede escribir la L2 después de responder al llamador; se espera a que el ítem exista.
    private async Task<bool> EsperarEnL2(string clave)
    {
        for (var intento = 0; intento < 50; intento++)
        {
            var item = (await local.Cliente!.GetItemAsync(local.Tabla, new() { ["PK"] = new AttributeValue { S = "CACHE#" + clave } }, Ct)).Item;
            if (item is { Count: > 0 })
            {
                return true;
            }

            await Task.Delay(100, Ct);
        }

        return false;
    }

    private sealed class RelojManual(DateTimeOffset inicio) : TimeProvider
    {
        private DateTimeOffset ahora = inicio;

        public override DateTimeOffset GetUtcNow() => ahora;

        public void Advance(TimeSpan intervalo) => ahora += intervalo;
    }
}
