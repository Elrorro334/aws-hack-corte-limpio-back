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

    [Theory]
    [InlineData("linea_2_natural", "natural", "linea_2_natural")]
    [InlineData("Línea 2 Natural", "Natural", "linea_2_natural")]
    [InlineData("linea_1_3_4_champagne", "champagne", "linea_1_3_4_champagne")]
    [InlineData("linea_2_natural", "blanco", "linea_2_natural_blanco")]
    [InlineData("natural", "natural", "natural_natural")]
    [InlineData("linea_2natural", "natural", "linea_2natural_natural")]
    public void ClavePerfil_LineaQueYaTraeElAcabado_NoLoDuplica(string linea, string acabado, string esperada)
    {
        Assert.Equal(esperada, CatalogoPrecios.ClavePerfil(linea, acabado));
    }

    [Fact]
    public void Constructor_SinMateriales_Lanza()
    {
        Assert.Throws<ArgumentNullException>(() => new CatalogoPrecios(null!));
    }
}
