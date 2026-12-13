using CorteLimpio.Application.Abstractions.Mensajeria;

namespace CorteLimpio.Application.Catalogo.ObtenerCatalogo;

public sealed record ObtenerCatalogoQuery : IQuery<CatalogoDto>;

public sealed record CatalogoDto(IReadOnlyList<MaterialDto> Materiales);

public sealed record MaterialDto(
    string Clave,
    string Nombre,
    string Categoria,
    string Unidad,
    decimal PrecioUnitario,
    string Moneda);
