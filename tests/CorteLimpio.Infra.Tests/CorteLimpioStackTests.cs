using System.Text.Json.Nodes;
using Amazon.CDK.Assertions;
using Xunit;

namespace CorteLimpio.Infra.Tests;

public sealed class CorteLimpioStackTests
{
    private static readonly string[] TiposPermitidos =
    [
        "AWS::KMS::Key",
        "AWS::DynamoDB::GlobalTable",
        "AWS::Lambda::Function",
        "AWS::Lambda::Permission",
        "AWS::Logs::LogGroup",
        "AWS::IAM::Role",
        "AWS::IAM::Policy",
        "AWS::ApiGateway::RestApi",
        "AWS::ApiGateway::Deployment",
        "AWS::ApiGateway::Stage",
        "AWS::ApiGateway::Resource",
        "AWS::ApiGateway::Method",
        "AWS::ApiGateway::Model",
        "AWS::ApiGateway::RequestValidator",
        "AWS::ApiGateway::GatewayResponse",
        "AWS::CDK::Metadata"
    ];

    private static Template Plantilla => PlantillaStack.Plantilla;

    [Fact]
    public void CA_001_12_SoloRecursosPermitidosSinCargoPorHora()
    {
        var tipos = PlantillaStack.Json["Resources"]!.AsObject()
            .Select(par => (string)par.Value!["Type"]!)
            .Distinct()
            .ToList();

        Assert.All(tipos, tipo => Assert.Contains(tipo, TiposPermitidos));
    }

    [Fact]
    public void T_021_TablaPrincipal_OnDemandConPitrKmsYProteccion()
    {
        Plantilla.HasResourceProperties("AWS::DynamoDB::GlobalTable", new Dictionary<string, object>
        {
            ["BillingMode"] = "PAY_PER_REQUEST",
            ["KeySchema"] = new object[]
            {
                new Dictionary<string, object> { ["AttributeName"] = "PK", ["KeyType"] = "HASH" },
                new Dictionary<string, object> { ["AttributeName"] = "SK", ["KeyType"] = "RANGE" }
            },
            ["SSESpecification"] = new Dictionary<string, object> { ["SSEEnabled"] = true, ["SSEType"] = "KMS" },
            ["Replicas"] = new object[]
            {
                Match.ObjectLike(new Dictionary<string, object>
                {
                    ["Region"] = "us-east-2",
                    ["DeletionProtectionEnabled"] = true,
                    ["PointInTimeRecoverySpecification"] = Match.ObjectLike(new Dictionary<string, object>
                    {
                        ["PointInTimeRecoveryEnabled"] = true
                    })
                })
            }
        });
    }

    [Fact]
    public void T_021_TablaCache_ConTtl()
    {
        Plantilla.ResourceCountIs("AWS::DynamoDB::GlobalTable", 2);
        Plantilla.HasResourceProperties("AWS::DynamoDB::GlobalTable", new Dictionary<string, object>
        {
            ["KeySchema"] = new object[] { new Dictionary<string, object> { ["AttributeName"] = "PK", ["KeyType"] = "HASH" } },
            ["TimeToLiveSpecification"] = new Dictionary<string, object> { ["AttributeName"] = "expiraEn", ["Enabled"] = true }
        });
    }

    [Fact]
    public void LlaveKms_ConRotacion()
    {
        Plantilla.ResourceCountIs("AWS::KMS::Key", 1);
        Plantilla.HasResourceProperties("AWS::KMS::Key", new Dictionary<string, object> { ["EnableKeyRotation"] = true });
        Plantilla.HasResource("AWS::KMS::Key", new Dictionary<string, object> { ["DeletionPolicy"] = "Retain" });
    }

    [Fact]
    public void SinConservarDatos_PermiteBorrar()
    {
        var (plantilla, _) = PlantillaStack.Crear(new ConfiguracionStack { ConservarDatos = false });

        plantilla.HasResource("AWS::KMS::Key", new Dictionary<string, object> { ["DeletionPolicy"] = "Delete" });
        plantilla.HasResourceProperties("AWS::DynamoDB::GlobalTable", new Dictionary<string, object>
        {
            ["Replicas"] = new object[]
            {
                Match.ObjectLike(new Dictionary<string, object> { ["DeletionProtectionEnabled"] = false })
            }
        });
    }

    [Fact]
    public void T_022_Lambda_Dotnet10Arm64ConConcurrenciaYVariables()
    {
        Plantilla.ResourceCountIs("AWS::Lambda::Function", 1);
        Plantilla.HasResourceProperties("AWS::Lambda::Function", new Dictionary<string, object>
        {
            ["Runtime"] = "dotnet10",
            ["Architectures"] = new[] { "arm64" },
            ["Handler"] = "CorteLimpio.Api",
            ["MemorySize"] = 1024,
            ["Timeout"] = 20,
            ["ReservedConcurrentExecutions"] = 5,
            ["Environment"] = new Dictionary<string, object>
            {
                ["Variables"] = Match.ObjectLike(new Dictionary<string, object>
                {
                    ["ASPNETCORE_ENVIRONMENT"] = "Production",
                    ["BEDROCK_MODEL_ID"] = "us.anthropic.claude-haiku-4-5-20251001-v1:0",
                    ["IVA_TASA"] = "0.16",
                    ["CORS_ORIGINS"] = "http://localhost:3000",
                    ["TABLE_NAME"] = Match.AnyValue(),
                    ["CACHE_TABLE_NAME"] = Match.AnyValue()
                })
            }
        });
    }

    [Fact]
    public void SinConcurrenciaReservada_NoLaDefine()
    {
        var (_, json) = PlantillaStack.Crear(new ConfiguracionStack { ConcurrenciaReservada = null });

        var funcion = Assert.Single(PlantillaStack.Recursos(json, "AWS::Lambda::Function"));
        Assert.Null(funcion["Properties"]!["ReservedConcurrentExecutions"]);
    }

    [Fact]
    public void NFR_001_09_Logs_SieteDiasCifrados()
    {
        Plantilla.ResourceCountIs("AWS::Logs::LogGroup", 2);
        Plantilla.AllResourcesProperties("AWS::Logs::LogGroup", new Dictionary<string, object>
        {
            ["RetentionInDays"] = 7,
            ["KmsKeyId"] = Match.AnyValue()
        });
    }

    [Fact]
    public void T_022_RestApiRegionalConThrottlingYLogsDeAcceso()
    {
        Plantilla.HasResourceProperties("AWS::ApiGateway::RestApi", new Dictionary<string, object>
        {
            ["EndpointConfiguration"] = new Dictionary<string, object> { ["Types"] = new[] { "REGIONAL" } }
        });
        Plantilla.HasResourceProperties("AWS::ApiGateway::Stage", new Dictionary<string, object>
        {
            ["StageName"] = "v1",
            ["AccessLogSetting"] = Match.ObjectLike(new Dictionary<string, object> { ["DestinationArn"] = Match.AnyValue() }),
            ["MethodSettings"] = new object[]
            {
                Match.ObjectLike(new Dictionary<string, object>
                {
                    ["ThrottlingRateLimit"] = 20,
                    ["ThrottlingBurstLimit"] = 40,
                    ["HttpMethod"] = "*",
                    ["ResourcePath"] = "/*"
                })
            }
        });
    }

    [Fact]
    public void T_022_MetodosDelContratoConValidacionDeCuerpo()
    {
        var metodos = PlantillaStack.Recursos(PlantillaStack.Json, "AWS::ApiGateway::Method").ToList();
        var verbos = metodos.Select(m => (string)m["Properties"]!["HttpMethod"]!).Where(v => v != "OPTIONS").OrderBy(v => v).ToList();

        Assert.Equal(["GET", "GET", "GET", "POST", "PUT"], verbos);
        Assert.Equal(2, metodos.Count(m => m["Properties"]!["RequestValidatorId"] is not null));
        Plantilla.ResourceCountIs("AWS::ApiGateway::Model", 2);
        Plantilla.HasResourceProperties("AWS::ApiGateway::RequestValidator", new Dictionary<string, object>
        {
            ["ValidateRequestBody"] = true,
            ["ValidateRequestParameters"] = true
        });
    }

    [Fact]
    public void T_022_ModeloDeBorrador_LimitaDescripcion()
    {
        Plantilla.HasResourceProperties("AWS::ApiGateway::Model", new Dictionary<string, object>
        {
            ["Name"] = "GenerarBorradorSolicitud",
            ["Schema"] = Match.ObjectLike(new Dictionary<string, object>
            {
                ["additionalProperties"] = false,
                ["required"] = new[] { "descripcion" },
                ["properties"] = Match.ObjectLike(new Dictionary<string, object>
                {
                    ["descripcion"] = new Dictionary<string, object> { ["type"] = "string", ["minLength"] = 1, ["maxLength"] = 2000 }
                })
            })
        });
        Plantilla.HasResourceProperties("AWS::ApiGateway::Model", new Dictionary<string, object>
        {
            ["Name"] = "ActualizarPartidasSolicitud",
            ["Schema"] = Match.ObjectLike(new Dictionary<string, object>
            {
                ["properties"] = Match.ObjectLike(new Dictionary<string, object>
                {
                    ["partidas"] = Match.ObjectLike(new Dictionary<string, object> { ["minItems"] = 1, ["maxItems"] = 50 })
                })
            })
        });
    }

    [Fact]
    public void NFR_001_07_CorsSoloOrigenesConfigurados()
    {
        var (_, json) = PlantillaStack.Crear(new ConfiguracionStack { CorsOrigins = ["https://app.example.com"] });

        var texto = json.ToJsonString();
        Assert.Contains("https://app.example.com", texto, StringComparison.Ordinal);
        Assert.DoesNotContain("'*'", texto, StringComparison.Ordinal);
    }

    [Fact]
    public void CorsVacio_Lanza()
    {
        Assert.Throws<ArgumentException>(() => PlantillaStack.Crear(new ConfiguracionStack { CorsOrigins = [] }));
    }

    [Fact]
    public void RespuestasDeGateway_SiguenEsquemaError()
    {
        Plantilla.ResourceCountIs("AWS::ApiGateway::GatewayResponse", 3);
        Plantilla.HasResourceProperties("AWS::ApiGateway::GatewayResponse", new Dictionary<string, object>
        {
            ["ResponseType"] = "THROTTLED",
            ["StatusCode"] = "429",
            ["ResponseTemplates"] = new Dictionary<string, object>
            {
                ["application/json"] = Match.StringLikeRegexp("LIMITE_EXCEDIDO")
            }
        });
        Plantilla.HasResourceProperties("AWS::ApiGateway::GatewayResponse", new Dictionary<string, object>
        {
            ["ResponseType"] = "BAD_REQUEST_BODY",
            ["ResponseTemplates"] = new Dictionary<string, object>
            {
                ["application/json"] = Match.StringLikeRegexp("DESCRIPCION_INVALIDA.*PARTIDAS_INVALIDAS|PARTIDAS_INVALIDAS.*DESCRIPCION_INVALIDA")
            }
        });
    }

    [Fact]
    public void CA_001_12_RolSinComodinesDeAccion()
    {
        var acciones = PlantillaStack.Recursos(PlantillaStack.Json, "AWS::IAM::Policy")
            .SelectMany(p => p["Properties"]!["PolicyDocument"]!["Statement"]!.AsArray())
            .SelectMany(s => s!["Action"] is JsonArray lista ? lista.Select(a => (string)a!) : [(string)s["Action"]!])
            .ToList();

        Assert.NotEmpty(acciones);
        Assert.All(acciones, accion => Assert.DoesNotContain("*", accion, StringComparison.Ordinal));
        Assert.Contains("bedrock:InvokeModel", acciones);
    }

    [Fact]
    public void T_023_PermisoDeBedrock_SoloModeloConfigurado()
    {
        var declaracion = PlantillaStack.Recursos(PlantillaStack.Json, "AWS::IAM::Policy")
            .SelectMany(p => p["Properties"]!["PolicyDocument"]!["Statement"]!.AsArray())
            .Single(s => (string?)s!["Sid"] == "InvocarModeloDelCopiloto")!;

        var recursos = declaracion["Resource"]!.AsArray().Select(r => r!.ToJsonString().Replace("\"", string.Empty, StringComparison.Ordinal)).ToList();

        Assert.Equal("bedrock:InvokeModel", (string?)declaracion["Action"]);
        Assert.Equal(2, recursos.Count);
        Assert.Contains(recursos, r => r.Contains(":bedrock:us-east-2:123456789012:inference-profile/us.anthropic.claude-haiku-4-5-20251001-v1:0", StringComparison.Ordinal));
        Assert.Contains(recursos, r => r.Contains(":bedrock:*::foundation-model/anthropic.claude-haiku-4-5-20251001-v1:0", StringComparison.Ordinal));
        Assert.All(recursos, r => Assert.DoesNotContain("haiku-5-5", r, StringComparison.Ordinal));
    }

    [Fact]
    public void Copiloto_OtroPerfilUs_UsaSuModeloBase()
    {
        var (_, json) = PlantillaStack.Crear(new ConfiguracionStack { BedrockModelId = "us.amazon.nova-2-lite-v1:0" });

        var texto = PlantillaStack.Recursos(json, "AWS::IAM::Policy")
            .SelectMany(p => p["Properties"]!["PolicyDocument"]!["Statement"]!.AsArray())
            .Single(s => (string?)s!["Sid"] == "InvocarModeloDelCopiloto")!["Resource"]!.ToJsonString();

        Assert.Contains("inference-profile/us.amazon.nova-2-lite-v1:0", texto, StringComparison.Ordinal);
        Assert.Contains(":bedrock:*::foundation-model/amazon.nova-2-lite-v1:0", texto, StringComparison.Ordinal);
    }

    [Fact]
    public void Copiloto_ModeloSinPerfil_SoloLaRegionDelStack()
    {
        var (_, json) = PlantillaStack.Crear(new ConfiguracionStack { BedrockModelId = "amazon.nova-lite-v1:0" });

        var declaracion = PlantillaStack.Recursos(json, "AWS::IAM::Policy")
            .SelectMany(p => p["Properties"]!["PolicyDocument"]!["Statement"]!.AsArray())
            .Single(s => (string?)s!["Sid"] == "InvocarModeloDelCopiloto")!;

        var texto = declaracion["Resource"]!.ToJsonString();
        Assert.Contains(":bedrock:us-east-2::foundation-model/amazon.nova-lite-v1:0", texto, StringComparison.Ordinal);
        Assert.DoesNotContain("inference-profile", texto, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("global.amazon.nova-2-lite-v1:0")]
    [InlineData(" ")]
    public void Copiloto_ModeloNoPermitido_Lanza(string modelo)
    {
        Assert.ThrowsAny<ArgumentException>(() => PlantillaStack.Crear(new ConfiguracionStack { BedrockModelId = modelo }));
    }

    [Fact]
    public void Lambda_PuedeLeerYEscribirAmbasTablas()
    {
        var texto = PlantillaStack.Recursos(PlantillaStack.Json, "AWS::IAM::Policy")
            .Single(p => p["Properties"]!["PolicyDocument"]!.ToJsonString().Contains("bedrock:InvokeModel", StringComparison.Ordinal))
            .ToJsonString();

        Assert.Contains("dynamodb:PutItem", texto, StringComparison.Ordinal);
        Assert.Contains("kms:GenerateDataKey", texto, StringComparison.Ordinal);
        Assert.DoesNotContain("dynamodb:Scan", texto, StringComparison.Ordinal);
        Assert.Contains("dynamodb:Query", texto, StringComparison.Ordinal);
        Assert.Contains("DatosPrincipal", texto, StringComparison.Ordinal);
        Assert.Contains("DatosCache", texto, StringComparison.Ordinal);
    }

    [Fact]
    public void Salidas_ExponenUrlYTabla()
    {
        Plantilla.HasOutput("ApiUrl", new Dictionary<string, object> { ["Value"] = Match.AnyValue() });
        Plantilla.HasOutput("TablaPrincipal", new Dictionary<string, object> { ["Value"] = Match.AnyValue() });
    }
}
