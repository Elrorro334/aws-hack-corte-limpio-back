using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Catalogo.Personal;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Catalogo.Personal;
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

internal sealed class CatalogoFalso(CatalogoPrecios? catalogo = null) : ICatalogoRepository, ICatalogoEfectivo
{
    public int Lecturas { get; private set; }

    public Task<CatalogoPrecios> ObtenerAsync(CancellationToken cancellationToken)
    {
        Lecturas++;
        return Task.FromResult(catalogo ?? CatalogoPrueba.Crear());
    }

    Task<CatalogoCombinado> ICatalogoEfectivo.ObtenerAsync(CancellationToken cancellationToken)
    {
        Lecturas++;
        return Task.FromResult(CombinadorCatalogo.Combinar(catalogo ?? CatalogoPrueba.Crear(), []));
    }
}

internal sealed class CotizacionesEnMemoria : ICotizacionRepository
{
    public Dictionary<(string, string), Cotizacion> Datos { get; } = [];

    public int Actualizaciones { get; private set; }

    public int Consultas { get; private set; }

    public int Listados { get; private set; }

    public int CambiosArchivo { get; private set; }

    public int Lecturas { get; private set; }

    public string? UltimoPropietarioLeido { get; private set; }

    public RangoUlid? UltimoRangoLeido { get; private set; }

    public string? UltimoPropietarioListado { get; private set; }

    public bool? UltimoFiltroArchivadas { get; private set; }

    public int? UltimoLimiteListado { get; private set; }

    public string? UltimoIdDesdeListado { get; private set; }

    public bool GuardarArchivoDevuelve { get; set; } = true;

    public bool BorrarAlFallarArchivo { get; set; }

    public PaginaCotizaciones? PaginaProgramada { get; set; }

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

    public Task<PaginaCotizaciones> ListarAsync(
        string propietarioId,
        bool archivadas,
        int limite,
        string? idDesde,
        CancellationToken cancellationToken)
    {
        Listados++;
        UltimoPropietarioListado = propietarioId;
        UltimoFiltroArchivadas = archivadas;
        UltimoLimiteListado = limite;
        UltimoIdDesdeListado = idDesde;

        if (PaginaProgramada is not null)
        {
            return Task.FromResult(PaginaProgramada);
        }

        var coincidentes = Datos.Values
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
        CambiosArchivo++;
        if (!GuardarArchivoDevuelve
            || !Datos.TryGetValue((propietarioId, id), out var actual)
            || (archivadaEn is not null && actual.Compartido is not null))
        {
            if (BorrarAlFallarArchivo)
            {
                Datos.Remove((propietarioId, id));
            }

            return Task.FromResult(false);
        }

        Datos[(propietarioId, id)] = Cotizacion.Rehidratar(
            actual.Id,
            actual.PropietarioId,
            actual.Estado,
            actual.Cliente,
            actual.Descripcion,
            actual.Partidas,
            actual.Totales,
            actual.CreadaEn,
            actualizadaEn,
            archivadaEn,
            actual.Compartido);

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
        Lecturas++;
        UltimoPropietarioLeido = propietarioId;
        UltimoRangoLeido = rango;
        TamanosLeidos.Add(tamano);
        var restantes = Datos.Values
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

    public int Unidades { get; private set; }

    public AmbitoCuota? Ambito { get; private set; }

    public Task<ResultadoCuota> ConsumirAsync(string propietarioId, int unidades, AmbitoCuota ambito, CancellationToken cancellationToken)
    {
        Consumos++;
        Unidades += unidades;
        Ambito = ambito;
        return Task.FromResult(Resultado);
    }
}

internal sealed class CacheEnMemoria : ICache
{
    private readonly Dictionary<string, object> valores = new(StringComparer.Ordinal);

    public List<(string Clave, PoliticaCache Politica)> Solicitudes { get; } = [];

    public bool SiempreVacia { get; init; }

    public async ValueTask<T?> ObtenerOCrearAsync<T>(
        string clave,
        Func<CancellationToken, ValueTask<T?>> fabrica,
        PoliticaCache politica,
        CancellationToken cancellationToken)
        where T : class
    {
        Solicitudes.Add((clave, politica));
        if (SiempreVacia)
        {
            return null;
        }

        if (valores.TryGetValue(clave, out var existente))
        {
            return (T)existente;
        }

        var nuevo = await fabrica(cancellationToken);
        if (nuevo is not null)
        {
            valores[clave] = nuevo;
        }

        return nuevo;
    }
}
