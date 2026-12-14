using System.Text.Json.Serialization;
using CorteLimpio.Application.Cotizaciones.ActualizarPartidas;
using CorteLimpio.Application.Cotizaciones.BuscarCotizaciones;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Domain.Cotizaciones;

namespace CorteLimpio.Api.Cotizaciones;

public sealed record GenerarBorradorSolicitud(string? Descripcion, string? Cliente, IReadOnlyList<string>? Imagenes = null);

/// <summary>Turno de conversación (spec 008, FR-008-05).</summary>
public sealed record EnviarMensajeSolicitud(string? Texto, IReadOnlyList<string>? Imagenes);

public sealed record ActualizarPartidasSolicitud(IReadOnlyList<PartidaEntradaDto>? Partidas);

public sealed record CambiarArchivoSolicitud
{
    [JsonRequired]
    public bool Archivada { get; init; }
}

public sealed record ResumenCotizacionRespuesta(
    string Id,
    string? Cliente,
    string DescripcionCorta,
    string Estado,
    bool Archivada,
    int NumeroPartidas,
    int PartidasPendientes,
    decimal Total,
    string Moneda,
    DateTimeOffset CreadaEn,
    DateTimeOffset? ActualizadaEn)
{
    public static ResumenCotizacionRespuesta Desde(ResumenCotizacionDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);
        return new(
            dto.Id,
            dto.Cliente,
            dto.DescripcionCorta,
            dto.Estado,
            dto.Archivada,
            dto.NumeroPartidas,
            dto.PartidasPendientes,
            dto.Total,
            dto.Moneda,
            dto.CreadaEn,
            dto.ActualizadaEn);
    }
}

public sealed record ListaCotizacionesRespuesta(
    IReadOnlyList<ResumenCotizacionRespuesta> Cotizaciones,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? SiguienteCursor)
{
    public static ListaCotizacionesRespuesta Desde(ListaCotizacionesDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);
        return new(
            [.. dto.Cotizaciones.Select(ResumenCotizacionRespuesta.Desde)],
            dto.SiguienteCursor);
    }
}

public sealed record BuscarCotizacionesSolicitud(
    string? Q,
    string? Estado,
    string? Desde,
    string? Hasta,
    bool? Archivadas,
    [property: JsonNumberHandling(JsonNumberHandling.Strict)] int? Limite,
    string? Cursor);

public sealed record ResultadoBusquedaRespuesta(
    IReadOnlyList<ResumenCotizacionRespuesta> Cotizaciones,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? SiguienteCursor,
    bool RevisionCompleta)
{
    public static ResultadoBusquedaRespuesta Desde(ResultadoBusquedaDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);
        return new(
            [.. dto.Cotizaciones.Select(ResumenCotizacionRespuesta.Desde)],
            dto.SiguienteCursor,
            dto.RevisionCompleta);
    }
}

public sealed record ResumenMensualRespuesta(string Periodo, int Cotizaciones, decimal TotalCotizado, string Moneda);

public sealed record ResumenCotizacionesRespuesta(
    int Activas,
    int Archivadas,
    int PorCompletar,
    ResumenMensualRespuesta Mes,
    bool Completo)
{
    public static ResumenCotizacionesRespuesta Desde(ResumenCotizaciones resumen)
    {
        ArgumentNullException.ThrowIfNull(resumen);
        return new(
            resumen.Activas,
            resumen.Archivadas,
            resumen.PorCompletar,
            new ResumenMensualRespuesta(
                resumen.Mes.Periodo,
                resumen.Mes.Cotizaciones,
                resumen.Mes.TotalCotizado,
                resumen.Mes.Moneda),
            resumen.Completo);
    }
}
