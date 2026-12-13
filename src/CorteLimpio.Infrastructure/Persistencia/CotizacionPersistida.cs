namespace CorteLimpio.Infrastructure.Persistencia;

internal sealed record PartidaPersistida(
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

internal sealed record TotalesPersistidos(decimal Subtotal, decimal IvaTasa, decimal Iva, decimal Total);

internal sealed record ContenidoCotizacion(IReadOnlyList<PartidaPersistida> Partidas, TotalesPersistidos Totales);
