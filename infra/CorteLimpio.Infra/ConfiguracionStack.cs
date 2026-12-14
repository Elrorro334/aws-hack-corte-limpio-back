namespace CorteLimpio.Infra;

public sealed record ConfiguracionStack
{
    public const string ModeloPredeterminado = "us.anthropic.claude-haiku-4-5-20251001-v1:0";
    public const string RutaCodigoPredeterminada = "src/CorteLimpio.Api/bin/Release/net10.0/linux-arm64/publish";

    public string BedrockModelId { get; init; } = ModeloPredeterminado;

    public IReadOnlyList<string> CorsOrigins { get; init; } = ["http://localhost:3000"];

    public IReadOnlyList<string> UrlsCallback { get; init; } = ["http://localhost:3000/api/auth/callback"];

    public IReadOnlyList<string> UrlsLogout { get; init; } = ["http://localhost:3000/sesion-cerrada"];

    public string? PrefijoDominioCognito { get; init; }

    public string RutaParametros { get; init; } = "/corte-limpio";

    public string IvaTasa { get; init; } = "0.16";

    public int CuotaBorradoresPorHora { get; init; } = 30;

    public string RutaCodigoLambda { get; init; } = RutaCodigoPredeterminada;

    public double? ConcurrenciaReservada { get; init; } = 5;

    public bool ConservarDatos { get; init; } = true;

    public string? CorreoAlertas { get; init; }
}
