namespace CorteLimpio.Application.Cotizaciones.Comun;

public sealed record CotizacionDto(
    string Id,
    string Estado,
    string? Cliente,
    string Descripcion,
    IReadOnlyList<PartidaDto> Partidas,
    TotalesDto Totales,
    DateTimeOffset CreadaEn,
    DateTimeOffset? ActualizadaEn);

public sealed record PartidaDto(
    string Id,
    string TipoPieza,
    int? AnchoMm,
    int? AltoMm,
    int Cantidad,
    string? LineaAluminio,
    string? Acabado,
    string? Vidrio,
    string? Notas,
    string Estado,
    IReadOnlyList<string> Preguntas,
    IReadOnlyList<string> MaterialesFaltantes,
    decimal? AreaVidrioM2,
    decimal? MetrosLinealesPerfil,
    decimal? Importe);

public sealed record TotalesDto(decimal Subtotal, decimal IvaTasa, decimal Iva, decimal Total, string Moneda);
