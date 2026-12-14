using Microsoft.Extensions.Options;

namespace CorteLimpio.Infrastructure.Configuracion;

internal sealed class ValidadorOpcionesCorteLimpio : IValidateOptions<OpcionesCorteLimpio>
{
    public ValidateOptionsResult Validate(string? name, OpcionesCorteLimpio options)
    {
        var fallas = new List<string>();

        if (string.IsNullOrWhiteSpace(options.BedrockModelId))
        {
            fallas.Add($"Falta la variable {OpcionesCorteLimpio.ClaveModelo}.");
        }

        if (string.IsNullOrWhiteSpace(options.TableName))
        {
            fallas.Add($"Falta la variable {OpcionesCorteLimpio.ClaveTabla}.");
        }

        if (string.IsNullOrWhiteSpace(options.CacheTableName))
        {
            fallas.Add($"Falta la variable {OpcionesCorteLimpio.ClaveTablaCache}.");
        }

        if (options.CuotaBorradoresPorHora is null or < 1 or > 1000)
        {
            fallas.Add($"La variable {OpcionesCorteLimpio.ClaveCuota} debe ser un entero entre 1 y 1000.");
        }

        if (options.IvaTasa is null or < 0m or > 1m)
        {
            fallas.Add($"La variable {OpcionesCorteLimpio.ClaveIva} debe ser un decimal entre 0 y 1.");
        }

        if (options.CorsOrigins.Count == 0)
        {
            fallas.Add($"Falta la variable {OpcionesCorteLimpio.ClaveCors}.");
        }
        else if (options.CorsOrigins.Any(origen => !EsOrigenValido(origen)))
        {
            fallas.Add($"La variable {OpcionesCorteLimpio.ClaveCors} solo admite orígenes http(s) absolutos sin ruta.");
        }

        if (string.IsNullOrWhiteSpace(options.GuardrailId) != string.IsNullOrWhiteSpace(options.GuardrailVersion))
        {
            fallas.Add(
                $"Las variables {OpcionesCorteLimpio.ClaveGuardrailId} y {OpcionesCorteLimpio.ClaveGuardrailVersion} van juntas.");
        }

        if (string.IsNullOrWhiteSpace(options.CargasBucket) != string.IsNullOrWhiteSpace(options.CargasKmsKeyId))
        {
            fallas.Add(
                $"Las variables {OpcionesCorteLimpio.ClaveCargasBucket} y {OpcionesCorteLimpio.ClaveCargasKms} van juntas.");
        }

        return fallas.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(fallas);
    }

    private static bool EsOrigenValido(string origen) =>
        Uri.TryCreate(origen, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
        && uri.AbsolutePath == "/"
        && string.IsNullOrEmpty(uri.Query)
        && !origen.EndsWith('/');
}
