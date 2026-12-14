using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Catalogo.Personal;
using CorteLimpio.Domain.Comun;

namespace CorteLimpio.Application.Catalogo.Personal;

/// <summary>Validación de <c>{categoria}/{clave}</c> antes de cualquier lectura (NFR-006-04).</summary>
public static class RutaMaterial
{
    public static readonly Error Invalida = ErroresCatalogo.ParametrosInvalidos(
        "La categoría o la clave del material no tienen el formato esperado.");

    public static bool EsValida(string? categoriaTexto, string? clave, out CategoriaMaterial categoria) =>
        CategoriasCatalogo.TryParse(categoriaTexto, out categoria) && NombreMaterial.EsClaveValida(clave);
}
