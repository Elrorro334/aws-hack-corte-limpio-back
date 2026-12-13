using System.Globalization;
using Amazon.CDK;
using CorteLimpio.Infra;

var app = new App();

string? Contexto(string clave) => app.Node.TryGetContext(clave)?.ToString();

static string[] Lista(string valor) => valor.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

static double? ConcurrenciaReservada(string? valor)
{
    if (!double.TryParse(valor, NumberStyles.Number, CultureInfo.InvariantCulture, out var concurrencia))
    {
        return 5;
    }

    return concurrencia > 0 ? concurrencia : null;
}

var configuracion = new ConfiguracionStack
{
    BedrockModelId = Contexto("bedrockModelId") ?? ConfiguracionStack.ModeloPredeterminado,
    CorsOrigins = Lista(Contexto("corsOrigins") ?? "http://localhost:3000"),
    RutaParametros = Contexto("ssmPath") ?? "/corte-limpio",
    IvaTasa = Contexto("ivaTasa") ?? "0.16",
    CuotaBorradoresPorHora = int.TryParse(Contexto("quotaPerHour"), out var cuota) ? cuota : 30,
    UrlsCallback = Lista(Contexto("callbackUrls") ?? "http://localhost:3000/api/auth/callback"),
    UrlsLogout = Lista(Contexto("logoutUrls") ?? "http://localhost:3000/sesion-cerrada"),
    PrefijoDominioCognito = Contexto("cognitoDomainPrefix"),
    RutaCodigoLambda = Contexto("lambdaCodePath") ?? ConfiguracionStack.RutaCodigoPredeterminada,
    ConcurrenciaReservada = ConcurrenciaReservada(Contexto("reservedConcurrency"))
};

_ = new CorteLimpioStack(app, "CorteLimpioStack", new StackProps
{
    Env = new Amazon.CDK.Environment
    {
        Account = System.Environment.GetEnvironmentVariable("CDK_DEFAULT_ACCOUNT"),
        Region = "us-east-2"
    },
    Description = "Corte Limpio: copiloto de cotización serverless"
}, configuracion);

_ = new DespliegueStack(app, "CorteLimpioDespliegue", new StackProps
{
    Env = new Amazon.CDK.Environment
    {
        Account = System.Environment.GetEnvironmentVariable("CDK_DEFAULT_ACCOUNT"),
        Region = "us-east-2"
    },
    Description = "Corte Limpio: rol de despliegue con OIDC para GitHub Actions"
}, Contexto("githubRepo") ?? "Elrorro334/aws-hack-corte-limpio-back", Contexto("githubEnvironment") ?? "produccion");

app.Synth();
