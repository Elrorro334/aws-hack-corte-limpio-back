using System.Text.Json;
using System.Text.Json.Nodes;
using Amazon.CDK;
using Amazon.CDK.Assertions;

namespace CorteLimpio.Infra.Tests;

internal static class PlantillaStack
{
    public const string Coleccion = "CDK";

    private static readonly Lazy<string> RutaCodigo = new(() =>
    {
        var ruta = Path.Join(Path.GetTempPath(), "corte-limpio-infra-tests", "codigo");
        Directory.CreateDirectory(ruta);
        File.WriteAllText(Path.Join(ruta, "CorteLimpio.Api.dll"), "prueba");
        return ruta;
    });

    private static readonly Lazy<(Template Plantilla, JsonObject Json)> Predeterminada = new(() => Crear(new ConfiguracionStack()));

    public static Template Plantilla => Predeterminada.Value.Plantilla;

    public static JsonObject Json => Predeterminada.Value.Json;

    public static (Template Plantilla, JsonObject Json) Crear(ConfiguracionStack configuracion)
    {
        var app = new App();
        var stack = new CorteLimpioStack(app, "Prueba", new StackProps
        {
            Env = new Amazon.CDK.Environment { Account = "123456789012", Region = "us-east-2" }
        }, configuracion with { RutaCodigoLambda = RutaCodigo.Value });

        var plantilla = Template.FromStack(stack);
        var json = JsonNode.Parse(JsonSerializer.Serialize(plantilla.ToJSON()))!.AsObject();
        return (plantilla, json);
    }

    public static IEnumerable<JsonObject> Recursos(JsonObject json, string tipo) =>
        json["Resources"]!.AsObject()
            .Select(par => par.Value!.AsObject())
            .Where(recurso => (string?)recurso["Type"] == tipo);

    public static IEnumerable<(string Id, JsonObject Recurso)> RecursosConId(JsonObject json, string tipo) =>
        json["Resources"]!.AsObject()
            .Where(par => (string?)par.Value!["Type"] == tipo)
            .Select(par => (par.Key, par.Value!.AsObject()));

    public static IReadOnlyList<string> HallazgosNag()
    {
        var app = new App();
        var stack = new CorteLimpioStack(app, "Nag", new StackProps
        {
            Env = new Amazon.CDK.Environment { Account = "123456789012", Region = "us-east-2" }
        }, new ConfiguracionStack { RutaCodigoLambda = RutaCodigo.Value, PrefijoDominioCognito = "corte-limpio-pruebas" });

        ReglasNag.Aplicar(stack);
        var anotaciones = Amazon.CDK.Assertions.Annotations.FromStack(stack);
#pragma warning disable CS0612
        return
        [
            .. anotaciones.FindError("*", Match.StringLikeRegexp("AwsSolutions-.*"))
                .Select(m => $"{m.Id}: {m.Entry.Data}")
        ];
#pragma warning restore CS0612
    }
}
