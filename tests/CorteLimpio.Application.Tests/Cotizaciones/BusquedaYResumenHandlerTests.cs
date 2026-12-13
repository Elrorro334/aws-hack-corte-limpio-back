using System.Buffers.Text;
using System.Text;
using CorteLimpio.Application.Cotizaciones.BuscarCotizaciones;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Application.Cotizaciones.ObtenerResumen;
using CorteLimpio.Application.Tests.Dobles;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Cotizaciones;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CorteLimpio.Application.Tests.Cotizaciones;

public sealed class BusquedaYResumenHandlerTests
{
    private const string UsuarioA = "sub-usuario-a";
    private const string UsuarioB = "sub-usuario-b";
    private static readonly TimeZoneInfo Cdmx = ZonaHoraria.CiudadMexico;

    private readonly CotizacionesEnMemoria _repositorio = new();
    private readonly RelojFijo _reloj = new() { Ahora = new DateTimeOffset(2026, 12, 13, 18, 0, 0, TimeSpan.Zero) };
    private readonly LoggerMemoria<BuscarCotizacionesHandler> _logger = new();
    private LimitesRecorrido _limites = LimitesRecorrido.PorDefecto;

    private BuscarCotizacionesHandler Busqueda(string usuario = UsuarioA) =>
        new(_repositorio, new UsuarioFijo(usuario), _reloj, _limites, _logger);

    private ObtenerResumenHandler Resumen(string usuario = UsuarioA) =>
        new(_repositorio, new UsuarioFijo(usuario), _reloj, _limites);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task CA_005_01_BuscaPorClienteYDescripcionSinAcentos()
    {
        Guardar(Dia(5), 1, cliente: "Sra. Martínez");
        Guardar(Dia(5), 2, cliente: "Juan Pérez");
        Guardar(Dia(5), 3, descripcion: "Cancel de baño templado");

        Assert.Equal([Id(Dia(5), 1)], await Ids(new BuscarCotizacionesQuery(Q: "martinez")));
        Assert.Equal([Id(Dia(5), 2)], await Ids(new BuscarCotizacionesQuery(Q: "PÉREZ")));
        Assert.Equal([Id(Dia(5), 3)], await Ids(new BuscarCotizacionesQuery(Q: "cancel de bano")));
    }

    [Fact]
    public async Task CA_005_02_FiltraPorEstado()
    {
        for (var i = 1; i <= 5; i++)
        {
            Guardar(Dia(5), i, pendientes: i > 2);
        }

        Assert.Equal(2, (await Ids(new BuscarCotizacionesQuery(Estado: "completas"))).Count);
        Assert.Equal(3, (await Ids(new BuscarCotizacionesQuery(Estado: "por_completar"))).Count);
        Assert.Equal(5, (await Ids(new BuscarCotizacionesQuery(Estado: "todas"))).Count);
    }

    [Fact]
    public async Task CA_005_03_DesdeIncluyeSoloDesdeLaMedianocheDeCiudadDeMexico()
    {
        var finNoviembre = RangoUlid.MaximoDelDia(new DateOnly(2026, 11, 30), Cdmx)[..10] + "0000000000000001";
        var inicioDiciembre = RangoUlid.MinimoDelDia(new DateOnly(2026, 12, 1), Cdmx)[..10] + "0000000000000001";
        Guardar(finNoviembre);
        Guardar(inicioDiciembre);

        Assert.Equal([inicioDiciembre], await Ids(new BuscarCotizacionesQuery(Desde: "2026-12-01")));
        Assert.Equal([finNoviembre], await Ids(new BuscarCotizacionesQuery(Hasta: "2026-11-30")));
        Assert.NotNull(_repositorio.UltimoRangoLeido);
    }

    [Fact]
    public async Task CA_005_04_CombinaTodosLosFiltros()
    {
        Guardar(Dia(3), 1, cliente: "Martínez", pendientes: true, archivada: true);
        Guardar(Dia(3), 2, cliente: "Martínez", pendientes: true);
        Guardar(Dia(3), 3, cliente: "Martínez", archivada: true);
        Guardar(Dia(10), 4, cliente: "Martínez", pendientes: true, archivada: true);
        Guardar(Dia(3), 5, cliente: "López", pendientes: true, archivada: true);

        var ids = await Ids(new BuscarCotizacionesQuery(
            Q: "martinez", Estado: "por_completar", Desde: "2026-12-01", Hasta: "2026-12-05", Archivadas: true));

        Assert.Equal([Id(Dia(3), 1)], ids);
    }

    [Fact]
    public async Task CA_005_05_CursorConOtrosFiltrosResponde400YSinFiltrosPagina()
    {
        for (var i = 1; i <= 5; i++)
        {
            Guardar(Dia(5), i, cliente: "Martínez");
        }

        var primera = (await Busqueda().Handle(new BuscarCotizacionesQuery(Q: "martinez", Limite: 2), Ct)).Valor;
        Assert.Equal([Id(Dia(5), 5), Id(Dia(5), 4)], primera.Cotizaciones.Select(c => c.Id));
        Assert.True(primera.RevisionCompleta);
        Assert.NotNull(primera.SiguienteCursor);

        var segunda = (await Busqueda().Handle(
            new BuscarCotizacionesQuery(Q: "MARTÍNEZ", Limite: 2, Cursor: primera.SiguienteCursor), Ct)).Valor;
        Assert.Equal([Id(Dia(5), 3), Id(Dia(5), 2)], segunda.Cotizaciones.Select(c => c.Id));

        var tercera = (await Busqueda().Handle(
            new BuscarCotizacionesQuery(Q: "martinez", Limite: 2, Cursor: segunda.SiguienteCursor), Ct)).Valor;
        Assert.Equal([Id(Dia(5), 1)], tercera.Cotizaciones.Select(c => c.Id));
        Assert.Null(tercera.SiguienteCursor);
        Assert.True(tercera.RevisionCompleta);

        var lecturasAntes = _repositorio.Lecturas;
        var otro = await Busqueda().Handle(new BuscarCotizacionesQuery(Q: "perez", Limite: 2, Cursor: primera.SiguienteCursor), Ct);
        Assert.Equal("PARAMETROS_INVALIDOS", otro.Error!.Codigo);
        Assert.Equal(lecturasAntes, _repositorio.Lecturas);
    }

    [Fact]
    public async Task CA_005_06_TopeDeLecturasDevuelveRevisionIncompletaYElCursorTerminaLaRevision()
    {
        _limites = new LimitesRecorrido(10, 5, 5);
        Guardar(Dia(1), 1, cliente: "Poco Frecuente");
        for (var i = 2; i <= 60; i++)
        {
            Guardar(Dia(1), i, cliente: "Otro");
        }

        var primera = (await Busqueda().Handle(new BuscarCotizacionesQuery(Q: "frecuente"), Ct)).Valor;
        Assert.Empty(primera.Cotizaciones);
        Assert.False(primera.RevisionCompleta);
        Assert.NotNull(primera.SiguienteCursor);
        Assert.Equal(10, _repositorio.Lecturas);
        Assert.All(_repositorio.TamanosLeidos, t => Assert.Equal(5, t));

        var segunda = (await Busqueda().Handle(new BuscarCotizacionesQuery(Q: "frecuente", Cursor: primera.SiguienteCursor), Ct)).Valor;
        Assert.Equal([Id(Dia(1), 1)], segunda.Cotizaciones.Select(c => c.Id));
        Assert.True(segunda.RevisionCompleta);
        Assert.Null(segunda.SiguienteCursor);
    }

    [Fact]
    public async Task PaginaExactaSinMasDatosNoDevuelveCursor()
    {
        _limites = new LimitesRecorrido(10, 2, 2);
        for (var i = 1; i <= 4; i++)
        {
            Guardar(Dia(1), i);
        }

        var resultado = (await Busqueda().Handle(new BuscarCotizacionesQuery(Limite: 4), Ct)).Valor;

        Assert.Equal(4, resultado.Cotizaciones.Count);
        Assert.Null(resultado.SiguienteCursor);
        Assert.True(resultado.RevisionCompleta);
    }

    [Fact]
    public async Task CA_005_07_NuncaDevuelveCotizacionesDeOtroUsuario()
    {
        Guardar(Dia(2), 1, cliente: "Martínez", propietario: UsuarioB);
        Guardar(Dia(2), 2, cliente: "Martínez");

        Assert.Equal([Id(Dia(2), 2)], await Ids(new BuscarCotizacionesQuery(Q: "martinez")));
        Assert.Equal(UsuarioA, _repositorio.UltimoPropietarioLeido);
    }

    [Theory]
    [InlineData("a", null, null, null, 20)]
    [InlineData("a234567890123456789012345678901234567890123456789012345678901234567890123456789012", null, null, null, 20)]
    [InlineData("ab\u0000", null, null, null, 20)]
    [InlineData("  ", null, null, null, 20)]
    [InlineData(null, "x", null, null, 20)]
    [InlineData(null, "Completas", null, null, 20)]
    [InlineData(null, null, "2026-12-10", "2026-12-01", 20)]
    [InlineData(null, null, "2025-11-01", "2026-12-05", 20)]
    [InlineData(null, null, null, "2026-12-14", 20)]
    [InlineData(null, null, "2026-12-14", null, 20)]
    [InlineData(null, null, "2026-13-01", null, 20)]
    [InlineData(null, null, "01/12/2026", null, 20)]
    [InlineData(null, null, null, "2026-2-1", 20)]
    [InlineData(null, null, null, null, 0)]
    [InlineData(null, null, null, null, 51)]
    public async Task CA_005_08_EntradasInvalidasResponden400SinLeer(string? q, string? estado, string? desde, string? hasta, int limite)
    {
        var resultado = await Busqueda().Handle(new BuscarCotizacionesQuery(q, estado, desde, hasta, false, limite), Ct);

        Assert.Equal("PARAMETROS_INVALIDOS", resultado.Error!.Codigo);
        Assert.Equal(0, _repositorio.Lecturas);
    }

    [Theory]
    [InlineData("2025-12-13", "2026-12-13")]
    [InlineData("2026-12-13", "2026-12-13")]
    [InlineData(null, "2026-12-13")]
    [InlineData("2026-12-13", null)]
    public async Task RangosEnElLimiteSonValidos(string? desde, string? hasta)
    {
        var resultado = await Busqueda().Handle(new BuscarCotizacionesQuery(Desde: desde, Hasta: hasta), Ct);

        Assert.True(resultado.EsExitoso);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(50)]
    public async Task LimitesExtremosSonValidos(int limite) =>
        Assert.True((await Busqueda().Handle(new BuscarCotizacionesQuery(Limite: limite), Ct)).EsExitoso);

    [Fact]
    public async Task TextoDeDosYOchentaCaracteresEsValido()
    {
        Assert.True((await Busqueda().Handle(new BuscarCotizacionesQuery(Q: "ab"), Ct)).EsExitoso);
        Assert.True((await Busqueda().Handle(new BuscarCotizacionesQuery(Q: new string('a', 80)), Ct)).EsExitoso);
    }

    [Theory]
    [InlineData("no-es-base64!")]
    [InlineData("e30")]
    public async Task CursorInvalidoResponde400(string cursor)
    {
        var resultado = await Busqueda().Handle(new BuscarCotizacionesQuery(Cursor: cursor), Ct);

        Assert.Equal("PARAMETROS_INVALIDOS", resultado.Error!.Codigo);
        Assert.Equal(0, _repositorio.Lecturas);
    }

    [Fact]
    public async Task CA_005_13_AuditoriaSoloConBanderasYConteos()
    {
        Guardar(Dia(4), 1, cliente: "Sra. Martínez", descripcion: "Ventana en Av. Reforma", total: 4321.99m);

        await Busqueda().Handle(
            new BuscarCotizacionesQuery(Q: "Martínez", Estado: "completas", Desde: "2026-12-01", SolicitudId: "req-9"), Ct);

        var log = Assert.Single(_logger.Mensajes);
        Assert.DoesNotContain("art", log, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Reforma", log, StringComparison.Ordinal);
        Assert.DoesNotContain("4321", log, StringComparison.Ordinal);
        Assert.DoesNotContain("2026-12-01", log, StringComparison.Ordinal);
        Assert.DoesNotContain(UsuarioA, log, StringComparison.Ordinal);
        Assert.Contains("conTexto=True", log, StringComparison.Ordinal);
        Assert.Contains("conEstado=True", log, StringComparison.Ordinal);
        Assert.Contains("conFechas=True", log, StringComparison.Ordinal);
        Assert.Contains("archivadas=False", log, StringComparison.Ordinal);
        Assert.Contains("conCursor=False", log, StringComparison.Ordinal);
        Assert.Contains("resultados=1", log, StringComparison.Ordinal);
        Assert.Contains("lecturas=1", log, StringComparison.Ordinal);
        Assert.Contains("solicitudId=req-9", log, StringComparison.Ordinal);
        Assert.Matches("usuarioHash=[0-9a-f]{64}", log);
    }

    [Fact]
    public async Task AuditoriaSinFiltrosYSinSolicitud()
    {
        await Busqueda().Handle(new BuscarCotizacionesQuery(Hasta: "2026-12-13", Archivadas: true), Ct);

        var log = Assert.Single(_logger.Mensajes);
        Assert.Contains("conTexto=False", log, StringComparison.Ordinal);
        Assert.Contains("conEstado=False", log, StringComparison.Ordinal);
        Assert.Contains("conFechas=True", log, StringComparison.Ordinal);
        Assert.Contains("archivadas=True", log, StringComparison.Ordinal);
        Assert.Contains("solicitudId=sin-solicitud", log, StringComparison.Ordinal);

        _logger.Habilitado = false;
        await Busqueda().Handle(new BuscarCotizacionesQuery(), Ct);
        Assert.Single(_logger.Mensajes);
        await Assert.ThrowsAsync<ArgumentNullException>(() => Busqueda().Handle(null!, Ct));
    }

    [Fact]
    public async Task AuditoriaMarcaCursorYSinFechas()
    {
        for (var i = 1; i <= 3; i++)
        {
            Guardar(Dia(2), i);
        }

        var primera = (await Busqueda().Handle(new BuscarCotizacionesQuery(Limite: 1), Ct)).Valor;
        await Busqueda().Handle(new BuscarCotizacionesQuery(Limite: 1, Cursor: primera.SiguienteCursor, SolicitudId: " "), Ct);

        Assert.Contains("conFechas=False", _logger.Mensajes[0], StringComparison.Ordinal);
        Assert.Contains("conCursor=True", _logger.Mensajes[1], StringComparison.Ordinal);
        Assert.Contains("solicitudId=sin-solicitud", _logger.Mensajes[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task CA_005_09_ResumenCuentaYSumaElMes()
    {
        decimal[] totalesMes = [10000.10m, 15000.20m, 9999.70m, 10000.00m];
        for (var i = 1; i <= 12; i++)
        {
            var delMes = i <= totalesMes.Length;
            Guardar(delMes ? Dia(2) : new DateOnly(2026, 11, 15), i, pendientes: i is 5 or 6 or 7, total: delMes ? totalesMes[i - 1] : 500m);
        }

        Guardar(Dia(3), 20, archivada: true, total: 999m);
        Guardar(Dia(3), 21, archivada: true, total: 999m);
        Guardar(Dia(3), 22, propietario: UsuarioB, total: 999m);

        var resumen = (await Resumen().Handle(new ObtenerResumenQuery(), Ct)).Valor;

        Assert.Equal(12, resumen.Activas);
        Assert.Equal(2, resumen.Archivadas);
        Assert.Equal(3, resumen.PorCompletar);
        Assert.Equal(new ResumenMensual("2026-12", 4, 45000.00m, Dinero.MonedaMxn), resumen.Mes);
        Assert.True(resumen.Completo);
        Assert.Equal(UsuarioA, _repositorio.UltimoPropietarioLeido);
        Assert.Null(_repositorio.UltimoRangoLeido);
    }

    [Fact]
    public async Task CA_005_11_ResumenQueExcedeElTopeNoEsCompleto()
    {
        _limites = new LimitesRecorrido(10, 2, 2);
        for (var i = 1; i <= 21; i++)
        {
            Guardar(Dia(1), i);
        }

        var resumen = (await Resumen().Handle(new ObtenerResumenQuery(), Ct)).Valor;

        Assert.False(resumen.Completo);
        Assert.Equal(20, resumen.Activas);
        Assert.Equal(10, _repositorio.Lecturas);
    }

    [Fact]
    public async Task ResumenQueLlenaExactamenteElTopeEsCompleto()
    {
        _limites = new LimitesRecorrido(10, 2, 2);
        for (var i = 1; i <= 19; i++)
        {
            Guardar(Dia(1), i);
        }

        var resumen = (await Resumen().Handle(new ObtenerResumenQuery(), Ct)).Valor;

        Assert.True(resumen.Completo);
        Assert.Equal(19, resumen.Activas);
    }

    [Fact]
    public async Task CA_005_12_UsuarioNuevoEnCeros()
    {
        var resumen = (await Resumen().Handle(new ObtenerResumenQuery(), Ct)).Valor;

        Assert.Equal(new ResumenCotizaciones(0, 0, 0, new ResumenMensual("2026-12", 0, 0m, Dinero.MonedaMxn), true), resumen);
        Assert.Empty((await Busqueda().Handle(new BuscarCotizacionesQuery(), Ct)).Valor.Cotizaciones);
        await Assert.ThrowsAsync<ArgumentNullException>(() => Resumen().Handle(null!, Ct));
    }

    [Fact]
    public void CursorBusqueda_IdaYVuelta()
    {
        var cursor = CursorBusqueda.Codificar(Id(Dia(1), 1), "0123456789abcdef");

        Assert.Equal(Id(Dia(1), 1), CursorBusqueda.Decodificar(cursor, "0123456789abcdef").Valor);
        Assert.True(CursorBusqueda.Decodificar(cursor, "fedcba9876543210").EsFallido);
        Assert.Matches("^[A-Za-z0-9_-]+$", cursor);
        Assert.True(cursor.Length <= CursorBusqueda.LongitudMaxima);
    }

    [Theory]
    [InlineData("{\"v\":2,\"id\":\"01M8R30HR00000000000000001\",\"f\":\"abc\"}")]
    [InlineData("{\"v\":1,\"id\":\"no-ulid\",\"f\":\"abc\"}")]
    [InlineData("{\"v\":1,\"id\":\"01M8R30HR00000000000000001\",\"f\":\"abc\",\"x\":1}")]
    [InlineData("{\"v\":1,\"id\":\"01M8R30HR00000000000000001\"}")]
    [InlineData("null")]
    [InlineData("[1]")]
    [InlineData("no es json")]
    public void CursorBusqueda_RechazaContenidoAlterado(string json)
    {
        var cursor = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(json));

        Assert.True(CursorBusqueda.Decodificar(cursor, "abc").EsFallido);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("a+b")]
    [InlineData("a")]
    public void CursorBusqueda_RechazaFormato(string? cursor) =>
        Assert.True(CursorBusqueda.Decodificar(cursor, "abc").EsFallido);

    [Fact]
    public void CursorBusqueda_RechazaLongitudMayorA160()
    {
        Assert.True(CursorBusqueda.Decodificar(new string('A', CursorBusqueda.LongitudMaxima + 1), "abc").EsFallido);
        Assert.Throws<ArgumentException>(() => CursorBusqueda.Codificar("no-ulid", "abc"));
        Assert.Throws<ArgumentException>(() => CursorBusqueda.Codificar(Id(Dia(1), 1), " "));
        Assert.Throws<ArgumentException>(() => CursorBusqueda.Decodificar("abc", " "));
    }

    [Fact]
    public void LimitesPorDefectoSonLosDeLaSpec() =>
        Assert.Equal(new LimitesRecorrido(10, 100, 500), LimitesRecorrido.PorDefecto);

    private async Task<List<string>> Ids(BuscarCotizacionesQuery query)
    {
        var resultado = await Busqueda().Handle(query, Ct);
        Assert.True(resultado.EsExitoso, resultado.Error?.Mensaje);
        return [.. resultado.Valor.Cotizaciones.Select(c => c.Id)];
    }

    private static DateOnly Dia(int dia) => new(2026, 12, dia);

    private static string Id(DateOnly dia, int n) => RangoUlid.MinimoDelDia(dia, Cdmx)[..10] + n.ToString("D16", System.Globalization.CultureInfo.InvariantCulture);

    private void Guardar(
        DateOnly dia,
        int n,
        string? cliente = null,
        string descripcion = "Ventana corrediza",
        bool pendientes = false,
        bool archivada = false,
        string propietario = UsuarioA,
        decimal total = 100m) =>
        Guardar(Id(dia, n), cliente, descripcion, pendientes, archivada, propietario, total,
            new DateTimeOffset(dia.ToDateTime(new TimeOnly(12, 0)), TimeSpan.FromHours(-6)));

    private void Guardar(
        string id,
        string? cliente = null,
        string descripcion = "Ventana corrediza",
        bool pendientes = false,
        bool archivada = false,
        string propietario = UsuarioA,
        decimal total = 100m,
        DateTimeOffset? creadaEn = null)
    {
        var catalogo = CatalogoPrueba.Crear();
        var partidas = new List<Domain.Cotizaciones.Partida> { CalculadoraCotizacion.CalcularPartida("p-1", Especificaciones.Corrediza(), catalogo) };
        if (pendientes)
        {
            partidas.Add(CalculadoraCotizacion.CalcularPartida("p-2", Especificaciones.Corrediza(altoMm: null), catalogo));
        }

        var creada = creadaEn ?? _reloj.Ahora;
        var totales = new Totales(Dinero.Mxn(total), 0m, Dinero.Cero, Dinero.Mxn(total));
        _repositorio.Datos[(propietario, id)] = Cotizacion.Rehidratar(
            id, propietario, EstadoCotizacion.Borrador, cliente, descripcion, partidas, totales, creada, null,
            archivada ? creada.AddHours(1) : null);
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
