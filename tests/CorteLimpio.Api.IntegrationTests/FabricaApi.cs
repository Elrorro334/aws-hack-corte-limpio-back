using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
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
    public const string Emisor = "https://cognito-idp.us-east-2.amazonaws.com/us-east-2_Prueba";
    public const string ClienteId = "cliente-prueba";

    private static readonly RSA ParLlaves = RSA.Create(2048);

    public static readonly RsaSecurityKey Llave = new(ParLlaves) { KeyId = "llave-prueba" };

    public bool UsarJwt { get; set; }

    public IdempotenciaEnMemoria Idempotencia { get; } = new();

    public CuotasProgramables Cuotas { get; } = new();

    public HttpClient CrearCliente(bool claveAutomatica = true) =>
        claveAutomatica ? CreateDefaultClient(new ClaveIdempotenciaAutomatica()) : CreateClient();

    public bool ConfigurarCognito { get; set; } = true;

    public string Entorno { get; set; } = "Testing";

    public CopilotoProgramable Copiloto { get; } = new();

    public CotizacionesEnMemoria Cotizaciones { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseEnvironment(Entorno);
        builder.UseSetting("BEDROCK_MODEL_ID", "modelo-prueba");
        builder.UseSetting("TABLE_NAME", "tabla-prueba");
        builder.UseSetting("CACHE_TABLE_NAME", "cache-pruebas");
        builder.UseSetting("IVA_TASA", "0.16");
        builder.UseSetting("CORS_ORIGINS", OrigenPermitido);
        builder.UseSetting("USUARIO_DESARROLLO", "usuario-dev");
        if (ConfigurarCognito)
        {
            builder.UseSetting("COGNITO_AUTHORITY", Emisor);
            builder.UseSetting("COGNITO_CLIENT_ID", ClienteId);
        }

        builder.ConfigureTestServices(servicios =>
        {
            servicios.RemoveAll<ICopilotoCotizacion>();
            servicios.RemoveAll<ICotizacionRepository>();
            servicios.RemoveAll<ICatalogoRepository>();
            servicios.AddSingleton<ICopilotoCotizacion>(Copiloto);
            servicios.AddSingleton<ICotizacionRepository>(Cotizaciones);
            servicios.AddSingleton<ICatalogoRepository, CatalogoFijo>();
            servicios.RemoveAll<IAlmacenIdempotencia>();
            servicios.RemoveAll<IControlCuotas>();
            servicios.AddSingleton<IAlmacenIdempotencia>(Idempotencia);
            servicios.AddSingleton<IControlCuotas>(Cuotas);
            if (UsarJwt)
            {
                servicios.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, opciones =>
                {
                    var configuracion = new OpenIdConnectConfiguration { Issuer = Emisor };
                    configuracion.SigningKeys.Add(Llave);
                    opciones.Authority = null;
                    opciones.Configuration = configuracion;
                });
                return;
            }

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

    public int Llamadas { get; private set; }

    public void ReiniciarContador() => Llamadas = 0;

    public Task<Cotizacion?> ObtenerAsync(string propietarioId, string id, CancellationToken cancellationToken)
    {
        Llamadas++;
        return FallarCon is not null
            ? Task.FromException<Cotizacion?>(FallarCon)
            : Task.FromResult(_datos.GetValueOrDefault((propietarioId, id)));
    }

    public Task AgregarAsync(Cotizacion cotizacion, CancellationToken cancellationToken)
    {
        Llamadas++;
        _datos[(cotizacion.PropietarioId, cotizacion.Id)] = cotizacion;
        return Task.CompletedTask;
    }

    public Task ActualizarAsync(Cotizacion cotizacion, CancellationToken cancellationToken) => AgregarAsync(cotizacion, cancellationToken);

    public Task<PaginaCotizaciones> ListarAsync(
        string propietarioId,
        bool archivadas,
        int limite,
        string? idDesde,
        CancellationToken cancellationToken)
    {
        Llamadas++;
        if (FallarCon is not null)
        {
            return Task.FromException<PaginaCotizaciones>(FallarCon);
        }

        var coincidentes = _datos.Values
            .Where(c => string.Equals(c.PropietarioId, propietarioId, StringComparison.Ordinal)
                && c.EstaArchivada == archivadas
                && (idDesde is null || string.CompareOrdinal(c.Id, idDesde) < 0))
            .OrderByDescending(c => c.Id, StringComparer.Ordinal)
            .Take(limite + 1)
            .ToList();

        var hayMas = coincidentes.Count > limite;
        var pagina = coincidentes.Take(limite).Select(ResumenCotizacion.Desde).ToList();
        var ultimoId = hayMas ? pagina[^1].Id : null;

        return Task.FromResult(new PaginaCotizaciones(pagina, ultimoId, hayMas));
    }

    public Task<bool> GuardarArchivoAsync(
        string propietarioId,
        string id,
        DateTimeOffset? archivadaEn,
        DateTimeOffset actualizadaEn,
        CancellationToken cancellationToken)
    {
        Llamadas++;
        if (FallarCon is not null)
        {
            return Task.FromException<bool>(FallarCon);
        }

        if (!_datos.TryGetValue((propietarioId, id), out var actual))
        {
            return Task.FromResult(false);
        }

        _datos[(propietarioId, id)] = Cotizacion.Rehidratar(
            actual.Id,
            actual.PropietarioId,
            actual.Estado,
            actual.Cliente,
            actual.Descripcion,
            actual.Partidas,
            actual.Totales,
            actual.CreadaEn,
            actualizadaEn,
            archivadaEn);

        return Task.FromResult(true);
    }

    public List<int> TamanosLeidos { get; } = [];

    public Task<LecturaCotizaciones> LeerAsync(
        string propietarioId,
        RangoUlid? rango,
        string? idDesde,
        int tamano,
        CancellationToken cancellationToken)
    {
        Llamadas++;
        if (FallarCon is not null)
        {
            return Task.FromException<LecturaCotizaciones>(FallarCon);
        }

        TamanosLeidos.Add(tamano);
        var restantes = _datos.Values
            .Where(c => string.Equals(c.PropietarioId, propietarioId, StringComparison.Ordinal)
                && (rango is null || rango.Contiene(c.Id))
                && (idDesde is null || string.CompareOrdinal(c.Id, idDesde) < 0))
            .OrderByDescending(c => c.Id, StringComparer.Ordinal)
            .ToList();

        var pagina = restantes.Take(tamano).ToList();
        var siguiente = restantes.Count > tamano ? pagina[^1].Id : null;
        return Task.FromResult(new LecturaCotizaciones(pagina, siguiente));
    }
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

internal sealed class ClaveIdempotenciaAutomatica : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Method == HttpMethod.Post && !request.Headers.Contains("Idempotency-Key"))
        {
            request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        }

        return base.SendAsync(request, cancellationToken);
    }
}

public sealed class IdempotenciaEnMemoria : IAlmacenIdempotencia
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<(string, string), RegistroIdempotencia> _datos = new();

    public Task<RegistroIdempotencia?> ReservarAsync(string propietarioId, string clave, string huella, CancellationToken cancellationToken) =>
        Task.FromResult(_datos.TryAdd((propietarioId, clave), new RegistroIdempotencia(huella, null))
            ? null
            : _datos[(propietarioId, clave)]);

    public Task CompletarAsync(string propietarioId, string clave, string cotizacionId, CancellationToken cancellationToken)
    {
        _datos[(propietarioId, clave)] = _datos[(propietarioId, clave)] with { CotizacionId = cotizacionId };
        return Task.CompletedTask;
    }

    public Task LiberarAsync(string propietarioId, string clave, CancellationToken cancellationToken)
    {
        if (_datos.TryGetValue((propietarioId, clave), out var registro) && registro.CotizacionId is null)
        {
            _datos.TryRemove((propietarioId, clave), out _);
        }

        return Task.CompletedTask;
    }
}

public sealed class CuotasProgramables : IControlCuotas
{
    private int _consumidas;

    public int Limite { get; set; } = int.MaxValue;

    public Task<ResultadoCuota> ConsumirAsync(string propietarioId, CancellationToken cancellationToken) =>
        Task.FromResult(Interlocked.Increment(ref _consumidas) <= Limite
            ? new ResultadoCuota(true, TimeSpan.Zero)
            : new ResultadoCuota(false, TimeSpan.FromSeconds(90.2)));
}
