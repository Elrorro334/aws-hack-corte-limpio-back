using Amazon.CDK;
using CorteLimpio.Infra;

var app = new App();

_ = new CorteLimpioStack(app, "CorteLimpioStack", new StackProps
{
    Env = new Amazon.CDK.Environment
    {
        Account = System.Environment.GetEnvironmentVariable("CDK_DEFAULT_ACCOUNT"),
        Region = "us-east-2"
    },
    Description = "Corte Limpio: copiloto de cotización serverless"
});

app.Synth();
