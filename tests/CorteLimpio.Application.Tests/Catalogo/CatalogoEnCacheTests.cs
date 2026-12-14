using CorteLimpio.Application.Catalogo.Cache;
using CorteLimpio.Application.Tests.Dobles;
using CorteLimpio.Domain.Catalogo;
using Xunit;

namespace CorteLimpio.Application.Tests.Catalogo;

public sealed class CatalogoEnCacheTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task CA_001_17_SegundaLecturaDelCatalogoNoLlegaAlOrigen()
    {
        var origen = new CatalogoFalso();
        var cache = new CacheEnMemoria();
        var catalogo = new CatalogoEnCache(origen, cache);

        var primero = await catalogo.ObtenerAsync(Ct);
        var segundo = await catalogo.ObtenerAsync(Ct);

        Assert.Equal(1, origen.Lecturas);
        Assert.Equal(Huella(primero), Huella(segundo));
        Assert.All(cache.Solicitudes, s =>
        {
            Assert.Equal("catalogo:v1", s.Clave);
            Assert.Equal(TimeSpan.FromMinutes(5), s.Politica.Memoria);
            Assert.Equal(TimeSpan.FromMinutes(30), s.Politica.Distribuida);
        });
    }

    [Fact]
    public async Task LaCopiaConservaClaveNombreCategoriaUnidadYPrecio()
    {
        var original = CatalogoPrueba.Crear();

        var restaurado = await new CatalogoEnCache(new CatalogoFalso(original), new CacheEnMemoria()).ObtenerAsync(Ct);

        Assert.Equal(Huella(original), Huella(restaurado));
        var vidrio = restaurado.Buscar(CategoriaMaterial.Vidrio, "claro_6mm");
        Assert.NotNull(vidrio);
        Assert.Equal(450m, vidrio.PrecioUnitario.Monto);
        Assert.Equal(Unidad.M2, vidrio.Unidad);
    }

    [Fact]
    public async Task SinValorEnCache_LeeDelOrigen()
    {
        var origen = new CatalogoFalso();

        var catalogo = await new CatalogoEnCache(origen, new CacheEnMemoria { SiempreVacia = true }).ObtenerAsync(Ct);

        Assert.Equal(1, origen.Lecturas);
        Assert.Equal(Huella(CatalogoPrueba.Crear()), Huella(catalogo));
    }

    [Fact]
    public void CopiaDeCatalogoNulo_Falla() =>
        Assert.Throws<ArgumentNullException>(() => CopiaCatalogo.Desde(null!));

    private static string Huella(CatalogoPrecios catalogo) =>
        string.Join('|', catalogo.Materiales.Select(m => $"{m.Clave};{m.Nombre};{m.Categoria};{m.Unidad};{m.PrecioUnitario.Monto}"));
}
