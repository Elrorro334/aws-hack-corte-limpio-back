using System.Security.Cryptography;
using System.Text;
using CorteLimpio.Application.Cotizaciones.CambiarArchivo;
using CorteLimpio.Application.Tests.Dobles;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Cotizaciones;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CorteLimpio.Application.Tests.Cotizaciones;

public sealed class CambiarArchivoHandlerTests
{
    private const string IdValido = "01JF0000000000000000000001";
    private const string UsuarioA = "sub-usuario-a-correo@ejemplo.com";
    private const string ClienteSensible = "Constructora Privada Norte S.A.";
    private const string DescripcionSensible = "Ventana en Av. Reforma 123 con vidrio templado 6mm";

    private readonly CotizacionesEnMemoria _repositorio = new();
    private readonly UsuarioFijo _usuario = new(UsuarioA);
    private readonly RelojFijo _reloj = new();
    private readonly LoggerMemoria<CambiarArchivoHandler> _logger = new();

    private CambiarArchivoHandler CrearHandler() => new(_repositorio, new CompartidosEnMemoria(_repositorio.Datos), _usuario, _reloj, _logger);

    private Cotizacion GuardarCotizacion(string propietarioId = UsuarioA, bool archivada = false)
    {
        var catalogo = CatalogoPrueba.Crear();
        var partida = CalculadoraCotizacion.CalcularPartida("p-1", Especificaciones.Corrediza(), catalogo);
        var totales = CalculadoraCotizacion.CalcularTotales([partida], 0.16m);
        var cotizacion = Cotizacion.CrearBorrador(
            IdValido,
            propietarioId,
            ClienteSensible,
            DescripcionSensible,
            [partida],
            totales,
            _reloj.Ahora);

        if (archivada)
        {
            cotizacion.Archivar(_reloj.Ahora.AddMinutes(10));
        }

        _repositorio.Datos[(propietarioId, IdValido)] = cotizacion;
        return cotizacion;
    }

    [Fact]
    public async Task ArchivarFijaFechaConRelojPersisteYRegistraAuditoriaSinDatosPersonales()
    {
        GuardarCotizacion();
        var momento = new DateTimeOffset(2026, 12, 13, 18, 30, 0, TimeSpan.Zero);
        _reloj.Ahora = momento;

        var resultado = await CrearHandler().Handle(
            new CambiarArchivoCommand(IdValido, Archivada: true, SolicitudId: "req-123"),
            TestContext.Current.CancellationToken);

        Assert.True(resultado.EsExitoso);
        Assert.True(resultado.Valor.Archivada);
        Assert.Equal(momento, resultado.Valor.ArchivadaEn);
        Assert.Equal(momento, resultado.Valor.ActualizadaEn);
        Assert.Equal(1, _repositorio.CambiosArchivo);

        var log = Assert.Single(_logger.Mensajes);
        var hashEsperado = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(UsuarioA)));
        Assert.Contains(hashEsperado, log, StringComparison.Ordinal);
        Assert.Contains(IdValido, log, StringComparison.Ordinal);
        Assert.Contains("archivar", log, StringComparison.Ordinal);
        Assert.Contains("req-123", log, StringComparison.Ordinal);
        Assert.DoesNotContain(UsuarioA, log, StringComparison.Ordinal);
        Assert.DoesNotContain(ClienteSensible, log, StringComparison.Ordinal);
        Assert.DoesNotContain(DescripcionSensible, log, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RestaurarLimpiaArchivadaEnYRegistraAuditoriaSinDatosPersonales()
    {
        GuardarCotizacion(archivada: true);
        var momento = new DateTimeOffset(2026, 12, 13, 19, 0, 0, TimeSpan.Zero);
        _reloj.Ahora = momento;

        var resultado = await CrearHandler().Handle(
            new CambiarArchivoCommand(IdValido, Archivada: false, SolicitudId: "req-456"),
            TestContext.Current.CancellationToken);

        Assert.True(resultado.EsExitoso);
        Assert.False(resultado.Valor.Archivada);
        Assert.Null(resultado.Valor.ArchivadaEn);
        Assert.Equal(momento, resultado.Valor.ActualizadaEn);
        Assert.Equal(1, _repositorio.CambiosArchivo);

        var log = Assert.Single(_logger.Mensajes);
        Assert.Contains("restaurar", log, StringComparison.Ordinal);
        Assert.Contains("req-456", log, StringComparison.Ordinal);
        Assert.DoesNotContain(UsuarioA, log, StringComparison.Ordinal);
        Assert.DoesNotContain(ClienteSensible, log, StringComparison.Ordinal);
        Assert.DoesNotContain(DescripcionSensible, log, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ArchivarYaArchivadaEsIdempotenteYNoEscribeNiCambiaFechas()
    {
        var original = GuardarCotizacion(archivada: true);
        var fechaOriginal = original.ArchivadaEn;
        var actualizadaOriginal = original.ActualizadaEn;
        _reloj.Ahora = new DateTimeOffset(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);

        var resultado = await CrearHandler().Handle(
            new CambiarArchivoCommand(IdValido, Archivada: true, SolicitudId: "req-789"),
            TestContext.Current.CancellationToken);

        Assert.True(resultado.EsExitoso);
        Assert.True(resultado.Valor.Archivada);
        Assert.Equal(fechaOriginal, resultado.Valor.ArchivadaEn);
        Assert.Equal(actualizadaOriginal, resultado.Valor.ActualizadaEn);
        Assert.Equal(0, _repositorio.CambiosArchivo);
    }

    [Fact]
    public async Task RestaurarActivaEsIdempotenteYNoEscribe()
    {
        GuardarCotizacion(archivada: false);

        var resultado = await CrearHandler().Handle(
            new CambiarArchivoCommand(IdValido, Archivada: false, SolicitudId: "req-790"),
            TestContext.Current.CancellationToken);

        Assert.True(resultado.EsExitoso);
        Assert.False(resultado.Valor.Archivada);
        Assert.Null(resultado.Valor.ArchivadaEn);
        Assert.Null(resultado.Valor.ActualizadaEn);
        Assert.Equal(0, _repositorio.CambiosArchivo);
    }

    [Fact]
    public async Task CotizacionDeOtroUsuarioRespondeNoEncontradaSinModificar()
    {
        GuardarCotizacion(propietarioId: "usuario-b", archivada: false);

        var resultado = await CrearHandler().Handle(
            new CambiarArchivoCommand(IdValido, Archivada: true, SolicitudId: "req-999"),
            TestContext.Current.CancellationToken);

        Assert.True(resultado.EsFallido);
        Assert.Equal("COTIZACION_NO_ENCONTRADA", resultado.Error!.Codigo);
        Assert.Equal(TipoError.NoEncontrado, resultado.Error.Tipo);
        Assert.Equal(0, _repositorio.CambiosArchivo);
        Assert.False(_repositorio.Datos[("usuario-b", IdValido)].EstaArchivada);
    }

    [Fact]
    public async Task IdInvalidoRespondeNoEncontradaSinConsultarRepositorio()
    {
        var resultado = await CrearHandler().Handle(
            new CambiarArchivoCommand("no-es-ulid", Archivada: true),
            TestContext.Current.CancellationToken);

        Assert.True(resultado.EsFallido);
        Assert.Equal("COTIZACION_NO_ENCONTRADA", resultado.Error!.Codigo);
        Assert.Equal(0, _repositorio.Consultas);
    }

    [Fact]
    public async Task SiLaCondicionFallaYLaCotizacionSigueRespondeConflictoSinAuditar()
    {
        GuardarCotizacion();
        _repositorio.GuardarArchivoDevuelve = false;

        var resultado = await CrearHandler().Handle(
            new CambiarArchivoCommand(IdValido, Archivada: true, SolicitudId: "req-cond"),
            TestContext.Current.CancellationToken);

        Assert.True(resultado.EsFallido);
        Assert.Equal("COTIZACION_EN_CONFLICTO", resultado.Error!.Codigo);
        Assert.Equal(2, _repositorio.Consultas);
        Assert.Empty(_logger.Mensajes);
    }

    [Fact]
    public async Task SiLaCotizacionDesaparecioAlGuardarRespondeNoEncontradaSinAuditar()
    {
        GuardarCotizacion();
        _repositorio.GuardarArchivoDevuelve = false;
        _repositorio.BorrarAlFallarArchivo = true;

        var resultado = await CrearHandler().Handle(
            new CambiarArchivoCommand(IdValido, Archivada: true, SolicitudId: "req-cond"),
            TestContext.Current.CancellationToken);

        Assert.True(resultado.EsFallido);
        Assert.Equal("COTIZACION_NO_ENCONTRADA", resultado.Error!.Codigo);
        Assert.Empty(_logger.Mensajes);
    }

    [Fact]
    public async Task ArchivarSinSolicitudIdRegistraValorPorDefectoYComandoNuloLanza()
    {
        GuardarCotizacion();

        var resultado = await CrearHandler().Handle(
            new CambiarArchivoCommand(IdValido, Archivada: true, SolicitudId: null),
            TestContext.Current.CancellationToken);

        Assert.True(resultado.EsExitoso);
        var log = Assert.Single(_logger.Mensajes);
        Assert.Contains("sin-solicitud", log, StringComparison.Ordinal);
        await Assert.ThrowsAsync<ArgumentNullException>(() => CrearHandler().Handle(null!, TestContext.Current.CancellationToken));
    }

    private sealed class LoggerMemoria<T> : ILogger<T>
    {
        public List<string> Mensajes { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Mensajes.Add(formatter(state, exception));
        }
    }
}
