using System.Buffers.Text;
using System.Text;
using CorteLimpio.Application.Cotizaciones.ListarCotizaciones;
using Xunit;

namespace CorteLimpio.Application.Tests.Cotizaciones;

public sealed class CursorListadoTests
{
    private const string UlidValido = "01JFA1234567890ABCDEFGHJKM";

    [Fact]
    public void CodificarYDecodificar_IdaYVueltaConservaElUlid()
    {
        var cursor = CursorListado.Codificar(UlidValido);

        Assert.NotEmpty(cursor);
        Assert.True(cursor.Length <= CursorListado.LongitudMaxima);
        Assert.DoesNotContain('=', cursor);
        Assert.DoesNotContain('+', cursor);
        Assert.DoesNotContain('/', cursor);

        var resultado = CursorListado.Decodificar(cursor);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(UlidValido, resultado.Valor);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("no+es/base64=")]
    [InlineData("abc*def")]
    [InlineData("===")]
    [InlineData("a")]
    public void Decodificar_TextoNoBase64Url_DevuelveParametrosInvalidos(string invalido)
    {
        var resultado = CursorListado.Decodificar(invalido);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("PARAMETROS_INVALIDOS", resultado.Error!.Codigo);
        Assert.False(string.IsNullOrWhiteSpace(resultado.Error.Mensaje));
    }

    [Fact]
    public void Decodificar_Exacto128CaracteresConCaracteresBorde_EsValido()
    {
        const string ulidConNueve = "01JFA1234567890ABCDEFGHJK9";
        var jsonBase = $$"""{"v":1, "id":"{{ulidConNueve}}"}""";
        var jsonPadded = jsonBase[..^1] + new string(' ', 96 - jsonBase.Length) + "}";
        var cursor128 = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(jsonPadded));

        Assert.Equal(CursorListado.LongitudMaxima, cursor128.Length);
        Assert.Contains('a', cursor128);
        Assert.Contains('9', cursor128);

        var resultado = CursorListado.Decodificar(cursor128);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(ulidConNueve, resultado.Valor);
    }

    [Fact]
    public void EsUlidValido_RechazaNuloVacioYLongitudIncorrecta()
    {
        Assert.False(CursorListado.EsUlidValido(null));
        Assert.False(CursorListado.EsUlidValido(""));
        Assert.False(CursorListado.EsUlidValido("01JF"));
        Assert.True(CursorListado.EsUlidValido(UlidValido));
    }

    [Theory]
    [InlineData("no-json")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"v":2,"id":"01JFA1234567890ABCDEFGHJKM"}""")]
    [InlineData("""{"v":"1","id":"01JFA1234567890ABCDEFGHJKM"}""")]
    [InlineData("""{"v":1,"id":"no-es-ulid"}""")]
    [InlineData("""{"v":1,"id":"01jfa1234567890abcdefghjkm"}""")]
    [InlineData("""{"v":1,"id":"01IFA1234567890ABCDEFGHJKM"}""")]
    [InlineData("""{"v":1,"id":123}""")]
    [InlineData("""{"v":1,"id":"01JFA1234567890ABCDEFGHJKM","extra":true}""")]
    [InlineData("""{"v":1,"pk":"USR#otro","id":"01JFA1234567890ABCDEFGHJKM"}""")]
    [InlineData("""{"v":1}""")]
    public void Decodificar_JsonOVarianteInvalida_DevuelveParametrosInvalidos(string json)
    {
        var cursor = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(json));

        var resultado = CursorListado.Decodificar(cursor);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("PARAMETROS_INVALIDOS", resultado.Error!.Codigo);
    }

    [Fact]
    public void Decodificar_MasDe128Caracteres_DevuelveParametrosInvalidos()
    {
        var largo = new string('A', CursorListado.LongitudMaxima + 1);

        var resultado = CursorListado.Decodificar(largo);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("PARAMETROS_INVALIDOS", resultado.Error!.Codigo);
    }

    [Fact]
    public void Codificar_UlidInvalido_LanzaArgumentException()
    {
        var ex1 = Assert.Throws<ArgumentException>(() => CursorListado.Codificar("invalido"));
        var ex2 = Assert.Throws<ArgumentException>(() => CursorListado.Codificar(""));
        Assert.False(string.IsNullOrWhiteSpace(ex1.Message));
        Assert.False(string.IsNullOrWhiteSpace(ex2.Message));
    }
}
