using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Cotizaciones;
using Xunit;

namespace CorteLimpio.Api.IntegrationTests;

/// <summary>Spec 006 de punta a punta en la API con dos usuarios (T-008).</summary>
public sealed class CatalogoPersonalApiTests : IDisposable
{
    private const string Catalogo = "/v1/catalogo";
    private const string Personal = "/v1/catalogo/personal";
    private const string Materiales = "/v1/catalogo/materiales";
    private const string Masivos = "/v1/catalogo/ajustes-masivos";

    private readonly FabricaApi _fabrica = new();

    public void Dispose() => _fabrica.Dispose();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Cliente(string? usuario = "usuario-a", bool claveAutomatica = true)
    {
        var cliente = _fabrica.CrearCliente(claveAutomatica);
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
        Assert.Equal(["codigo", "mensaje", "solicitudId"], cuerpo.Select(p => p.Key).Order(StringComparer.Ordinal));
    }

    private static async Task<HttpResponseMessage> EnviarJson(HttpClient cliente, HttpMethod metodo, string ruta, string json)
    {
        using var solicitud = new HttpRequestMessage(metodo, ruta) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        return await cliente.SendAsync(solicitud, Ct);
    }

    private static async Task<decimal> Precio(HttpClient cliente, string clave)
    {
        using var respuesta = await cliente.GetAsync(Catalogo, Ct);
        var material = (await Json(respuesta))["materiales"]!.AsArray().Single(m => (string?)m!["clave"] == clave);
        return (decimal)material!["precioUnitario"]!;
    }

    [Fact]
    public async Task CA_006_01_UsuarioNuevoRecibeElBaseConElMismoEsquema()
    {
        using var respuesta = await Cliente().GetAsync(Catalogo, Ct);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("no-store, private", string.Join(", ", respuesta.Headers.CacheControl!.ToString().Split(", ").Order(StringComparer.Ordinal)));
        var materiales = (await Json(respuesta))["materiales"]!.AsArray();
        Assert.Equal(4, materiales.Count);
        Assert.All(materiales, m => Assert.Equal(
            ["categoria", "clave", "moneda", "nombre", "precioUnitario", "unidad"],
            m!.AsObject().Select(p => p.Key).Order(StringComparer.Ordinal)));
    }

    [Fact]
    public async Task CA_006_02_CA_006_10_AjusteDeAEsInvisibleParaB()
    {
        var a = Cliente();
        var b = Cliente("usuario-b");

        using var respuesta = await a.PutAsJsonAsync($"{Materiales}/vidrio/claro_6mm", new { precioUnitario = 520.50m }, Ct);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var cuerpo = await Json(respuesta);
        Assert.Equal("ajustado", (string?)cuerpo["origen"]);
        Assert.Equal(450m, (decimal)cuerpo["precioBase"]!);
        Assert.False(cuerpo.ContainsKey("linea"));
        Assert.Equal(520.50m, await Precio(a, "claro_6mm"));
        Assert.Equal(450m, await Precio(b, "claro_6mm"));
        using var personalB = await b.GetAsync(Personal, Ct);
        Assert.DoesNotContain(
            (await Json(personalB))["materiales"]!.AsArray(),
            m => (string?)m!["origen"] != "base");
    }

    [Fact]
    public async Task RenombrarLineaPropiaPorPutCambiaLaClaveSoloParaSuDueno()
    {
        var a = Cliente();
        using var creado = await a.PostAsJsonAsync(Materiales, new { categoria = "perfil", linea = "Eurovent 35", acabado = "negro", precioUnitario = 365.00m }, Ct);
        Assert.Equal(HttpStatusCode.Created, creado.StatusCode);

        using var renombrado = await EnviarJson(a, HttpMethod.Put, Materiales + "/perfil/eurovent_35_negro", """{"linea":"Eurovent 45","acabado":"Negro mate"}""");

        Assert.Equal(HttpStatusCode.OK, renombrado.StatusCode);
        var cuerpo = await Json(renombrado);
        Assert.Equal("eurovent_45_negro_mate", (string?)cuerpo["clave"]);
        Assert.Equal("Eurovent 45", (string?)cuerpo["linea"]);
        Assert.Equal("Negro mate", (string?)cuerpo["acabado"]);
        Assert.Equal(365.00m, (decimal)cuerpo["precioUnitario"]!);

        using var personal = await a.GetAsync(Personal, Ct);
        var claves = (await Json(personal))["materiales"]!.AsArray()
            .Where(m => (string?)m!["origen"] == "propio").Select(m => (string?)m!["clave"]).ToList();
        Assert.Equal(["eurovent_45_negro_mate"], claves);

        var b = Cliente("usuario-b");
        await AssertError(
            await EnviarJson(b, HttpMethod.Put, Materiales + "/perfil/eurovent_45_negro_mate", """{"linea":"Robada"}"""),
            HttpStatusCode.NotFound,
            "MATERIAL_NO_ENCONTRADO");
        await AssertError(
            await EnviarJson(a, HttpMethod.Put, Materiales + "/perfil/linea_2_natural", """{"linea":"Otra"}"""),
            HttpStatusCode.BadRequest,
            "PARAMETROS_INVALIDOS");
    }

    [Fact]
    public async Task CA_006_04_LineaPropiaCotizaConSuPrecio()
    {
        var a = Cliente();
        using var natural = await a.PostAsJsonAsync(Materiales, new { categoria = "perfil", linea = "Eurovent 35", acabado = "natural", precioUnitario = 310.00m }, Ct);
        using var negro = await a.PostAsJsonAsync(Materiales, new { categoria = "perfil", linea = "Eurovent 35", acabado = "negro", precioUnitario = 365.00m }, Ct);

        Assert.Equal(HttpStatusCode.Created, negro.StatusCode);
        Assert.Equal("/v1/catalogo/materiales/perfil/eurovent_35_negro", negro.Headers.Location!.OriginalString);
        var creado = await Json(negro);
        Assert.Equal("eurovent_35_negro", (string?)creado["clave"]);
        Assert.Equal("propio", (string?)creado["origen"]);
        Assert.Equal("ml", (string?)creado["unidad"]);
        Assert.Equal("Eurovent 35", (string?)creado["linea"]);
        Assert.False(creado.ContainsKey("precioBase"));

        _fabrica.Copiloto.Responder = _ => Result.Exito<IReadOnlyList<EspecificacionPartida>>(
        [
            new EspecificacionPartida(TipoPieza.VentanaCorrediza, Medida.EnMilimetros(1200).Valor, Medida.EnMilimetros(1000).Valor, 1,
                "eurovent_35", "negro", "claro_6mm", null, [])
        ]);
        using var borrador = await a.PostAsJsonAsync(
            "/v1/cotizaciones/borradores", new { descripcion = "ventana corrediza 1.20 x 1.00 eurovent 35 negro vidrio claro 6mm" }, Ct);

        var partida = (await Json(borrador))["partidas"]!.AsArray().Single()!;
        Assert.Equal("completa", (string?)partida["estado"]);
        Assert.Empty(partida["materialesFaltantes"]!.AsArray());

        var otro = Cliente("usuario-b");
        using var borradorB = await otro.PostAsJsonAsync(
            "/v1/cotizaciones/borradores", new { descripcion = "ventana corrediza 1.20 x 1.00 eurovent 35 negro vidrio claro 6mm" }, Ct);
        Assert.Equal("sin_precio", (string?)(await Json(borradorB))["partidas"]!.AsArray().Single()!["estado"]);
    }

    [Fact]
    public async Task CA_006_05_CA_006_06_DuplicadoYManoDeObra()
    {
        using var duplicado = await Cliente().PostAsJsonAsync(Materiales, new { categoria = "vidrio", nombre = "Claro 6mm", precioUnitario = 1m }, Ct);
        using var manoObra = await Cliente().PostAsJsonAsync(Materiales, new { categoria = "mano_obra", nombre = "Instalación", precioUnitario = 1m }, Ct);

        await AssertError(duplicado, HttpStatusCode.Conflict, "MATERIAL_DUPLICADO");
        await AssertError(manoObra, HttpStatusCode.BadRequest, "CATEGORIA_NO_PERMITIDA");
        Assert.Equal(0, _fabrica.Personal.Escrituras);
    }

    [Fact]
    public async Task CA_006_07_BorrarAjustePropioYBaseSinAjuste()
    {
        var a = Cliente();
        (await a.PutAsJsonAsync($"{Materiales}/vidrio/claro_6mm", new { precioUnitario = 520m }, Ct)).Dispose();
        (await a.PostAsJsonAsync(Materiales, new { categoria = "vidrio", nombre = "Filtrasol 6 mm", precioUnitario = 700m }, Ct)).Dispose();

        using var quitarAjuste = await a.DeleteAsync($"{Materiales}/vidrio/claro_6mm", Ct);
        using var borrarPropio = await a.DeleteAsync($"{Materiales}/vidrio/filtrasol_6_mm", Ct);
        using var sinAjuste = await a.DeleteAsync($"{Materiales}/vidrio/claro_6mm", Ct);

        Assert.Equal(HttpStatusCode.NoContent, quitarAjuste.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, borrarPropio.StatusCode);
        await AssertError(sinAjuste, HttpStatusCode.NotFound, "MATERIAL_NO_ENCONTRADO");
        Assert.Equal(450m, await Precio(a, "claro_6mm"));
        Assert.Empty(_fabrica.Personal.Todo);
    }

    [Fact]
    public async Task CA_006_08_AjusteMasivoEsIdempotente()
    {
        var a = Cliente(claveAutomatica: false);
        (await a.PutAsJsonAsync($"{Materiales}/perfil/linea_2_natural", new { precioUnitario = 300m }, Ct)).Dispose();
        (await a.PostAsJsonAsync(Materiales, new { categoria = "perfil", linea = "Euro", acabado = "negro", precioUnitario = 333.33m }, Ct)).Dispose();
        (await a.PostAsJsonAsync(Materiales, new { categoria = "perfil", linea = "Euro", acabado = "blanco", precioUnitario = 100m }, Ct)).Dispose();
        (await a.PutAsJsonAsync($"{Materiales}/perfil/euro_blanco", new { activo = false }, Ct)).Dispose();
        var clave = Guid.NewGuid().ToString();

        HttpRequestMessage Solicitud(object cuerpo)
        {
            var solicitud = new HttpRequestMessage(HttpMethod.Post, Masivos) { Content = JsonContent.Create(cuerpo) };
            solicitud.Headers.Add("Idempotency-Key", clave);
            return solicitud;
        }

        using var solicitudPrimera = Solicitud(new { categoria = "perfil", porcentaje = 8 });
        using var solicitudRepetida = Solicitud(new { categoria = "perfil", porcentaje = 8 });
        using var solicitudOtra = Solicitud(new { categoria = "perfil", porcentaje = 9 });
        using var primera = await a.SendAsync(solicitudPrimera, Ct);
        using var repetida = await a.SendAsync(solicitudRepetida, Ct);
        using var otra = await a.SendAsync(solicitudOtra, Ct);

        Assert.Equal(HttpStatusCode.OK, primera.StatusCode);
        var resultado = await Json(primera);
        Assert.Equal(["actualizados", "categoria", "porcentaje"], resultado.Select(p => p.Key).Order(StringComparer.Ordinal));
        Assert.Equal(2, (int)resultado["actualizados"]!);
        Assert.Equal(2, (int)(await Json(repetida))["actualizados"]!);
        await AssertError(otra, HttpStatusCode.Conflict, "IDEMPOTENCIA_EN_CONFLICTO");
        Assert.Equal(324.00m, await Precio(a, "linea_2_natural"));
        Assert.Equal(360.00m, await Precio(a, "euro_negro"));
        using var personal = await a.GetAsync(Personal, Ct);
        var blanco = (await Json(personal))["materiales"]!.AsArray().Single(m => (string?)m!["clave"] == "euro_blanco")!;
        Assert.Equal(100m, (decimal)blanco["precioUnitario"]!);
        Assert.False((bool)blanco["activo"]!);
    }

    [Fact]
    public async Task AjusteMasivoSinClaveOConFalloParcial()
    {
        var a = Cliente(claveAutomatica: false);
        using var sinClave = await a.PostAsJsonAsync(Masivos, new { categoria = "vidrio", porcentaje = 5 }, Ct);
        await AssertError(sinClave, HttpStatusCode.BadRequest, "PARAMETROS_INVALIDOS");

        _fabrica.Personal.NoProcesadosEnPrimerLote = 1;
        using var solicitud = new HttpRequestMessage(HttpMethod.Post, Masivos) { Content = JsonContent.Create(new { categoria = "mano_obra", porcentaje = 5 }) };
        solicitud.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        using var parcial = await a.SendAsync(solicitud, Ct);

        await AssertError(parcial, HttpStatusCode.ServiceUnavailable, "CATALOGO_NO_DISPONIBLE");
        Assert.Equal(600m, await Precio(a, "ventana_corrediza"));
        Assert.Equal(900m, await Precio(a, "cancel_bano"));
        Assert.Empty(_fabrica.Personal.Todo);
    }

    [Fact]
    public async Task CA_006_12_LimiteDePropios()
    {
        var a = Cliente();
        for (var i = 0; i < 200; i++)
        {
            await _fabrica.Personal.CrearAsync("usuario-a", Domain.Catalogo.Personal.RegistroPersonal.Propio(
                CategoriaMaterial.Vidrio, $"v{i}", $"Vidrio {i}", Dinero.Mxn(1m), true, null, null, DateTimeOffset.UnixEpoch), Ct);
        }

        using var respuesta = await a.PostAsJsonAsync(Materiales, new { categoria = "vidrio", nombre = "Uno más", precioUnitario = 1m }, Ct);

        await AssertError(respuesta, HttpStatusCode.Conflict, "LIMITE_MATERIALES");
        using var personal = await a.GetAsync(Personal, Ct);
        var limites = (await Json(personal))["limites"]!.AsObject();
        Assert.Equal(200, (int)limites["propios"]!);
        Assert.Equal(200, (int)limites["maximoPropios"]!);
    }

    public static TheoryData<string, string, string> CuerposInvalidos() => new()
    {
        { "POST", Materiales, """{"categoria":"vidrio","nombre":"Vidrio","precioUnitario":0}""" },
        { "POST", Materiales, """{"categoria":"vidrio","nombre":"Vidrio","precioUnitario":1000000}""" },
        { "POST", Materiales, """{"categoria":"vidrio","nombre":"Vidrio","precioUnitario":10.001}""" },
        { "POST", Materiales, """{"categoria":"vidrio","nombre":"V","precioUnitario":1}""" },
        { "POST", Materiales, $$"""{"categoria":"vidrio","nombre":"{{new string('a', 61)}}","precioUnitario":1}""" },
        { "POST", Materiales, """{"categoria":"vidrio","nombre":"<script>","precioUnitario":1}""" },
        { "POST", Materiales, """{"categoria":"vidrio","nombre":"Vidrio","precioUnitario":1,"extra":true}""" },
        { "POST", Materiales, """{"categoria":"x","nombre":"Vidrio","precioUnitario":1}""" },
        { "POST", Materiales, """{"categoria":"vidrio","nombre":"Vidrio","precioUnitario":"1"}""" },
        { "POST", Materiales, """{"categoria":"vidrio","nombre":"Vidrio",""" },
        { "PUT", $"{Materiales}/vidrio/ABC", """{"precioUnitario":1}""" },
        { "PUT", $"{Materiales}/x/claro_6mm", """{"precioUnitario":1}""" },
        { "PUT", $"{Materiales}/vidrio/claro_6mm", """{}""" },
        { "PUT", $"{Materiales}/vidrio/claro_6mm", """{"nombre":"Nuevo"}""" },
        { "PUT", $"{Materiales}/vidrio/claro_6mm", """{"activo":"no"}""" },
        { "DELETE", $"{Materiales}/vidrio/ABC", "" },
        { "POST", Masivos, """{"categoria":"vidrio","porcentaje":0}""" },
        { "POST", Masivos, """{"categoria":"vidrio","porcentaje":101}""" },
        { "POST", Masivos, """{"categoria":"vidrio","porcentaje":-51}""" },
        { "POST", Masivos, """{"categoria":"vidrio","porcentaje":5,"usuario":"usuario-b"}""" }
    };

    [Theory]
    [MemberData(nameof(CuerposInvalidos))]
    public async Task CA_006_11_EntradasInvalidasResponden400SinEscribir(string metodo, string ruta, string cuerpo)
    {
        using var respuesta = metodo == "DELETE"
            ? await Cliente().DeleteAsync(ruta, Ct)
            : await EnviarJson(Cliente(), new HttpMethod(metodo), ruta, cuerpo);

        await AssertError(respuesta, HttpStatusCode.BadRequest, "PARAMETROS_INVALIDOS");
        Assert.Equal(0, _fabrica.Personal.Escrituras);
    }

    [Fact]
    public async Task NFR_006_03_CuerpoMayorA2KbSeRechaza()
    {
        var cuerpo = $$"""{"categoria":"vidrio","nombre":"Vidrio","precioUnitario":1,"relleno":"{{new string('a', 2100)}}"}""";

        using var respuesta = await EnviarJson(Cliente(), HttpMethod.Post, Materiales, cuerpo);

        await AssertError(respuesta, HttpStatusCode.BadRequest, "PARAMETROS_INVALIDOS");
    }

    [Fact]
    public async Task ParametrosDeConsultaDesconocidosSeRechazan()
    {
        using var respuesta = await Cliente().GetAsync($"{Personal}?usuario=usuario-b", Ct);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("GET", Catalogo)]
    [InlineData("GET", Personal)]
    [InlineData("POST", Materiales)]
    [InlineData("PUT", "/v1/catalogo/materiales/vidrio/claro_6mm")]
    [InlineData("DELETE", "/v1/catalogo/materiales/vidrio/claro_6mm")]
    [InlineData("POST", Masivos)]
    public async Task CA_006_13_SinUsuarioNoAutenticado(string metodo, string ruta)
    {
        using var solicitud = new HttpRequestMessage(new HttpMethod(metodo), ruta);
        if (metodo is "POST" or "PUT")
        {
            solicitud.Content = JsonContent.Create(new { categoria = "vidrio", precioUnitario = 1m });
        }

        using var respuesta = await Cliente(null).SendAsync(solicitud, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        Assert.Equal(0, _fabrica.Personal.Escrituras);
    }

    [Theory]
    [InlineData("GET", Personal)]
    [InlineData("POST", Masivos)]
    public async Task NFR_006_10_RutasLiteralesNoCaenEnCategoriaYClave(string metodo, string ruta)
    {
        using var solicitud = new HttpRequestMessage(new HttpMethod(metodo), ruta);
        if (metodo == "POST")
        {
            solicitud.Content = JsonContent.Create(new { categoria = "vidrio", porcentaje = 5 });
        }

        using var respuesta = await Cliente().SendAsync(solicitud, Ct);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains("no-store", respuesta.Headers.CacheControl!.ToString(), StringComparison.Ordinal);
        Assert.Contains("private", respuesta.Headers.CacheControl!.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task CA_006_09_CotizacionGuardadaNoCambiaHastaReenviarPartidas()
    {
        var a = Cliente();
        using var creada = await a.PostAsJsonAsync("/v1/cotizaciones/borradores", new { descripcion = "2 ventanas" }, Ct);
        var cotizacion = await Json(creada);
        var id = (string)cotizacion["id"]!;
        var total = (decimal)cotizacion["totales"]!["total"]!;

        (await a.PutAsJsonAsync($"{Materiales}/vidrio/claro_6mm", new { precioUnitario = 495m }, Ct)).Dispose();
        using var leida = await a.GetAsync($"/v1/cotizaciones/{id}", Ct);
        Assert.Equal(total, (decimal)(await Json(leida))["totales"]!["total"]!);

        var partidas = cotizacion["partidas"]!.AsArray().Select(p => new
        {
            id = (string?)p!["id"],
            tipoPieza = (string?)p["tipoPieza"],
            anchoMm = (int?)p["anchoMm"],
            altoMm = (int?)p["altoMm"],
            cantidad = (int)p["cantidad"]!,
            lineaAluminio = (string?)p["lineaAluminio"],
            acabado = (string?)p["acabado"],
            vidrio = (string?)p["vidrio"]
        }).ToList();
        using var recalculada = await a.PutAsJsonAsync($"/v1/cotizaciones/{id}/partidas", new { partidas }, Ct);
        Assert.True((decimal)(await Json(recalculada))["totales"]!["total"]! > total);
    }
}
