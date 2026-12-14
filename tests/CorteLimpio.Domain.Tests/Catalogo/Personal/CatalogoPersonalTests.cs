using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Catalogo.Personal;
using Xunit;

namespace CorteLimpio.Domain.Tests.Catalogo.Personal;

public sealed class CombinadorCatalogoTests
{
    private static readonly DateTimeOffset Fecha = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void SinCapaPersonal_ElEfectivoEsIgualAlBase()
    {
        var combinado = CombinadorCatalogo.Combinar(CatalogoPrueba.Crear(), []);

        Assert.Equal(4, combinado.Efectivo.Materiales.Count);
        Assert.All(combinado.Vista, m => Assert.Equal(OrigenMaterial.Base, m.Origen));
        Assert.All(combinado.Vista, m => Assert.True(m.Activo));
        Assert.All(combinado.Vista, m => Assert.Null(m.PrecioBase));
        Assert.All(combinado.Vista, m => Assert.Null(m.ActualizadoEn));
        Assert.Equal(0, combinado.Propios);
        Assert.Empty(combinado.Conflictos);
    }

    [Fact]
    public void FR_006_03_AjusteCambiaPrecioYConservaElBase()
    {
        var ajuste = RegistroPersonal.Ajuste(CategoriaMaterial.Vidrio, "claro_6mm", Dinero.Mxn(520m), true, Fecha);

        var combinado = CombinadorCatalogo.Combinar(CatalogoPrueba.Crear(), [ajuste]);

        var vidrio = Assert.Single(combinado.Vista, m => m.Clave == "claro_6mm");
        Assert.Equal(OrigenMaterial.Ajustado, vidrio.Origen);
        Assert.Equal(520m, vidrio.PrecioUnitario.Monto);
        Assert.Equal(450m, vidrio.PrecioBase!.Value.Monto);
        Assert.Equal(Fecha, vidrio.ActualizadoEn);
        Assert.Equal(520m, combinado.Efectivo.Buscar(CategoriaMaterial.Vidrio, "claro_6mm")!.PrecioUnitario.Monto);
    }

    [Fact]
    public void FR_006_04_AjusteSinPrecioSoloDesactiva()
    {
        var ajuste = RegistroPersonal.Ajuste(CategoriaMaterial.Perfil, "linea_2_natural", null, false, Fecha);

        var combinado = CombinadorCatalogo.Combinar(CatalogoPrueba.Crear(), [ajuste]);

        var perfil = Assert.Single(combinado.Vista, m => m.Clave == "linea_2_natural");
        Assert.False(perfil.Activo);
        Assert.Equal(180m, perfil.PrecioUnitario.Monto);
        Assert.Null(combinado.Efectivo.Buscar(CategoriaMaterial.Perfil, "linea_2_natural"));
        Assert.Equal(3, combinado.Efectivo.Materiales.Count);
    }

    [Fact]
    public void AjusteDeOtraCategoriaNoAplica()
    {
        var ajuste = RegistroPersonal.Ajuste(CategoriaMaterial.Perfil, "claro_6mm", Dinero.Mxn(1m), false, Fecha);

        var combinado = CombinadorCatalogo.Combinar(CatalogoPrueba.Crear(), [ajuste]);

        Assert.All(combinado.Vista, m => Assert.Equal(OrigenMaterial.Base, m.Origen));
        Assert.Equal(4, combinado.Efectivo.Materiales.Count);
    }

    [Fact]
    public void FR_006_05_PropioSeAgregaConLaUnidadDeSuCategoria()
    {
        var propio = RegistroPersonal.Propio(
            CategoriaMaterial.Perfil, "euro_negro", "Perfil Euro negro", Dinero.Mxn(210m), true, "Euro", "Negro", Fecha);

        var combinado = CombinadorCatalogo.Combinar(CatalogoPrueba.Crear(), [propio]);

        var material = Assert.Single(combinado.Vista, m => m.Clave == "euro_negro");
        Assert.Equal(OrigenMaterial.Propio, material.Origen);
        Assert.Equal(Unidad.Ml, material.Unidad);
        Assert.Equal("Euro", material.Linea);
        Assert.Equal("Negro", material.Acabado);
        Assert.Null(material.PrecioBase);
        Assert.Equal(1, combinado.Propios);
        Assert.NotNull(combinado.Efectivo.Buscar(CategoriaMaterial.Perfil, "euro_negro"));
    }

    [Fact]
    public void PropioInactivoNoEntraAlEfectivo()
    {
        var propio = RegistroPersonal.Propio(
            CategoriaMaterial.Vidrio, "filtrasol_6mm", "Filtrasol 6 mm", Dinero.Mxn(700m), false, null, null, Fecha);

        var combinado = CombinadorCatalogo.Combinar(CatalogoPrueba.Crear(), [propio]);

        Assert.False(Assert.Single(combinado.Vista, m => m.Clave == "filtrasol_6mm").Activo);
        Assert.Null(combinado.Efectivo.Buscar(CategoriaMaterial.Vidrio, "filtrasol_6mm"));
        Assert.Equal(1, combinado.Propios);
    }

    [Fact]
    public void NFR_006_05_PropioQueChocaConUnBaseNuncaLoSustituye()
    {
        var propio = RegistroPersonal.Propio(
            CategoriaMaterial.Vidrio, "claro_6mm", "Vidrio claro 6 mm barato", Dinero.Mxn(1m), true, null, null, Fecha);

        var combinado = CombinadorCatalogo.Combinar(CatalogoPrueba.Crear(), [propio]);

        Assert.Equal(450m, combinado.Efectivo.Buscar(CategoriaMaterial.Vidrio, "claro_6mm")!.PrecioUnitario.Monto);
        Assert.Same(propio, Assert.Single(combinado.Conflictos));
        Assert.False(Assert.Single(combinado.Vista, m => m.Origen == OrigenMaterial.Propio).Activo);
        Assert.Equal(4, combinado.Efectivo.Materiales.Count);
    }

    [Fact]
    public void VistaSeOrdenaPorCategoriaLineaYNombre()
    {
        var b = RegistroPersonal.Propio(CategoriaMaterial.Perfil, "z_b", "B perfil", Dinero.Mxn(1m), true, "Alfa", "x", Fecha);
        var a = RegistroPersonal.Propio(CategoriaMaterial.Perfil, "z_a", "A perfil", Dinero.Mxn(1m), true, "Beta", "x", Fecha);
        var c = RegistroPersonal.Propio(CategoriaMaterial.Perfil, "z_c", "a perfil", Dinero.Mxn(1m), true, "Alfa", "x", Fecha);

        var combinado = CombinadorCatalogo.Combinar(CatalogoPrueba.Crear(), [a, b, c]);

        var claves = combinado.Vista.Select(m => m.Clave).ToList();
        Assert.Equal(["claro_6mm", "linea_2_natural", "z_c", "z_b", "z_a", "cancel_bano", "ventana_corrediza"], claves);
    }

    [Fact]
    public void Combinar_RechazaNulos()
    {
        Assert.Throws<ArgumentNullException>(() => CombinadorCatalogo.Combinar(null!, []));
        Assert.Throws<ArgumentNullException>(() => CombinadorCatalogo.Combinar(CatalogoPrueba.Crear(), null!));
    }
}

public sealed class RegistroPersonalTests
{
    private static readonly DateTimeOffset Fecha = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void PropioDeManoDeObraNoSePermite()
    {
        Assert.Throws<ArgumentException>(() => RegistroPersonal.Propio(
            CategoriaMaterial.ManoObra, "x", "Mano de obra", Dinero.Mxn(1m), true, null, null, Fecha));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void ClaveYNombreVaciosNoSePermiten(string vacio)
    {
        Assert.ThrowsAny<ArgumentException>(() => RegistroPersonal.Ajuste(CategoriaMaterial.Vidrio, vacio, null, true, Fecha));
        Assert.ThrowsAny<ArgumentException>(() => RegistroPersonal.Propio(
            CategoriaMaterial.Vidrio, vacio, "Nombre", Dinero.Mxn(1m), true, null, null, Fecha));
        Assert.ThrowsAny<ArgumentException>(() => RegistroPersonal.Propio(
            CategoriaMaterial.Vidrio, "clave", vacio, Dinero.Mxn(1m), true, null, null, Fecha));
    }

    [Fact]
    public void Con_EnPropioActualizaNombreYConservaLineaAcabado()
    {
        var propio = RegistroPersonal.Propio(CategoriaMaterial.Perfil, "euro_negro", "Euro", Dinero.Mxn(1m), true, "Euro", "Negro", Fecha);
        var despues = Fecha.AddHours(1);

        var nuevo = propio.Con(Dinero.Mxn(2m), false, "Euro nuevo", despues);
        var sinNombre = propio.Con(Dinero.Mxn(3m), true, null, despues);

        Assert.Equal("Euro nuevo", nuevo.Nombre);
        Assert.Equal(2m, nuevo.Precio!.Value.Monto);
        Assert.False(nuevo.Activo);
        Assert.Equal("Euro", nuevo.Linea);
        Assert.Equal("Negro", nuevo.Acabado);
        Assert.True(nuevo.EsPropio);
        Assert.Equal(despues, nuevo.ActualizadoEn);
        Assert.Equal("Euro", sinNombre.Nombre);
    }

    [Fact]
    public void Con_EnAjusteIgnoraElNombre()
    {
        var ajuste = RegistroPersonal.Ajuste(CategoriaMaterial.Vidrio, "claro_6mm", Dinero.Mxn(1m), true, Fecha);

        var nuevo = ajuste.Con(null, false, "No aplica", Fecha);

        Assert.Null(nuevo.Nombre);
        Assert.Null(nuevo.Precio);
        Assert.False(nuevo.EsPropio);
        Assert.Equal(CategoriaMaterial.Vidrio, nuevo.Categoria);
        Assert.Equal("claro_6mm", nuevo.Clave);
    }
}

public sealed class RegistroPersonalValidacionTests
{
    private static readonly DateTimeOffset Fecha = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("filtrasol", "Línea filtrasol_6", "nombre")]
    [InlineData("Filtrasol", "Filtrasol", "clave")]
    [InlineData("", "Filtrasol", "clave")]
    [InlineData("filtrasol", "F", "nombre")]
    public void UnPropioInvalidoNoSePuedeCrearNiGuardar(string clave, string nombre, string parametro)
    {
        var error = Assert.Throws<ArgumentException>(() =>
            RegistroPersonal.Propio(CategoriaMaterial.Vidrio, clave, nombre, Dinero.Mxn(10m), true, null, null, Fecha));

        Assert.Equal(parametro, error.ParamName);
    }

    [Fact]
    public void RenombrarUnPropioValidaElNombreNuevo()
    {
        var propio = RegistroPersonal.Propio(CategoriaMaterial.Vidrio, "filtrasol", "Filtrasol", Dinero.Mxn(10m), true, null, null, Fecha);

        Assert.Equal("nombre", Assert.Throws<ArgumentException>(() => propio.Con(null, true, "<script>", Fecha)).ParamName);
        Assert.Equal("Filtrasol 6 mm", propio.Con(null, true, "Filtrasol 6 mm", Fecha).Nombre);
        Assert.Equal("Filtrasol", propio.Con(null, false, null, Fecha).Nombre);
    }

    [Fact]
    public void UnAjusteIgnoraElNombre()
    {
        var ajuste = RegistroPersonal.Ajuste(CategoriaMaterial.Vidrio, "claro_6mm", null, false, Fecha);

        Assert.Null(ajuste.Con(null, true, "<script>", Fecha).Nombre);
    }
}

public sealed class NombreMaterialTests
{
    [Theory]
    [InlineData("Vidrio claro 6 mm", true)]
    [InlineData("Perfil 3\" línea (Euro) + felpa", true)]
    [InlineData("Ventana 1.5×1.2/doble-hoja, vidrio", true)]
    [InlineData("  Ab  ", true)]
    [InlineData("A", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("<script>", false)]
    [InlineData("precio; DROP", false)]
    [InlineData("hola\nmundo", false)]
    [InlineData("nombre_con_guion_bajo", false)]
    public void EsNombreValido(string? texto, bool esperado) => Assert.Equal(esperado, NombreMaterial.EsNombreValido(texto));

    [Fact]
    public void NombreRespetaLimites()
    {
        Assert.True(NombreMaterial.EsNombreValido(new string('a', 60)));
        Assert.False(NombreMaterial.EsNombreValido(new string('a', 61)));
        Assert.True(NombreMaterial.EsParteValida(new string('a', 40)));
        Assert.False(NombreMaterial.EsParteValida(new string('a', 41)));
        Assert.True(NombreMaterial.EsParteValida("E"));
        Assert.False(NombreMaterial.EsParteValida(" "));
        Assert.False(NombreMaterial.EsParteValida(null));
        Assert.False(NombreMaterial.EsParteValida("a{b}"));
    }

    [Theory]
    [InlineData("Filtrasol 6 mm", "filtrasol_6_mm")]
    [InlineData("  Línea Euro  ", "linea_euro")]
    [InlineData("Vidrio (templado) 10\"", "vidrio_templado_10")]
    [InlineData("a--b", "a_b")]
    public void Clave_DerivaUnaClaveSegura(string texto, string esperado) => Assert.Equal(esperado, NombreMaterial.Clave(texto));

    [Fact]
    public void Clave_SinCaracteresValidosDevuelveNulo()
    {
        Assert.Null(NombreMaterial.Clave("()"));
        Assert.Null(NombreMaterial.Clave(new string('a', 81)));
        Assert.Equal(new string('a', 80), NombreMaterial.Clave(new string('a', 80)));
        Assert.Throws<ArgumentException>(() => NombreMaterial.Clave(" "));
    }

    [Fact]
    public void ClavePerfil_UneLineaYAcabado()
    {
        Assert.Equal("euro_negro", NombreMaterial.ClavePerfil("Euro", "Negro"));
        Assert.Equal("linea_3_natural_mate", NombreMaterial.ClavePerfil("Línea 3", "Natural mate"));
        Assert.Null(NombreMaterial.ClavePerfil("()", "Negro"));
        Assert.Null(NombreMaterial.ClavePerfil("Euro", "()"));
    }

    [Theory]
    [InlineData("claro_6mm", true)]
    [InlineData("a", true)]
    [InlineData("Claro", false)]
    [InlineData("a-b", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("../x", false)]
    public void EsClaveValida(string? clave, bool esperado) => Assert.Equal(esperado, NombreMaterial.EsClaveValida(clave));
}

public sealed class AjusteMasivoTests
{
    [Theory]
    [InlineData(100, 10, 110)]
    [InlineData(100, -50, 50)]
    [InlineData(100, 100, 200)]
    [InlineData(0.01, -50, 0.01)]
    [InlineData(0.03, -50, 0.02)]
    [InlineData(450, 7.5, 483.75)]
    [InlineData(10.05, 0.05, 10.06)]
    public void Aplicar_RedondeaADosDecimalesSinBajarDelMinimo(decimal precio, decimal porcentaje, decimal esperado) =>
        Assert.Equal(esperado, AjusteMasivo.Aplicar(Dinero.Mxn(precio), porcentaje).Monto);

    [Theory]
    [InlineData(-50, true)]
    [InlineData(100, true)]
    [InlineData(0.01, true)]
    [InlineData(0, false)]
    [InlineData(-50.01, false)]
    [InlineData(100.01, false)]
    [InlineData(1.005, false)]
    public void EsPorcentajeValido(decimal porcentaje, bool esperado) =>
        Assert.Equal(esperado, AjusteMasivo.EsPorcentajeValido(porcentaje));

    [Fact]
    public void Aplicar_RechazaPorcentajeInvalido() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => AjusteMasivo.Aplicar(Dinero.Mxn(1m), 0m));

    [Theory]
    [InlineData(0.01, true)]
    [InlineData(999999.99, true)]
    [InlineData(0, false)]
    [InlineData(1000000, false)]
    [InlineData(1.001, false)]
    [InlineData(-1, false)]
    public void EsPrecioValido(decimal precio, bool esperado) => Assert.Equal(esperado, AjusteMasivo.EsPrecioValido(precio));
}
