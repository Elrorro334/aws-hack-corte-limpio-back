using CorteLimpio.Application.Catalogo.ObtenerCatalogo;
using CorteLimpio.Application.Tests.Dobles;
using CorteLimpio.Domain.Catalogo;
using Xunit;

namespace CorteLimpio.Application.Tests.Catalogo;

public sealed class ObtenerCatalogoHandlerTests
{
    [Fact]
    public async Task CA_001_08_DevuelveTodosLosMaterialesOrdenados()
    {
        var handler = new ObtenerCatalogoHandler(new CatalogoFalso());

        var resultado = await handler.Handle(new ObtenerCatalogoQuery(), TestContext.Current.CancellationToken);

        Assert.True(resultado.EsExitoso);
        var materiales = resultado.Valor.Materiales;
        Assert.Equal(4, materiales.Count);
        Assert.Equal(["claro_6mm", "linea_2_natural", "cancel_bano", "ventana_corrediza"], materiales.Select(m => m.Clave));
        Assert.Equal(new MaterialDto("claro_6mm", "Vidrio claro 6 mm", "vidrio", "m2", 450m, "MXN"), materiales[0]);
        Assert.Equal("perfil", materiales[1].Categoria);
        Assert.Equal("ml", materiales[1].Unidad);
        Assert.Equal("mano_obra", materiales[2].Categoria);
        Assert.Equal("pieza", materiales[2].Unidad);
    }

    [Fact]
    public void Claves_ValoresDesconocidos_Lanzan()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ObtenerCatalogoHandler.ClaveCategoria((CategoriaMaterial)9));
        Assert.Throws<ArgumentOutOfRangeException>(() => ObtenerCatalogoHandler.ClaveUnidad((Unidad)9));
    }
}
