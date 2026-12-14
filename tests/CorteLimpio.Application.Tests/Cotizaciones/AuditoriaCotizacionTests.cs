using CorteLimpio.Application.Cotizaciones.ActualizarPartidas;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Application.Cotizaciones.GenerarBorrador;
using CorteLimpio.Application.Tests.Dobles;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Cotizaciones;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CorteLimpio.Application.Tests.Cotizaciones;

public sealed class AuditoriaCotizacionTests
{
    private const string Usuario = "sub-usuario-a-correo@ejemplo.com";
    private const string Cliente = "Constructora Privada Norte S.A.";
    private const string Descripcion = "Ventana en Av. Reforma 123 con vidrio templado";

    private readonly CotizacionesEnMemoria _repositorio = new();
    private readonly GeneradorSecuencial _generador = new();
    private readonly RelojFijo _reloj = new();
    private readonly UsuarioFijo _usuario = new(Usuario);
    private readonly LoggerMemoria<GenerarBorradorHandler> _logCrear = new();
    private readonly LoggerMemoria<ActualizarPartidasHandler> _logEditar = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private GenerarBorradorHandler Generar(ILogger<GenerarBorradorHandler>? logger) => Fabrica.Borrador(
        new CopilotoFalso { Respuesta = Result.Exito<IReadOnlyList<EspecificacionPartida>>([Especificaciones.Corrediza()]) },
        new CatalogoFalso(), _repositorio, _generador, _reloj, _usuario, new ParametrosFijos(), logger);

    private ActualizarPartidasHandler Editar(ILogger<ActualizarPartidasHandler>? logger) => new(
        new CatalogoFalso(), _repositorio, _generador, _reloj, _usuario, new ParametrosFijos(), logger);

    [Fact]
    public async Task NFR_T_13_CrearYEditarRegistranEventoSinDatosPersonales()
    {
        var creada = await Generar(_logCrear).Handle(new GenerarBorradorCommand(Descripcion, Cliente, null, "req-crear"), Ct);
        var editada = await Editar(_logEditar).Handle(
            new ActualizarPartidasCommand(
                creada.Valor.Id,
                [new PartidaEntradaDto(null, "ventana_fija", 900, 900, 1, "linea_2", "natural", "claro_6mm", "nota privada"),
                 new PartidaEntradaDto(null, "ventana_fija", 800, 800, 1, "linea_2", "natural", "claro_6mm", null)],
                "req-editar"),
            Ct);

        Assert.True(editada.EsExitoso);
        var crear = Assert.Single(_logCrear.Mensajes);
        var editar = Assert.Single(_logEditar.Mensajes);
        Assert.StartsWith($"Auditoría cotización: accion=crear cotizacionId={creada.Valor.Id} ", crear, StringComparison.Ordinal);
        Assert.Matches("usuarioHash=[0-9a-f]{64} partidas=1 solicitudId=req-crear$", crear);
        Assert.Matches($"^Auditoría cotización: accion=editar cotizacionId={creada.Valor.Id} usuarioHash=[0-9a-f]{{64}} partidas=2 solicitudId=req-editar$", editar);
        foreach (var mensaje in new[] { crear, editar })
        {
            Assert.DoesNotContain(Usuario, mensaje, StringComparison.Ordinal);
            Assert.DoesNotContain("Constructora", mensaje, StringComparison.Ordinal);
            Assert.DoesNotContain("Reforma", mensaje, StringComparison.Ordinal);
            Assert.DoesNotContain("nota privada", mensaje, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task SinSolicitudUsaMarcadorYSinLoggerNoFalla()
    {
        await Generar(_logCrear).Handle(new GenerarBorradorCommand(Descripcion, null), Ct);
        var sinLogger = await Generar(null).Handle(new GenerarBorradorCommand(Descripcion, null), Ct);
        var edicion = await Editar(null).Handle(
            new ActualizarPartidasCommand(sinLogger.Valor.Id, [new PartidaEntradaDto(null, "ventana_fija", 900, 900, 1, "linea_2", "natural", "claro_6mm", null)]),
            Ct);

        Assert.EndsWith("solicitudId=sin-solicitud", Assert.Single(_logCrear.Mensajes), StringComparison.Ordinal);
        Assert.True(sinLogger.EsExitoso);
        Assert.True(edicion.EsExitoso);
    }

    [Fact]
    public async Task EdicionRechazadaOLoggerApagadoNoRegistran()
    {
        var rechazada = await Editar(_logEditar).Handle(
            new ActualizarPartidasCommand("01JF0000000000000000000099", [new PartidaEntradaDto(null, "ventana_fija", 900, 900, 1, null, null, null, null)]),
            Ct);
        _logCrear.Habilitado = false;
        await Generar(_logCrear).Handle(new GenerarBorradorCommand(Descripcion, null, null, "req"), Ct);

        Assert.True(rechazada.EsFallido);
        Assert.Empty(_logEditar.Mensajes);
        Assert.Empty(_logCrear.Mensajes);
        Assert.Throws<ArgumentNullException>(() => AuditoriaCotizacion.Registrar(null!, "crear", "id", "u", 1, null));
    }

    [Fact]
    public void HashDelUsuarioEsSha256EnMinusculas()
    {
        var logger = new LoggerMemoria<AuditoriaCotizacionTests>();

        AuditoriaCotizacion.Registrar(logger, AuditoriaCotizacion.AccionEditar, "id-1", "abc", 3, " ");

        Assert.Equal(
            "Auditoría cotización: accion=editar cotizacionId=id-1 usuarioHash=ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad partidas=3 solicitudId=sin-solicitud",
            Assert.Single(logger.Mensajes));
    }

    private sealed class LoggerMemoria<T> : ILogger<T>
    {
        public List<string> Mensajes { get; } = [];

        public bool Habilitado { get; set; } = true;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => Habilitado;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Mensajes.Add(formatter(state, exception));
    }
}
