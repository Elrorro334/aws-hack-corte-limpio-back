using System.Security.Claims;
using System.Text.Encodings.Web;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Cotizaciones;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CorteLimpio.Api.IntegrationTests;

public sealed class FabricaApi : WebApplicationFactory<Program>
{
    public const string EncabezadoUsuario = "X-Usuario-Prueba";
    public const string OrigenPermitido = "https://app.example.com";

    public string Entorno { get; set; } = "Testing";

    public CopilotoProgramable Copiloto { get; } = new();

    public CotizacionesEnMemoria Cotizaciones { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseEnvironment(Entorno);
        builder.UseSetting("BEDROCK_MODEL_ID", "modelo-prueba");
        builder.UseSetting("TABLE_NAME", "tabla-prueba");
        builder.UseSetting("IVA_TASA", "0.16");
        builder.UseSetting("CORS_ORIGINS", OrigenPermitido);
        builder.UseSetting("USUARIO_DESARROLLO", "usuario-dev");

        builder.ConfigureTestServices(servicios =>
        {
            servicios.RemoveAll<ICopilotoCotizacion>();
            servicios.RemoveAll<ICotizacionRepository>();
            servicios.RemoveAll<ICatalogoRepository>();
            servicios.AddSingleton<ICopilotoCotizacion>(Copiloto);
            servicios.AddSingleton<ICotizacionRepository>(Cotizaciones);
            servicios.AddSingleton<ICatalogoRepository, CatalogoFijo>();
            servicios.AddAuthentication(EsquemaPrueba.Nombre)
                .AddScheme<AuthenticationSchemeOptions, EsquemaPrueba>(EsquemaPrueba.Nombre, _ => { });
        });
    }
}

internal sealed class EsquemaPrueba(
    IOptionsMonitor<AuthenticationSchemeOptions> opciones,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(opciones, logger, encoder)
{
    public const string Nombre = "Prueba";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var usuario = Request.Headers[FabricaApi.EncabezadoUsuario].ToString();
        if (string.IsNullOrWhiteSpace(usuario))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var identidad = new ClaimsIdentity([new Claim("sub", usuario)], Nombre);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identidad), Nombre)));
    }
}

public sealed class CopilotoProgramable : ICopilotoCotizacion
{
    public Func<string, Result<IReadOnlyList<EspecificacionPartida>>> Responder { get; set; } = _ =>
        Result.Exito<IReadOnlyList<EspecificacionPartida>>(
        [
            new EspecificacionPartida(
                TipoPieza.VentanaCorrediza,
                Medida.EnMilimetros(1500).Valor,
                Medida.EnMilimetros(1200).Valor,
                2,
                "linea_2",
                "natural",
                "claro_6mm",
                null,
                []),
            new EspecificacionPartida(TipoPieza.CancelBano, Medida.EnMilimetros(1200).Valor, null, 1, "linea_2", "natural", "claro_6mm", null, [])
        ]);

    public int Invocaciones { get; private set; }

    public Task<Result<IReadOnlyList<EspecificacionPartida>>> InterpretarAsync(
        string descripcion,
        CatalogoPrecios catalogo,
        CancellationToken cancellationToken)
    {
        Invocaciones++;
        return Task.FromResult(Responder(descripcion));
    }
}

public sealed class CotizacionesEnMemoria : ICotizacionRepository
{
    private readonly Dictionary<(string, string), Cotizacion> _datos = [];

    public Exception? FallarCon { get; set; }

    public Task<Cotizacion?> ObtenerAsync(string propietarioId, string id, CancellationToken cancellationToken) =>
        FallarCon is not null ? Task.FromException<Cotizacion?>(FallarCon) : Task.FromResult(_datos.GetValueOrDefault((propietarioId, id)));

    public Task AgregarAsync(Cotizacion cotizacion, CancellationToken cancellationToken)
    {
        _datos[(cotizacion.PropietarioId, cotizacion.Id)] = cotizacion;
        return Task.CompletedTask;
    }

    public Task ActualizarAsync(Cotizacion cotizacion, CancellationToken cancellationToken) => AgregarAsync(cotizacion, cancellationToken);
}

internal sealed class CatalogoFijo : ICatalogoRepository
{
    public Task<CatalogoPrecios> ObtenerAsync(CancellationToken cancellationToken) => Task.FromResult(new CatalogoPrecios(
    [
        Material.Crear("claro_6mm", "Vidrio claro 6 mm", CategoriaMaterial.Vidrio, Unidad.M2, Dinero.Mxn(450m)),
        Material.Crear("linea_2_natural", "Perfil línea 2 natural", CategoriaMaterial.Perfil, Unidad.Ml, Dinero.Mxn(180m)),
        Material.Crear("ventana_corrediza", "Mano de obra ventana corrediza", CategoriaMaterial.ManoObra, Unidad.Pieza, Dinero.Mxn(600m)),
        Material.Crear("cancel_bano", "Mano de obra cancel de baño", CategoriaMaterial.ManoObra, Unidad.Pieza, Dinero.Mxn(900m))
    ]));
}
