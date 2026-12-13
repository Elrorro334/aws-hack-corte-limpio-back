using System.Globalization;
using Amazon.CDK;
using CorteLimpio.Infra;

var app = new App();

string? Contexto(string clave) => app.Node.TryGetContext(clave)?.ToString();

var configuracion = new ConfiguracionStack
{
    BedrockModelId = Contexto("bedrockModelId") ?? ConfiguracionStack.ModeloPredeterminado,
    CorsOrigins = (Contexto("corsOrigins") ?? "http://localhost:3000")
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
    IvaTasa = Contexto("ivaTasa") ?? "0.16",
    RutaCodigoLambda = Contexto("lambdaCodePath") ?? ConfiguracionStack.RutaCodigoPredeterminada,
    ConcurrenciaReservada = double.TryParse(Contexto("reservedConcurrency"), NumberStyles.Number, CultureInfo.InvariantCulture, out var concurrencia)
        ? (concurrencia > 0 ? concurrencia : null)
        : 5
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

app.Synth();
