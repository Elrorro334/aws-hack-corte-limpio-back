using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Application.Cotizaciones.GenerarBorrador;
using CorteLimpio.Application.Tests.Dobles;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Cotizaciones;
using Xunit;

namespace CorteLimpio.Application.Tests.Cotizaciones;

public sealed class GenerarBorradorHandlerTests
{
    private readonly CopilotoFalso _copiloto = new();
    private readonly CotizacionesEnMemoria _repositorio = new();
    private readonly RelojFijo _reloj = new();

    private GenerarBorradorHandler Crear() => Fabrica.Borrador(
        _copiloto, new CatalogoFalso(), _repositorio, new GeneradorSecuencial(), _reloj, new UsuarioFijo(), new ParametrosFijos());

    [Fact]
    public async Task CA_001_01_GeneraYGuardaBorradorCalculado()
    {
        _copiloto.Respuesta = Result.Exito<IReadOnlyList<EspecificacionPartida>>([Especificaciones.Corrediza()]);

        var resultado = await Crear().Handle(
            new GenerarBorradorCommand("  2 ventanas corredizas  ", "Sra. López"),
            TestContext.Current.CancellationToken);

        Assert.True(resultado.EsExitoso);
        var dto = resultado.Valor;
        Assert.Equal("borrador", dto.Estado);
        Assert.Equal("2 ventanas corredizas", dto.Descripcion);
        Assert.Equal("2 ventanas corredizas", _copiloto.UltimaDescripcion);
        Assert.Equal("Sra. López", dto.Cliente);
        Assert.Equal(_reloj.Ahora, dto.CreadaEn);
        Assert.Null(dto.ActualizadaEn);

        var partida = Assert.Single(dto.Partidas);
        Assert.Equal("completa", partida.Estado);
        Assert.Equal("ventana_corrediza", partida.TipoPieza);
        Assert.Equal(1500, partida.AnchoMm);
        Assert.Equal(1200, partida.AltoMm);
        Assert.Equal(2, partida.Cantidad);
        Assert.Equal(3.60m, partida.AreaVidrioM2);
        Assert.Equal(6708m, partida.Importe);

        Assert.Equal(new TotalesDto(6708m, 0.16m, 1073.28m, 7781.28m, "MXN"), dto.Totales);

        var guardada = Assert.Single(_repositorio.Datos.Values);
        Assert.Equal(dto.Id, guardada.Id);
        Assert.Equal("usuario-a", guardada.PropietarioId);
        Assert.NotEqual(partida.Id, dto.Id);
    }

    [Fact]
    public async Task CA_001_02_PartidaIncompletaConPregunta()
    {
        _copiloto.Respuesta = Result.Exito<IReadOnlyList<EspecificacionPartida>>([Especificaciones.Corrediza(altoMm: null)]);

        var resultado = await Crear().Handle(new GenerarBorradorCommand("un cancel", null), TestContext.Current.CancellationToken);

        var partida = Assert.Single(resultado.Valor.Partidas);
        Assert.Equal("incompleta", partida.Estado);
        Assert.Null(partida.AltoMm);
        Assert.NotEmpty(partida.Preguntas);
        Assert.Equal(0m, resultado.Valor.Totales.Total);
    }

    [Fact]
    public async Task CA_001_03_MaterialInexistente_SinPrecio()
    {
        _copiloto.Respuesta = Result.Exito<IReadOnlyList<EspecificacionPartida>>([Especificaciones.Corrediza(vidrio: "templado_10mm")]);

        var resultado = await Crear().Handle(new GenerarBorradorCommand("templado", null), TestContext.Current.CancellationToken);

        var partida = Assert.Single(resultado.Valor.Partidas);
        Assert.Equal("sin_precio", partida.Estado);
        Assert.Contains("vidrio:templado_10mm", partida.MaterialesFaltantes);
        Assert.Null(partida.Importe);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CA_001_11_DescripcionVacia_NoInvocaCopiloto(string? descripcion)
    {
        var resultado = await Crear().Handle(new GenerarBorradorCommand(descripcion, null), TestContext.Current.CancellationToken);

        Assert.Equal("DESCRIPCION_INVALIDA", resultado.Error!.Codigo);
        Assert.Equal(0, _copiloto.Invocaciones);
    }

    [Fact]
    public async Task CA_001_11_DescripcionDe2001Caracteres_NoInvocaCopiloto()
    {
        var resultado = await Crear().Handle(
            new GenerarBorradorCommand(new string('a', 2001), null),
            TestContext.Current.CancellationToken);

        Assert.Equal("DESCRIPCION_INVALIDA", resultado.Error!.Codigo);
        Assert.Equal(TipoError.Validacion, resultado.Error.Tipo);
        Assert.Equal(0, _copiloto.Invocaciones);
    }

    [Fact]
    public async Task DescripcionDe2000Caracteres_EsValida()
    {
        var resultado = await Crear().Handle(
            new GenerarBorradorCommand(new string('a', 2000), new string('c', 120)),
            TestContext.Current.CancellationToken);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(1, _copiloto.Invocaciones);
    }

    [Fact]
    public async Task ClienteDemasiadoLargo_Falla()
    {
        var resultado = await Crear().Handle(
            new GenerarBorradorCommand("ventana", new string('c', 121)),
            TestContext.Current.CancellationToken);

        Assert.Equal("DESCRIPCION_INVALIDA", resultado.Error!.Codigo);
        Assert.Equal(0, _copiloto.Invocaciones);
    }

    [Fact]
    public async Task CA_001_10_CopilotoFalla_PropagaErrorYNoGuarda()
    {
        _copiloto.Respuesta = Result.Fallo<IReadOnlyList<EspecificacionPartida>>(ErroresAplicacion.CopilotoNoDisponible);

        var resultado = await Crear().Handle(new GenerarBorradorCommand("ventana", null), TestContext.Current.CancellationToken);

        Assert.Equal("COPILOTO_NO_DISPONIBLE", resultado.Error!.Codigo);
        Assert.Equal(TipoError.NoDisponible, resultado.Error.Tipo);
        Assert.Empty(_repositorio.Datos);
    }

    [Fact]
    public async Task ComandoNulo_Lanza()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => Crear().Handle(null!, TestContext.Current.CancellationToken));
    }
}
