using System.Text;
using System.Text.RegularExpressions;

namespace CorteLimpio.Domain.Catalogo.Personal;

/// <summary>Validación de textos del catálogo personal (NFR-006-03) y derivación de claves.</summary>
public static partial class NombreMaterial
{
    public const int LongitudMinimaNombre = 2;
    public const int LongitudMaximaNombre = 60;
    public const int LongitudMaximaParte = 40;
    public const int LongitudMaximaClave = 80;

    public static bool EsNombreValido(string? texto) =>
        texto is not null
        && texto.Trim().Length is >= LongitudMinimaNombre and <= LongitudMaximaNombre
        && Permitido().IsMatch(texto.Trim());

    public static bool EsParteValida(string? texto) =>
        texto is not null
        && texto.Trim().Length is >= 1 and <= LongitudMaximaParte
        && Permitido().IsMatch(texto.Trim());

    public static bool EsClaveValida(string? clave) => clave is not null && ClavePermitida().IsMatch(clave);

    /// <summary>
    /// Clave segura para rutas: normaliza como el catálogo base y luego conserva solo
    /// <c>[a-z0-9_]</c>, sin guiones bajos repetidos ni en los extremos.
    /// </summary>
    public static string? Clave(string texto)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(texto);
        var normalizada = Material.ClaveNormalizada(texto);
        var resultado = new StringBuilder(normalizada.Length);
        foreach (var caracter in normalizada)
        {
            var valido = caracter is (>= 'a' and <= 'z') or (>= '0' and <= '9');
            var siguiente = valido ? caracter : '_';
            if (siguiente == '_' && (resultado.Length == 0 || resultado[^1] == '_'))
            {
                continue;
            }

            resultado.Append(siguiente);
        }

        var clave = resultado.ToString().TrimEnd('_');
        return EsClaveValida(clave) ? clave : null;
    }

    public static string? ClavePerfil(string linea, string acabado)
    {
        var claveLinea = Clave(linea);
        var claveAcabado = Clave(acabado);
        return claveLinea is null || claveAcabado is null
            ? null
            : Clave(CatalogoPrecios.ClavePerfil(claveLinea, claveAcabado));
    }

    [GeneratedRegex("^[\\p{L}\\p{N} .,/()\"+×-]+$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex Permitido();

    [GeneratedRegex("^[a-z0-9_]{1,80}$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex ClavePermitida();
}
