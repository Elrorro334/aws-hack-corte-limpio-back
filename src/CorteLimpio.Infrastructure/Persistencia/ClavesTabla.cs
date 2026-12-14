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
    public const string PrefijoPublico = "COMP#";
    public const string SkPerfil = "PERFIL";

    public const string ExpiraEn = "expiraEn";

    public static string PkUsuario(string propietarioId) => PrefijoUsuario + HashUsuario(propietarioId);

    public static string HashUsuario(string propietarioId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(propietarioId);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(propietarioId)));
    }

    public static string PkIdempotencia(string propietarioId, string clave) => $"IDEM#{HashUsuario(propietarioId)}#{clave}";

    public static string PkCuota(string propietarioId, DateTimeOffset ventana) =>
        $"CUOTA#{HashUsuario(propietarioId)}#{ventana.UtcDateTime:yyyyMMddHH}";

    /// <summary>Llave del enlace público: solo el SHA-256 del token, nunca el token (NFR-007-01).</summary>
    public static string PkPublico(string tokenHash) => PrefijoPublico + tokenHash;

    public static string SkCotizacion(string id) => PrefijoCotizacion + id;

    public static string SkMaterial(string categoria, string clave) => $"{PrefijoMaterial}{categoria}#{clave}";
}
