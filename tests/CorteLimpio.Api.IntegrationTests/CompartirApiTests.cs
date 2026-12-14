using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using CorteLimpio.Api.Errores;
using CorteLimpio.Domain.Compartir;
using CorteLimpio.Domain.Cotizaciones;
using Xunit;

namespace CorteLimpio.Api.IntegrationTests;

/// <summary>Perfil, cliente y enlace público de punta a punta por HTTP (spec 007).</summary>
public sealed class CompartirApiTests : IDisposable
{
    private const string Id = "01JF000000000000007Q2M9XKD";
    private const string UsuarioA = "usuario-a";

    private readonly FabricaApi _fabrica = new();

    public void Dispose() => _fabrica.Dispose();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Cliente(string? usuario = UsuarioA)
    {
        var cliente = _fabrica.CrearCliente();
        if (usuario is not null)
        {
            cliente.DefaultRequestHeaders.Add(FabricaApi.EncabezadoUsuario, usuario);
        }

        return cliente;
    }

    private static StringContent Cuerpo(string json) => new(json, Encoding.UTF8, "application/json");

    private static async Task<JsonObject> Json(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<JsonObject>(Ct))!;

    private static async Task AssertError(HttpResponseMessage respuesta, HttpStatusCode estado, string codigo)
    {
        Assert.Equal(estado, respuesta.StatusCode);
        var cuerpo = await Json(respuesta);
        Assert.Equal(codigo, (string?)cuerpo["codigo"]);
        Assert.False(string.IsNullOrWhiteSpace((string?)cuerpo["mensaje"]));
    }

    private static IEnumerable<string> Llaves(JsonObject objeto) => objeto.Select(p => p.Key).Order(StringComparer.Ordinal);

    private async Task Sembrar(string? cliente = "Constructora Norte", string propietario = UsuarioA)
    {
        var partida = CalculadoraCotizacion.CalcularPartida(
            "P1",
            new EspecificacionPartida(
                TipoPieza.VentanaCorrediza, Medida.EnMilimetros(1500).Valor, Medida.EnMilimetros(1200).Valor, 3,
                "linea_2", "natural", "claro_6mm", "nota interna", []),
            await new CatalogoFijo().ObtenerAsync(Ct));
        _fabrica.Cotizaciones.Datos[(propietario, Id)] = Cotizacion.CrearBorrador(
            Id, propietario, cliente, "descripción privada", [partida],
            CalculadoraCotizacion.CalcularTotales([partida], 0.16m),
            new DateTimeOffset(2026, 12, 13, 10, 0, 0, TimeSpan.Zero));
    }

    private static async Task GuardarPerfil(HttpClient cliente)
    {
        using var respuesta = await cliente.PutAsync(
            "/v1/perfil",
            Cuerpo("""{"nombreTaller":"Aluminios Sánchez","telefono":"5512345678","ciudad":"Puebla","condiciones":"Precios con IVA."}"""),
            Ct);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
    }

    [Fact]
    public async Task CA_007_01_PerfilNoExisteHastaGuardarloYNoSeCachea()
    {
        using var cliente = Cliente();

        using var antes = await cliente.GetAsync("/v1/perfil", Ct);
        await AssertError(antes, HttpStatusCode.NotFound, "PERFIL_NO_ENCONTRADO");

        using var guardado = await cliente.PutAsync("/v1/perfil", Cuerpo("""{"nombreTaller":"  Taller Sur  "}"""), Ct);
        Assert.Equal(HttpStatusCode.OK, guardado.StatusCode);
        var cuerpo = await Json(guardado);
        Assert.Equal(["actualizadoEn", "nombreTaller", "plantillaMensaje", "vigenciaDias"], Llaves(cuerpo));
        Assert.Equal("Taller Sur", (string?)cuerpo["nombreTaller"]);
        Assert.Equal(15, (int)cuerpo["vigenciaDias"]!);

        using var despues = await cliente.GetAsync("/v1/perfil", Ct);
        Assert.Equal(HttpStatusCode.OK, despues.StatusCode);
        Assert.True(despues.Headers.CacheControl is { NoStore: true, Private: true });

        using var otro = Cliente("usuario-b");
        using var ajeno = await otro.GetAsync("/v1/perfil", Ct);
        await AssertError(ajeno, HttpStatusCode.NotFound, "PERFIL_NO_ENCONTRADO");
    }

    [Theory]
    [InlineData("""{"nombreTaller":"T"}""")]
    [InlineData("""{"nombreTaller":"Taller","plantillaMensaje":"Sin marcador"}""")]
    [InlineData("""{"nombreTaller":"Taller","vigenciaDias":"15"}""")]
    [InlineData("""{"nombreTaller":"Taller","extra":1}""")]
    [InlineData("""{}""")]
    [InlineData("no es json")]
    public async Task CA_007_02_PerfilInvalidoResponde400(string json)
    {
        using var cliente = Cliente();

        using var respuesta = await cliente.PutAsync("/v1/perfil", Cuerpo(json), Ct);

        await AssertError(respuesta, HttpStatusCode.BadRequest, "PARAMETROS_INVALIDOS");
        Assert.Empty(_fabrica.Perfiles.Datos);
    }

    [Fact]
    public async Task CambiarClienteSoloEnLaPropia()
    {
        await Sembrar(cliente: null);
        using var cliente = Cliente();

        using var respuesta = await cliente.PutAsync($"/v1/cotizaciones/{Id}/cliente", Cuerpo("""{"cliente":" Doña Mary "}"""), Ct);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("Doña Mary", (string?)(await Json(respuesta))["cliente"]);

        using var vacio = await cliente.PutAsync($"/v1/cotizaciones/{Id}/cliente", Cuerpo("""{"cliente":""}"""), Ct);
        await AssertError(vacio, HttpStatusCode.BadRequest, "PARAMETROS_INVALIDOS");
        using var sinCampo = await cliente.PutAsync($"/v1/cotizaciones/{Id}/cliente", Cuerpo("{}"), Ct);
        await AssertError(sinCampo, HttpStatusCode.BadRequest, "PARAMETROS_INVALIDOS");

        using var otro = Cliente("usuario-b");
        using var ajena = await otro.PutAsync($"/v1/cotizaciones/{Id}/cliente", Cuerpo("""{"cliente":"X"}"""), Ct);
        await AssertError(ajena, HttpStatusCode.NotFound, "COTIZACION_NO_ENCONTRADA");
    }

    [Fact]
    public async Task CA_007_03_IncompletaRespondeLosPendientesEnSnakeCase()
    {
        await Sembrar(cliente: null);
        using var cliente = Cliente();

        using var respuesta = await cliente.PutAsync($"/v1/cotizaciones/{Id}/compartido", null, Ct);

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        var cuerpo = await Json(respuesta);
        Assert.Equal("COTIZACION_INCOMPLETA", (string?)cuerpo["codigo"]);
        var pendientes = cuerpo["pendientes"]!.AsArray();
        Assert.Equal(["falta_perfil_taller", "falta_cliente"], pendientes.Select(p => (string?)p!["tipo"]));
        Assert.All(pendientes, p => Assert.Null(p!["partidaId"]));
        Assert.Empty(_fabrica.Compartidos.Publicos);
    }

    [Fact]
    public async Task CA_007_04_A_08_FlujoCompletoDelEnlace()
    {
        await Sembrar();
        using var cliente = Cliente();
        await GuardarPerfil(cliente);

        using var creado = await cliente.PutAsync($"/v1/cotizaciones/{Id}/compartido", Cuerpo("""{"vigenciaDias":7}"""), Ct);
        Assert.Equal(HttpStatusCode.OK, creado.StatusCode);
        Assert.True(creado.Headers.CacheControl is { NoStore: true, Private: true });
        var enlace = await Json(creado);
        Assert.Equal(
            ["creadoEn", "desactualizado", "expiraEn", "folio", "instantaneaEn", "moneda", "plantillaMensaje", "ruta", "token", "total", "ultimaVistaEn", "vistas"],
            Llaves(enlace));
        var token = (string)enlace["token"]!;
        Assert.Equal(43, token.Length);
        Assert.Equal("/c/" + token, (string?)enlace["ruta"]);
        Assert.Equal("CL-7Q2M9XKD", (string?)enlace["folio"]);
        Assert.Equal("MXN", (string?)enlace["moneda"]);
        Assert.Null(enlace["ultimaVistaEn"]);

        // La lectura pública no lleva sesión.
        using var anonimo = Cliente(usuario: null);
        using var publica = await anonimo.GetAsync($"/v1/publico/cotizaciones/{token}", Ct);
        Assert.Equal(HttpStatusCode.OK, publica.StatusCode);
        Assert.True(publica.Headers.CacheControl is { NoStore: true, Private: true });
        Assert.Equal("noindex, nofollow, noarchive", publica.Headers.GetValues("X-Robots-Tag").Single());
        Assert.Equal("no-referrer", publica.Headers.GetValues("Referrer-Policy").Single());
        var texto = await publica.Content.ReadAsStringAsync(Ct);
        foreach (var prohibido in new[] { UsuarioA, "descripción privada", "nota interna", "claro_6mm", Id, token })
        {
            Assert.DoesNotContain(prohibido, texto, StringComparison.Ordinal);
        }

        var instantanea = (await publica.Content.ReadFromJsonAsync<JsonObject>(Ct))!;
        Assert.Equal(["cliente", "condiciones", "emitidaEn", "folio", "partidas", "taller", "totales", "vigenteHasta"], Llaves(instantanea));
        Assert.Equal(["ciudad", "nombre", "telefono"], Llaves(instantanea["taller"]!.AsObject()));
        Assert.Equal(
            ["acabado", "altoMm", "anchoMm", "areaVidrioM2", "cantidad", "concepto", "importe", "linea", "medidas", "metrosLinealesPerfil", "numero", "precioUnitario", "vidrio"],
            Llaves(instantanea["partidas"]![0]!.AsObject()));
        Assert.Equal(["iva", "ivaTasa", "moneda", "subtotal", "total"], Llaves(instantanea["totales"]!.AsObject()));
        Assert.Equal("Vidrio claro 6 mm", (string?)instantanea["partidas"]![0]!["vidrio"]);

        // Volver a compartir conserva el token y reporta la vista.
        using var repetido = await cliente.PutAsync($"/v1/cotizaciones/{Id}/compartido", null, Ct);
        var segundo = await Json(repetido);
        Assert.Equal(token, (string?)segundo["token"]);
        Assert.Equal(1, (long)segundo["vistas"]!);

        using var consulta = await cliente.GetAsync($"/v1/cotizaciones/{Id}/compartido", Ct);
        Assert.Equal(token, (string?)(await Json(consulta))["token"]);

        // Otro usuario no ve ni revoca el enlace.
        using var otro = Cliente("usuario-b");
        using var ajeno = await otro.GetAsync($"/v1/cotizaciones/{Id}/compartido", Ct);
        await AssertError(ajeno, HttpStatusCode.NotFound, "COTIZACION_NO_ENCONTRADA");
        using var ajenoBorrar = await otro.DeleteAsync($"/v1/cotizaciones/{Id}/compartido", Ct);
        await AssertError(ajenoBorrar, HttpStatusCode.NotFound, "COTIZACION_NO_ENCONTRADA");

        // Un enlace nuevo invalida el anterior.
        using var nuevo = await cliente.PutAsync($"/v1/cotizaciones/{Id}/compartido", Cuerpo("""{"nuevoEnlace":true}"""), Ct);
        var tokenNuevo = (string)(await Json(nuevo))["token"]!;
        Assert.NotEqual(token, tokenNuevo);
        using var viejo = await anonimo.GetAsync($"/v1/publico/cotizaciones/{token}", Ct);
        await AssertError(viejo, HttpStatusCode.NotFound, "ENLACE_NO_DISPONIBLE");

        // Revocar es inmediato e idempotente.
        using var revocado = await cliente.DeleteAsync($"/v1/cotizaciones/{Id}/compartido", Ct);
        Assert.Equal(HttpStatusCode.NoContent, revocado.StatusCode);
        using var otraVez = await cliente.DeleteAsync($"/v1/cotizaciones/{Id}/compartido", Ct);
        Assert.Equal(HttpStatusCode.NoContent, otraVez.StatusCode);
        using var despues = await anonimo.GetAsync($"/v1/publico/cotizaciones/{tokenNuevo}", Ct);
        await AssertError(despues, HttpStatusCode.NotFound, "ENLACE_NO_DISPONIBLE");
        using var sinEnlace = await cliente.GetAsync($"/v1/cotizaciones/{Id}/compartido", Ct);
        await AssertError(sinEnlace, HttpStatusCode.NotFound, "ENLACE_NO_ENCONTRADO");
    }

    [Fact]
    public async Task CA_007_09_ArchivarRevocaElEnlaceYYaNoSeComparte()
    {
        await Sembrar();
        using var cliente = Cliente();
        await GuardarPerfil(cliente);
        using var creado = await cliente.PutAsync($"/v1/cotizaciones/{Id}/compartido", null, Ct);
        var token = (string)(await Json(creado))["token"]!;

        using var archivada = await cliente.PutAsync($"/v1/cotizaciones/{Id}/archivo", Cuerpo("""{"archivada":true}"""), Ct);
        Assert.Equal(HttpStatusCode.OK, archivada.StatusCode);

        using var anonimo = Cliente(usuario: null);
        using var publica = await anonimo.GetAsync($"/v1/publico/cotizaciones/{token}", Ct);
        await AssertError(publica, HttpStatusCode.NotFound, "ENLACE_NO_DISPONIBLE");
        using var otraVez = await cliente.PutAsync($"/v1/cotizaciones/{Id}/compartido", null, Ct);
        await AssertError(otraVez, HttpStatusCode.Conflict, "COTIZACION_ARCHIVADA");
    }

    [Theory]
    [InlineData("""{"vigenciaDias":0}""")]
    [InlineData("""{"vigenciaDias":91}""")]
    [InlineData("""{"vigenciaDias":"7"}""")]
    [InlineData("""{"nuevoEnlace":"si"}""")]
    [InlineData("""{"otro":1}""")]
    public async Task CompartirConCuerpoInvalidoResponde400(string json)
    {
        await Sembrar();
        using var cliente = Cliente();
        await GuardarPerfil(cliente);

        using var respuesta = await cliente.PutAsync($"/v1/cotizaciones/{Id}/compartido", Cuerpo(json), Ct);

        await AssertError(respuesta, HttpStatusCode.BadRequest, "PARAMETROS_INVALIDOS");
        Assert.Empty(_fabrica.Compartidos.Publicos);
    }

    [Theory]
    [InlineData("corto")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA%3D")]
    public async Task CA_007_07_TokenMalFormadoOInexistenteDaElMismo404(string token)
    {
        using var anonimo = Cliente(usuario: null);

        using var respuesta = await anonimo.GetAsync($"/v1/publico/cotizaciones/{token}", Ct);

        await AssertError(respuesta, HttpStatusCode.NotFound, "ENLACE_NO_DISPONIBLE");
        Assert.Equal("noindex, nofollow, noarchive", respuesta.Headers.GetValues("X-Robots-Tag").Single());
    }

    [Theory]
    [InlineData("GET", "/v1/perfil")]
    [InlineData("PUT", "/v1/perfil")]
    [InlineData("PUT", "/v1/cotizaciones/" + Id + "/cliente")]
    [InlineData("GET", "/v1/cotizaciones/" + Id + "/compartido")]
    [InlineData("PUT", "/v1/cotizaciones/" + Id + "/compartido")]
    [InlineData("DELETE", "/v1/cotizaciones/" + Id + "/compartido")]
    public async Task CA_007_16_RutasDelDuenoSinSesionResponden401(string verbo, string ruta)
    {
        using var anonimo = Cliente(usuario: null);
        using var solicitud = new HttpRequestMessage(new HttpMethod(verbo), ruta);
        if (verbo == "PUT")
        {
            solicitud.Content = Cuerpo("{}");
        }

        using var respuesta = await anonimo.SendAsync(solicitud, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Theory]
    [InlineData(TipoPendiente.FaltaPerfilTaller, "falta_perfil_taller")]
    [InlineData(TipoPendiente.FaltaCliente, "falta_cliente")]
    [InlineData(TipoPendiente.SinPartidas, "sin_partidas")]
    [InlineData(TipoPendiente.PartidaIncompleta, "partida_incompleta")]
    [InlineData(TipoPendiente.PartidaSinPrecio, "partida_sin_precio")]
    public void CadaPendienteTieneSuClaveDelContrato(TipoPendiente tipo, string clave)
    {
        Assert.Equal(clave, PendienteRespuesta.Clave(tipo));
        Assert.Equal(new PendienteRespuesta(clave, "P1"), PendienteRespuesta.Desde(new Pendiente(tipo, "P1")));
    }

    [Fact]
    public void UnPendienteDesconocidoNoSeTraduce() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => PendienteRespuesta.Clave((TipoPendiente)99));

    private static StringContent Relleno(string json, int bytes) =>
        Cuerpo(json + new string(' ', bytes - Encoding.UTF8.GetByteCount(json)));

    [Fact]
    public async Task ElCuerpoDeCompartirSeLimitaA1024Bytes()
    {
        await Sembrar(cliente: null);
        using var cliente = Cliente();

        using var enElLimite = await cliente.PutAsync($"/v1/cotizaciones/{Id}/compartido", Relleno("""{"vigenciaDias":7}""", 1024), Ct);
        using var excedido = await cliente.PutAsync($"/v1/cotizaciones/{Id}/compartido", Relleno("""{"vigenciaDias":7}""", 1025), Ct);

        Assert.Equal(HttpStatusCode.Conflict, enElLimite.StatusCode);
        Assert.True(excedido.StatusCode is HttpStatusCode.RequestEntityTooLarge or HttpStatusCode.BadRequest, $"Llegó {(int)excedido.StatusCode}.");
    }

    [Fact]
    public async Task ElCuerpoDelPerfilSeLimitaA4096Bytes()
    {
        using var cliente = Cliente();

        using var enElLimite = await cliente.PutAsync("/v1/perfil", Relleno("""{"nombreTaller":"Taller"}""", 4096), Ct);
        using var excedido = await cliente.PutAsync("/v1/perfil", Relleno("""{"nombreTaller":"Taller"}""", 4097), Ct);

        Assert.Equal(HttpStatusCode.OK, enElLimite.StatusCode);
        Assert.True(excedido.StatusCode is HttpStatusCode.RequestEntityTooLarge or HttpStatusCode.BadRequest, $"Llegó {(int)excedido.StatusCode}.");
    }
}
