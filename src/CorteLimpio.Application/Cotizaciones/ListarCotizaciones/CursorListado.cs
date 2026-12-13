using System.Buffers.Text;
using System.Text;
using System.Text.Json;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Domain.Comun;

namespace CorteLimpio.Application.Cotizaciones.ListarCotizaciones;

public static class CursorListado
{
    public const int LongitudMaxima = 128;
    public const int VersionActual = 1;
    private const int LongitudUlid = 26;
    private const string AlfabetoUlid = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    private static readonly Error CursorInvalido = ErroresAplicacion.ParametrosInvalidos("El cursor no es válido.");

    public static bool EsUlidValido(string? valor)
    {
        if (string.IsNullOrEmpty(valor) || valor.Length != LongitudUlid)
        {
            return false;
        }

        foreach (var caracter in valor)
        {
            if (!AlfabetoUlid.Contains(caracter, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    public static string Codificar(string id)
    {
        if (!EsUlidValido(id))
        {
            throw new ArgumentException("El identificador debe ser un ULID válido.", nameof(id));
        }

        var json = JsonSerializer.SerializeToUtf8Bytes(new PayloadCursor(VersionActual, id));
        return Base64Url.EncodeToString(json);
    }

    public static Result<string> Decodificar(string? texto)
    {
        if (string.IsNullOrEmpty(texto) || texto.Length > LongitudMaxima || !EsBase64Url(texto))
        {
            return Result.Fallo<string>(CursorInvalido);
        }

        var buffer = new byte[Base64Url.GetMaxDecodedLength(texto.Length)];
        if (!Base64Url.TryDecodeFromChars(texto.AsSpan(), buffer, out var escritos))
        {
            return Result.Fallo<string>(CursorInvalido);
        }

        try
        {
            using var documento = JsonDocument.Parse(buffer.AsMemory(0, escritos));
            return ExtraerId(documento.RootElement);
        }
        catch (JsonException)
        {
            return Result.Fallo<string>(CursorInvalido);
        }
    }

    private static Result<string> ExtraerId(JsonElement raiz)
    {
        if (raiz.ValueKind != JsonValueKind.Object)
        {
            return Result.Fallo<string>(CursorInvalido);
        }

        int? version = null;
        string? id = null;
        var propiedades = 0;

        foreach (var propiedad in raiz.EnumerateObject())
        {
            propiedades++;
            if (propiedad.Name == "v" && propiedad.Value.ValueKind == JsonValueKind.Number && propiedad.Value.TryGetInt32(out var v))
            {
                version = v;
            }
            else if (propiedad.Name == "id" && propiedad.Value.ValueKind == JsonValueKind.String)
            {
                id = propiedad.Value.GetString();
            }
            else
            {
                return Result.Fallo<string>(CursorInvalido);
            }
        }

        return propiedades == 2 && version == VersionActual && EsUlidValido(id)
            ? Result.Exito(id!)
            : Result.Fallo<string>(CursorInvalido);
    }

    private static bool EsBase64Url(string texto)
    {
        foreach (var c in texto)
        {
            var valido = (c is >= 'A' and <= 'Z')
                || (c is >= 'a' and <= 'z')
                || (c is >= '0' and <= '9')
                || c == '-'
                || c == '_';
            if (!valido)
            {
                return false;
            }
        }

        return true;
    }

    private sealed record PayloadCursor(int v, string id);
}
