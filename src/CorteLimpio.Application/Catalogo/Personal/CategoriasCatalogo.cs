using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Catalogo.Personal;

namespace CorteLimpio.Application.Catalogo.Personal;

public static class CategoriasCatalogo
{
    public static bool TryParse(string? texto, out CategoriaMaterial categoria)
    {
        switch (texto)
        {
            case "vidrio":
                categoria = CategoriaMaterial.Vidrio;
                return true;
            case "perfil":
                categoria = CategoriaMaterial.Perfil;
                return true;
            case "mano_obra":
                categoria = CategoriaMaterial.ManoObra;
                return true;
            default:
                categoria = default;
                return false;
        }
    }

    public static string Clave(CategoriaMaterial categoria) => categoria switch
    {
        CategoriaMaterial.Vidrio => "vidrio",
        CategoriaMaterial.Perfil => "perfil",
        CategoriaMaterial.ManoObra => "mano_obra",
        _ => throw new ArgumentOutOfRangeException(nameof(categoria), categoria, null)
    };

    public static string Origen(OrigenMaterial origen) => origen switch
    {
        OrigenMaterial.Base => "base",
        OrigenMaterial.Ajustado => "ajustado",
        OrigenMaterial.Propio => "propio",
        _ => throw new ArgumentOutOfRangeException(nameof(origen), origen, null)
    };
}
