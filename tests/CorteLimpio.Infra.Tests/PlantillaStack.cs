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
        var ruta = Path.Combine(Path.GetTempPath(), "corte-limpio-infra-tests", "codigo");
        Directory.CreateDirectory(ruta);
        File.WriteAllText(Path.Combine(ruta, "CorteLimpio.Api.dll"), "prueba");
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
}
