using System.Net;
using Xunit;

namespace CorteLimpio.Smoke.Tests;

public sealed class SaludSmokeTests
{
    private static readonly Uri? BaseUrl =
        Uri.TryCreate(Environment.GetEnvironmentVariable("SMOKE_BASE_URL"), UriKind.Absolute, out var uri) ? uri : null;

    [Fact]
    public async Task Salud_RespondeOk()
    {
        Assert.SkipWhen(BaseUrl is null, "SMOKE_BASE_URL no está definida; las pruebas de smoke corren después del despliegue.");

        using var cliente = new HttpClient { BaseAddress = BaseUrl, Timeout = TimeSpan.FromSeconds(10) };
        using var respuesta = await cliente.GetAsync(new Uri("v1/salud", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
    }

    [Fact]
    public async Task Catalogo_SinToken_NoAutenticado()
    {
        Assert.SkipWhen(BaseUrl is null, "SMOKE_BASE_URL no está definida; las pruebas de smoke corren después del despliegue.");

        using var cliente = new HttpClient { BaseAddress = BaseUrl, Timeout = TimeSpan.FromSeconds(10) };
        using var respuesta = await cliente.GetAsync(new Uri("v1/catalogo", UriKind.Relative), TestContext.Current.CancellationToken);
        var cuerpo = await respuesta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        Assert.Contains("NO_AUTENTICADO", cuerpo, StringComparison.Ordinal);
    }
}
