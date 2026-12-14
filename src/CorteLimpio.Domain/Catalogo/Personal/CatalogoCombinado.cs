namespace CorteLimpio.Domain.Catalogo.Personal;

/// <summary>Resultado de combinar el catálogo base con la capa personal de un usuario.</summary>
public sealed record CatalogoCombinado(
    CatalogoPrecios Efectivo,
    IReadOnlyList<MaterialPersonal> Vista,
    int Propios,
    IReadOnlyList<RegistroPersonal> Conflictos);
