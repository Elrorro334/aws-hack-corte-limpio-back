using System.Buffers.Text;
using System.Text.Json;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Application.Cotizaciones.ListarCotizaciones;
using CorteLimpio.Domain.Comun;

namespace CorteLimpio.Application.Cotizaciones.BuscarCotizaciones;

public static class CursorBusqueda
{
    public const int LongitudMaxima = 160;
    public const int VersionActual = 1;

    private static readonly Error CursorInvalido = ErroresAplicacion.ParametrosInvalidos("El cursor no es válido para estos filtros.");

    public static string Codificar(string id, string huella)
    {
        if (!CursorListado.EsUlidValido(id))
        {
            throw new ArgumentException("El identificador debe ser un ULID válido.", nameof(id));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(huella);
        var json = JsonSerializer.SerializeToUtf8Bytes(new PayloadCursorBusqueda(VersionActual, id, huella));
        return Base64Url.EncodeToString(json);
    }

    public static Result<string> Decodificar(string? texto, string huellaEsperada)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(huellaEsperada);

        if (string.IsNullOrEmpty(texto) || texto.Length > LongitudMaxima || !texto.All(EsCaracterBase64Url))
        {
            return Result.Fallo<string>(CursorInvalido);
        }

        try
        {
            var payload = JsonSerializer.Deserialize<PayloadCursorBusqueda>(
                Base64Url.DecodeFromChars(texto.AsSpan()),
                OpcionesJson);

            return payload is { V: VersionActual }
                && CursorListado.EsUlidValido(payload.Id)
                && string.Equals(payload.F, huellaEsperada, StringComparison.Ordinal)
                    ? Result.Exito(payload.Id)
                    : Result.Fallo<string>(CursorInvalido);
        }
        catch (Exception ex) when (ex is FormatException or JsonException)
        {
            return Result.Fallo<string>(CursorInvalido);
        }
    }

    private static readonly JsonSerializerOptions OpcionesJson = new()
    {
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true
    };

    private static bool EsCaracterBase64Url(char c) =>
        c is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-' or '_';

    private sealed record PayloadCursorBusqueda(
        [property: System.Text.Json.Serialization.JsonPropertyName("v")] int V,
        [property: System.Text.Json.Serialization.JsonPropertyName("id")] string Id,
        [property: System.Text.Json.Serialization.JsonPropertyName("f")] string F);
}
