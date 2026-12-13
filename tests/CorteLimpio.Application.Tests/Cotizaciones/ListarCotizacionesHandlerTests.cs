using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Application.Cotizaciones.ListarCotizaciones;
using CorteLimpio.Application.Tests.Dobles;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Cotizaciones;
using Xunit;

namespace CorteLimpio.Application.Tests.Cotizaciones;

public sealed class ListarCotizacionesHandlerTests
{
    private readonly CotizacionesEnMemoria _repositorio = new();
    private readonly UsuarioFijo _usuario = new("usuario-a");
    private readonly RelojFijo _reloj = new();

    private ListarCotizacionesHandler CrearHandler() => new(_repositorio, _usuario);

    private Cotizacion CrearCotizacion(string propietarioId, string id, string descripcion = "Ventana corrediza", bool archivada = false)
    {
        var catalogo = CatalogoPrueba.Crear();
        var partida = CalculadoraCotizacion.CalcularPartida("p-1", Especificaciones.Corrediza(), catalogo);
        var totales = CalculadoraCotizacion.CalcularTotales([partida], 0.16m);
        var cotizacion = Cotizacion.CrearBorrador(id, propietarioId, "Cliente A", descripcion, [partida], totales, _reloj.Ahora);
        if (archivada)
        {
            cotizacion.Archivar(_reloj.Ahora.AddMinutes(5));
        }

        _repositorio.Datos[(propietarioId, id)] = cotizacion;
        return cotizacion;
    }

    [Fact]
    public async Task PasaPropietarioDelContextoYOrdenaDeMasRecienteAMasAntigua()
    {
        CrearCotizacion("usuario-a", "01JF0000000000000000000001");
        CrearCotizacion("usuario-a", "01JF0000000000000000000003");
        CrearCotizacion("usuario-a", "01JF0000000000000000000002");
        CrearCotizacion("usuario-b", "01JF0000000000000000000009");

        var resultado = await CrearHandler().Handle(new ListarCotizacionesQuery(), TestContext.Current.CancellationToken);

        Assert.True(resultado.EsExitoso);
        Assert.Equal("usuario-a", _repositorio.UltimoPropietarioListado);
        Assert.False(_repositorio.UltimoFiltroArchivadas);
        Assert.Equal(20, _repositorio.UltimoLimiteListado);
        Assert.Null(_repositorio.UltimoIdDesdeListado);
        Assert.Equal(
            ["01JF0000000000000000000003", "01JF0000000000000000000002", "01JF0000000000000000000001"],
            resultado.Valor.Cotizaciones.Select(c => c.Id));
        Assert.Null(resultado.Valor.SiguienteCursor);
    }

    [Fact]
    public async Task ArmaCursorConElUltimoElementoCuandoHayMasYContinuaDesdeEseId()
    {
        CrearCotizacion("usuario-a", "01JF0000000000000000000001");
        CrearCotizacion("usuario-a", "01JF0000000000000000000002");
        CrearCotizacion("usuario-a", "01JF0000000000000000000003");

        var handler = CrearHandler();
        var pagina1 = await handler.Handle(new ListarCotizacionesQuery(Limite: 2), TestContext.Current.CancellationToken);

        Assert.True(pagina1.EsExitoso);
        Assert.Equal(["01JF0000000000000000000003", "01JF0000000000000000000002"], pagina1.Valor.Cotizaciones.Select(c => c.Id));
        Assert.NotNull(pagina1.Valor.SiguienteCursor);
        Assert.Equal("01JF0000000000000000000002", CursorListado.Decodificar(pagina1.Valor.SiguienteCursor).Valor);

        var pagina2 = await handler.Handle(
            new ListarCotizacionesQuery(Limite: 2, Cursor: pagina1.Valor.SiguienteCursor),
            TestContext.Current.CancellationToken);

        Assert.True(pagina2.EsExitoso);
        Assert.Equal("01JF0000000000000000000002", _repositorio.UltimoIdDesdeListado);
        Assert.Equal(["01JF0000000000000000000001"], pagina2.Valor.Cotizaciones.Select(c => c.Id));
        Assert.Null(pagina2.Valor.SiguienteCursor);
    }

    [Fact]
    public async Task EmiteCursorDesdeUltimoIdEvaluadoAunquePaginaEsteVaciaSiHayMas()
    {
        _repositorio.PaginaProgramada = new PaginaCotizaciones([], "01JF0000000000000000000005", HayMas: true);

        var resultado = await CrearHandler().Handle(new ListarCotizacionesQuery(), TestContext.Current.CancellationToken);

        Assert.True(resultado.EsExitoso);
        Assert.Empty(resultado.Valor.Cotizaciones);
        Assert.NotNull(resultado.Valor.SiguienteCursor);
        Assert.Equal("01JF0000000000000000000005", CursorListado.Decodificar(resultado.Valor.SiguienteCursor).Valor);
    }

    [Fact]
    public async Task FiltraSoloArchivadasCuandoSeSolicita()
    {
        CrearCotizacion("usuario-a", "01JF0000000000000000000001", archivada: false);
        CrearCotizacion("usuario-a", "01JF0000000000000000000002", archivada: true);

        var resultado = await CrearHandler().Handle(new ListarCotizacionesQuery(Archivadas: true), TestContext.Current.CancellationToken);

        Assert.True(resultado.EsExitoso);
        Assert.True(_repositorio.UltimoFiltroArchivadas);
        var unica = Assert.Single(resultado.Valor.Cotizaciones);
        Assert.Equal("01JF0000000000000000000002", unica.Id);
        Assert.True(unica.Archivada);
        Assert.Equal("borrador", unica.Estado);
    }

    [Fact]
    public async Task SinCotizacionesDevuelveListaVaciaSinCursor()
    {
        var resultado = await CrearHandler().Handle(new ListarCotizacionesQuery(), TestContext.Current.CancellationToken);

        Assert.True(resultado.EsExitoso);
        Assert.Empty(resultado.Valor.Cotizaciones);
        Assert.Null(resultado.Valor.SiguienteCursor);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(51)]
    public async Task LimiteFueraDeRangoFallaSinConsultarRepositorio(int limite)
    {
        var resultado = await CrearHandler().Handle(new ListarCotizacionesQuery(Limite: limite), TestContext.Current.CancellationToken);

        Assert.True(resultado.EsFallido);
        Assert.Equal("PARAMETROS_INVALIDOS", resultado.Error!.Codigo);
        Assert.False(string.IsNullOrWhiteSpace(resultado.Error.Mensaje));
        Assert.Equal(TipoError.Validacion, resultado.Error.Tipo);
        Assert.Equal(0, _repositorio.Listados);
    }

    [Fact]
    public async Task NoEmiteCursorCuandoHayMasEsFalsoAunqueHayaUltimoId()
    {
        _repositorio.PaginaProgramada = new PaginaCotizaciones([], "01JF0000000000000000000005", HayMas: false);

        var resultado = await CrearHandler().Handle(new ListarCotizacionesQuery(), TestContext.Current.CancellationToken);

        Assert.True(resultado.EsExitoso);
        Assert.Null(resultado.Valor.SiguienteCursor);
    }

    [Fact]
    public async Task ArgumentosNulosLanzanExcepcion()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => CrearHandler().Handle(null!, TestContext.Current.CancellationToken));
        ResumenCotizacion resumenNulo = null!;
        Assert.Throws<ArgumentNullException>(() => resumenNulo.ADto());
    }

    [Theory]
    [InlineData("")]
    [InlineData("cursor-invalido!")]
    [InlineData("e30")]
    public async Task CursorInvalidoFallaSinConsultarRepositorio(string cursor)
    {
        var resultado = await CrearHandler().Handle(new ListarCotizacionesQuery(Cursor: cursor), TestContext.Current.CancellationToken);

        Assert.True(resultado.EsFallido);
        Assert.Equal("PARAMETROS_INVALIDOS", resultado.Error!.Codigo);
        Assert.Equal(0, _repositorio.Listados);
    }

    [Fact]
    public async Task LimitesExtremosValidosUnoYCincuentaPasan()
    {
        var r1 = await CrearHandler().Handle(new ListarCotizacionesQuery(Limite: 1), TestContext.Current.CancellationToken);
        var r50 = await CrearHandler().Handle(new ListarCotizacionesQuery(Limite: 50), TestContext.Current.CancellationToken);

        Assert.True(r1.EsExitoso);
        Assert.True(r50.EsExitoso);
        Assert.Equal(2, _repositorio.Listados);
    }
}
