using CorteLimpio.Domain.Comun;

namespace CorteLimpio.Application.Catalogo.Personal;

public static class ErroresCatalogo
{
    public static Error ParametrosInvalidos(string detalle) => new("PARAMETROS_INVALIDOS", detalle, TipoError.Validacion);

    public static readonly Error CategoriaNoPermitida = new(
        "CATEGORIA_NO_PERMITIDA",
        "La mano de obra no se crea como material propio; solo se ajusta su precio.",
        TipoError.Validacion);

    public static readonly Error MaterialDuplicado = new(
        "MATERIAL_DUPLICADO",
        "Ya existe un material con esa clave en tu catálogo.",
        TipoError.Conflicto);

    public static Error LimiteMateriales(int maximo) => new(
        "LIMITE_MATERIALES",
        $"Alcanzaste el máximo de {maximo} materiales propios.",
        TipoError.Conflicto);

    public static readonly Error MaterialNoEncontrado = new(
        "MATERIAL_NO_ENCONTRADO",
        "No encontramos ese material en tu catálogo.",
        TipoError.NoEncontrado);

    public static readonly Error CatalogoNoDisponible = new(
        "CATALOGO_NO_DISPONIBLE",
        "No pudimos guardar el ajuste. No se cambió ningún precio; intenta de nuevo.",
        TipoError.NoDisponible);
}
