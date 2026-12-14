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
    public const string ClaveCargasBucket = "CARGAS_BUCKET";
    public const string ClaveCargasKms = "CARGAS_KMS_KEY_ID";
    public const int CuotaCargasPorHora = 30;

    public string? BedrockModelId { get; set; }

    public string? TableName { get; set; }

    public string? CacheTableName { get; set; }

    public int? CuotaBorradoresPorHora { get; set; } = CuotaPredeterminada;

    public decimal? IvaTasa { get; set; }

    public IReadOnlyList<string> CorsOrigins { get; set; } = [];

    public string? GuardrailId { get; set; }

    public string? GuardrailVersion { get; set; }

    /// <summary>Bucket de cargas temporales de imágenes (spec 008).</summary>
    public string? CargasBucket { get; set; }

    /// <summary>ARN de la CMK con la que S3 cifra las cargas (FR-008-02).</summary>
    public string? CargasKmsKeyId { get; set; }
}
