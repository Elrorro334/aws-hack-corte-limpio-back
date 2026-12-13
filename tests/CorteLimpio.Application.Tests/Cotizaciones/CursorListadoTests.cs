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
    public void Decodificar_TextoNoBase64Url_DevuelveParametrosInvalidos(string invalido)
    {
        var resultado = CursorListado.Decodificar(invalido);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("PARAMETROS_INVALIDOS", resultado.Error!.Codigo);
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
        Assert.Throws<ArgumentException>(() => CursorListado.Codificar("invalido"));
        Assert.Throws<ArgumentException>(() => CursorListado.Codificar(""));
    }
}
