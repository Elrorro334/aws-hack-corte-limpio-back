using System.Net;
using System.Text;
using CorteLimpio.Api.Catalogo;
using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Catalogo.ObtenerCatalogo;
using CorteLimpio.Application.Catalogo.Personal;
using CorteLimpio.Domain.Comun;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace CorteLimpio.Api.IntegrationTests;

/// <summary>
/// Controlador del catálogo sin la canalización HTTP: errores del handler, encabezado privado en cada método y
/// argumentos nulos (los demás casos se cubren de punta a punta en <see cref="CatalogoPersonalApiTests"/>).
/// </summary>
public sealed class CatalogoControllerTests : IDisposable
{
    private static readonly Error Falla = new("CATALOGO_NO_DISPONIBLE", "falla", TipoError.NoDisponible);

    private readonly FabricaApi _fabrica = new();

    public void Dispose() => _fabrica.Dispose();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static CatalogoController Controlador() => new()
    {
        ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { TraceIdentifier = "req-1" } }
    };

    private sealed class FallaQuery<TQuery, T> : IQueryHandler<TQuery, T>
        where TQuery : IQuery<T>
    {
        public Task<Result<T>> Handle(TQuery query, CancellationToken cancellationToken) => Task.FromResult<Result<T>>(Falla);
    }

    private sealed class FallaComando<TCommand, T> : ICommandHandler<TCommand, T>
        where TCommand : ICommand<T>
    {
        public Task<Result<T>> Handle(TCommand command, CancellationToken cancellationToken) => Task.FromResult<Result<T>>(Falla);
    }

    private static void AssertFallaPrivada(CatalogoController controlador, IActionResult resultado)
    {
        var objeto = Assert.IsType<ObjectResult>(resultado);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, objeto.StatusCode);
        Assert.Equal(CatalogoController.CachePrivada, controlador.Response.Headers.CacheControl.ToString());
    }

    [Fact]
    public async Task LasLecturasPropaganElErrorDelHandler()
    {
        var c1 = Controlador();
        AssertFallaPrivada(c1, await c1.Obtener(new FallaQuery<ObtenerCatalogoQuery, CatalogoDto>(), Ct));

        var c2 = Controlador();
        AssertFallaPrivada(c2, await c2.ObtenerPersonal(new FallaQuery<ObtenerCatalogoPersonalQuery, CatalogoPersonalDto>(), Ct));
    }

    [Fact]
    public async Task LasEscriturasRespondenPrivadasAunqueFallen()
    {
        var crear = Controlador();
        AssertFallaPrivada(crear, await crear.Crear(
            new CrearMaterialSolicitud("vidrio", "Filtrasol", null, null, 10m),
            new FallaComando<CrearMaterialCommand, MaterialPersonalDto>(),
            Ct));

        var actualizar = Controlador();
        AssertFallaPrivada(actualizar, await actualizar.Actualizar(
            "vidrio", "claro_6mm",
            new ActualizarMaterialSolicitud(10m, null, null),
            new FallaComando<ActualizarMaterialCommand, MaterialPersonalDto>(),
            Ct));

        var borrar = Controlador();
        AssertFallaPrivada(borrar, await borrar.Borrar("vidrio", "claro_6mm", new FallaComando<BorrarMaterialCommand, Borrado>(), Ct));

        var masivo = Controlador();
        AssertFallaPrivada(masivo, await masivo.AjusteMasivo(
            new AjusteMasivoSolicitud("perfil", 5m),
            Guid.NewGuid().ToString(),
            new FallaComando<AplicarAjusteMasivoCommand, AjusteMasivoDto>(),
            Ct));
    }

    [Fact]
    public async Task ArgumentosNulosSonErrorDeProgramacion()
    {
        var c = Controlador();
        var solicitudCrear = new CrearMaterialSolicitud("vidrio", "Filtrasol", null, null, 10m);
        var solicitudActualizar = new ActualizarMaterialSolicitud(10m, null, null);
        var solicitudMasiva = new AjusteMasivoSolicitud("perfil", 5m);

        await Assert.ThrowsAsync<ArgumentNullException>(() => c.Obtener(null!, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => c.ObtenerPersonal(null!, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => c.Crear(null!, new FallaComando<CrearMaterialCommand, MaterialPersonalDto>(), Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => c.Crear(solicitudCrear, null!, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            c.Actualizar("vidrio", "x", null!, new FallaComando<ActualizarMaterialCommand, MaterialPersonalDto>(), Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => c.Actualizar("vidrio", "x", solicitudActualizar, null!, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => c.Borrar("vidrio", "x", null!, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            c.AjusteMasivo(null!, null, new FallaComando<AplicarAjusteMasivoCommand, AjusteMasivoDto>(), Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => c.AjusteMasivo(solicitudMasiva, null, null!, Ct));
        Assert.Throws<ArgumentNullException>(() => MaterialPersonalRespuesta.Desde(null!));
        Assert.Throws<ArgumentNullException>(() => CatalogoPersonalRespuesta.Desde(null!));
    }

    [Fact]
    public async Task NFR_006_03_CuerpoValidoDeMasDe2KbEnElCatalogoSeRechaza()
    {
        var cliente = _fabrica.CrearCliente(true);
        cliente.DefaultRequestHeaders.Add(FabricaApi.EncabezadoUsuario, "usuario-a");
        var relleno = new string(' ', 2100);
        using var cuerpo = new StringContent(
            $$"""{"categoria":"vidrio",{{relleno}}"nombre":"Filtrasol 6 mm","precioUnitario":10}""",
            Encoding.UTF8,
            "application/json");

        var respuesta = await cliente.PostAsync(new Uri("/v1/catalogo/materiales", UriKind.Relative), cuerpo, Ct);

        Assert.True(
            respuesta.StatusCode is HttpStatusCode.RequestEntityTooLarge or HttpStatusCode.BadRequest,
            $"Se esperaba 413 o 400 y llegó {(int)respuesta.StatusCode}.");
        Assert.Equal(0, _fabrica.Personal.Escrituras);
    }
}
