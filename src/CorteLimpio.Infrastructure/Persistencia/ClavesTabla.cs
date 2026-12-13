using System.Security.Cryptography;
using System.Text;

namespace CorteLimpio.Infrastructure.Persistencia;

internal static class ClavesTabla
{
    public const string Pk = "PK";
    public const string Sk = "SK";
    public const string PkCatalogo = "CATALOGO";
    public const string PrefijoMaterial = "MAT#";
    public const string PrefijoUsuario = "USR#";
    public const string PrefijoCotizacion = "COT#";

    public static string PkUsuario(string propietarioId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(propietarioId);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(propietarioId));
        return PrefijoUsuario + Convert.ToHexStringLower(hash);
    }

    public static string SkCotizacion(string id) => PrefijoCotizacion + id;

    public static string SkMaterial(string categoria, string clave) => $"{PrefijoMaterial}{categoria}#{clave}";
}
