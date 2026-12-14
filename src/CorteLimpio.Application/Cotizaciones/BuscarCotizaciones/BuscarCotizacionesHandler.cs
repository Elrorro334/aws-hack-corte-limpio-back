using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Cotizaciones;
using Microsoft.Extensions.Logging;

namespace CorteLimpio.Application.Cotizaciones.BuscarCotizaciones;

public sealed partial class BuscarCotizacionesHandler(
    ICotizacionRepository cotizacionRepository,
    IUsuarioActual usuarioActual,
    IReloj reloj,
    LimitesRecorrido limites,
    ILogger<BuscarCotizacionesHandler> logger) : IQueryHandler<BuscarCotizacionesQuery, ResultadoBusquedaDto>
{
    public const int LimiteMinimo = 1;
    public const int LimiteMaximo = 50;
    public const int LimitePorDefecto = 20;
    public const int LongitudMinimaTexto = 2;
    public const int LongitudMaximaTexto = 80;
    public const int DiasMaximosRango = 366;

    public async Task<Result<ResultadoBusquedaDto>> Handle(BuscarCotizacionesQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var validacion = Validar(query);
        if (validacion.EsFallido)
        {
            return validacion.Error!;
        }

        var filtro = validacion.Valor;
        string? idDesde = null;
        if (query.Cursor is not null)
        {
            var cursor = CursorBusqueda.Decodificar(query.Cursor, filtro.Huella());
            if (cursor.EsFallido)
            {
                return cursor.Error!;
            }

            idDesde = cursor.Valor;
        }

        var rango = RangoUlid.Para(filtro.Desde, filtro.Hasta, ZonaHoraria.CiudadMexico);
        var objetivo = query.Limite + 1;
        var encontradas = new List<Cotizacion>(objetivo);
        var lecturas = 0;

        while (lecturas < limites.MaximoLecturas && encontradas.Count < objetivo)
        {
            var lectura = await cotizacionRepository
                .LeerAsync(usuarioActual.Id, rango, idDesde, limites.TamanoBusqueda, cancellationToken)
                .ConfigureAwait(false);
            lecturas++;

            foreach (var cotizacion in lectura.Elementos.Where(filtro.Cumple))
            {
                encontradas.Add(cotizacion);
                if (encontradas.Count == objetivo)
                {
                    break;
                }
            }

            idDesde = lectura.UltimoIdEvaluado;
            if (idDesde is null)
            {
                break;
            }
        }

        var resultado = Armar(encontradas, query.Limite, idDesde, filtro.Huella());
        Auditar(query, filtro, resultado.Cotizaciones.Count, lecturas);
        return resultado;
    }

    private static ResultadoBusquedaDto Armar(List<Cotizacion> encontradas, int limite, string? pendiente, string huella)
    {
        if (encontradas.Count > limite)
        {
            var pagina = encontradas.GetRange(0, limite);
            return new ResultadoBusquedaDto(
                [.. pagina.Select(c => ResumenCotizacion.Desde(c).ADto())],
                CursorBusqueda.Codificar(pagina[^1].Id, huella),
                RevisionCompleta: true);
        }

        var resumenes = encontradas.Select(c => ResumenCotizacion.Desde(c).ADto()).ToList();
        return pendiente is null
            ? new ResultadoBusquedaDto(resumenes, null, RevisionCompleta: true)
            : new ResultadoBusquedaDto(resumenes, CursorBusqueda.Codificar(pendiente, huella), RevisionCompleta: false);
    }

    private Result<FiltroCotizaciones> Validar(BuscarCotizacionesQuery query)
    {
        if (query.Limite is < LimiteMinimo or > LimiteMaximo)
        {
            return Invalido($"El límite debe estar entre {LimiteMinimo} y {LimiteMaximo}.");
        }

        if (query.Q is not null && !TextoValido(query.Q))
        {
            return Invalido($"El texto debe tener entre {LongitudMinimaTexto} y {LongitudMaximaTexto} caracteres visibles.");
        }

        if (!TryEstado(query.Estado, out var estado))
        {
            return Invalido("El estado debe ser todas, completas o por_completar.");
        }

        if (!TryFecha(query.Desde, out var desde) || !TryFecha(query.Hasta, out var hasta))
        {
            return Invalido("Las fechas deben tener el formato AAAA-MM-DD.");
        }

        var hoy = ZonaHoraria.FechaLocal(reloj.Ahora, ZonaHoraria.CiudadMexico);
        if (hasta > hoy || desde > (hasta ?? hoy))
        {
            return Invalido("El rango de fechas no es válido.");
        }

        if (desde is { } inicio && hasta is { } fin && fin.DayNumber - inicio.DayNumber >= DiasMaximosRango)
        {
            return Invalido($"El rango de fechas no puede superar {DiasMaximosRango} días.");
        }

        return FiltroCotizaciones.Crear(query.Q, estado, desde, hasta, query.Archivadas);
    }

    private static Result<FiltroCotizaciones> Invalido(string detalle) =>
        Result.Fallo<FiltroCotizaciones>(ErroresAplicacion.ParametrosInvalidos(detalle));

    private static bool TextoValido(string texto) =>
        texto.Length is >= LongitudMinimaTexto and <= LongitudMaximaTexto
        && !texto.Any(char.IsControl)
        && TextoBusqueda.Normalizar(texto).Length > 0;

    private static bool TryEstado(string? valor, out EstadoBusqueda estado)
    {
        switch (valor)
        {
            case null or "todas":
                estado = EstadoBusqueda.Todas;
                return true;
            case "completas":
                estado = EstadoBusqueda.Completas;
                return true;
            case "por_completar":
                estado = EstadoBusqueda.PorCompletar;
                return true;
            default:
                estado = EstadoBusqueda.Todas;
                return false;
        }
    }

    private static bool TryFecha(string? valor, out DateOnly? fecha)
    {
        fecha = null;
        if (valor is null)
        {
            return true;
        }

        if (!DateOnly.TryParseExact(valor, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var leida))
        {
            return false;
        }

        fecha = leida;
        return true;
    }

    private void Auditar(BuscarCotizacionesQuery query, FiltroCotizaciones filtro, int resultados, int lecturas)
    {
        if (logger.IsEnabled(LogLevel.Information))
        {
            var usuarioHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(usuarioActual.Id)));
            var solicitudId = string.IsNullOrWhiteSpace(query.SolicitudId) ? "sin-solicitud" : query.SolicitudId;
            var conFechas = filtro.Desde is not null || filtro.Hasta is not null;
            RegistrarAuditoria(
                logger,
                usuarioHash,
                filtro.Texto is not null,
                filtro.Estado != EstadoBusqueda.Todas,
                conFechas,
                filtro.Archivadas,
                query.Cursor is not null,
                resultados,
                lecturas,
                solicitudId);
        }
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Auditoría búsqueda: usuarioHash={UsuarioHash} conTexto={ConTexto} conEstado={ConEstado} conFechas={ConFechas} archivadas={Archivadas} conCursor={ConCursor} resultados={Resultados} lecturas={Lecturas} solicitudId={SolicitudId}")]
    private static partial void RegistrarAuditoria(
        ILogger logger,
        string usuarioHash,
        bool conTexto,
        bool conEstado,
        bool conFechas,
        bool archivadas,
        bool conCursor,
        int resultados,
        int lecturas,
        string solicitudId);
}
