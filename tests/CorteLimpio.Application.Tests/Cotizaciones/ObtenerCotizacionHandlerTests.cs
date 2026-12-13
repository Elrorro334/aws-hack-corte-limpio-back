using CorteLimpio.Application.Cotizaciones.GenerarBorrador;
using CorteLimpio.Application.Cotizaciones.ObtenerCotizacion;
using CorteLimpio.Application.Tests.Dobles;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Cotizaciones;
using Xunit;

namespace CorteLimpio.Application.Tests.Cotizaciones;

public sealed class ObtenerCotizacionHandlerTests
{
    private readonly CotizacionesEnMemoria _repositorio = new();
    private readonly UsuarioFijo _usuario = new();

    private async Task<string> CrearBorrador()
    {
        var copiloto = new CopilotoFalso
        {
            Respuesta = Result.Exito<IReadOnlyList<EspecificacionPartida>>([Especificaciones.Corrediza()])
        };
        var generar = new GenerarBorradorHandler(
            copiloto, new CatalogoFalso(), _repositorio, new GeneradorSecuencial(), new RelojFijo(), _usuario, new ParametrosFijos());
        var resultado = await generar.Handle(new GenerarBorradorCommand("ventana", null), TestContext.Current.CancellationToken);
        return resultado.Valor.Id;
    }

    [Fact]
    public async Task CA_001_05_DevuelveElBorradorCreado()
    {
        var id = await CrearBorrador();
        var handler = new ObtenerCotizacionHandler(_repositorio, _usuario);

        var resultado = await handler.Handle(new ObtenerCotizacionQuery(id), TestContext.Current.CancellationToken);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(id, resultado.Valor.Id);
        Assert.Equal("borrador", resultado.Valor.Estado);
        Assert.Single(resultado.Valor.Partidas);
    }

    [Theory]
    [InlineData("01JF0000000000000000000099")]
    [InlineData("no-es-ulid")]
    [InlineData("01jf0000000000000000000001")]
    [InlineData("")]
    public async Task CA_001_06_IdInexistenteOInvalido_NoEncontrada(string id)
    {
        await CrearBorrador();
        var handler = new ObtenerCotizacionHandler(_repositorio, _usuario);

        var resultado = await handler.Handle(new ObtenerCotizacionQuery(id), TestContext.Current.CancellationToken);

        Assert.Equal("COTIZACION_NO_ENCONTRADA", resultado.Error!.Codigo);
        Assert.Equal(TipoError.NoEncontrado, resultado.Error.Tipo);
    }

    [Fact]
    public async Task CA_001_15_CotizacionDeOtroUsuario_NoEncontrada()
    {
        var id = await CrearBorrador();
        var handler = new ObtenerCotizacionHandler(_repositorio, new UsuarioFijo("usuario-b"));

        var resultado = await handler.Handle(new ObtenerCotizacionQuery(id), TestContext.Current.CancellationToken);

        Assert.Equal("COTIZACION_NO_ENCONTRADA", resultado.Error!.Codigo);
    }

    [Fact]
    public async Task RepositorioDevuelveCotizacionAjena_NoEncontrada()
    {
        var id = await CrearBorrador();
        var ajena = _repositorio.Datos[("usuario-a", id)];
        _repositorio.Datos[("usuario-b", id)] = ajena;
        var handler = new ObtenerCotizacionHandler(_repositorio, new UsuarioFijo("usuario-b"));

        var resultado = await handler.Handle(new ObtenerCotizacionQuery(id), TestContext.Current.CancellationToken);

        Assert.Equal("COTIZACION_NO_ENCONTRADA", resultado.Error!.Codigo);
    }

    [Fact]
    public async Task ConsultaNula_Lanza()
    {
        var handler = new ObtenerCotizacionHandler(_repositorio, _usuario);

        await Assert.ThrowsAsync<ArgumentNullException>(() => handler.Handle(null!, TestContext.Current.CancellationToken));
    }
}
