using System.Globalization;
using Microsoft.Extensions.Configuration;

namespace CorteLimpio.Infrastructure.Configuracion;

internal static class LectorOpcionesCorteLimpio
{
    public static void Leer(IConfiguration configuracion, OpcionesCorteLimpio opciones)
    {
        opciones.BedrockModelId = Texto(configuracion, OpcionesCorteLimpio.ClaveModelo);
        opciones.TableName = Texto(configuracion, OpcionesCorteLimpio.ClaveTabla);
        opciones.CacheTableName = Texto(configuracion, OpcionesCorteLimpio.ClaveTablaCache);
        var cuota = Texto(configuracion, OpcionesCorteLimpio.ClaveCuota);
        opciones.CuotaBorradoresPorHora = cuota is null
            ? OpcionesCorteLimpio.CuotaPredeterminada
            : int.TryParse(cuota, NumberStyles.None, CultureInfo.InvariantCulture, out var valor) ? valor : null;
        opciones.IvaTasa = decimal.TryParse(
            Texto(configuracion, OpcionesCorteLimpio.ClaveIva),
            NumberStyles.Number,
            CultureInfo.InvariantCulture,
            out var iva)
            ? iva
            : null;
        opciones.CorsOrigins = (Texto(configuracion, OpcionesCorteLimpio.ClaveCors) ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        opciones.GuardrailId = Texto(configuracion, OpcionesCorteLimpio.ClaveGuardrailId);
        opciones.GuardrailVersion = Texto(configuracion, OpcionesCorteLimpio.ClaveGuardrailVersion);
        opciones.CargasBucket = Texto(configuracion, OpcionesCorteLimpio.ClaveCargasBucket);
        opciones.CargasKmsKeyId = Texto(configuracion, OpcionesCorteLimpio.ClaveCargasKms);
    }

    private static string? Texto(IConfiguration configuracion, string clave)
    {
        var valor = configuracion[clave];
        return string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
    }
}
