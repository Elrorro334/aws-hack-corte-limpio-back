using System.Security.Cryptography;
using System.Text;

namespace CorteLimpio.Domain.Compartir;

/// <summary>Enlace activo guardado en el ítem de la cotización, dentro de la partición del dueño (NFR-007-01).</summary>
public sealed record EnlaceCompartido(
    string Token,
    string TokenHash,
    DateTimeOffset CreadoEn,
    DateTimeOffset InstantaneaEn,
    DateTimeOffset ExpiraEn)
{
    public bool EstaVigente(DateTimeOffset ahora) => ExpiraEn > ahora;

    public bool EstaDesactualizado(DateTimeOffset? actualizadaEn) => actualizadaEn > InstantaneaEn;

    public string Ruta => TokenCompartido.Ruta(Token);
}

public static class TokenCompartido
{
    public const int Longitud = 43;
    public const int PrefijoAuditoria = 8;

    public static bool EsFormatoValido(string? token) =>
        token is { Length: Longitud } && token.All(EsCaracterBase64Url);

    /// <summary>SHA-256 del token en hexadecimal: la única forma en que el token aparece en la llave pública.</summary>
    public static string Hash(string token)
    {
        ArgumentNullException.ThrowIfNull(token);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }

    public static string Ruta(string token) => "/c/" + token;

    private static bool EsCaracterBase64Url(char c) =>
        char.IsAsciiLetterOrDigit(c) || c is '-' or '_';
}
