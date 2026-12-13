using System.Globalization;

namespace CorteLimpio.Infra;

public static class ContextoCdk
{
    public const string RepositorioPredeterminado = "Elrorro334@171287380/aws-hack-corte-limpio-back@1494560982";
    public const string EntornoPredeterminado = "produccion";
    public const double ConcurrenciaPredeterminada = 5;

    public static ConfiguracionStack Configuracion(Func<string, string?> contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);

        return new ConfiguracionStack
        {
            BedrockModelId = contexto("bedrockModelId") ?? ConfiguracionStack.ModeloPredeterminado,
            CorsOrigins = Lista(contexto("corsOrigins") ?? "http://localhost:3000"),
            RutaParametros = contexto("ssmPath") ?? "/corte-limpio",
            IvaTasa = contexto("ivaTasa") ?? "0.16",
            CuotaBorradoresPorHora = int.TryParse(contexto("quotaPerHour"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var cuota) ? cuota : 30,
            UrlsCallback = Lista(contexto("callbackUrls") ?? "http://localhost:3000/api/auth/callback"),
            UrlsLogout = Lista(contexto("logoutUrls") ?? "http://localhost:3000/sesion-cerrada"),
            PrefijoDominioCognito = contexto("cognitoDomainPrefix"),
            RutaCodigoLambda = contexto("lambdaCodePath") ?? ConfiguracionStack.RutaCodigoPredeterminada,
            ConcurrenciaReservada = ConcurrenciaReservada(contexto("reservedConcurrency")),
            CorreoAlertas = string.IsNullOrWhiteSpace(contexto("alertasCorreo")) ? null : contexto("alertasCorreo")
        };
    }

    public static string Repositorio(Func<string, string?> contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        return contexto("githubRepo") ?? RepositorioPredeterminado;
    }

    public static string Entorno(Func<string, string?> contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        return contexto("githubEnvironment") ?? EntornoPredeterminado;
    }

    public static string[] Lista(string valor)
    {
        ArgumentNullException.ThrowIfNull(valor);
        return valor.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    public static double? ConcurrenciaReservada(string? valor)
    {
        if (!double.TryParse(valor, NumberStyles.Number, CultureInfo.InvariantCulture, out var concurrencia))
        {
            return ConcurrenciaPredeterminada;
        }

        return concurrencia > 0 ? concurrencia : null;
    }
}
