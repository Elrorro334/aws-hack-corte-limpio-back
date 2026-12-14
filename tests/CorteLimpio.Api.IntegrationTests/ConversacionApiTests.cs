using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Domain.Conversacion;
using CorteLimpio.Domain.Cotizaciones;
using Xunit;

namespace CorteLimpio.Api.IntegrationTests;

/// <summary>Cargas de imágenes y conversación por HTTP (spec 008).</summary>
public sealed class ConversacionApiTests : IDisposable
{
    private const string Id = "01JF000000000000008Q2M9XKD";
    private const string Imagen1 = "01JF000000000000008XMG0001";
    private const string Imagen2 = "01JF000000000000008XMG0002";
    private const string UsuarioA = "usuario-a";

    private readonly FabricaApi _fabrica = new();

    public void Dispose() => _fabrica.Dispose();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Cliente(string? usuario = UsuarioA, bool claveAutomatica = true)
    {
        var cliente = _fabrica.CrearCliente(claveAutomatica);
        if (usuario is not null)
        {
            cliente.DefaultRequestHeaders.Add(FabricaApi.EncabezadoUsuario, usuario);
        }

        return cliente;
    }

    private static StringContent Cuerpo(string json) => new(json, Encoding.UTF8, "application/json");

    private static async Task<JsonObject> Json(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<JsonObject>(Ct))!;

    private static IEnumerable<string> Llaves(JsonNode? nodo) => nodo!.AsObject().Select(p => p.Key).Order(StringComparer.Ordinal);

    private static async Task AssertError(HttpResponseMessage respuesta, HttpStatusCode estado, string codigo)
    {
        Assert.Equal(estado, respuesta.StatusCode);
        var cuerpo = await Json(respuesta);
        Assert.Equal(codigo, (string?)cuerpo["codigo"]);
        Assert.False(string.IsNullOrWhiteSpace((string?)cuerpo["mensaje"]));
    }

    private static byte[] Png(int ancho = 4, int alto = 3)
    {
        byte[] datos = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R', 0, 0, 0, 0, 0, 0, 0, 0, 8, 2, 0, 0, 0];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(datos.AsSpan(16), ancho);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(datos.AsSpan(20), alto);
        return datos;
    }

    private async Task Sembrar(string propietario = UsuarioA)
    {
        var partida = CalculadoraCotizacion.CalcularPartida(
            "P1",
            new EspecificacionPartida(
                TipoPieza.VentanaCorrediza, Medida.EnMilimetros(1500).Valor, Medida.EnMilimetros(1200).Valor, 1,
                "linea_2", "natural", "claro_6mm", null, []),
            await new CatalogoFijo().ObtenerAsync(Ct));
        _fabrica.Cotizaciones.Datos[(propietario, Id)] = Cotizacion.CrearBorrador(
            Id, propietario, "Cliente", "una ventana corrediza", [partida],
            CalculadoraCotizacion.CalcularTotales([partida], 0.16m),
            new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public async Task CA_008_01_SolicitarCargas_201ConContratoYSinCache()
    {
        using var cliente = Cliente();

        using var respuesta = await cliente.PostAsync(
            "/v1/cargas/imagenes",
            Cuerpo("""{"imagenes":[{"tipo":"image/jpeg","bytes":204800},{"tipo":"image/png","bytes":1}]}"""),
            Ct);

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        Assert.Equal("no-store, private", respuesta.Headers.CacheControl!.ToString());
        var cuerpo = await Json(respuesta);
        Assert.Equal(["cargas"], Llaves(cuerpo));
        var cargas = cuerpo["cargas"]!.AsArray();
        Assert.Equal(2, cargas.Count);
        Assert.Equal(["campos", "expiraEn", "id", "url"], Llaves(cargas[0]));
        Assert.Equal(26, ((string?)cargas[0]!["id"])!.Length);
        Assert.Equal("image/jpeg", (string?)cargas[0]!["campos"]!["Content-Type"]);
        Assert.Equal(AmbitoCuota.Cargas, _fabrica.Cuotas.UltimoAmbito);
        Assert.Equal(2, _fabrica.Cuotas.Consumidas);
    }

    [Theory]
    [InlineData("""{"imagenes":[]}""")]
    [InlineData("""{"imagenes":[{"tipo":"image/gif","bytes":10}]}""")]
    [InlineData("""{"imagenes":[{"tipo":"image/png","bytes":1572865}]}""")]
    [InlineData("""{"imagenes":"x"}""")]
    [InlineData("""{"imagenes":[{"tipo":"image/png","bytes":"diez"}]}""")]
    [InlineData("no json")]
    public async Task CA_008_02_SolicitarCargasInvalida_400(string json)
    {
        using var cliente = Cliente();

        using var respuesta = await cliente.PostAsync("/v1/cargas/imagenes", Cuerpo(json), Ct);

        await AssertError(respuesta, HttpStatusCode.BadRequest, "PARAMETROS_INVALIDOS");
    }

    [Fact]
    public async Task SolicitarCargas_CuerpoMayorAlLimite_Rechaza()
    {
        using var cliente = Cliente();
        var relleno = new string(' ', 1100);

        using var respuesta = await cliente.PostAsync("/v1/cargas/imagenes", Cuerpo($$"""{"imagenes":[{"tipo":"image/png","bytes":1}]}{{relleno}}"""), Ct);

        Assert.True(respuesta.StatusCode is HttpStatusCode.RequestEntityTooLarge or HttpStatusCode.BadRequest, $"Llegó {(int)respuesta.StatusCode}.");
    }

    [Fact]
    public async Task NFR_008_13_SolicitarCargasSinCuota_429()
    {
        _fabrica.Cuotas.Limite = 0;
        using var cliente = Cliente();

        using var respuesta = await cliente.PostAsync("/v1/cargas/imagenes", Cuerpo("""{"imagenes":[{"tipo":"image/png","bytes":10}]}"""), Ct);

        await AssertError(respuesta, HttpStatusCode.TooManyRequests, "LIMITE_EXCEDIDO");
    }

    [Theory]
    [InlineData("POST", "/v1/cargas/imagenes")]
    [InlineData("POST", "/v1/cotizaciones/" + Id + "/mensajes")]
    [InlineData("GET", "/v1/cotizaciones/" + Id + "/mensajes")]
    public async Task RutasNuevas_SinSesion_401(string metodo, string ruta)
    {
        using var cliente = Cliente(usuario: null);
        using var solicitud = new HttpRequestMessage(new HttpMethod(metodo), ruta);
        if (metodo == "POST")
        {
            solicitud.Content = Cuerpo("{}");
        }

        using var respuesta = await cliente.SendAsync(solicitud, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task CA_008_03_Mensaje_200ConCotizacionYTurno()
    {
        await Sembrar();
        _fabrica.Cargas.Subir(UsuarioA, Imagen1, "image/png", Png());
        _fabrica.CopilotoConversacion.Responder = _ => new SalidaTurno(
            "Agregué un cancel.",
            new CambiosCotizacion(
                [new EspecificacionPartida(TipoPieza.CancelBano, Medida.EnMilimetros(1200).Valor, Medida.EnMilimetros(1900).Valor, 1, "linea_2", "natural", "claro_6mm", null, [])],
                [],
                []),
            100,
            20);
        using var cliente = Cliente();

        using var respuesta = await cliente.PostAsync(
            $"/v1/cotizaciones/{Id}/mensajes",
            Cuerpo($$"""{"texto":"agrega un cancel","imagenes":["{{Imagen1}}"]}"""),
            Ct);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("no-store, private", respuesta.Headers.CacheControl!.ToString());
        var cuerpo = await Json(respuesta);
        Assert.Equal(["cotizacion", "mensaje"], Llaves(cuerpo));
        var mensaje = cuerpo["mensaje"]!;
        Assert.Equal(["cambios", "creadoEn", "imagenes", "respuesta", "texto", "turno"], Llaves(mensaje));
        Assert.Equal(["actualizadas", "agregadas", "eliminadas"], Llaves(mensaje["cambios"]));
        Assert.Equal(2, (int)mensaje["turno"]!);
        Assert.Equal(1, (int)mensaje["imagenes"]!);
        Assert.Equal("Agregué un cancel.", (string?)mensaje["respuesta"]);
        Assert.Equal(2, cuerpo["cotizacion"]!["partidas"]!.AsArray().Count);
        Assert.Single(_fabrica.CopilotoConversacion.Ultimo!.Imagenes);
        Assert.False(_fabrica.Cargas.Existe(UsuarioA, Imagen1));
        Assert.Equal(2, _fabrica.Cuotas.Consumidas);
        Assert.Equal(AmbitoCuota.Copiloto, _fabrica.Cuotas.UltimoAmbito);

        using var historial = await cliente.GetAsync($"/v1/cotizaciones/{Id}/mensajes", Ct);
        Assert.Equal(HttpStatusCode.OK, historial.StatusCode);
        Assert.Equal("no-store, private", historial.Headers.CacheControl!.ToString());
        var conversacion = await Json(historial);
        Assert.Equal(["maximoTurnos", "turnos"], Llaves(conversacion));
        Assert.Equal(30, (int)conversacion["maximoTurnos"]!);
        Assert.Equal([1, 2], conversacion["turnos"]!.AsArray().Select(t => (int)t!["turno"]!));
        Assert.Equal("una ventana corrediza", (string?)conversacion["turnos"]![0]!["texto"]);
    }

    [Fact]
    public async Task NFR_008_12_MismaClave_DevuelveElMismoTurnoSinOtraLlamada()
    {
        await Sembrar();
        using var cliente = Cliente(claveAutomatica: false);
        var clave = Guid.NewGuid().ToString();

        async Task<HttpResponseMessage> Enviar(string texto)
        {
            using var solicitud = new HttpRequestMessage(HttpMethod.Post, $"/v1/cotizaciones/{Id}/mensajes") { Content = Cuerpo($$"""{"texto":"{{texto}}"}""") };
            solicitud.Headers.Add("Idempotency-Key", clave);
            return await cliente.SendAsync(solicitud, Ct);
        }

        using var primera = await Enviar("hola");
        using var segunda = await Enviar("hola");
        using var distinta = await Enviar("adiós");

        Assert.Equal(HttpStatusCode.OK, primera.StatusCode);
        Assert.Equal(HttpStatusCode.OK, segunda.StatusCode);
        Assert.Equal((await Json(primera))["mensaje"]!.ToJsonString(), (await Json(segunda))["mensaje"]!.ToJsonString());
        Assert.Equal(1, _fabrica.CopilotoConversacion.Invocaciones);
        await AssertError(distinta, HttpStatusCode.Conflict, "IDEMPOTENCIA_EN_CONFLICTO");
    }

    [Fact]
    public async Task Mensaje_SinClaveDeIdempotencia_400()
    {
        await Sembrar();
        using var cliente = Cliente(claveAutomatica: false);

        using var respuesta = await cliente.PostAsync($"/v1/cotizaciones/{Id}/mensajes", Cuerpo("""{"texto":"hola"}"""), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal(0, _fabrica.CopilotoConversacion.Invocaciones);
    }

    [Theory]
    [InlineData("""{}""", "PARAMETROS_INVALIDOS")]
    [InlineData("""{"texto":"  "}""", "PARAMETROS_INVALIDOS")]
    [InlineData("""{"texto":"hola","imagenes":["no-ulid"]}""", "PARAMETROS_INVALIDOS")]
    [InlineData("""{"texto":"hola","imagenes":"x"}""", "PARAMETROS_INVALIDOS")]
    [InlineData("""{"texto":5}""", "PARAMETROS_INVALIDOS")]
    [InlineData("""{"texto":"hola","imagenes":["01JF000000000000008XMG0001"]}""", "IMAGEN_INVALIDA")]
    public async Task CA_008_09_Y_10_MensajeInvalido_400(string json, string codigo)
    {
        await Sembrar();
        using var cliente = Cliente();

        using var respuesta = await cliente.PostAsync($"/v1/cotizaciones/{Id}/mensajes", Cuerpo(json), Ct);

        await AssertError(respuesta, HttpStatusCode.BadRequest, codigo);
        Assert.Equal(0, _fabrica.CopilotoConversacion.Invocaciones);
    }

    [Fact]
    public async Task CA_008_10_ImagenMayorA2000Px_400ConSuId()
    {
        await Sembrar();
        _fabrica.Cargas.Subir(UsuarioA, Imagen1, "image/png", Png());
        _fabrica.Cargas.Subir(UsuarioA, Imagen2, "image/png", Png(2001, 5));
        using var cliente = Cliente();

        using var respuesta = await cliente.PostAsync(
            $"/v1/cotizaciones/{Id}/mensajes",
            Cuerpo($$"""{"texto":"mira","imagenes":["{{Imagen1}}","{{Imagen2}}"]}"""),
            Ct);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        var cuerpo = await Json(respuesta);
        Assert.Equal("IMAGEN_INVALIDA", (string?)cuerpo["codigo"]);
        Assert.Contains(Imagen2, (string?)cuerpo["mensaje"], StringComparison.Ordinal);
        Assert.False(_fabrica.Cargas.Existe(UsuarioA, Imagen1));
        Assert.False(_fabrica.Cargas.Existe(UsuarioA, Imagen2));
    }

    [Theory]
    [InlineData("usuario-b")]
    [InlineData(null)]
    public async Task CA_008_15_CotizacionAjenaOInexistente_404(string? propietario)
    {
        if (propietario is not null)
        {
            await Sembrar(propietario);
        }

        using var cliente = Cliente();

        using var post = await cliente.PostAsync($"/v1/cotizaciones/{Id}/mensajes", Cuerpo("""{"texto":"hola"}"""), Ct);
        using var get = await cliente.GetAsync($"/v1/cotizaciones/{Id}/mensajes", Ct);
        using var invalido = await cliente.GetAsync("/v1/cotizaciones/no-es-ulid/mensajes", Ct);

        await AssertError(post, HttpStatusCode.NotFound, "COTIZACION_NO_ENCONTRADA");
        await AssertError(get, HttpStatusCode.NotFound, "COTIZACION_NO_ENCONTRADA");
        await AssertError(invalido, HttpStatusCode.NotFound, "COTIZACION_NO_ENCONTRADA");
    }

    [Fact]
    public async Task CA_008_14_Archivada_409()
    {
        await Sembrar();
        _fabrica.Cotizaciones.Datos[(UsuarioA, Id)].Archivar(DateTimeOffset.UtcNow);
        using var cliente = Cliente();

        using var respuesta = await cliente.PostAsync($"/v1/cotizaciones/{Id}/mensajes", Cuerpo("""{"texto":"hola"}"""), Ct);

        await AssertError(respuesta, HttpStatusCode.Conflict, "COTIZACION_ARCHIVADA");
    }

    [Fact]
    public async Task CA_008_13_ConversacionLlena_409()
    {
        await Sembrar();
        var cotizacion = _fabrica.Cotizaciones.Datos[(UsuarioA, Id)];
        for (var n = 2; n <= 30; n++)
        {
            cotizacion.RegistrarTurno(n);
        }

        using var cliente = Cliente();

        using var respuesta = await cliente.PostAsync($"/v1/cotizaciones/{Id}/mensajes", Cuerpo("""{"texto":"hola"}"""), Ct);

        await AssertError(respuesta, HttpStatusCode.Conflict, "CONVERSACION_LLENA");
    }

    [Fact]
    public async Task CA_008_12_ConflictoDeEscritura_409()
    {
        await Sembrar();
        _fabrica.Conversaciones.Conflicto = true;
        using var cliente = Cliente();

        using var respuesta = await cliente.PostAsync($"/v1/cotizaciones/{Id}/mensajes", Cuerpo("""{"texto":"hola"}"""), Ct);

        await AssertError(respuesta, HttpStatusCode.Conflict, "COTIZACION_EN_CONFLICTO");
    }

    [Fact]
    public async Task CA_008_18_ContenidoNoPermitido_422YCopilotoCaido_503()
    {
        await Sembrar();
        using var cliente = Cliente();
        _fabrica.CopilotoConversacion.Responder = _ => ErroresAplicacion.ContenidoNoPermitido;

        using var bloqueado = await cliente.PostAsync($"/v1/cotizaciones/{Id}/mensajes", Cuerpo("""{"texto":"hola"}"""), Ct);
        await AssertError(bloqueado, (HttpStatusCode)422, "CONTENIDO_NO_PERMITIDO");

        _fabrica.CopilotoConversacion.Responder = _ => ErroresAplicacion.CopilotoNoDisponible;
        using var caido = await cliente.PostAsync($"/v1/cotizaciones/{Id}/mensajes", Cuerpo("""{"texto":"hola"}"""), Ct);
        await AssertError(caido, HttpStatusCode.ServiceUnavailable, "COPILOTO_NO_DISPONIBLE");
        Assert.Empty(_fabrica.Conversaciones.De(UsuarioA, Id));
    }

    [Fact]
    public async Task NFR_008_13_MensajeSinCuota_429()
    {
        await Sembrar();
        _fabrica.Cuotas.Limite = 1;
        _fabrica.Cargas.Subir(UsuarioA, Imagen1, "image/png", Png());
        using var cliente = Cliente();

        using var respuesta = await cliente.PostAsync(
            $"/v1/cotizaciones/{Id}/mensajes",
            Cuerpo($$"""{"texto":"hola","imagenes":["{{Imagen1}}"]}"""),
            Ct);

        await AssertError(respuesta, HttpStatusCode.TooManyRequests, "LIMITE_EXCEDIDO");
        Assert.Equal(0, _fabrica.CopilotoConversacion.Invocaciones);
    }

    [Fact]
    public async Task CA_008_01_BorradorSoloConImagenes_201()
    {
        _fabrica.Cargas.Subir(UsuarioA, Imagen1, "image/png", Png());
        _fabrica.CopilotoConversacion.Responder = _ => new SalidaTurno(
            "Leí el croquis.",
            new CambiosCotizacion(
                [new EspecificacionPartida(TipoPieza.VentanaFija, Medida.EnMilimetros(800).Valor, Medida.EnMilimetros(600).Valor, 1, "linea_2", "natural", "claro_6mm", null, [])],
                [],
                []),
            100,
            20);
        using var cliente = Cliente();

        using var respuesta = await cliente.PostAsync(
            "/v1/cotizaciones/borradores",
            Cuerpo($$"""{"descripcion":"","imagenes":["{{Imagen1}}"]}"""),
            Ct);

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var cotizacion = await Json(respuesta);
        Assert.Equal(Cotizacion.DescripcionSoloImagenes, (string?)cotizacion["descripcion"]);
        Assert.Equal(0, _fabrica.Copiloto.Invocaciones);
        var turno = Assert.Single(_fabrica.Conversaciones.De(UsuarioA, (string)cotizacion["id"]!));
        Assert.Equal(1, turno.Imagenes);
        Assert.Equal(2, _fabrica.Cuotas.Consumidas);
    }

    [Fact]
    public async Task BorradorSinTextoNiImagenes_400()
    {
        using var cliente = Cliente();

        using var respuesta = await cliente.PostAsync("/v1/cotizaciones/borradores", Cuerpo("""{"descripcion":""}"""), Ct);

        await AssertError(respuesta, HttpStatusCode.BadRequest, "DESCRIPCION_INVALIDA");
    }
}
