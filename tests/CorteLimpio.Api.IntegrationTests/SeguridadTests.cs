using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using CorteLimpio.Api.Seguridad;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace CorteLimpio.Api.IntegrationTests;

public sealed class SeguridadTests : IDisposable
{
    private readonly FabricaApi _fabrica = new() { UsarJwt = true };

    public void Dispose() => _fabrica.Dispose();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Token(
        string sub = "usuario-a",
        string tokenUse = "access",
        string clienteId = FabricaApi.ClienteId,
        string emisor = FabricaApi.Emisor,
        DateTime? expira = null,
        SecurityKey? llave = null)
    {
        var ahora = DateTime.UtcNow;
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = emisor,
            NotBefore = ahora.AddMinutes(-10),
            IssuedAt = ahora.AddMinutes(-10),
            Expires = expira ?? ahora.AddMinutes(30),
            Claims = new Dictionary<string, object>
            {
                ["sub"] = sub,
                ["token_use"] = tokenUse,
                ["client_id"] = clienteId,
                ["scope"] = "openid email"
            },
            SigningCredentials = new SigningCredentials(llave ?? FabricaApi.Llave, SecurityAlgorithms.RsaSha256)
        });
    }

    private HttpClient Cliente(string? token)
    {
        var cliente = _fabrica.CrearCliente();
        if (token is not null)
        {
            cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return cliente;
    }

    private static async Task AssertNoAutenticado(HttpResponseMessage respuesta)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<JsonObject>(Ct);
        Assert.Equal("NO_AUTENTICADO", (string?)cuerpo!["codigo"]);
    }

    [Fact]
    public async Task TokenDeAccesoValido_Permite()
    {
        using var respuesta = await Cliente(Token()).GetAsync(new Uri("/v1/catalogo", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
    }

    [Fact]
    public async Task CA_001_15_SubDelTokenAislaCotizaciones()
    {
        using var creada = await Cliente(Token("usuario-a")).PostAsJsonAsync("/v1/cotizaciones/borradores", new { descripcion = "ventana" }, Ct);
        var id = (string)(await creada.Content.ReadFromJsonAsync<JsonObject>(Ct))!["id"]!;

        using var propia = await Cliente(Token("usuario-a")).GetAsync(new Uri($"/v1/cotizaciones/{id}", UriKind.Relative), Ct);
        using var ajena = await Cliente(Token("usuario-b")).GetAsync(new Uri($"/v1/cotizaciones/{id}", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.OK, propia.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, ajena.StatusCode);
    }

    public static TheoryData<string?> TokensInvalidos()
    {
        using var otroPar = System.Security.Cryptography.RSA.Create(2048);
        var otraLlave = new RsaSecurityKey(otroPar) { KeyId = "otra" };
        return
        [
            (string?)null,
            "no-es-un-jwt",
            Token(expira: DateTime.UtcNow.AddMinutes(-5)),
            Token(emisor: "https://cognito-idp.us-east-2.amazonaws.com/us-east-2_Otro"),
            Token(tokenUse: "id"),
            Token(clienteId: "otro-cliente"),
            Token(sub: " "),
            Token(llave: otraLlave)
        ];
    }

    [Theory]
    [MemberData(nameof(TokensInvalidos))]
    public async Task CA_001_14_TokenAusenteOInvalido_NoAutenticado(string? token)
    {
        using var respuesta = await Cliente(token).GetAsync(new Uri("/v1/catalogo", UriKind.Relative), Ct);

        await AssertNoAutenticado(respuesta);
    }

    [Fact]
    public async Task Salud_NoRequiereToken()
    {
        using var respuesta = await Cliente(null).GetAsync(new Uri("/v1/salud", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
    }

    [Fact]
    public async Task EncabezadosDeSeguridad_EnTodasLasRespuestas()
    {
        using var respuesta = await Cliente(null).GetAsync(new Uri("/v1/salud", UriKind.Relative), Ct);

        Assert.Equal("nosniff", respuesta.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", respuesta.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("no-referrer", respuesta.Headers.GetValues("Referrer-Policy").Single());
        Assert.Contains("max-age=31536000", respuesta.Headers.GetValues("Strict-Transport-Security").Single(), StringComparison.Ordinal);
        Assert.Contains("default-src 'none'", respuesta.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
        Assert.True(respuesta.Headers.CacheControl!.NoStore);
    }

    [Theory]
    [InlineData("/v1/cotizaciones/borradores", "POST", "DESCRIPCION_INVALIDA")]
    [InlineData("/v1/cotizaciones/01JF0000000000000000000001/partidas", "PUT", "PARTIDAS_INVALIDAS")]
    public async Task NFR_T_10_CuerpoMayorA16KB_400(string ruta, string metodo, string codigo)
    {
        var json = $$"""{"descripcion":"{{new string('a', EncabezadosSeguridad.LimiteCuerpoBytes)}}"}""";
        using var solicitud = new HttpRequestMessage(new HttpMethod(metodo), ruta)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

        using var respuesta = await Cliente(Token()).SendAsync(solicitud, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<JsonObject>(Ct);
        Assert.Equal(codigo, (string?)cuerpo!["codigo"]);
    }

    [Fact]
    public async Task CuerpoDentroDelLimite_SePermite()
    {
        using var respuesta = await Cliente(Token()).PostAsJsonAsync(
            "/v1/cotizaciones/borradores", new { descripcion = new string('a', 2000) }, Ct);

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
    }

    [Fact]
    public void FueraDeDesarrolloSinCognito_NoArranca()
    {
        using var fabrica = new FabricaApi { ConfigurarCognito = false };

        var error = Assert.ThrowsAny<Exception>(() => fabrica.CreateClient());
        Assert.Contains("COGNITO_AUTHORITY", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task DesarrolloSinCognito_UsaUsuarioLocal()
    {
        using var fabrica = new FabricaApi { ConfigurarCognito = false, Entorno = "Development", UsarJwt = true };

        using var respuesta = await fabrica.CreateClient().GetAsync(new Uri("/v1/catalogo", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
    }

    [Fact]
    public void EsTokenDeAcceso_ValidaClaims()
    {
        Assert.False(AutenticacionCognito.EsTokenDeAcceso(null, FabricaApi.ClienteId));
    }
}
