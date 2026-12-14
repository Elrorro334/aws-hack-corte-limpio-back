namespace CorteLimpio.Domain.Compartir;

/// <summary>Textos libres del perfil y del cliente: longitud y sin caracteres de control (NFR-007-13).</summary>
public static class TextoPerfil
{
    public static bool EsValido(string? texto, int minimo, int maximo) =>
        texto is not null
        && texto.Length >= minimo
        && texto.Length <= maximo
        && !texto.Any(EsControl);

    private static bool EsControl(char caracter) =>
        char.IsControl(caracter) || caracter is '\u2028' or '\u2029' or '\u200E' or '\u200F' or (>= '\u202A' and <= '\u202E') or (>= '\u2066' and <= '\u2069');
}
