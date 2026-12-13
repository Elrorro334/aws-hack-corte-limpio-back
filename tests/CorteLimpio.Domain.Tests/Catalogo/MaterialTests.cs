using CorteLimpio.Domain.Catalogo;
using Xunit;

namespace CorteLimpio.Domain.Tests.Catalogo;

public sealed class MaterialTests
{
    [Fact]
    public void Crear_NormalizaClaveYNombre()
    {
        var material = Material.Crear(" Línea 2 Natural ", " Perfil ", CategoriaMaterial.Perfil, Unidad.Ml, Dinero.Mxn(10m));

        Assert.Equal("linea_2_natural", material.Clave);
        Assert.Equal("Perfil", material.Nombre);
        Assert.Equal(CategoriaMaterial.Perfil, material.Categoria);
        Assert.Equal(Unidad.Ml, material.Unidad);
        Assert.Equal(10m, material.PrecioUnitario.Monto);
    }

    [Theory]
    [InlineData(CategoriaMaterial.Vidrio, Unidad.Ml)]
    [InlineData(CategoriaMaterial.Perfil, Unidad.M2)]
    [InlineData(CategoriaMaterial.ManoObra, Unidad.M2)]
    public void Crear_UnidadIncorrecta_Lanza(CategoriaMaterial categoria, Unidad unidad)
    {
        Assert.Throws<ArgumentException>(() => Material.Crear("x", "x", categoria, unidad, Dinero.Cero));
    }

    [Theory]
    [InlineData("", "nombre")]
    [InlineData("clave", " ")]
    public void Crear_TextosVacios_Lanza(string clave, string nombre)
    {
        Assert.ThrowsAny<ArgumentException>(() => Material.Crear(clave, nombre, CategoriaMaterial.Vidrio, Unidad.M2, Dinero.Cero));
    }

    [Theory]
    [InlineData(CategoriaMaterial.Vidrio, Unidad.M2)]
    [InlineData(CategoriaMaterial.Perfil, Unidad.Ml)]
    [InlineData(CategoriaMaterial.ManoObra, Unidad.Pieza)]
    public void UnidadDe_DevuelveUnidadDeLaCategoria(CategoriaMaterial categoria, Unidad esperada)
    {
        Assert.Equal(esperada, Material.UnidadDe(categoria));
    }

    [Fact]
    public void UnidadDe_CategoriaDesconocida_Lanza()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Material.UnidadDe((CategoriaMaterial)99));
    }

    [Theory]
    [InlineData("Claro 6mm", "claro_6mm")]
    [InlineData("  templado--10 mm ", "templado_10_mm")]
    [InlineData("Línea 1¾", "linea_1¾")]
    [InlineData("_champagne_", "champagne")]
    [InlineData("negro", "negro")]
    public void ClaveNormalizada_QuitaAcentosYEspacios(string entrada, string esperada)
    {
        Assert.Equal(esperada, Material.ClaveNormalizada(entrada));
    }
}
