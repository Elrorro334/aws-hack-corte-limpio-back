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
}
