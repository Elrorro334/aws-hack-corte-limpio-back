using CorteLimpio.Application.Cotizaciones.ActualizarPartidas;
using CorteLimpio.Application.Cotizaciones.GenerarBorrador;
using CorteLimpio.Application.Tests.Dobles;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Cotizaciones;
using Xunit;

namespace CorteLimpio.Application.Tests.Cotizaciones;

public sealed class ActualizarPartidasHandlerTests
{
    private readonly CotizacionesEnMemoria _repositorio = new();
    private readonly UsuarioFijo _usuario = new();
    private readonly RelojFijo _reloj = new();
    private readonly GeneradorSecuencial _generador = new();

    private static PartidaEntradaDto Entrada(
        string? id = null,
        string? tipo = "ventana_corrediza",
        int? ancho = 1500,
        int? alto = 1200,
        int cantidad = 2,
        string? linea = "Línea 2",
        string? acabado = "Natural",
        string? vidrio = "claro_6mm",
        string? notas = null) =>
        new(id, tipo, ancho, alto, cantidad, linea, acabado, vidrio, notas);

    private async Task<(string Id, string PartidaId)> CrearBorradorIncompleto()
    {
        var copiloto = new CopilotoFalso
        {
            Respuesta = Result.Exito<IReadOnlyList<EspecificacionPartida>>([Especificaciones.Corrediza(altoMm: null)])
        };
        var generar = new GenerarBorradorHandler(
            copiloto, new CatalogoFalso(), _repositorio, _generador, _reloj, _usuario, new ParametrosFijos());
        var resultado = await generar.Handle(new GenerarBorradorCommand("ventana", null), TestContext.Current.CancellationToken);
        return (resultado.Valor.Id, resultado.Valor.Partidas[0].Id);
    }

    private ActualizarPartidasHandler Crear(UsuarioFijo? usuario = null) => new(
        new CatalogoFalso(), _repositorio, _generador, _reloj, usuario ?? _usuario, new ParametrosFijos());

    [Fact]
    public async Task CA_001_07_CorregirAlto_PartidaCompletaYTotalesRecalculados()
    {
        var (id, partidaId) = await CrearBorradorIncompleto();
        _reloj.Ahora = _reloj.Ahora.AddMinutes(5);

        var resultado = await Crear().Handle(
            new ActualizarPartidasCommand(id, [Entrada(id: partidaId, notas: "  con mosquitero ")]),
            TestContext.Current.CancellationToken);

        Assert.True(resultado.EsExitoso);
        var partida = Assert.Single(resultado.Valor.Partidas);
        Assert.Equal(partidaId, partida.Id);
        Assert.Equal("completa", partida.Estado);
        Assert.Equal("linea_2", partida.LineaAluminio);
        Assert.Equal("natural", partida.Acabado);
        Assert.Equal("con mosquitero", partida.Notas);
        Assert.Equal(7781.28m, resultado.Valor.Totales.Total);
        Assert.Equal(_reloj.Ahora, resultado.Valor.ActualizadaEn);
        Assert.Equal(1, _repositorio.Actualizaciones);
    }

    [Fact]
    public async Task PartidaSinId_RecibeIdNuevo()
    {
        var (id, partidaId) = await CrearBorradorIncompleto();

        var resultado = await Crear().Handle(
            new ActualizarPartidasCommand(id, [Entrada(id: " "), Entrada(ancho: null, linea: " ", vidrio: null, notas: " ")]),
            TestContext.Current.CancellationToken);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(2, resultado.Valor.Partidas.Count);
        Assert.DoesNotContain(resultado.Valor.Partidas, p => p.Id == partidaId);
        Assert.Equal("incompleta", resultado.Valor.Partidas[1].Estado);
        Assert.Null(resultado.Valor.Partidas[1].LineaAluminio);
        Assert.Null(resultado.Valor.Partidas[1].Notas);
    }

    public static TheoryData<PartidaEntradaDto?> PartidasInvalidas() =>
    [
        (PartidaEntradaDto?)null,
        Entrada(tipo: "domo"),
        Entrada(tipo: null),
        Entrada(cantidad: 0),
        Entrada(ancho: 0),
        Entrada(alto: 20001),
        Entrada(notas: new string('n', 501)),
        Entrada(linea: new string('l', 81)),
        Entrada(acabado: new string('a', 81)),
        Entrada(vidrio: new string('v', 81)),
        Entrada(id: new string('i', 81))
    ];

    [Theory]
    [MemberData(nameof(PartidasInvalidas))]
    public async Task PartidaInvalida_PartidasInvalidasSinGuardar(PartidaEntradaDto? entrada)
    {
        var (id, _) = await CrearBorradorIncompleto();

        var resultado = await Crear().Handle(new ActualizarPartidasCommand(id, [entrada!]), TestContext.Current.CancellationToken);

        Assert.Equal("PARTIDAS_INVALIDAS", resultado.Error!.Codigo);
        Assert.Equal(0, _repositorio.Actualizaciones);
    }

    [Fact]
    public async Task LimitesDeTexto_SonValidos()
    {
        var (id, _) = await CrearBorradorIncompleto();

        var resultado = await Crear().Handle(
            new ActualizarPartidasCommand(id, [Entrada(notas: new string('n', 500), linea: new string('l', 80), ancho: 20000, alto: 1, cantidad: 1)]),
            TestContext.Current.CancellationToken);

        Assert.True(resultado.EsExitoso);
    }

    [Fact]
    public async Task IdsRepetidos_PartidasInvalidas()
    {
        var (id, _) = await CrearBorradorIncompleto();

        var resultado = await Crear().Handle(
            new ActualizarPartidasCommand(id, [Entrada(id: "P1"), Entrada(id: " P1 ")]),
            TestContext.Current.CancellationToken);

        Assert.Equal("PARTIDAS_INVALIDAS", resultado.Error!.Codigo);
    }

    [Fact]
    public async Task SinPartidasODemasiadas_PartidasInvalidas()
    {
        var (id, _) = await CrearBorradorIncompleto();
        var handler = Crear();

        var nulas = await handler.Handle(new ActualizarPartidasCommand(id, null), TestContext.Current.CancellationToken);
        var vacias = await handler.Handle(new ActualizarPartidasCommand(id, []), TestContext.Current.CancellationToken);
        var demasiadas = await handler.Handle(
            new ActualizarPartidasCommand(id, [.. Enumerable.Range(0, 51).Select(_ => Entrada())]),
            TestContext.Current.CancellationToken);
        var cincuenta = await handler.Handle(
            new ActualizarPartidasCommand(id, [.. Enumerable.Range(0, 50).Select(_ => Entrada())]),
            TestContext.Current.CancellationToken);

        Assert.Equal("PARTIDAS_INVALIDAS", nulas.Error!.Codigo);
        Assert.Equal("PARTIDAS_INVALIDAS", vacias.Error!.Codigo);
        Assert.Equal("PARTIDAS_INVALIDAS", demasiadas.Error!.Codigo);
        Assert.True(cincuenta.EsExitoso);
    }

    [Fact]
    public async Task CA_001_15_OtroUsuario_NoEncontrada()
    {
        var (id, _) = await CrearBorradorIncompleto();

        var resultado = await Crear(new UsuarioFijo("usuario-b"))
            .Handle(new ActualizarPartidasCommand(id, [Entrada()]), TestContext.Current.CancellationToken);

        Assert.Equal("COTIZACION_NO_ENCONTRADA", resultado.Error!.Codigo);
        Assert.Equal(0, _repositorio.Actualizaciones);
    }

    [Fact]
    public async Task RepositorioDevuelveCotizacionAjena_NoEncontrada()
    {
        var (id, _) = await CrearBorradorIncompleto();
        _repositorio.Datos[("usuario-b", id)] = _repositorio.Datos[("usuario-a", id)];

        var resultado = await Crear(new UsuarioFijo("usuario-b"))
            .Handle(new ActualizarPartidasCommand(id, [Entrada()]), TestContext.Current.CancellationToken);

        Assert.Equal("COTIZACION_NO_ENCONTRADA", resultado.Error!.Codigo);
    }

    [Fact]
    public async Task IdInvalido_NoEncontrada()
    {
        var resultado = await Crear().Handle(
            new ActualizarPartidasCommand("x", [Entrada()]),
            TestContext.Current.CancellationToken);

        Assert.Equal("COTIZACION_NO_ENCONTRADA", resultado.Error!.Codigo);
    }

    [Fact]
    public async Task CotizacionNoEditable_Conflicto()
    {
        var (id, _) = await CrearBorradorIncompleto();
        var original = _repositorio.Datos[("usuario-a", id)];
        _repositorio.Datos[("usuario-a", id)] = Cotizacion.Rehidratar(
            original.Id, original.PropietarioId, (EstadoCotizacion)1, null, original.Descripcion,
            original.Partidas, original.Totales, original.CreadaEn, null);

        var resultado = await Crear().Handle(new ActualizarPartidasCommand(id, [Entrada()]), TestContext.Current.CancellationToken);

        Assert.Equal("COTIZACION_NO_EDITABLE", resultado.Error!.Codigo);
        Assert.Equal(TipoError.Conflicto, resultado.Error.Tipo);
        Assert.Equal(0, _repositorio.Actualizaciones);
    }

    [Fact]
    public async Task ComandoNulo_Lanza()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => Crear().Handle(null!, TestContext.Current.CancellationToken));
    }
}
