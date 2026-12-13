using System.Globalization;
using System.Text;

namespace CorteLimpio.Domain.Catalogo;

public sealed record Material
{
    private Material(string clave, string nombre, CategoriaMaterial categoria, Unidad unidad, Dinero precioUnitario)
    {
        Clave = clave;
        Nombre = nombre;
        Categoria = categoria;
        Unidad = unidad;
        PrecioUnitario = precioUnitario;
    }

    public string Clave { get; }

    public string Nombre { get; }

    public CategoriaMaterial Categoria { get; }

    public Unidad Unidad { get; }

    public Dinero PrecioUnitario { get; }

    public static Material Crear(string clave, string nombre, CategoriaMaterial categoria, Unidad unidad, Dinero precioUnitario)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clave);
        ArgumentException.ThrowIfNullOrWhiteSpace(nombre);

        var unidadEsperada = UnidadDe(categoria);
        if (unidad != unidadEsperada)
        {
            throw new ArgumentException($"La categoría {categoria} se cotiza en {unidadEsperada}.", nameof(unidad));
        }

        return new Material(ClaveNormalizada(clave), nombre.Trim(), categoria, unidad, precioUnitario);
    }

    public static Unidad UnidadDe(CategoriaMaterial categoria) => categoria switch
    {
        CategoriaMaterial.Vidrio => Unidad.M2,
        CategoriaMaterial.Perfil => Unidad.Ml,
        CategoriaMaterial.ManoObra => Unidad.Pieza,
        _ => throw new ArgumentOutOfRangeException(nameof(categoria), categoria, null)
    };

    public static string ClaveNormalizada(string clave)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clave);

        var descompuesta = clave.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var resultado = new StringBuilder(descompuesta.Length);
        foreach (var caracter in descompuesta)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(caracter) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            var normalizado = char.IsWhiteSpace(caracter) || caracter == '-' ? '_' : caracter;
            if (normalizado == '_' && (resultado.Length == 0 || resultado[^1] == '_'))
            {
                continue;
            }

            resultado.Append(normalizado);
        }

        return resultado.ToString().TrimEnd('_');
    }
}
