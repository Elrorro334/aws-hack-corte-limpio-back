using System.Text.Json.Serialization;
using CorteLimpio.Application.Catalogo.Personal;

namespace CorteLimpio.Api.Catalogo;

public sealed record CrearMaterialSolicitud(
    string? Categoria,
    string? Nombre,
    string? Linea,
    string? Acabado,
    decimal? PrecioUnitario);

public sealed record ActualizarMaterialSolicitud(decimal? PrecioUnitario, bool? Activo, string? Nombre)
{
    public string? Linea { get; init; }

    public string? Acabado { get; init; }
}

public sealed record AjusteMasivoSolicitud(string? Categoria, decimal? Porcentaje);

public sealed record MaterialPersonalRespuesta(
    string Clave,
    string Nombre,
    string Categoria,
    string Unidad,
    decimal PrecioUnitario,
    string Moneda,
    string Origen,
    bool Activo,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? PrecioBase,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Linea,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Acabado,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTimeOffset? ActualizadoEn)
{
    public static MaterialPersonalRespuesta Desde(MaterialPersonalDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);
        return new(
            dto.Clave,
            dto.Nombre,
            dto.Categoria,
            dto.Unidad,
            dto.PrecioUnitario,
            dto.Moneda,
            dto.Origen,
            dto.Activo,
            dto.PrecioBase,
            dto.Linea,
            dto.Acabado,
            dto.ActualizadoEn);
    }
}

public sealed record LimitesCatalogoRespuesta(int Propios, int MaximoPropios);

public sealed record CatalogoPersonalRespuesta(IReadOnlyList<MaterialPersonalRespuesta> Materiales, LimitesCatalogoRespuesta Limites)
{
    public static CatalogoPersonalRespuesta Desde(CatalogoPersonalDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);
        return new([.. dto.Materiales.Select(MaterialPersonalRespuesta.Desde)], new(dto.Propios, dto.MaximoPropios));
    }
}
