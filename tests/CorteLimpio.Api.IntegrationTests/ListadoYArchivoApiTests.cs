using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Cotizaciones;
using Xunit;

namespace CorteLimpio.Api.IntegrationTests;

public sealed class ListadoYArchivoApiTests : IDisposable
{
    private readonly FabricaApi _fabrica = new();

    public void Dispose() => _fabrica.Dispose();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Cliente(string? usuario = "usuario-a")
    {
        var cliente = _fabrica.CrearCliente();
        if (usuario is not null)
        {
            cliente.DefaultRequestHeaders.Add(FabricaApi.EncabezadoUsuario, usuario);
        }

        return cliente;
    }

    private static async Task<JsonObject> Json(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<JsonObject>(Ct))!;

    private static async Task AssertError(HttpResponseMessage respuesta, HttpStatusCode estado, string codigo)
    {
        Assert.Equal(estado, respuesta.StatusCode);
        var cuerpo = await Json(respuesta);
        Assert.Equal(codigo, (string?)cuerpo["codigo"]);
        Assert.False(string.IsNullOrWhiteSpace((string?)cuerpo["mensaje"]));
        Assert.False(string.IsNullOrWhiteSpace((string?)cuerpo["solicitudId"]));
    }

    private async Task<Cotizacion> SembrarCotizacion(
        string propietarioId,
        int numero,
        string? descripcion = null,
        DateTimeOffset? archivadaEn = null,
        decimal? totalForzado = null,
        int numeroPartidas = 1,
        int partidasPendientes = 0)
    {
        var id = $"01JF{numero:D22}";
        var partidas = new List<Partida>();
        for (var i = 0; i < numeroPartidas; i++)
        {
            var esPendiente = i < partidasPendientes;
            partidas.Add(new Partida
            {
                Id = $"P{i + 1}",
                Especificacion = new EspecificacionPartida(
                    TipoPieza.VentanaCorrediza,
                    Medida.EnMilimetros(1500).Valor,
                    Medida.EnMilimetros(1200).Valor,
                    1,
                    "linea_2",
                    "natural",
                    esPendiente ? "vidrio_sin_precio" : "claro_6mm",
                    null,
                    []),
                Estado = esPendiente ? EstadoPartida.SinPrecio : EstadoPartida.Completa,
                Preguntas = [],
                MaterialesFaltantes = esPendiente ? ["vidrio_sin_precio"] : [],
                AreaVidrioM2 = 1.8m,
                MetrosLinealesPerfil = 5.4m,
                Importe = esPendiente ? null : Dinero.Mxn(1500m)
            });
        }

        var total = totalForzado ?? 1740m;
        var totales = new Totales(Dinero.Mxn(total / 1.16m), 0.16m, Dinero.Mxn(total - (total / 1.16m)), Dinero.Mxn(total));
        var cotizacion = Cotizacion.Rehidratar(
            id,
            propietarioId,
            EstadoCotizacion.Borrador,
            $"Cliente {numero}",
            descripcion ?? $"Ventana #{numero}",
            partidas,
            totales,
            new DateTimeOffset(2026, 12, 13, 10, 0, 0, TimeSpan.Zero).AddMinutes(numero),
            archivadaEn,
            archivadaEn);

        await _fabrica.Cotizaciones.AgregarAsync(cotizacion, Ct);
        return cotizacion;
    }

    [Fact]
    public async Task CA_004_01_ListaSoloCotizacionesDelUsuarioEnOrdenDescendenteYConNoStore()
    {
        await SembrarCotizacion("usuario-a", 1);
        await SembrarCotizacion("usuario-a", 2);
        await SembrarCotizacion("usuario-a", 3);
        await SembrarCotizacion("usuario-b", 4);
        await SembrarCotizacion("usuario-b", 5);

        using var respuesta = await Cliente("usuario-a").GetAsync(new Uri("/v1/cotizaciones", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("no-store", respuesta.Headers.CacheControl?.ToString());

        var cuerpo = await Json(respuesta);
        Assert.Equal(["cotizaciones"], cuerpo.Select(p => p.Key).OrderBy(k => k));

        var lista = cuerpo["cotizaciones"]!.AsArray();
        Assert.Equal(
            ["01JF0000000000000000000003", "01JF0000000000000000000002", "01JF0000000000000000000001"],
            lista.Select(x => (string)x!["id"]!));

        var llavesResumen = lista[0]!.AsObject().Select(p => p.Key).OrderBy(k => k).ToArray();
        string[] llavesEsperadas =
        [
            "actualizadaEn", "archivada", "cliente", "creadaEn", "descripcionCorta",
            "estado", "id", "moneda", "numeroPartidas", "partidasPendientes", "total"
        ];
        Assert.Equal(llavesEsperadas, llavesResumen);
    }

    [Fact]
    public async Task CA_004_02_Pagina45CotizacionesEnBloquesDe20_20Y5SinCursorAlFinal()
    {
        for (var i = 1; i <= 45; i++)
        {
            await SembrarCotizacion("usuario-a", i);
        }

        var cliente = Cliente("usuario-a");
        var ids = new List<string>();
        string? cursor = null;
        var tamanos = new List<int>();

        for (var pagina = 0; pagina < 4; pagina++)
        {
            var ruta = cursor is null ? "/v1/cotizaciones?limite=20" : $"/v1/cotizaciones?limite=20&cursor={cursor}";
            using var respuesta = await cliente.GetAsync(new Uri(ruta, UriKind.Relative), Ct);
            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);

            var cuerpo = await Json(respuesta);
            var elementos = cuerpo["cotizaciones"]!.AsArray();
            tamanos.Add(elementos.Count);
            ids.AddRange(elementos.Select(x => (string)x!["id"]!));

            if (cuerpo.TryGetPropertyValue("siguienteCursor", out var nodoCursor))
            {
                cursor = (string)nodoCursor!;
                Assert.False(string.IsNullOrWhiteSpace(cursor));
            }
            else
            {
                cursor = null;
                break;
            }
        }

        Assert.Null(cursor);
        Assert.Equal([20, 20, 5], tamanos);
        Assert.Equal(45, ids.Distinct().Count());
    }

    [Fact]
    public async Task CA_004_03_ResumenTraeConteosTotalGuardadoYDescripcionCorta()
    {
        var descripcionLarga = new string('a', 200);
        await SembrarCotizacion(
            "usuario-a",
            1,
            descripcion: descripcionLarga,
            totalForzado: 3656.32m,
            numeroPartidas: 3,
            partidasPendientes: 1);

        using var respuesta = await Cliente("usuario-a").GetAsync(new Uri("/v1/cotizaciones", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var resumen = (await Json(respuesta))["cotizaciones"]!.AsArray()[0]!.AsObject();
        Assert.Equal(3, (int)resumen["numeroPartidas"]!);
        Assert.Equal(1, (int)resumen["partidasPendientes"]!);
        Assert.Equal(3656.32m, (decimal)resumen["total"]!);
        Assert.Equal("MXN", (string)resumen["moneda"]!);
        Assert.Equal(140, ((string)resumen["descripcionCorta"]!).Length);
    }

    [Fact]
    public async Task CA_004_04_Y_CA_004_05_ArchivarRestaurarEIdempotencia()
    {
        var cot = await SembrarCotizacion("usuario-a", 1);
        var cliente = Cliente("usuario-a");

        using var respArchivar = await cliente.PutAsJsonAsync($"/v1/cotizaciones/{cot.Id}/archivo", new { archivada = true }, Ct);
        Assert.Equal(HttpStatusCode.OK, respArchivar.StatusCode);
        Assert.Equal("no-store", respArchivar.Headers.CacheControl?.ToString());
        var archivadaJson = await Json(respArchivar);
        Assert.True((bool)archivadaJson["archivada"]!);
        var primeraFecha = (string)archivadaJson["archivadaEn"]!;
        Assert.False(string.IsNullOrWhiteSpace(primeraFecha));

        // CA-004-05: idempotente al archivar de nuevo
        using var respArchivarOtraVez = await cliente.PutAsJsonAsync($"/v1/cotizaciones/{cot.Id}/archivo", new { archivada = true }, Ct);
        Assert.Equal(HttpStatusCode.OK, respArchivarOtraVez.StatusCode);
        var segundaJson = await Json(respArchivarOtraVez);
        Assert.Equal(primeraFecha, (string)segundaJson["archivadaEn"]!);

        // Desaparece de activas y aparece en archivadas
        using var activas = await cliente.GetAsync(new Uri("/v1/cotizaciones", UriKind.Relative), Ct);
        Assert.Empty((await Json(activas))["cotizaciones"]!.AsArray());

        using var archivadas = await cliente.GetAsync(new Uri("/v1/cotizaciones?archivadas=true", UriKind.Relative), Ct);
        Assert.Single((await Json(archivadas))["cotizaciones"]!.AsArray());

        // Restaurar
        using var respRestaurar = await cliente.PutAsJsonAsync($"/v1/cotizaciones/{cot.Id}/archivo", new { archivada = false }, Ct);
        Assert.Equal(HttpStatusCode.OK, respRestaurar.StatusCode);
        var restauradaJson = await Json(respRestaurar);
        Assert.False((bool)restauradaJson["archivada"]!);
        Assert.Null(restauradaJson["archivadaEn"]);

        using var activasDespues = await cliente.GetAsync(new Uri("/v1/cotizaciones?archivadas=false", UriKind.Relative), Ct);
        Assert.Single((await Json(activasDespues))["cotizaciones"]!.AsArray());
    }

    [Fact]
    public async Task CA_004_06_EditarPartidasDeCotizacionArchivadaDevuelve409()
    {
        var cot = await SembrarCotizacion("usuario-a", 1, archivadaEn: new DateTimeOffset(2026, 12, 13, 15, 0, 0, TimeSpan.Zero));

        using var respuesta = await Cliente("usuario-a").PutAsJsonAsync(
            $"/v1/cotizaciones/{cot.Id}/partidas",
            new
            {
                partidas = new[]
                {
                    new { tipoPieza = "ventana_corrediza", anchoMm = 1500, altoMm = 1200, cantidad = 1 }
                }
            },
            Ct);

        await AssertError(respuesta, HttpStatusCode.Conflict, "COTIZACION_NO_EDITABLE");
    }

    [Fact]
    public async Task CA_004_07_CotizacionDeOtroUsuarioDevuelve404SinModificarla()
    {
        var cotB = await SembrarCotizacion("usuario-b", 1);
        var clienteA = Cliente("usuario-a");

        using var r1 = await clienteA.PutAsJsonAsync($"/v1/cotizaciones/{cotB.Id}/archivo", new { archivada = true }, Ct);
        using var r2 = await clienteA.PutAsJsonAsync($"/v1/cotizaciones/{cotB.Id}/archivo", new { archivada = false }, Ct);
        using var r3 = await clienteA.GetAsync(new Uri($"/v1/cotizaciones/{cotB.Id}", UriKind.Relative), Ct);

        await AssertError(r1, HttpStatusCode.NotFound, "COTIZACION_NO_ENCONTRADA");
        await AssertError(r2, HttpStatusCode.NotFound, "COTIZACION_NO_ENCONTRADA");
        await AssertError(r3, HttpStatusCode.NotFound, "COTIZACION_NO_ENCONTRADA");

        var intacta = await _fabrica.Cotizaciones.ObtenerAsync("usuario-b", cotB.Id, Ct);
        Assert.False(intacta!.EstaArchivada);
    }

    [Theory]
    [InlineData("/v1/cotizaciones?cursor=invalido!")]
    [InlineData("/v1/cotizaciones?cursor=")]
    [InlineData("/v1/cotizaciones?limite=0")]
    [InlineData("/v1/cotizaciones?limite=51")]
    [InlineData("/v1/cotizaciones?limite=abc")]
    [InlineData("/v1/cotizaciones?limite=1.5")]
    [InlineData("/v1/cotizaciones?archivadas=si")]
    [InlineData("/v1/cotizaciones?archivadas=1")]
    [InlineData("/v1/cotizaciones?desconocido=1")]
    [InlineData("/v1/cotizaciones?limite=10&limite=20")]
    [InlineData("/v1/cotizaciones?Limite=10")]
    public async Task CA_004_08_ParametrosConsultaInvalidosDevuelven400SinConsultarRepositorio(string ruta)
    {
        _fabrica.Cotizaciones.ReiniciarContador();

        using var respuesta = await Cliente("usuario-a").GetAsync(new Uri(ruta, UriKind.Relative), Ct);

        await AssertError(respuesta, HttpStatusCode.BadRequest, "PARAMETROS_INVALIDOS");
        Assert.Equal(0, _fabrica.Cotizaciones.Llamadas);
    }

    [Theory]
    [InlineData("""{"archivada":"true"}""")]
    [InlineData("""{"archivada":true,"x":1}""")]
    [InlineData("""{}""")]
    [InlineData("""{"archivada":null}""")]
    public async Task CA_004_09_CuerpoInvalidoEnArchivoDevuelve400SinConsultarRepositorio(string json)
    {
        _fabrica.Cotizaciones.ReiniciarContador();
        using var contenido = new StringContent(json, Encoding.UTF8, "application/json");

        using var respuesta = await Cliente("usuario-a").PutAsync(
            new Uri("/v1/cotizaciones/01JF0000000000000000000001/archivo", UriKind.Relative),
            contenido,
            Ct);

        await AssertError(respuesta, HttpStatusCode.BadRequest, "PARAMETROS_INVALIDOS");
        Assert.Equal(0, _fabrica.Cotizaciones.Llamadas);
    }

    [Fact]
    public async Task CA_004_09_CuerpoMayorA1KbEnArchivoDevuelve400SinConsultarRepositorio()
    {
        var cot = await SembrarCotizacion("usuario-a", 1);
        _fabrica.Cotizaciones.ReiniciarContador();
        var baseJson = """{"archivada":true}""";
        var cuerpoExcedido = baseJson + new string(' ', 1025 - Encoding.UTF8.GetByteCount(baseJson));
        using var contenidoExcedido = new StringContent(cuerpoExcedido, Encoding.UTF8, "application/json");

        using var respuestaExcedida = await Cliente("usuario-a").PutAsync(
            new Uri($"/v1/cotizaciones/{cot.Id}/archivo", UriKind.Relative),
            contenidoExcedido,
            Ct);

        await AssertError(respuestaExcedida, HttpStatusCode.BadRequest, "PARAMETROS_INVALIDOS");
        Assert.Equal(0, _fabrica.Cotizaciones.Llamadas);

        var cuerpoExacto = baseJson + new string(' ', 1024 - Encoding.UTF8.GetByteCount(baseJson));
        using var contenidoExacto = new StringContent(cuerpoExacto, Encoding.UTF8, "application/json");
        using var respuestaExacta = await Cliente("usuario-a").PutAsync(
            new Uri($"/v1/cotizaciones/{cot.Id}/archivo", UriKind.Relative),
            contenidoExacto,
            Ct);

        Assert.Equal(HttpStatusCode.OK, respuestaExacta.StatusCode);
    }

    [Fact]
    public async Task CA_004_10_UsuarioSinCotizacionesRecibeListaVaciaSinCursor()
    {
        using var respuesta = await Cliente("usuario-nuevo").GetAsync(new Uri("/v1/cotizaciones", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var cuerpo = await Json(respuesta);
        Assert.Empty(cuerpo["cotizaciones"]!.AsArray());
        Assert.False(cuerpo.ContainsKey("siguienteCursor"));
    }

    [Fact]
    public async Task CA_004_15_RespuestasActualesConservanCampos021YAgreganArchivada()
    {
        var cliente = Cliente("usuario-a");
        using var creadaResp = await cliente.PostAsJsonAsync(
            "/v1/cotizaciones/borradores",
            new { descripcion = "2 ventanas corredizas", cliente = "Sra. López" },
            Ct);

        Assert.Equal(HttpStatusCode.Created, creadaResp.StatusCode);
        var creada = await Json(creadaResp);
        Assert.False((bool)creada["archivada"]!);
        Assert.True(creada.TryGetPropertyValue("archivadaEn", out var archivadaEn));
        Assert.Null(archivadaEn);

        var id = (string)creada["id"]!;
        using var obtenidaResp = await cliente.GetAsync(new Uri($"/v1/cotizaciones/{id}", UriKind.Relative), Ct);
        Assert.Equal(HttpStatusCode.OK, obtenidaResp.StatusCode);
        var obtenida = await Json(obtenidaResp);
        Assert.False((bool)obtenida["archivada"]!);
        Assert.Null(obtenida["archivadaEn"]);
    }

    [Theory]
    [InlineData("GET", "/v1/cotizaciones")]
    [InlineData("PUT", "/v1/cotizaciones/01JF0000000000000000000001/archivo")]
    public async Task SinUsuario_NuevosEndpointsResponden401SinConsultarRepositorio(string metodo, string ruta)
    {
        _fabrica.Cotizaciones.ReiniciarContador();
        using var solicitud = new HttpRequestMessage(new HttpMethod(metodo), ruta);
        if (metodo == "PUT")
        {
            solicitud.Content = JsonContent.Create(new { archivada = true });
        }

        using var respuesta = await Cliente(null).SendAsync(solicitud, Ct);

        await AssertError(respuesta, HttpStatusCode.Unauthorized, "NO_AUTENTICADO");
        Assert.Equal(0, _fabrica.Cotizaciones.Llamadas);
    }
}
