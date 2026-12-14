using CorteLimpio.Application.Catalogo.ObtenerCatalogo;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Catalogo.Personal;

namespace CorteLimpio.Application.Catalogo.Personal;

public sealed record MaterialPersonalDto(
    string Clave,
    string Nombre,
    string Categoria,
    string Unidad,
    decimal PrecioUnitario,
    string Moneda,
    string Origen,
    bool Activo,
    decimal? PrecioBase,
    string? Linea,
    string? Acabado,
    DateTimeOffset? ActualizadoEn)
{
    public static MaterialPersonalDto Desde(MaterialPersonal material)
    {
        ArgumentNullException.ThrowIfNull(material);
        return new(
            material.Clave,
            material.Nombre,
            CategoriasCatalogo.Clave(material.Categoria),
            ObtenerCatalogoHandler.ClaveUnidad(material.Unidad),
            material.PrecioUnitario.Monto,
            Dinero.MonedaMxn,
            CategoriasCatalogo.Origen(material.Origen),
            material.Activo,
            material.PrecioBase?.Monto,
            material.Linea,
            material.Acabado,
            material.ActualizadoEn);
    }
}

public sealed record CatalogoPersonalDto(IReadOnlyList<MaterialPersonalDto> Materiales, int Propios, int MaximoPropios);

public sealed record AjusteMasivoDto(string Categoria, decimal Porcentaje, int Actualizados);
