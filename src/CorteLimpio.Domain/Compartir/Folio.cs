namespace CorteLimpio.Domain.Compartir;

public static class Folio
{
    public const string Prefijo = "CL-";
    public const int Caracteres = 8;

    /// <summary><c>CL-</c> y los últimos 8 caracteres del ULID de la cotización.</summary>
    public static string De(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentOutOfRangeException.ThrowIfLessThan(id.Length, Caracteres);
        return Prefijo + id[^Caracteres..].ToUpperInvariant();
    }
}
