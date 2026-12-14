using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using System.Text.Encodings.Web;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Tests.Dobles;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Catalogo.Personal;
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

    public CatalogoPersonalEnMemoria Personal { get; } = new();

    public PerfilesEnMemoria Perfiles { get; } = new();

    public CompartidosEnMemoria Compartidos => _compartidos ??= new CompartidosEnMemoria(Cotizaciones.Datos);

    private CompartidosEnMemoria? _compartidos;

    public ConversacionesEnMemoria Conversaciones => _conversaciones ??= new ConversacionesEnMemoria(Cotizaciones);

    private ConversacionesEnMemoria? _conversaciones;

    public CargasEnMemoria Cargas { get; } = new();

    public CopilotoConversacionProgramable CopilotoConversacion { get; } = new();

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
            servicios.RemoveAll<ICatalogoPersonalRepository>();
            servicios.AddSingleton<ICatalogoPersonalRepository>(Personal);
            servicios.RemoveAll<IAlmacenIdempotencia>();
            servicios.RemoveAll<IControlCuotas>();
            servicios.AddSingleton<IAlmacenIdempotencia>(Idempotencia);
            servicios.AddSingleton<IControlCuotas>(Cuotas);
            servicios.RemoveAll<IPerfilTallerRepository>();
            servicios.RemoveAll<ICompartidoRepository>();
            servicios.RemoveAll<IGeneradorToken>();
            servicios.AddSingleton<IPerfilTallerRepository>(Perfiles);
            servicios.AddSingleton<ICompartidoRepository>(Compartidos);
            servicios.AddSingleton<IGeneradorToken>(new GeneradorTokenSecuencial());
            servicios.RemoveAll<IConversacionRepository>();
            servicios.RemoveAll<IAlmacenCargas>();
            servicios.RemoveAll<IRegistroCargas>();
            servicios.RemoveAll<ICopilotoConversacion>();
            servicios.AddSingleton<IConversacionRepository>(Conversaciones);
            servicios.AddSingleton<IAlmacenCargas>(Cargas);
            servicios.AddSingleton<IRegistroCargas>(Cargas);
            servicios.AddSingleton<ICopilotoConversacion>(CopilotoConversacion);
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

    internal Dictionary<(string, string), Cotizacion> Datos => _datos;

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

    public int Consumidas => _consumidas;

    public AmbitoCuota? UltimoAmbito { get; private set; }

    public Task<ResultadoCuota> ConsumirAsync(string propietarioId, int unidades, AmbitoCuota ambito, CancellationToken cancellationToken)
    {
        UltimoAmbito = ambito;
        return Task.FromResult(Interlocked.Add(ref _consumidas, unidades) <= Limite
            ? new ResultadoCuota(true, TimeSpan.Zero)
            : new ResultadoCuota(false, TimeSpan.FromSeconds(90.2)));
    }
}

public sealed class CatalogoPersonalEnMemoria : ICatalogoPersonalRepository
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<(string, CategoriaMaterial, string), RegistroPersonal> _datos = new();

    public int Escrituras { get; private set; }

    public int NoProcesadosEnPrimerLote { get; set; }

    private int _lotes;

    public IReadOnlyList<(string Propietario, RegistroPersonal Registro)> Todo => [.. _datos.Select(d => (d.Key.Item1, d.Value))];

    public Task<IReadOnlyList<RegistroPersonal>> ObtenerAsync(string propietarioId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<RegistroPersonal>>([.. _datos.Where(d => d.Key.Item1 == propietarioId).Select(d => d.Value)]);

    public Task<bool> CrearAsync(string propietarioId, RegistroPersonal registro, CancellationToken cancellationToken)
    {
        var creado = _datos.TryAdd((propietarioId, registro.Categoria, registro.Clave), registro);
        Escrituras += creado ? 1 : 0;
        return Task.FromResult(creado);
    }

    public Task GuardarAsync(string propietarioId, RegistroPersonal registro, CancellationToken cancellationToken)
    {
        Escrituras++;
        _datos[(propietarioId, registro.Categoria, registro.Clave)] = registro;
        return Task.CompletedTask;
    }

    public Task<bool> BorrarAsync(string propietarioId, CategoriaMaterial categoria, string clave, CancellationToken cancellationToken)
    {
        var borrado = _datos.TryRemove((propietarioId, categoria, clave), out _);
        Escrituras += borrado ? 1 : 0;
        return Task.FromResult(borrado);
    }

    public Task<bool> RenombrarAsync(string propietarioId, string claveAnterior, RegistroPersonal nuevo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(nuevo);
        if (!_datos.TryAdd((propietarioId, nuevo.Categoria, nuevo.Clave), nuevo))
        {
            return Task.FromResult(false);
        }

        if (!_datos.TryRemove((propietarioId, nuevo.Categoria, claveAnterior), out _))
        {
            _datos.TryRemove((propietarioId, nuevo.Categoria, nuevo.Clave), out _);
            return Task.FromResult(false);
        }

        Escrituras++;
        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<OperacionLote>> EscribirLoteAsync(
        string propietarioId,
        IReadOnlyList<OperacionLote> operaciones,
        CancellationToken cancellationToken)
    {
        var noProcesados = ++_lotes == 1 ? NoProcesadosEnPrimerLote : 0;
        var escritas = operaciones.Take(operaciones.Count - noProcesados).ToList();
        foreach (var operacion in escritas)
        {
            Escrituras++;
            if (operacion.Guardar is { } registro)
            {
                _datos[(propietarioId, registro.Categoria, registro.Clave)] = registro;
            }
            else
            {
                _datos.TryRemove((propietarioId, operacion.Categoria, operacion.Clave), out _);
            }
        }

        return Task.FromResult<IReadOnlyList<OperacionLote>>([.. operaciones.Skip(escritas.Count)]);
    }
}
