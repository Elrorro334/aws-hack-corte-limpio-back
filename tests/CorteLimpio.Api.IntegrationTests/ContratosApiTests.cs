using System.Net;
using System.Security.Claims;
using System.Text;
using CorteLimpio.Api.Cotizaciones;
using CorteLimpio.Api.Errores;
using CorteLimpio.Api.Seguridad;
using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Cotizaciones.ActualizarPartidas;
using CorteLimpio.Application.Cotizaciones.CambiarArchivo;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Application.Cotizaciones.GenerarBorrador;
using CorteLimpio.Application.Cotizaciones.ListarCotizaciones;
using CorteLimpio.Application.Cotizaciones.ObtenerCotizacion;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using NSubstitute;
using Xunit;

namespace CorteLimpio.Api.IntegrationTests;

public sealed class ContratosApiTests : IDisposable
{
    private readonly FabricaApi _fabrica = new() { UsarJwt = true };

    public void Dispose() => _fabrica.Dispose();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class Entorno(string nombre) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = nombre;
        public string ApplicationName { get; set; } = "pruebas";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static IConfiguration Configuracion(params (string Clave, string Valor)[] valores) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(valores.Select(v => new KeyValuePair<string, string?>(v.Clave, v.Valor)))
            .Build();

    private JwtBearerOptions OpcionesJwt()
    {
        _ = _fabrica.Server;
        return _fabrica.Services.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(JwtBearerDefaults.AuthenticationScheme);
    }

    [Fact]
    public void Jwt_ValidacionEstricta()
    {
        var opciones = OpcionesJwt();
        var parametros = opciones.TokenValidationParameters;

        Assert.True(opciones.RequireHttpsMetadata);
        Assert.False(opciones.MapInboundClaims);
        Assert.True(parametros.ValidateIssuer);
        Assert.Equal(FabricaApi.Emisor, parametros.ValidIssuer);
        Assert.False(parametros.ValidateAudience);
        Assert.True(parametros.ValidateLifetime);
        Assert.True(parametros.RequireExpirationTime);
        Assert.True(parametros.RequireSignedTokens);
        Assert.True(parametros.ValidateIssuerSigningKey);
        Assert.Equal([SecurityAlgorithms.RsaSha256], parametros.ValidAlgorithms);
        Assert.Equal(AutenticacionCognito.ToleranciaReloj, parametros.ClockSkew);
        Assert.Equal("sub", parametros.NameClaimType);
    }

    [Theory]
    [InlineData("id", FabricaApi.ClienteId, false)]
    [InlineData("access", "otro-cliente", false)]
    [InlineData("access", FabricaApi.ClienteId, true)]
    public async Task Jwt_SoloAceptaTokensDeAccesoDelCliente(string uso, string cliente, bool aceptado)
    {
        var opciones = OpcionesJwt();
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("token_use", uso), new Claim("client_id", cliente), new Claim("sub", "usuario-a")], "jwt"));
        var contexto = new TokenValidatedContext(
            new DefaultHttpContext(),
            new AuthenticationScheme(JwtBearerDefaults.AuthenticationScheme, null, typeof(JwtBearerHandler)),
            opciones)
        {
            Principal = principal
        };

        await opciones.Events.OnTokenValidated(contexto);

        if (aceptado)
        {
            Assert.Null(contexto.Result);
        }
        else
        {
            Assert.Equal("El token no es de acceso para este cliente.", contexto.Result!.Failure!.Message);
        }
    }

    [Fact]
    public void Cognito_EmisorSinHttps_NoArranca()
    {
        var error = Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddAutenticacionCognito(
            Configuracion(("COGNITO_AUTHORITY", "http://cognito.example.com"), ("COGNITO_CLIENT_ID", "c")),
            new Entorno(Environments.Production)));

        Assert.Equal("La variable COGNITO_AUTHORITY debe ser una URL https absoluta.", error.Message);
    }

    [Theory]
    [InlineData("COGNITO_AUTHORITY", FabricaApi.Emisor)]
    [InlineData("COGNITO_CLIENT_ID", "c")]
    public void Cognito_ConfiguracionIncompletaFueraDeDesarrollo_NoArranca(string clave, string valor) =>
        Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddAutenticacionCognito(
            Configuracion((clave, valor)), new Entorno(Environments.Production)));

    [Fact]
    public void Cognito_ArgumentosNulos_Lanzan()
    {
        Assert.Throws<ArgumentNullException>(() => new ServiceCollection().AddAutenticacionCognito(null!, new Entorno("Testing")));
        Assert.Throws<ArgumentNullException>(() => new ServiceCollection().AddAutenticacionCognito(Configuracion(), null!));
    }

    [Fact]
    public async Task Cognito_DesarrolloSinConfiguracion_RegistraAutenticacionSinEsquemaJwt()
    {
        var servicios = new ServiceCollection().AddLogging()
            .AddAutenticacionCognito(Configuracion(), new Entorno(Environments.Development));
        using var proveedor = servicios.BuildServiceProvider();

        var esquemas = await proveedor.GetRequiredService<IAuthenticationSchemeProvider>().GetAllSchemesAsync();

        Assert.Empty(esquemas);
    }

    [Fact]
    public async Task Cors_AnunciaSoloMetodosYEncabezadosDelContrato()
    {
        using var solicitud = new HttpRequestMessage(HttpMethod.Options, "/v1/cotizaciones/borradores");
        solicitud.Headers.Add("Origin", FabricaApi.OrigenPermitido);
        solicitud.Headers.Add("Access-Control-Request-Method", "POST");
        solicitud.Headers.Add("Access-Control-Request-Headers", "authorization,content-type,idempotency-key");

        using var respuesta = await _fabrica.CreateClient().SendAsync(solicitud, Ct);

        Assert.Equal("GET,POST,PUT", string.Join(",", respuesta.Headers.GetValues("Access-Control-Allow-Methods")));
        Assert.Equal(
            "Authorization,Content-Type,Idempotency-Key",
            string.Join(",", respuesta.Headers.GetValues("Access-Control-Allow-Headers")));
        Assert.Equal("3600", respuesta.Headers.GetValues("Access-Control-Max-Age").Single());
    }

    [Fact]
    public async Task Cors_VariosOrigenesSeparadosPorComa()
    {
        using var fabrica = _fabrica.WithWebHostBuilder(b =>
            b.UseSetting("CORS_ORIGINS", $"https://otro.example.com, ,{FabricaApi.OrigenPermitido} "));
        using var solicitud = new HttpRequestMessage(HttpMethod.Options, "/v1/cotizaciones/borradores");
        solicitud.Headers.Add("Origin", FabricaApi.OrigenPermitido);
        solicitud.Headers.Add("Access-Control-Request-Method", "POST");

        using var respuesta = await fabrica.CreateClient().SendAsync(solicitud, Ct);

        Assert.Equal(FabricaApi.OrigenPermitido, respuesta.Headers.GetValues("Access-Control-Allow-Origin").Single());
    }

    [Fact]
    public async Task EncabezadoCorp_SameOrigin()
    {
        using var respuesta = await _fabrica.CreateClient().GetAsync("/v1/salud", Ct);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("same-origin", respuesta.Headers.GetValues("Cross-Origin-Resource-Policy").Single());
    }

    [Theory]
    [InlineData("Development", HttpStatusCode.OK)]
    [InlineData("Testing", HttpStatusCode.NotFound)]
    public async Task OpenApi_SoloEnDesarrollo(string entorno, HttpStatusCode esperado)
    {
        using var fabrica = new FabricaApi { Entorno = entorno, ConfigurarCognito = entorno != "Development" };

        using var respuesta = await fabrica.CreateClient().GetAsync("/openapi/v1.json", Ct);

        Assert.Equal(esperado, respuesta.StatusCode);
    }

    [Fact]
    public async Task LimiteCuerpo_CuerpoExactoEnElLimite_SePermite()
    {
        var json = "{\"descripcion\":\"2 ventanas\"}";
        var cuerpo = json + new string(' ', EncabezadosSeguridad.LimiteCuerpoBytes - Encoding.UTF8.GetByteCount(json));
        using var _fabricaSinJwt = new FabricaApi();
        using var cliente = _fabricaSinJwt.CrearCliente();
        cliente.DefaultRequestHeaders.Add(FabricaApi.EncabezadoUsuario, "usuario-a");
        using var contenido = new StringContent(cuerpo, Encoding.UTF8, "application/json");

        using var respuesta = await cliente.PostAsync("/v1/cotizaciones/borradores", contenido, Ct);

        Assert.Equal(EncabezadosSeguridad.LimiteCuerpoBytes, contenido.Headers.ContentLength);
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
    }

    private sealed class LimiteServidor(bool soloLectura) : IHttpMaxRequestBodySizeFeature
    {
        public bool IsReadOnly { get; } = soloLectura;
        public long? MaxRequestBodySize { get; set; }
    }

    [Theory]
    [InlineData(false, 10L)]
    [InlineData(true, null)]
    public async Task LimiteCuerpo_AjustaElLimiteDelServidorSiEsEditable(bool soloLectura, long? esperado)
    {
        using var proveedor = new ServiceCollection().BuildServiceProvider();
        var app = new ApplicationBuilder(proveedor);
        app.UseLimiteCuerpo(10);
        app.Run(_ => Task.CompletedTask);
        var caracteristica = new LimiteServidor(soloLectura);
        var contexto = new DefaultHttpContext();
        contexto.Features.Set<IHttpMaxRequestBodySizeFeature>(caracteristica);

        await app.Build()(contexto);

        Assert.Equal(esperado, caracteristica.MaxRequestBodySize);
    }

    private static UsuarioActualHttp Usuario(ClaimsIdentity identidad) =>
        new(
            new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identidad) } },
            Configuracion(),
            new Entorno(Environments.Production));

    [Fact]
    public void UsuarioActual_PrefiereSubYCaeANameIdentifier()
    {
        Assert.Equal("s", Usuario(new ClaimsIdentity([new Claim("sub", "s"), new Claim(ClaimTypes.NameIdentifier, "n")], "jwt")).Id);
        Assert.Equal("n", Usuario(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "n")], "jwt")).Id);
    }

    [Fact]
    public void UsuarioActual_IdentidadNoAutenticada_Lanza()
    {
        var anonimo = Usuario(new ClaimsIdentity([new Claim("sub", "s")]));

        var error = Assert.Throws<UsuarioNoAutenticadoException>(() => anonimo.Id);
        Assert.Equal("La solicitud no tiene un usuario autenticado.", error.Message);
    }

    [Fact]
    public async Task ArgumentosNulos_Lanzan()
    {
        var controlador = new CotizacionesController();
        var generar = Substitute.For<ICommandHandler<GenerarBorradorCommand, CotizacionDto>>();
        var actualizar = Substitute.For<ICommandHandler<ActualizarPartidasCommand, CotizacionDto>>();
        var cambiarArchivo = Substitute.For<ICommandHandler<CambiarArchivoCommand, CotizacionDto>>();
        var contexto = new DefaultHttpContext();

        await Assert.ThrowsAsync<ArgumentNullException>(() => controlador.Listar(null!, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => controlador.GenerarBorrador(null!, null, generar, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => controlador.GenerarBorrador(new("d", null), null, null!, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => controlador.Obtener("id", null!, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => controlador.ActualizarPartidas("id", null!, actualizar, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => controlador.ActualizarPartidas("id", new([]), null!, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => controlador.CambiarArchivo("id", null!, cambiarArchivo, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => controlador.CambiarArchivo("id", new() { Archivada = true }, null!, Ct));
        Assert.Throws<ArgumentNullException>(() => ResumenCotizacionRespuesta.Desde(null!));
        Assert.Throws<ArgumentNullException>(() => ListaCotizacionesRespuesta.Desde(null!));
        Assert.Throws<ArgumentNullException>(() => new ParametrosConsultaPermitidosAttribute("limite").OnActionExecuting(null!));
        Assert.Throws<ArgumentNullException>(() => ErroresSolicitud.ParaRuta(null!));
        Assert.Throws<ArgumentNullException>(() => RespuestaModeloInvalido.Crear(null!));
        Assert.Throws<ArgumentNullException>(() => ResultadoHttp.Problema(null!, ErroresApi.Interno));
        Assert.Throws<ArgumentNullException>(() => contexto.Problema(null!));
        Assert.Throws<ArgumentNullException>(() => new RequiereUsuarioFilter(Substitute.For<IUsuarioActual>()).OnAuthorization(null!));

        var manejador = new ManejadorExcepciones(NullLogger<ManejadorExcepciones>.Instance);
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await manejador.TryHandleAsync(null!, new InvalidOperationException(), Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await manejador.TryHandleAsync(contexto, null!, Ct));
    }
}
