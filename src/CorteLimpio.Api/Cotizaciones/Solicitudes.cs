using System.Text.Json.Serialization;
using CorteLimpio.Application.Cotizaciones.ActualizarPartidas;
using CorteLimpio.Application.Cotizaciones.Comun;

namespace CorteLimpio.Api.Cotizaciones;

public sealed record GenerarBorradorSolicitud(string? Descripcion, string? Cliente);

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
