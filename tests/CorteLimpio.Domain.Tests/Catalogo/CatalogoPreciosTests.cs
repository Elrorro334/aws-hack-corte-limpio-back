using CorteLimpio.Domain.Catalogo;
using Xunit;

namespace CorteLimpio.Domain.Tests.Catalogo;

public sealed class CatalogoPreciosTests
{
    [Fact]
    public void Buscar_EncuentraPorCategoriaYClaveNormalizada()
    {
        var catalogo = CatalogoPrueba.Crear();

        Assert.NotNull(catalogo.Buscar(CategoriaMaterial.Vidrio, "Claro 6mm"));
        Assert.Null(catalogo.Buscar(CategoriaMaterial.Perfil, "claro_6mm"));
        Assert.Null(catalogo.Buscar(CategoriaMaterial.Vidrio, "templado_10mm"));
        Assert.Null(catalogo.Buscar(CategoriaMaterial.Vidrio, " "));
    }

    [Fact]
    public void Claves_FiltraPorCategoria()
    {
        var catalogo = CatalogoPrueba.Crear();

        Assert.Equal(["claro_6mm"], catalogo.Claves(CategoriaMaterial.Vidrio));
        Assert.Equal(["ventana_corrediza", "cancel_bano"], catalogo.Claves(CategoriaMaterial.ManoObra));
        Assert.Equal(4, catalogo.Materiales.Count);
    }

    [Fact]
    public void ClavePerfil_CombinaLineaYAcabado()
    {
        Assert.Equal("linea_2_natural", CatalogoPrecios.ClavePerfil("Línea 2", "Natural"));
    }

    [Fact]
    public void Constructor_SinMateriales_Lanza()
    {
        Assert.Throws<ArgumentNullException>(() => new CatalogoPrecios(null!));
    }
}
