namespace CorteLimpio.Infrastructure.Configuracion;

public sealed class OpcionesCorteLimpio
{
    public const string ClaveModelo = "BEDROCK_MODEL_ID";
    public const string ClaveTabla = "TABLE_NAME";
    public const string ClaveIva = "IVA_TASA";
    public const string ClaveCors = "CORS_ORIGINS";
    public const string ClaveTablaCache = "CACHE_TABLE_NAME";
    public const string ClaveCuota = "CUOTA_BORRADORES_POR_HORA";
    public const int CuotaPredeterminada = 30;
    public const string ClaveGuardrailId = "BEDROCK_GUARDRAIL_ID";
    public const string ClaveGuardrailVersion = "BEDROCK_GUARDRAIL_VERSION";

    public string? BedrockModelId { get; set; }

    public string? TableName { get; set; }

    public string? CacheTableName { get; set; }

    public int? CuotaBorradoresPorHora { get; set; } = CuotaPredeterminada;

    public decimal? IvaTasa { get; set; }

    public IReadOnlyList<string> CorsOrigins { get; set; } = [];

    public string? GuardrailId { get; set; }

    public string? GuardrailVersion { get; set; }
}
