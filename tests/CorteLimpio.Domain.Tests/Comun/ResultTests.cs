using CorteLimpio.Domain.Comun;
using Xunit;

namespace CorteLimpio.Domain.Tests.Comun;

public sealed class ResultTests
{
    private static readonly Error ErrorPrueba = new("CODIGO", "Mensaje", TipoError.Validacion);

    [Fact]
    public void Exito_NoTieneError()
    {
        var resultado = Result.Exito();

        Assert.True(resultado.EsExitoso);
        Assert.False(resultado.EsFallido);
        Assert.Null(resultado.Error);
    }

    [Fact]
    public void Fallo_ConservaElError()
    {
        var resultado = Result.Fallo(ErrorPrueba);

        Assert.True(resultado.EsFallido);
        Assert.False(resultado.EsExitoso);
        Assert.Same(ErrorPrueba, resultado.Error);
    }

    [Fact]
    public void Fallo_SinError_Lanza()
    {
        Assert.Throws<ArgumentNullException>(() => Result.Fallo(null!));
        Assert.Throws<ArgumentNullException>(() => Result.Fallo<int>(null!));
    }

    [Fact]
    public void ExitoGenerico_ExponeElValor()
    {
        var resultado = Result.Exito(42);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(42, resultado.Valor);
    }

    [Fact]
    public void FalloGenerico_AlLeerValor_Lanza()
    {
        var resultado = Result.Fallo<int>(ErrorPrueba);

        Assert.Same(ErrorPrueba, resultado.Error);
        Assert.Throws<InvalidOperationException>(() => resultado.Valor);
    }

    [Fact]
    public void ConversionesImplicitas_CreanExitoYFallo()
    {
        Result<string> exito = "valor";
        Result<string> fallo = ErrorPrueba;

        Assert.Equal("valor", exito.Valor);
        Assert.Same(ErrorPrueba, fallo.Error);
    }
}
