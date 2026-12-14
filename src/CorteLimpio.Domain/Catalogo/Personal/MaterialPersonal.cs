namespace CorteLimpio.Domain.Catalogo.Personal;

/// <summary>Material tal como lo ve el usuario en la administración de su catálogo.</summary>
public sealed record MaterialPersonal(
    string Clave,
    string Nombre,
    CategoriaMaterial Categoria,
    Unidad Unidad,
    Dinero PrecioUnitario,
    OrigenMaterial Origen,
    bool Activo,
    Dinero? PrecioBase,
    string? Linea,
    string? Acabado,
    DateTimeOffset? ActualizadoEn);
