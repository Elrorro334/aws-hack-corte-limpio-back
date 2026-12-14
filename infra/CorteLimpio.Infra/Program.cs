using Amazon.CDK;
using CorteLimpio.Infra;

var app = new App();

string? Contexto(string clave) => app.Node.TryGetContext(clave)?.ToString();

var entorno = new Amazon.CDK.Environment
{
    Account = System.Environment.GetEnvironmentVariable("CDK_DEFAULT_ACCOUNT"),
    Region = "us-east-2"
};

var principal = new CorteLimpioStack(app, "CorteLimpioStack", new StackProps
{
    Env = entorno,
    Description = "Corte Limpio: copiloto de cotización serverless"
}, ContextoCdk.Configuracion(Contexto));
ReglasNag.Aplicar(principal);

_ = new DespliegueStack(app, "CorteLimpioDespliegue", new StackProps
{
    Env = entorno,
    Description = "Corte Limpio: rol de despliegue con OIDC para GitHub Actions"
}, ContextoCdk.Repositorio(Contexto), ContextoCdk.Entorno(Contexto));

app.Synth();
