using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Cotizaciones;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CorteLimpio.Api.IntegrationTests;

public sealed class BusquedaYResumenApiTests : IDisposable
{
    private const string Busquedas = "/v1/cotizaciones/busquedas";
    private const string RutaResumen = "/v1/cotizaciones/resumen";

    private readonly FabricaApi _fabrica = new();
    private readonly ProveedorLogsMemoria _logs = new();
    private readonly WebApplicationFactory<Program> _conLogs;

    public BusquedaYResumenApiTests() =>
        _conLogs = _fabrica.WithWebHostBuilder(b => b.ConfigureLogging(l => l.AddProvider(_logs)));

    public void Dispose()
    {
        _conLogs.Dispose();
        _fabrica.Dispose();
        _logs.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static DateOnly Hoy => ZonaHoraria.FechaLocal(DateTimeOffset.UtcNow, ZonaHoraria.CiudadMexico);

    private HttpClient Cliente(string? usuario = "usuario-a")
    {
        var cliente = _conLogs.CreateClient();
        if (usuario is not null)
        {
            cliente.DefaultRequestHeaders.Add(FabricaApi.EncabezadoUsuario, usuario);
        }

        return cliente;
    }

    private async Task<HttpResponseMessage> Buscar(string json, string? usuario = "usuario-a")
    {
        using var contenido = new StringContent(json, Encoding.UTF8, "application/json");
        return await Cliente(usuario).PostAsync(Busquedas, contenido, Ct);
    }

    private static async Task<JsonObject> Json(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<JsonObject>(Ct))!;

    private static string Id(DateOnly dia, int n) =>
        RangoUlid.MinimoDelDia(dia, ZonaHoraria.CiudadMexico)[..10] + n.ToString("D16", CultureInfo.InvariantCulture);

    private async Task Sembrar(
        string propietario,
        string id,
        DateOnly dia,
        string? cliente = null,
        string descripcion = "Ventana corrediza",
        bool pendiente = false,
        bool archivada = false,
        decimal total = 1000m)
    {
        var partida = new Partida
        {
            Id = "P1",
            Especificacion = new EspecificacionPartida(
                TipoPieza.VentanaCorrediza,
                Medida.EnMilimetros(1500).Valor,
                Medida.EnMilimetros(1200).Valor,
                1,
                "linea_2",
                "natural",
                pendiente ? "vidrio_sin_precio" : "claro_6mm",
                null,
                []),
            Estado = pendiente ? EstadoPartida.SinPrecio : EstadoPartida.Completa,
            Preguntas = [],
            MaterialesFaltantes = pendiente ? ["vidrio_sin_precio"] : [],
            AreaVidrioM2 = 1.8m,
            MetrosLinealesPerfil = 5.4m,
            Importe = pendiente ? null : Dinero.Mxn(total)
        };

        var creada = new DateTimeOffset(dia.ToDateTime(new TimeOnly(0, 0, 1)), TimeSpan.FromHours(-6));
        var totales = new Totales(Dinero.Mxn(total), 0m, Dinero.Cero, Dinero.Mxn(total));
        await _fabrica.Cotizaciones.AgregarAsync(
            Cotizacion.Rehidratar(
                id, propietario, EstadoCotizacion.Borrador, cliente, descripcion, [partida], totales, creada, null,
                archivada ? creada.AddMinutes(5) : null),
            Ct);
    }

    [Fact]
    public async Task CA_005_01_BuscaSinAcentosConLlavesDelContratoYCachePrivada()
    {
        await Sembrar("usuario-a", Id(Hoy, 1), Hoy, cliente: "Sra. Martínez");
        await Sembrar("usuario-a", Id(Hoy, 2), Hoy, cliente: "Juan Pérez");
        await Sembrar("usuario-b", Id(Hoy, 3), Hoy, cliente: "Martínez de B");

        using var respuesta = await Buscar("{\"q\":\"MARTINEZ\"}");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.True(respuesta.Headers.CacheControl is { Private: true, NoStore: true });
        var cuerpo = await Json(respuesta);
        Assert.Equal(["cotizaciones", "revisionCompleta"], cuerpo.Select(p => p.Key).Order(StringComparer.Ordinal));
        var lista = cuerpo["cotizaciones"]!.AsArray();
        var unica = Assert.Single(lista)!.AsObject();
        Assert.Equal(Id(Hoy, 1), (string?)unica["id"]);
        Assert.True((bool)cuerpo["revisionCompleta"]!);
        Assert.Equal(
            ["actualizadaEn", "archivada", "cliente", "creadaEn", "descripcionCorta", "estado", "id", "moneda", "numeroPartidas", "partidasPendientes", "total"],
            unica.Select(p => p.Key).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task CA_005_02_CA_005_04_FiltraPorEstadoFechasYArchivadas()
    {
        var ayer = Hoy.AddDays(-1);
        await Sembrar("usuario-a", Id(ayer, 1), ayer, pendiente: true, archivada: true, cliente: "Martínez");
        await Sembrar("usuario-a", Id(ayer, 2), ayer, pendiente: false, archivada: true, cliente: "Martínez");
        await Sembrar("usuario-a", Id(Hoy, 3), Hoy, pendiente: true, archivada: true, cliente: "Martínez");
        await Sembrar("usuario-a", Id(ayer, 4), ayer, pendiente: true, cliente: "Martínez");

        var fecha = ayer.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        using var respuesta = await Buscar(
            $"{{\"q\":\"martinez\",\"estado\":\"por_completar\",\"desde\":\"{fecha}\",\"hasta\":\"{fecha}\",\"archivadas\":true}}");

        var lista = (await Json(respuesta))["cotizaciones"]!.AsArray();
        Assert.Equal([Id(ayer, 1)], lista.Select(c => (string?)c!["id"]));

        using var completas = await Buscar("{\"estado\":\"completas\",\"archivadas\":true}");
        Assert.Equal([Id(ayer, 2)], (await Json(completas))["cotizaciones"]!.AsArray().Select(c => (string?)c!["id"]));
    }

    [Fact]
    public async Task CA_005_05_PaginaYRechazaCursorConOtrosFiltros()
    {
        for (var n = 1; n <= 3; n++)
        {
            await Sembrar("usuario-a", Id(Hoy, n), Hoy, cliente: "Martínez");
        }

        using var primera = await Buscar("{\"q\":\"martinez\",\"limite\":2}");
        var cursor = (string?)(await Json(primera))["siguienteCursor"];
        Assert.NotNull(cursor);

        using var segunda = await Buscar($"{{\"q\":\"martinez\",\"limite\":2,\"cursor\":\"{cursor}\"}}");
        var cuerpo = await Json(segunda);
        Assert.Equal([Id(Hoy, 1)], cuerpo["cotizaciones"]!.AsArray().Select(c => (string?)c!["id"]));
        Assert.False(cuerpo.ContainsKey("siguienteCursor"));

        using var otra = await Buscar($"{{\"q\":\"perez\",\"limite\":2,\"cursor\":\"{cursor}\"}}");
        Assert.Equal(HttpStatusCode.BadRequest, otra.StatusCode);
        Assert.Equal("PARAMETROS_INVALIDOS", (string?)(await Json(otra))["codigo"]);
    }

    public static TheoryData<string> CuerposInvalidos()
    {
        var manana = DateTimeOffset.UtcNow.AddDays(2).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return new TheoryData<string>
        {
            "{\"q\":\"a\"}",
            "{\"q\":\"" + new string('a', 81) + "\"}",
            "{\"q\":\"ab\\u0000\"}",
            "{\"desde\":\"2026-12-10\",\"hasta\":\"2026-12-01\"}",
            "{\"desde\":\"2025-01-01\",\"hasta\":\"2026-02-04\"}",
            "{\"hasta\":\"" + manana + "\"}",
            "{\"estado\":\"x\"}",
            "{\"campo\":1}",
            "{\"limite\":\"20\"}",
            "{\"archivadas\":\"si\"}",
            "{\"limite\":0}",
            "[]",
            "no es json",
            "{\"cursor\":\"" + new string('A', 161) + "\"}"
        };
    }

    [Theory]
    [MemberData(nameof(CuerposInvalidos))]
    public async Task CA_005_08_CuerposInvalidosResponden400SinConsultarElRepositorio(string json)
    {
        _fabrica.Cotizaciones.ReiniciarContador();

        using var respuesta = await Buscar(json);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal("PARAMETROS_INVALIDOS", (string?)(await Json(respuesta))["codigo"]);
        Assert.Equal(0, _fabrica.Cotizaciones.Llamadas);
    }

    [Fact]
    public async Task CA_005_08_CuerpoMayorADosKbResponde400()
    {
        _fabrica.Cotizaciones.ReiniciarContador();
        var json = "{\"q\":\"ab\"" + new string(' ', 2048) + "}";

        using var respuesta = await Buscar(json);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal("PARAMETROS_INVALIDOS", (string?)(await Json(respuesta))["codigo"]);
        Assert.Equal(0, _fabrica.Cotizaciones.Llamadas);
    }

    [Fact]
    public async Task BusquedaNoAceptaParametrosEnLaUrl()
    {
        using var contenido = new StringContent("{}", Encoding.UTF8, "application/json");
        using var respuesta = await Cliente().PostAsync(Busquedas + "?q=martinez", contenido, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task CA_005_09_ResumenConLlavesDelContrato()
    {
        decimal[] totales = [10000.10m, 15000.20m, 9999.70m, 10000.00m];
        for (var n = 0; n < totales.Length; n++)
        {
            await Sembrar("usuario-a", Id(Hoy, n + 1), Hoy, total: totales[n], pendiente: n == 0);
        }

        await Sembrar("usuario-a", Id(Hoy, 9), Hoy, archivada: true, total: 300m);
        await Sembrar("usuario-b", Id(Hoy, 10), Hoy, total: 999m);

        using var respuesta = await Cliente().GetAsync(RutaResumen, Ct);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.True(respuesta.Headers.CacheControl is { Private: true, NoStore: true });
        var cuerpo = await Json(respuesta);
        Assert.Equal(["activas", "archivadas", "completo", "mes", "porCompletar"], cuerpo.Select(p => p.Key).Order(StringComparer.Ordinal));
        Assert.Equal(4, (int)cuerpo["activas"]!);
        Assert.Equal(1, (int)cuerpo["archivadas"]!);
        Assert.Equal(1, (int)cuerpo["porCompletar"]!);
        Assert.True((bool)cuerpo["completo"]!);
        var mes = cuerpo["mes"]!.AsObject();
        Assert.Equal(["cotizaciones", "moneda", "periodo", "totalCotizado"], mes.Select(p => p.Key).Order(StringComparer.Ordinal));
        Assert.Equal(Hoy.ToString("yyyy-MM", CultureInfo.InvariantCulture), (string?)mes["periodo"]);
        Assert.Equal(4, (int)mes["cotizaciones"]!);
        Assert.Equal(45000.00m, (decimal)mes["totalCotizado"]!);
        Assert.Equal("MXN", (string?)mes["moneda"]);
    }

    [Fact]
    public async Task CA_005_12_CA_005_14_ResumenNoSeResuelveComoIdYUsuarioNuevoEnCeros()
    {
        using var respuesta = await Cliente("usuario-nuevo").GetAsync(RutaResumen, Ct);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var cuerpo = await Json(respuesta);
        Assert.False(cuerpo.ContainsKey("id"));
        Assert.Equal(0, (int)cuerpo["activas"]!);
        Assert.Equal(0m, (decimal)cuerpo["mes"]!["totalCotizado"]!);
        Assert.True((bool)cuerpo["completo"]!);
    }

    [Fact]
    public async Task ResumenRechazaParametrosDeConsulta()
    {
        using var respuesta = await Cliente().GetAsync(RutaResumen + "?archivadas=true", Ct);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("GET", RutaResumen)]
    [InlineData("POST", Busquedas)]
    public async Task CA_005_14_SinTokenResponde401(string metodo, string ruta)
    {
        using var solicitud = new HttpRequestMessage(new HttpMethod(metodo), ruta);
        if (metodo == "POST")
        {
            solicitud.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        }

        using var respuesta = await Cliente(usuario: null).SendAsync(solicitud, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task CA_005_13_LogsNoContienenTextoClienteNiTotales()
    {
        await Sembrar("usuario-a", Id(Hoy, 1), Hoy, cliente: "Sra. Martínez", descripcion: "Ventana en Av. Reforma", total: 4321.99m);

        using var respuesta = await Buscar("{\"q\":\"Martínez\"}");
        using var resumen = await Cliente().GetAsync(RutaResumen, Ct);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var todos = string.Join('\n', _logs.Mensajes);
        Assert.Contains("Auditoría búsqueda", todos, StringComparison.Ordinal);
        Assert.DoesNotContain("artínez", todos, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("martinez", todos, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Reforma", todos, StringComparison.Ordinal);
        Assert.DoesNotContain("4321", todos, StringComparison.Ordinal);
    }

    private sealed class ProveedorLogsMemoria : ILoggerProvider
    {
        private readonly ConcurrentQueue<string> _mensajes = new();

        public IEnumerable<string> Mensajes => _mensajes;

        public ILogger CreateLogger(string categoryName) => new LoggerMemoria(_mensajes);

        public void Dispose()
        {
        }

        private sealed class LoggerMemoria(ConcurrentQueue<string> mensajes) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter) =>
                mensajes.Enqueue(formatter(state, exception));
        }
    }
}
