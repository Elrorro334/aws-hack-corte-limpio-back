using System.Security.Cryptography;
using CorteLimpio.Application.Abstractions.Puertos;

namespace CorteLimpio.Infrastructure.Comun;

internal sealed class UlidGeneradorId(TimeProvider timeProvider) : IGeneradorId
{
    private const string Alfabeto = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    private const int BytesAleatorios = 10;

    public string Nuevo()
    {
        Span<byte> aleatorio = stackalloc byte[BytesAleatorios];
        RandomNumberGenerator.Fill(aleatorio);
        return Codificar(timeProvider.GetUtcNow().ToUnixTimeMilliseconds(), aleatorio);
    }

    internal static string Codificar(long milisegundos, ReadOnlySpan<byte> aleatorio)
    {
        if (milisegundos < 0 || milisegundos > 0xFFFF_FFFF_FFFF)
        {
            throw new ArgumentOutOfRangeException(nameof(milisegundos));
        }

        if (aleatorio.Length != BytesAleatorios)
        {
            throw new ArgumentException($"Se requieren {BytesAleatorios} bytes aleatorios.", nameof(aleatorio));
        }

        Span<char> resultado = stackalloc char[26];
        var tiempo = (ulong)milisegundos;
        for (var i = 9; i >= 0; i--)
        {
            resultado[i] = Alfabeto[(int)(tiempo & 31)];
            tiempo >>= 5;
        }

        var alto = ((ulong)aleatorio[0] << 32) | ((ulong)aleatorio[1] << 24) | ((ulong)aleatorio[2] << 16)
            | ((ulong)aleatorio[3] << 8) | aleatorio[4];
        var bajo = ((ulong)aleatorio[5] << 32) | ((ulong)aleatorio[6] << 24) | ((ulong)aleatorio[7] << 16)
            | ((ulong)aleatorio[8] << 8) | aleatorio[9];

        for (var i = 17; i >= 10; i--)
        {
            resultado[i] = Alfabeto[(int)(alto & 31)];
            alto >>= 5;
        }

        for (var i = 25; i >= 18; i--)
        {
            resultado[i] = Alfabeto[(int)(bajo & 31)];
            bajo >>= 5;
        }

        return new string(resultado);
    }
}
