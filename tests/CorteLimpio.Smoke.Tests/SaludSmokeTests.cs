using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Xunit;

namespace CorteLimpio.Smoke.Tests;

public sealed class SaludSmokeTests
{
    private static readonly Uri? BaseUrl =
        Uri.TryCreate(Environment.GetEnvironmentVariable("SMOKE_BASE_URL"), UriKind.Absolute, out var uri) ? uri : null;

    private static readonly bool Obligatorio =
        string.Equals(Environment.GetEnvironmentVariable("SMOKE_OBLIGATORIO"), "true", StringComparison.OrdinalIgnoreCase);

    private static void RequiereEntorno()
    {
        Assert.False(Obligatorio && BaseUrl is null, "SMOKE_OBLIGATORIO=true exige una SMOKE_BASE_URL absoluta.");
        Assert.SkipWhen(BaseUrl is null, "SMOKE_BASE_URL no está definida; las pruebas de smoke corren después del despliegue.");
    }

    private static HttpClient Cliente(bool conUserAgent = true)
    {
        var cliente = new HttpClient { BaseAddress = BaseUrl, Timeout = TimeSpan.FromSeconds(10) };
        if (conUserAgent)
        {
            cliente.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("CorteLimpio-Smoke", "1.0"));
        }

        return cliente;
    }

    [Fact]
    public async Task Salud_RespondeOk()
    {
        RequiereEntorno();

        using var cliente = Cliente();
        using var respuesta = await cliente.GetAsync(new Uri("v1/salud", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("nosniff", respuesta.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", respuesta.Headers.GetValues("X-Frame-Options").Single());
        Assert.StartsWith("max-age=31536000", respuesta.Headers.GetValues("Strict-Transport-Security").Single(), StringComparison.Ordinal);
        Assert.Equal("default-src 'none'; frame-ancestors 'none'", respuesta.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Fact]
    public async Task Catalogo_SinToken_NoAutenticado()
    {
        RequiereEntorno();

        using var cliente = Cliente();
        using var respuesta = await cliente.GetAsync(new Uri("v1/catalogo", UriKind.Relative), TestContext.Current.CancellationToken);
        var cuerpo = await respuesta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        Assert.Contains("NO_AUTENTICADO", cuerpo, StringComparison.Ordinal);
    }

    private const int IntentosPropagacion = 6;
    private static readonly TimeSpan EsperaPropagacion = TimeSpan.FromSeconds(10);

    [Theory]
    [InlineData("GET", "v1/cotizaciones")]
    [InlineData("POST", "v1/cotizaciones/borradores")]
    [InlineData("GET", "v1/cotizaciones/01JF0000000000000000000001")]
    [InlineData("PUT", "v1/cotizaciones/01JF0000000000000000000001/partidas")]
    [InlineData("PUT", "v1/cotizaciones/01JF0000000000000000000001/archivo")]
    [InlineData("POST", "v1/cotizaciones/busquedas")]
    [InlineData("GET", "v1/cotizaciones/resumen")]
    [InlineData("GET", "v1/catalogo/personal")]
    [InlineData("POST", "v1/catalogo/materiales")]
    [InlineData("PUT", "v1/catalogo/materiales/vidrio/claro_6mm")]
    [InlineData("DELETE", "v1/catalogo/materiales/vidrio/claro_6mm")]
    [InlineData("POST", "v1/catalogo/ajustes-masivos")]
    [InlineData("GET", "v1/perfil")]
    [InlineData("PUT", "v1/perfil")]
    [InlineData("PUT", "v1/cotizaciones/01JF0000000000000000000001/cliente")]
    [InlineData("GET", "v1/cotizaciones/01JF0000000000000000000001/compartido")]
    [InlineData("PUT", "v1/cotizaciones/01JF0000000000000000000001/compartido")]
    [InlineData("DELETE", "v1/cotizaciones/01JF0000000000000000000001/compartido")]
    public async Task Cotizaciones_SinToken_NoAutenticado(string metodo, string ruta)
    {
        RequiereEntorno();

        using var cliente = Cliente();
        var estado = HttpStatusCode.Forbidden;
        for (var intento = 0; intento < IntentosPropagacion && estado == HttpStatusCode.Forbidden; intento++)
        {
            if (intento > 0)
            {
                await Task.Delay(EsperaPropagacion, TestContext.Current.CancellationToken);
            }

            using var solicitud = new HttpRequestMessage(new HttpMethod(metodo), new Uri(ruta, UriKind.Relative))
            {
                Content = metodo is "GET" or "DELETE" ? null : new StringContent("{}", Encoding.UTF8, "application/json")
            };
            solicitud.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
            using var respuesta = await cliente.SendAsync(solicitud, TestContext.Current.CancellationToken);
            estado = respuesta.StatusCode;
        }

        Assert.Equal(HttpStatusCode.Unauthorized, estado);
    }

    [Fact]
    public async Task EnlacePublico_TokenInexistente_NoDisponibleSinIndexar()
    {
        RequiereEntorno();

        using var cliente = Cliente();
        var ruta = new Uri("v1/publico/cotizaciones/" + new string('A', 43), UriKind.Relative);
        HttpResponseMessage? respuesta = null;
        try
        {
            for (var intento = 0; intento < IntentosPropagacion; intento++)
            {
                if (intento > 0)
                {
                    await Task.Delay(EsperaPropagacion, TestContext.Current.CancellationToken);
                }

                respuesta?.Dispose();
                respuesta = await cliente.GetAsync(ruta, TestContext.Current.CancellationToken);
                if (respuesta.StatusCode != HttpStatusCode.Forbidden)
                {
                    break;
                }
            }

            var cuerpo = await respuesta!.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
            Assert.Contains("ENLACE_NO_DISPONIBLE", cuerpo, StringComparison.Ordinal);
            Assert.Equal("noindex, nofollow, noarchive", respuesta.Headers.GetValues("X-Robots-Tag").Single());
            Assert.Equal("no-referrer", respuesta.Headers.GetValues("Referrer-Policy").Single());
        }
        finally
        {
            respuesta?.Dispose();
        }
    }

    [Fact]
    public async Task TokenFalsificado_NoAutenticado()
    {
        RequiereEntorno();

        static string Base64Url(string texto) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(texto)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var token = string.Join(
            '.',
            Base64Url("{\"alg\":\"RS256\",\"kid\":\"falsa\"}"),
            Base64Url($"{{\"sub\":\"intruso\",\"token_use\":\"access\",\"exp\":{DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds()}}}"),
            Base64Url("firma-invalida"));
        using var cliente = Cliente();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var respuesta = await cliente.GetAsync(new Uri("v1/catalogo", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task Waf_SinUserAgent_Bloquea()
    {
        RequiereEntorno();

        using var cliente = Cliente(conUserAgent: false);
        using var respuesta = await cliente.GetAsync(new Uri("v1/salud", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }
}
