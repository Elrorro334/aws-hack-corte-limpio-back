using Xunit;

namespace CorteLimpio.Infra.Tests;

public sealed class RecursosIncrustadosTests
{
    [Fact]
    public void Bytes_DevuelveLogoPngCompleto()
    {
        var bytes = RecursosIncrustados.Bytes("logo-corte-limpio.png");

        Assert.Equal(85_641, bytes.Length);
        Assert.Equal([0x89, 0x50, 0x4E, 0x47], bytes[..4]);
    }

    [Fact]
    public void Json_ConvierteATiposSerializablesPorJsii()
    {
        var settings = RecursosIncrustados.Json("managed-login-settings.json");

        var components = Assert.IsType<Dictionary<string, object>>(settings["components"]);
        var form = Assert.IsType<Dictionary<string, object>>(components["form"]);
        Assert.IsType<double>(form["borderRadius"]);

        var logo = Assert.IsType<Dictionary<string, object>>(form["logo"]);
        Assert.IsType<bool>(logo["enabled"]);
        Assert.IsType<string>(logo["location"]);

        var favicon = Assert.IsType<Dictionary<string, object>>(components["favicon"]);
        var enabledTypes = Assert.IsType<object[]>(favicon["enabledTypes"]);
        Assert.Equal(["ICO", "SVG"], enabledTypes);
    }

    [Fact]
    public void RecursoInexistente_LanzaInvalidOperationException()
    {
        Assert.Throws<InvalidOperationException>(() => RecursosIncrustados.Bytes("no-existe.bin"));
        Assert.Throws<InvalidOperationException>(() => RecursosIncrustados.Json("no-existe.json"));
    }

    [Fact]
    public void NombreVacio_LanzaArgumentException()
    {
        Assert.Throws<ArgumentException>(() => RecursosIncrustados.Bytes(" "));
    }

    [Fact]
    public void CA_003_03_SettingsUsaPaletaDeCorteLimpioYEsquemaClaro()
    {
        var settings = RecursosIncrustados.Json("managed-login-settings.json");

        static object Valor(Dictionary<string, object> raiz, params string[] ruta)
        {
            object actual = raiz;
            foreach (var segmento in ruta)
            {
                actual = Assert.IsType<Dictionary<string, object>>(actual)[segmento];
            }

            return actual;
        }

        Assert.Equal("LIGHT", Valor(settings, "categories", "global", "colorSchemeMode"));
        Assert.Equal(true, Valor(settings, "components", "form", "logo", "enabled"));
        Assert.Equal(false, Valor(settings, "components", "pageBackground", "image", "enabled"));
        Assert.Equal("0154d6ff", Valor(settings, "components", "primaryButton", "lightMode", "defaults", "backgroundColor"));
        Assert.Equal("0644a4ff", Valor(settings, "components", "primaryButton", "lightMode", "hover", "backgroundColor"));
        Assert.Equal("0644a4ff", Valor(settings, "components", "primaryButton", "lightMode", "active", "backgroundColor"));
        Assert.Equal("ffffffff", Valor(settings, "components", "primaryButton", "lightMode", "defaults", "textColor"));
        Assert.Equal("f8f8f9ff", Valor(settings, "components", "pageBackground", "lightMode", "color"));
        Assert.Equal("ffffffff", Valor(settings, "components", "form", "lightMode", "backgroundColor"));
        Assert.Equal("dbdde0ff", Valor(settings, "components", "form", "lightMode", "borderColor"));
        Assert.Equal("dbdde0ff", Valor(settings, "componentClasses", "input", "lightMode", "defaults", "borderColor"));
        Assert.Equal("646d78ff", Valor(settings, "componentClasses", "input", "lightMode", "placeholderColor"));
        Assert.Equal("dbdde0ff", Valor(settings, "componentClasses", "divider", "lightMode", "borderColor"));
        Assert.Equal("0154d6ff", Valor(settings, "componentClasses", "focusState", "lightMode", "borderColor"));
        Assert.Equal("111e2fff", Valor(settings, "components", "pageText", "lightMode", "headingColor"));
        Assert.Equal("111e2fff", Valor(settings, "components", "pageText", "lightMode", "bodyColor"));
        Assert.Equal("111e2fff", Valor(settings, "componentClasses", "inputLabel", "lightMode", "textColor"));
        Assert.Equal("646d78ff", Valor(settings, "components", "pageText", "lightMode", "descriptionColor"));
        Assert.Equal("646d78ff", Valor(settings, "componentClasses", "inputDescription", "lightMode", "textColor"));
        Assert.Equal("0154d6ff", Valor(settings, "componentClasses", "link", "lightMode", "defaults", "textColor"));
        Assert.Equal("0644a4ff", Valor(settings, "componentClasses", "link", "lightMode", "hover", "textColor"));
        Assert.Equal("dc2626ff", Valor(settings, "components", "alert", "lightMode", "error", "borderColor"));
        Assert.Equal("dc2626ff", Valor(settings, "componentClasses", "statusIndicator", "lightMode", "error", "borderColor"));
        Assert.Equal("dc2626ff", Valor(settings, "componentClasses", "statusIndicator", "lightMode", "error", "indicatorColor"));
    }
}
