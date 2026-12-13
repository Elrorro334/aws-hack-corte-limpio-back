using System.Globalization;
using Microsoft.Extensions.Configuration;

namespace CorteLimpio.Infrastructure.Configuracion;

internal static class LectorOpcionesCorteLimpio
{
    public static void Leer(IConfiguration configuracion, OpcionesCorteLimpio opciones)
    {
        opciones.BedrockModelId = Texto(configuracion, OpcionesCorteLimpio.ClaveModelo);
        opciones.TableName = Texto(configuracion, OpcionesCorteLimpio.ClaveTabla);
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
    }

    private static string? Texto(IConfiguration configuracion, string clave)
    {
        var valor = configuracion[clave];
        return string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
    }
}
