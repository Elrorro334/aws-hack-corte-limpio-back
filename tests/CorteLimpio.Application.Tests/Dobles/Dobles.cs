using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Cotizaciones;

namespace CorteLimpio.Application.Tests.Dobles;

internal static class CatalogoPrueba
{
    public static CatalogoPrecios Crear() => new(
    [
        Material.Crear("claro_6mm", "Vidrio claro 6 mm", CategoriaMaterial.Vidrio, Unidad.M2, Dinero.Mxn(450m)),
        Material.Crear("linea_2_natural", "Perfil línea 2 natural", CategoriaMaterial.Perfil, Unidad.Ml, Dinero.Mxn(180m)),
        Material.Crear("ventana_corrediza", "Mano de obra ventana corrediza", CategoriaMaterial.ManoObra, Unidad.Pieza, Dinero.Mxn(600m)),
        Material.Crear("cancel_bano", "Mano de obra cancel de baño", CategoriaMaterial.ManoObra, Unidad.Pieza, Dinero.Mxn(900m))
    ]);
}

internal sealed class CatalogoFalso(CatalogoPrecios? catalogo = null) : ICatalogoRepository
{
    public int Lecturas { get; private set; }

    public Task<CatalogoPrecios> ObtenerAsync(CancellationToken cancellationToken)
    {
        Lecturas++;
        return Task.FromResult(catalogo ?? CatalogoPrueba.Crear());
    }
}

internal sealed class CotizacionesEnMemoria : ICotizacionRepository
{
    public Dictionary<(string, string), Cotizacion> Datos { get; } = [];

    public int Actualizaciones { get; private set; }

    public int Consultas { get; private set; }

    public Task<Cotizacion?> ObtenerAsync(string propietarioId, string id, CancellationToken cancellationToken)
    {
        Consultas++;
        return Task.FromResult(Datos.GetValueOrDefault((propietarioId, id)));
    }

    public Task AgregarAsync(Cotizacion cotizacion, CancellationToken cancellationToken)
    {
        Datos.Add((cotizacion.PropietarioId, cotizacion.Id), cotizacion);
        return Task.CompletedTask;
    }

    public Task ActualizarAsync(Cotizacion cotizacion, CancellationToken cancellationToken)
    {
        Actualizaciones++;
        Datos[(cotizacion.PropietarioId, cotizacion.Id)] = cotizacion;
        return Task.CompletedTask;
    }
}

internal sealed class CopilotoFalso : ICopilotoCotizacion
{
    public Result<IReadOnlyList<EspecificacionPartida>> Respuesta { get; set; } =
        Result.Exito<IReadOnlyList<EspecificacionPartida>>([]);

    public int Invocaciones { get; private set; }

    public string? UltimaDescripcion { get; private set; }

    public Exception? Lanzar { get; set; }

    public Task<Result<IReadOnlyList<EspecificacionPartida>>> InterpretarAsync(
        string descripcion,
        CatalogoPrecios catalogo,
        CancellationToken cancellationToken)
    {
        Invocaciones++;
        UltimaDescripcion = descripcion;
        return Lanzar is null ? Task.FromResult(Respuesta) : Task.FromException<Result<IReadOnlyList<EspecificacionPartida>>>(Lanzar);
    }
}

internal sealed class GeneradorSecuencial : IGeneradorId
{
    private int _siguiente;

    public string Nuevo() => $"01JF{++_siguiente:D22}";
}

internal sealed class RelojFijo : IReloj
{
    public DateTimeOffset Ahora { get; set; } = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);
}

internal sealed class UsuarioFijo(string id = "usuario-a") : IUsuarioActual
{
    public string Id { get; set; } = id;
}

internal sealed class ParametrosFijos : IParametrosCotizacion
{
    public decimal IvaTasa => 0.16m;
}

internal static class Especificaciones
{
    public static EspecificacionPartida Corrediza(int? altoMm = 1200, string vidrio = "claro_6mm") => new(
        TipoPieza.VentanaCorrediza,
        Medida.EnMilimetros(1500).Valor,
        altoMm is null ? null : Medida.EnMilimetros(altoMm.Value).Valor,
        2,
        "linea_2",
        "natural",
        vidrio,
        null,
        []);
}

internal sealed class IdempotenciaFalsa : IAlmacenIdempotencia
{
    public RegistroIdempotencia? Previo { get; set; }

    public List<string> Eventos { get; } = [];

    public string? UltimaHuella { get; private set; }

    public Task<RegistroIdempotencia?> ReservarAsync(string propietarioId, string clave, string huella, CancellationToken cancellationToken)
    {
        UltimaHuella = huella;
        Eventos.Add($"reservar:{propietarioId}:{clave}");
        return Task.FromResult(Previo);
    }

    public Task CompletarAsync(string propietarioId, string clave, string cotizacionId, CancellationToken cancellationToken)
    {
        Eventos.Add($"completar:{cotizacionId}");
        return Task.CompletedTask;
    }

    public Task LiberarAsync(string propietarioId, string clave, CancellationToken cancellationToken)
    {
        Eventos.Add("liberar");
        return Task.CompletedTask;
    }
}

internal sealed class CuotasFalsas : IControlCuotas
{
    public ResultadoCuota Resultado { get; set; } = new(true, TimeSpan.Zero);

    public int Consumos { get; private set; }

    public Task<ResultadoCuota> ConsumirAsync(string propietarioId, CancellationToken cancellationToken)
    {
        Consumos++;
        return Task.FromResult(Resultado);
    }
}
