using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace CorteLimpio.Api.IntegrationTests;

public sealed class ProteccionBorradorTests : IDisposable
{
    private const string Borradores = "/v1/cotizaciones/borradores";
    private readonly FabricaApi _fabrica = new();

    public void Dispose() => _fabrica.Dispose();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Cliente(string usuario = "usuario-a")
    {
        var cliente = _fabrica.CrearCliente(claveAutomatica: false);
        cliente.DefaultRequestHeaders.Add(FabricaApi.EncabezadoUsuario, usuario);
        return cliente;
    }

    private static async Task<HttpResponseMessage> Enviar(HttpClient cliente, string? clave, string descripcion = "ventana corrediza")
    {
        using var solicitud = new HttpRequestMessage(HttpMethod.Post, Borradores)
        {
            Content = JsonContent.Create(new { descripcion })
        };
        if (clave is not null)
        {
            solicitud.Headers.Add("Idempotency-Key", clave);
        }

        return await cliente.SendAsync(solicitud, Ct);
    }

    private static async Task<string?> Codigo(HttpResponseMessage respuesta) =>
        (string?)(await respuesta.Content.ReadFromJsonAsync<JsonObject>(Ct))!["codigo"];

    [Theory]
    [InlineData(null)]
    [InlineData("no-es-uuid")]
    public async Task SinClaveValida_400(string? clave)
    {
        using var respuesta = await Enviar(Cliente(), clave);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal("DESCRIPCION_INVALIDA", await Codigo(respuesta));
        Assert.Equal(0, _fabrica.Copiloto.Invocaciones);
    }

    [Fact]
    public async Task CA_001_16_ClaveRepetida_MismaCotizacionYUnaSolaLlamada()
    {
        var clave = Guid.NewGuid().ToString();
        var cliente = Cliente();

        using var primera = await Enviar(cliente, clave);
        using var segunda = await Enviar(cliente, clave);

        Assert.Equal(HttpStatusCode.Created, primera.StatusCode);
        Assert.Equal(HttpStatusCode.Created, segunda.StatusCode);
        var id1 = (string?)(await primera.Content.ReadFromJsonAsync<JsonObject>(Ct))!["id"];
        var id2 = (string?)(await segunda.Content.ReadFromJsonAsync<JsonObject>(Ct))!["id"];
        Assert.Equal(id1, id2);
        Assert.Equal(1, _fabrica.Copiloto.Invocaciones);
    }

    [Fact]
    public async Task ClaveRepetidaConOtraDescripcion_409()
    {
        var clave = Guid.NewGuid().ToString();
        var cliente = Cliente();

        using var primera = await Enviar(cliente, clave);
        using var segunda = await Enviar(cliente, clave, "otra cosa");

        Assert.Equal(HttpStatusCode.Conflict, segunda.StatusCode);
        Assert.Equal("IDEMPOTENCIA_EN_CONFLICTO", await Codigo(segunda));
    }

    [Fact]
    public async Task MismaClaveDeOtroUsuario_NoSeMezcla()
    {
        var clave = Guid.NewGuid().ToString();

        using var a = await Enviar(Cliente("usuario-a"), clave);
        using var b = await Enviar(Cliente("usuario-b"), clave);

        Assert.Equal(HttpStatusCode.Created, b.StatusCode);
        Assert.Equal(2, _fabrica.Copiloto.Invocaciones);
    }

    [Fact]
    public async Task CA_001_20_CuotaExcedida_429ConRetryAfter()
    {
        _fabrica.Cuotas.Limite = 1;
        var cliente = Cliente();

        using var permitida = await Enviar(cliente, Guid.NewGuid().ToString());
        using var excedida = await Enviar(cliente, Guid.NewGuid().ToString());

        Assert.Equal(HttpStatusCode.Created, permitida.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, excedida.StatusCode);
        Assert.Equal("LIMITE_EXCEDIDO", await Codigo(excedida));
        Assert.Equal(TimeSpan.FromSeconds(91), excedida.Headers.RetryAfter!.Delta);
        Assert.Equal(1, _fabrica.Copiloto.Invocaciones);
    }

    [Fact]
    public async Task TrasUnaFalla_LaMismaClaveSePuedeReintentar()
    {
        var clave = Guid.NewGuid().ToString();
        var cliente = Cliente();
        var original = _fabrica.Copiloto.Responder;
        _fabrica.Copiloto.Responder = _ => CorteLimpio.Application.Cotizaciones.Comun.ErroresAplicacion.CopilotoNoDisponible;

        using var fallida = await Enviar(cliente, clave);
        _fabrica.Copiloto.Responder = original;
        using var reintento = await Enviar(cliente, clave);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, fallida.StatusCode);
        Assert.Equal(HttpStatusCode.Created, reintento.StatusCode);
    }
}
