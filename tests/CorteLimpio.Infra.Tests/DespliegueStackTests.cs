using System.Text.Json;
using System.Text.Json.Nodes;
using Amazon.CDK;
using Amazon.CDK.Assertions;
using Xunit;

namespace CorteLimpio.Infra.Tests;

[Collection(PlantillaStack.Coleccion)]
public sealed class DespliegueStackTests
{
    private static readonly Lazy<JsonObject> Json = new(() => Crear("dueno/repo", "produccion"));

    private static JsonObject Crear(string repositorio, string entorno)
    {
        var app = new App();
        var stack = new DespliegueStack(app, "Despliegue", new StackProps
        {
            Env = new Amazon.CDK.Environment { Account = "123456789012", Region = "us-east-2" }
        }, repositorio, entorno);
        return JsonNode.Parse(JsonSerializer.Serialize(Template.FromStack(stack).ToJSON()))!.AsObject();
    }

    private static JsonObject Unico(string tipo) =>
        Assert.Single(PlantillaStack.Recursos(Json.Value, tipo))["Properties"]!.AsObject();

    [Fact]
    public void T_044_ProveedorOidcDeGitHub()
    {
        var proveedor = Unico("AWS::IAM::OIDCProvider");
        Assert.Equal("https://token.actions.githubusercontent.com", (string?)proveedor["Url"]);
        Assert.Equal(["sts.amazonaws.com"], proveedor["ClientIdList"]!.AsArray().Select(c => (string)c!));
    }

    [Fact]
    public void T_044_RolSoloParaElEntornoDeProduccionDelRepositorio()
    {
        var rol = PlantillaStack.Recursos(Json.Value, "AWS::IAM::Role")
            .Single(r => (string?)r["Properties"]!["RoleName"] == "corte-limpio-despliegue-github")["Properties"]!;

        Assert.Equal(3600, (int)rol["MaxSessionDuration"]!);
        var declaracion = Assert.Single(rol["AssumeRolePolicyDocument"]!["Statement"]!.AsArray())!;
        Assert.Equal("sts:AssumeRoleWithWebIdentity", (string?)declaracion["Action"]);
        var condicion = declaracion["Condition"]!["StringEquals"]!;
        Assert.Equal("sts.amazonaws.com", (string?)condicion["token.actions.githubusercontent.com:aud"]);
        Assert.Equal("repo:dueno/repo:environment:produccion", (string?)condicion["token.actions.githubusercontent.com:sub"]);
        Assert.Null(declaracion["Condition"]!["StringLike"]);
    }

    [Fact]
    public void T_044_SoloPuedeAsumirLosRolesDeBootstrapDeCdk()
    {
        var declaraciones = PlantillaStack.Recursos(Json.Value, "AWS::IAM::Policy")
            .SelectMany(p => p["Properties"]!["PolicyDocument"]!["Statement"]!.AsArray())
            .ToList();

        var declaracion = Assert.Single(declaraciones)!;
        Assert.Equal("AsumirRolesDeBootstrapDeCdk", (string?)declaracion["Sid"]);
        Assert.Equal("sts:AssumeRole", (string?)declaracion["Action"]);
        var recursos = declaracion["Resource"]!.AsArray().Select(r => r!.ToJsonString()).ToList();
        Assert.Equal(3, recursos.Count);
        string[] roles = ["deploy-role", "file-publishing-role", "lookup-role"];
        for (var i = 0; i < roles.Length; i++)
        {
            Assert.Contains($":iam::123456789012:role/cdk-hnb659fds-{roles[i]}-123456789012-us-east-2", recursos[i], StringComparison.Ordinal);
        }

        Assert.All(recursos, r => Assert.DoesNotContain("*", r, StringComparison.Ordinal));
    }

    [Fact]
    public void T_044_SalidaConElArnDelRol() =>
        Assert.NotNull(Json.Value["Outputs"]!["RolDespliegueArn"]);

    [Fact]
    public void T_044_SujetoInmutableDeGitHub()
    {
        var json = Crear(ContextoCdk.RepositorioPredeterminado, "produccion");
        var rol = Assert.Single(PlantillaStack.Recursos(json, "AWS::IAM::Role"))["Properties"]!;
        var condicion = rol["AssumeRolePolicyDocument"]!["Statement"]![0]!["Condition"]!["StringEquals"]!;

        Assert.Equal(
            "repo:Elrorro334@171287380/aws-hack-corte-limpio-back@1494560982:environment:produccion",
            (string?)condicion["token.actions.githubusercontent.com:sub"]);
    }

    [Theory]
    [InlineData("", "produccion")]
    [InlineData("sin-propietario", "produccion")]
    [InlineData("a/b/c", "produccion")]
    [InlineData("dueno/repo", " ")]
    public void T_044_ParametrosInvalidos_Lanzan(string repositorio, string entorno) =>
        Assert.ThrowsAny<ArgumentException>(() => Crear(repositorio, entorno));
}
