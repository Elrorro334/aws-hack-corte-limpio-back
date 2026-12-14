using System.Security.Cryptography;
using CorteLimpio.Application.Abstractions.Puertos;

namespace CorteLimpio.Infrastructure.Comun;

/// <summary>Token del enlace público: 256 bits de <see cref="RandomNumberGenerator"/> en base64url sin relleno (NFR-007-01).</summary>
internal sealed class GeneradorTokenSeguro : IGeneradorToken
{
    public const int Bytes = 32;

    public string Generar() => Base64Url(RandomNumberGenerator.GetBytes(Bytes));

    internal static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
