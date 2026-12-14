namespace CorteLimpio.Domain.Compartir;

/// <summary>Lo único que ve el cliente final: copia congelada al compartir (FR-007-14 a 16).</summary>
public sealed record InstantaneaPublica(
    string Folio,
    DateTimeOffset EmitidaEn,
    DateOnly VigenteHasta,
    TallerPublico Taller,
    string Cliente,
    string? Condiciones,
    IReadOnlyList<PartidaPublica> Partidas,
    TotalesPublicos Totales);

public sealed record TallerPublico(string Nombre, string? Telefono, string? Correo, string? Ciudad);

public sealed record PartidaPublica(
    int Numero,
    string Concepto,
    int Cantidad,
    int AnchoMm,
    int AltoMm,
    string Medidas,
    string Linea,
    string Acabado,
    string Vidrio,
    decimal AreaVidrioM2,
    decimal MetrosLinealesPerfil,
    decimal PrecioUnitario,
    decimal Importe);

public sealed record TotalesPublicos(decimal Subtotal, decimal IvaTasa, decimal Iva, decimal Total, string Moneda);
