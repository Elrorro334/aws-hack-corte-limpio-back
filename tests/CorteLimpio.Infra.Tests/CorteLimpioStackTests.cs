using System.Text.Json.Nodes;
using Amazon.CDK.Assertions;
using Xunit;

namespace CorteLimpio.Infra.Tests;

[Collection(PlantillaStack.Coleccion)]
public sealed class CorteLimpioStackTests
{
    private static readonly string[] TiposPermitidos =
    [
        "AWS::KMS::Key",
        "AWS::S3::Bucket",
        "AWS::S3::BucketPolicy",
        "AWS::DynamoDB::GlobalTable",
        "AWS::Lambda::Function",
        "AWS::SSM::Parameter",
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
        "AWS::ApiGateway::Account",
        "AWS::ApiGateway::Authorizer",
        "AWS::Cognito::UserPool",
        "AWS::Cognito::UserPoolClient",
        "AWS::Cognito::UserPoolDomain",
        "AWS::Cognito::ManagedLoginBranding",
        "AWS::WAFv2::WebACL",
        "AWS::WAFv2::WebACLAssociation",
        "AWS::Bedrock::Guardrail",
        "AWS::Bedrock::GuardrailVersion",
        "AWS::SNS::Topic",
        "AWS::SNS::TopicPolicy",
        "AWS::SNS::Subscription",
        "AWS::CloudWatch::Alarm",
        "AWS::Logs::MetricFilter",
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
        Plantilla.AssertRecursoCon("AWS::DynamoDB::GlobalTable", new Dictionary<string, object>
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
        Plantilla.AssertCantidad("AWS::DynamoDB::GlobalTable", 2);
        // NFR-007-06: la tabla principal también expira los enlaces públicos COMP# por TTL.
        Assert.All(
            PlantillaStack.Recursos(PlantillaStack.Json, "AWS::DynamoDB::GlobalTable"),
            t => Assert.Equal(
                """{"AttributeName":"expiraEn","Enabled":true}""",
                t["Properties"]!["TimeToLiveSpecification"]!.ToJsonString()));
        Plantilla.AssertRecursoCon("AWS::DynamoDB::GlobalTable", new Dictionary<string, object>
        {
            ["KeySchema"] = new object[] { new Dictionary<string, object> { ["AttributeName"] = "PK", ["KeyType"] = "HASH" } },
            ["TimeToLiveSpecification"] = new Dictionary<string, object> { ["AttributeName"] = "expiraEn", ["Enabled"] = true }
        });
    }

    [Fact]
    public void LlaveKms_ConRotacion()
    {
        Plantilla.AssertCantidad("AWS::KMS::Key", 1);
        Plantilla.AssertRecursoCon("AWS::KMS::Key", new Dictionary<string, object> { ["EnableKeyRotation"] = true });
        Plantilla.AssertRecurso("AWS::KMS::Key", new Dictionary<string, object> { ["DeletionPolicy"] = "Retain" });
    }

    [Fact]
    public void SinConservarDatos_PermiteBorrar()
    {
        var (plantilla, _) = PlantillaStack.Crear(new ConfiguracionStack { ConservarDatos = false });

        plantilla.AssertRecurso("AWS::KMS::Key", new Dictionary<string, object> { ["DeletionPolicy"] = "Delete" });
        plantilla.AssertRecursoCon("AWS::DynamoDB::GlobalTable", new Dictionary<string, object>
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
        Plantilla.AssertCantidad("AWS::Lambda::Function", 1);
        Plantilla.AssertRecursoCon("AWS::Lambda::Function", new Dictionary<string, object>
        {
            ["Runtime"] = "dotnet10",
            ["Architectures"] = new[] { "arm64" },
            ["Handler"] = "CorteLimpio.Api",
            ["MemorySize"] = 1024,
            ["Timeout"] = 28,
            ["ReservedConcurrentExecutions"] = 5,
            ["Environment"] = new Dictionary<string, object>
            {
                ["Variables"] = new Dictionary<string, object>
                {
                    ["ASPNETCORE_ENVIRONMENT"] = "Production",
                    ["CONFIG_SSM_PATH"] = "/corte-limpio"
                }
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
        Plantilla.AssertCantidad("AWS::Logs::LogGroup", 2);
        Plantilla.AllResourcesProperties("AWS::Logs::LogGroup", new Dictionary<string, object>
        {
            ["RetentionInDays"] = 7,
            ["KmsKeyId"] = Match.AnyValue()
        });
    }

    [Fact]
    public void T_022_RestApiRegionalConThrottlingYLogsDeAcceso()
    {
        Plantilla.AssertRecursoCon("AWS::ApiGateway::RestApi", new Dictionary<string, object>
        {
            ["EndpointConfiguration"] = new Dictionary<string, object> { ["Types"] = new[] { "REGIONAL" } }
        });
        Plantilla.AssertRecursoCon("AWS::ApiGateway::Stage", new Dictionary<string, object>
        {
            ["StageName"] = "api",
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

        Assert.Equal(
            ["DELETE", "DELETE", "GET", "GET", "GET", "GET", "GET", "GET", "GET", "GET", "GET", "GET", "POST", "POST", "POST", "POST", "POST", "POST", "PUT", "PUT", "PUT", "PUT", "PUT", "PUT"],
            verbos);
        Assert.Equal(11, metodos.Count(m => m["Properties"]!["RequestValidatorId"] is not null));
        Plantilla.AssertCantidad("AWS::ApiGateway::Model", 11);
        Plantilla.AssertRecursoCon("AWS::ApiGateway::RequestValidator", new Dictionary<string, object>
        {
            ["ValidateRequestBody"] = true,
            ["ValidateRequestParameters"] = true
        });
    }

    [Fact]
    public void T_022_ModeloDeBorrador_LimitaDescripcion()
    {
        Plantilla.AssertRecursoCon("AWS::ApiGateway::Model", new Dictionary<string, object>
        {
            ["Name"] = "GenerarBorradorSolicitud",
            ["Schema"] = Match.ObjectLike(new Dictionary<string, object>
            {
                ["additionalProperties"] = false,
                ["required"] = new[] { "descripcion" },
                ["properties"] = Match.ObjectLike(new Dictionary<string, object>
                {
                    ["descripcion"] = new Dictionary<string, object> { ["type"] = "string", ["minLength"] = 0, ["maxLength"] = 2000 }
                })
            })
        });
        Plantilla.AssertRecursoCon("AWS::ApiGateway::Model", new Dictionary<string, object>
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
        Plantilla.AssertCantidad("AWS::ApiGateway::GatewayResponse", 5);
        Plantilla.AssertRecursoCon("AWS::ApiGateway::GatewayResponse", new Dictionary<string, object>
        {
            ["ResponseType"] = "UNAUTHORIZED",
            ["StatusCode"] = "401",
            ["ResponseTemplates"] = new Dictionary<string, object> { ["application/json"] = Match.StringLikeRegexp("NO_AUTENTICADO") }
        });
        Plantilla.AssertRecursoCon("AWS::ApiGateway::GatewayResponse", new Dictionary<string, object>
        {
            ["ResponseType"] = "REQUEST_TOO_LARGE",
            ["StatusCode"] = "400"
        });
        Plantilla.AssertRecursoCon("AWS::ApiGateway::GatewayResponse", new Dictionary<string, object>
        {
            ["ResponseType"] = "THROTTLED",
            ["StatusCode"] = "429",
            ["ResponseTemplates"] = new Dictionary<string, object>
            {
                ["application/json"] = Match.StringLikeRegexp("LIMITE_EXCEDIDO")
            }
        });
        Plantilla.AssertRecursoCon("AWS::ApiGateway::GatewayResponse", new Dictionary<string, object>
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
    public void NFR_006_14_EscriturasEnLaTablaPrincipalSoloEnParticionesDeUsuario()
    {
        var sentencias = PlantillaStack.Recursos(PlantillaStack.Json, "AWS::IAM::Policy")
            .SelectMany(p => p["Properties"]!["PolicyDocument"]!["Statement"]!.AsArray())
            .Select(s => s!.AsObject())
            .ToList();

        var escritura = sentencias.Single(s => (string?)s["Sid"] == "EscribirSoloParticionesDeUsuario");
        Assert.Equal(
            ["dynamodb:BatchWriteItem", "dynamodb:ConditionCheckItem", "dynamodb:DeleteItem", "dynamodb:PutItem", "dynamodb:UpdateItem"],
            escritura["Action"]!.AsArray().Select(a => (string)a!).Order(StringComparer.Ordinal));
        Assert.Equal(
            """{"ForAllValues:StringLike":{"dynamodb:LeadingKeys":["USR#*"]}}""",
            escritura["Condition"]!.ToJsonString());
        Assert.Contains("DatosPrincipal", escritura["Resource"]!.ToJsonString(), StringComparison.Ordinal);
        Assert.DoesNotContain("DatosCache", escritura["Resource"]!.ToJsonString(), StringComparison.Ordinal);

        var lectura = sentencias.Single(s => (string?)s["Sid"] == "LeerTablaPrincipal");
        Assert.Equal(["dynamodb:GetItem", "dynamodb:Query"], lectura["Action"]!.AsArray().Select(a => (string)a!).Order(StringComparer.Ordinal));

        var sinCondicionSobrePrincipal = sentencias
            .Where(s => s["Condition"] is null && s["Resource"]!.ToJsonString().Contains("DatosPrincipal", StringComparison.Ordinal))
            .SelectMany(s => s["Action"] is JsonArray lista ? lista.Select(a => (string)a!) : [(string)s["Action"]!])
            .Where(a => a.StartsWith("dynamodb:", StringComparison.Ordinal))
            .ToList();
        Assert.All(sinCondicionSobrePrincipal, a => Assert.Contains(a, new[] { "dynamodb:GetItem", "dynamodb:Query" }));

        // NFR-007-09: los enlaces públicos solo con acciones de un ítem y solo en particiones COMP#.
        var publicos = sentencias.Single(s => (string?)s["Sid"] == "EscribirSoloEnlacesPublicos");
        Assert.Equal(
            ["dynamodb:ConditionCheckItem", "dynamodb:DeleteItem", "dynamodb:PutItem", "dynamodb:UpdateItem"],
            publicos["Action"]!.AsArray().Select(a => (string)a!).Order(StringComparer.Ordinal));
        Assert.Equal(
            """{"ForAllValues:StringLike":{"dynamodb:LeadingKeys":["COMP#*"]}}""",
            publicos["Condition"]!.ToJsonString());
        Assert.Contains("DatosPrincipal", publicos["Resource"]!.ToJsonString(), StringComparison.Ordinal);
        Assert.DoesNotContain("DatosCache", publicos["Resource"]!.ToJsonString(), StringComparison.Ordinal);

        var cache = sentencias.Single(s => (string?)s["Sid"] == "LeerYEscribirCache");
        Assert.DoesNotContain("DatosPrincipal", cache["Resource"]!.ToJsonString(), StringComparison.Ordinal);
        Assert.DoesNotContain("BatchWriteItem", cache["Action"]!.ToJsonString(), StringComparison.Ordinal);
    }

    [Fact]
    public void NFR_006_10_RutasDelCatalogoProtegidasYConModelos()
    {
        var recursos = PlantillaStack.Recursos(PlantillaStack.Json, "AWS::ApiGateway::Resource")
            .Select(r => (string)r["Properties"]!["PathPart"]!)
            .ToList();
        Assert.Contains("personal", recursos);
        Assert.Contains("materiales", recursos);
        Assert.Contains("{categoria}", recursos);
        Assert.Contains("{clave}", recursos);
        Assert.Contains("ajustes-masivos", recursos);

        Plantilla.AssertRecursoCon("AWS::ApiGateway::Model", new Dictionary<string, object>
        {
            ["Name"] = "CrearMaterialSolicitud",
            ["Schema"] = Match.ObjectLike(new Dictionary<string, object>
            {
                ["additionalProperties"] = false,
                ["required"] = new[] { "categoria", "precioUnitario" },
                ["properties"] = Match.ObjectLike(new Dictionary<string, object>
                {
                    ["categoria"] = new Dictionary<string, object> { ["type"] = "string", ["enum"] = new[] { "vidrio", "perfil", "mano_obra" } },
                    ["nombre"] = new Dictionary<string, object> { ["type"] = "string", ["minLength"] = 2, ["maxLength"] = 60 },
                    ["precioUnitario"] = new Dictionary<string, object> { ["type"] = "number", ["minimum"] = 0.01, ["maximum"] = 999999.99 }
                })
            })
        });
        Plantilla.AssertRecursoCon("AWS::ApiGateway::Model", new Dictionary<string, object>
        {
            ["Name"] = "ActualizarMaterialSolicitud",
            ["Schema"] = Match.ObjectLike(new Dictionary<string, object>
            {
                ["additionalProperties"] = false,
                ["minProperties"] = 1,
                ["properties"] = Match.ObjectLike(new Dictionary<string, object>
                {
                    ["linea"] = Match.ObjectLike(new Dictionary<string, object> { ["minLength"] = 1, ["maxLength"] = 40 }),
                    ["acabado"] = Match.ObjectLike(new Dictionary<string, object> { ["minLength"] = 1, ["maxLength"] = 40 })
                })
            })
        });
        Plantilla.AssertRecursoCon("AWS::ApiGateway::Model", new Dictionary<string, object>
        {
            ["Name"] = "AjusteMasivoSolicitud",
            ["Schema"] = Match.ObjectLike(new Dictionary<string, object>
            {
                ["additionalProperties"] = false,
                ["properties"] = Match.ObjectLike(new Dictionary<string, object>
                {
                    ["porcentaje"] = new Dictionary<string, object> { ["type"] = "number", ["minimum"] = -50, ["maximum"] = 100 }
                })
            })
        });

        var borrar = PlantillaStack.Recursos(PlantillaStack.Json, "AWS::ApiGateway::Method")
            .Select(m => m["Properties"]!.AsObject())
            .Single(p => (string?)p["HttpMethod"] == "DELETE" && p["RequestParameters"]?["method.request.path.clave"] is not null);
        Assert.Equal("COGNITO_USER_POOLS", (string?)borrar["AuthorizationType"]);
        Assert.True((bool)borrar["RequestParameters"]!["method.request.path.clave"]!);
    }

    [Fact]
    public void Salidas_ExponenUrlYTabla()
    {
        Plantilla.AssertSalida("ApiUrl", new Dictionary<string, object> { ["Value"] = Match.AnyValue() });
        Plantilla.AssertSalida("TablaPrincipal", new Dictionary<string, object> { ["Value"] = Match.AnyValue() });
    }

    [Fact]
    public void T_030_UserPool_MfaTotpOpcionalYPoliticaFuerte()
    {
        Plantilla.AssertCantidad("AWS::Cognito::UserPool", 1);
        Plantilla.AssertRecursoCon("AWS::Cognito::UserPool", new Dictionary<string, object>
        {
            ["MfaConfiguration"] = "OPTIONAL",
            ["EnabledMfas"] = new[] { "SOFTWARE_TOKEN_MFA" },
            ["UsernameAttributes"] = new[] { "email" },
            ["AutoVerifiedAttributes"] = new[] { "email" },
            ["DeletionProtection"] = "ACTIVE",
            ["UserPoolTier"] = "ESSENTIALS",
            ["Policies"] = new Dictionary<string, object>
            {
                ["PasswordPolicy"] = Match.ObjectLike(new Dictionary<string, object>
                {
                    ["MinimumLength"] = 12,
                    ["RequireLowercase"] = true,
                    ["RequireUppercase"] = true,
                    ["RequireNumbers"] = true,
                    ["RequireSymbols"] = true
                })
            },
            ["AccountRecoverySetting"] = new Dictionary<string, object>
            {
                ["RecoveryMechanisms"] = new object[] { new Dictionary<string, object> { ["Name"] = "verified_email", ["Priority"] = 1 } }
            }
        });
    }

    [Fact]
    public void T_030_ClientePublicoSoloCodigoConPkce()
    {
        Plantilla.AssertRecursoCon("AWS::Cognito::UserPoolClient", new Dictionary<string, object>
        {
            ["GenerateSecret"] = false,
            ["AllowedOAuthFlows"] = new[] { "code" },
            ["AllowedOAuthFlowsUserPoolClient"] = true,
            ["AllowedOAuthScopes"] = new[] { "openid", "email", "profile", "aws.cognito.signin.user.admin" },
            ["CallbackURLs"] = new[] { "http://localhost:3000/api/auth/callback" },
            ["LogoutURLs"] = new[] { "http://localhost:3000/sesion-cerrada" },
            ["SupportedIdentityProviders"] = new[] { "COGNITO" },
            ["PreventUserExistenceErrors"] = "ENABLED",
            ["EnableTokenRevocation"] = true,
            ["AccessTokenValidity"] = 60,
            ["RefreshTokenValidity"] = 10080
        });

        var cliente = Assert.Single(PlantillaStack.Recursos(PlantillaStack.Json, "AWS::Cognito::UserPoolClient"));
        var flujos = cliente["Properties"]!["ExplicitAuthFlows"]!.AsArray().Select(f => (string)f!).ToList();
        Assert.Equal(["ALLOW_REFRESH_TOKEN_AUTH"], flujos);
    }

    [Fact]
    public void T_030_DominioConPrefijoDeLaCuenta()
    {
        Plantilla.AssertRecursoCon("AWS::Cognito::UserPoolDomain", new Dictionary<string, object>
        {
            ["Domain"] = "corte-limpio-123456789012"
        });

        var (plantilla, _) = PlantillaStack.Crear(new ConfiguracionStack { PrefijoDominioCognito = "mi-taller" });
        plantilla.AssertRecursoCon("AWS::Cognito::UserPoolDomain", new Dictionary<string, object> { ["Domain"] = "mi-taller" });
    }

    [Fact]
    public void CA_003_01_DominioUsaManagedLoginVersion2()
    {
        Plantilla.AssertRecursoCon("AWS::Cognito::UserPoolDomain", new Dictionary<string, object>
        {
            ["ManagedLoginVersion"] = 2
        });
        var dominio = Assert.Single(PlantillaStack.Recursos(PlantillaStack.Json, "AWS::Cognito::UserPoolDomain"));
        Assert.Equal(2, (int)dominio["Properties"]!["ManagedLoginVersion"]!);
    }

    [Fact]
    public void CA_003_02_Y_04_MarcaConSettingsPersonalizadoYLogoDeCorteLimpio()
    {
        var json = PlantillaStack.Json;
        var userPoolId = Assert.Single(PlantillaStack.RecursosConId(json, "AWS::Cognito::UserPool")).Id;
        var clienteId = Assert.Single(PlantillaStack.RecursosConId(json, "AWS::Cognito::UserPoolClient")).Id;
        var dominioId = Assert.Single(PlantillaStack.RecursosConId(json, "AWS::Cognito::UserPoolDomain")).Id;
        var logoBytes = RecursosIncrustados.Bytes("logo-corte-limpio.png");
        var logoBase64 = Convert.ToBase64String(logoBytes);

        Assert.True(logoBytes.Length < 1_000_000);
        Plantilla.AssertCantidad("AWS::Cognito::ManagedLoginBranding", 1);
        Plantilla.AssertRecursoCon("AWS::Cognito::ManagedLoginBranding", new Dictionary<string, object>
        {
            ["UserPoolId"] = new Dictionary<string, object> { ["Ref"] = userPoolId },
            ["ClientId"] = new Dictionary<string, object> { ["Ref"] = clienteId },
            ["UseCognitoProvidedValues"] = false
        });

        var marca = Assert.Single(PlantillaStack.Recursos(json, "AWS::Cognito::ManagedLoginBranding"));
        Assert.Contains(dominioId, marca["DependsOn"]!.AsArray().Select(d => (string)d!));

        var settingsEsperados = JsonNode.Parse(RecursosIncrustados.Bytes("managed-login-settings.json"));
        Assert.True(JsonNode.DeepEquals(settingsEsperados, marca["Properties"]!["Settings"]));

        var asset = Assert.Single(marca["Properties"]!["Assets"]!.AsArray())!.AsObject();
        Assert.Equal("FORM_LOGO", (string?)asset["Category"]);
        Assert.Equal("LIGHT", (string?)asset["ColorMode"]);
        Assert.Equal("PNG", (string?)asset["Extension"]);
        Assert.Equal(logoBase64, (string?)asset["Bytes"]);
    }

    [Fact]
    public void CA_003_08_PlantillaSintetizadaPesaMenosDeUnMegabyte()
    {
        var bytes = System.Text.Encoding.UTF8.GetByteCount(PlantillaStack.Json.ToJsonString());

        Assert.True(bytes < 1_000_000, $"La plantilla pesa {bytes} bytes y supera el límite de 1 000 000 bytes.");
    }

    [Fact]
    public void T_030_SinUrlsDeCallback_Lanza()
    {
        Assert.Throws<ArgumentException>(() => PlantillaStack.Crear(new ConfiguracionStack { UrlsCallback = [] }));
        Assert.Throws<ArgumentException>(() => PlantillaStack.Crear(new ConfiguracionStack { UrlsLogout = [] }));
    }

    [Fact]
    public void CA_001_14_MetodosProtegidosConAutorizadorDeCognitoSalvoSalud()
    {
        Plantilla.AssertRecursoCon("AWS::ApiGateway::Authorizer", new Dictionary<string, object>
        {
            ["Type"] = "COGNITO_USER_POOLS",
            ["IdentitySource"] = "method.request.header.Authorization",
            ["AuthorizerResultTtlInSeconds"] = 300
        });

        var metodos = PlantillaStack.Recursos(PlantillaStack.Json, "AWS::ApiGateway::Method")
            .Select(m => m["Properties"]!.AsObject())
            .Where(p => (string?)p["HttpMethod"] != "OPTIONS")
            .ToList();

        var protegidos = metodos.Where(p => (string?)p["AuthorizationType"] == "COGNITO_USER_POOLS").ToList();
        var publicos = metodos.Where(p => (string?)p["AuthorizationType"] != "COGNITO_USER_POOLS").ToList();

        Assert.Equal(22, protegidos.Count);
        Assert.All(protegidos, p => Assert.Equal(["openid"], p["AuthorizationScopes"]!.AsArray().Select(s => (string)s!)));
        Assert.Equal(2, publicos.Count);
        Assert.All(publicos, p =>
        {
            Assert.Equal("GET", (string?)p["HttpMethod"]);
            Assert.Equal("NONE", (string?)p["AuthorizationType"]);
            Assert.Null(p["AuthorizerId"]);
        });
    }

    [Fact]
    public void T_034_LambdaRecibeEmisorYClienteDeCognito()
    {
        Assert.Contains("cognito-idp.us-east-2.amazonaws.com", Parametro(PlantillaStack.Json, "COGNITO_AUTHORITY").ToJsonString(), StringComparison.Ordinal);
        Assert.Contains("Ref", Parametro(PlantillaStack.Json, "COGNITO_CLIENT_ID").ToJsonString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Salidas_ExponenDatosDeCognito()
    {
        Plantilla.AssertSalida("CognitoUserPoolId", new Dictionary<string, object> { ["Value"] = Match.AnyValue() });
        Plantilla.AssertSalida("CognitoClientId", new Dictionary<string, object> { ["Value"] = Match.AnyValue() });
        Plantilla.AssertSalida("CognitoDominio", new Dictionary<string, object> { ["Value"] = Match.AnyValue() });
        Plantilla.AssertSalida("CognitoEmisor", new Dictionary<string, object> { ["Value"] = Match.AnyValue() });
    }

    [Fact]
    public void T_029_WafRegionalConReglasAdministradasTasaYCuerpo()
    {
        var acl = Assert.Single(PlantillaStack.Recursos(PlantillaStack.Json, "AWS::WAFv2::WebACL"))["Properties"]!.AsObject();

        Assert.Equal("REGIONAL", (string?)acl["Scope"]);
        Assert.NotNull(acl["DefaultAction"]!["Allow"]);
        Assert.Equal("KB_16", (string?)acl["AssociationConfig"]!["RequestBody"]!["API_GATEWAY"]!["DefaultSizeInspectionLimit"]);

        var reglas = acl["Rules"]!.AsArray().Select(r => r!.AsObject()).ToList();
        var grupos = reglas
            .Where(r => r["Statement"]!["ManagedRuleGroupStatement"] is not null)
            .Select(r => (string)r["Statement"]!["ManagedRuleGroupStatement"]!["Name"]!)
            .ToList();
        Assert.Equal(
            ["AWSManagedRulesAmazonIpReputationList", "AWSManagedRulesAnonymousIpList", "AWSManagedRulesCommonRuleSet", "AWSManagedRulesKnownBadInputsRuleSet"],
            grupos);
        Assert.Equal(reglas.Count, reglas.Select(r => (int)r["Priority"]!).Distinct().Count());
        Assert.All(reglas, r => Assert.True((bool)r["VisibilityConfig"]!["CloudWatchMetricsEnabled"]!));

        Assert.Equal(
            ["ReputacionIp", "IpAnonimas", "ReglasComunes", "EntradasMaliciosas", "TasaPublica", "TasaPorIp", "CuerpoMaximo"],
            reglas.OrderBy(r => (int)r["Priority"]!).Select(r => (string)r["Name"]!));

        // NFR-007-03 / CA-007-14: límite propio de la ruta pública, evaluado antes del general.
        var publica = reglas.Single(r => (string?)r["Name"] == "TasaPublica");
        Assert.NotNull(publica["Action"]!["Block"]);
        var tasaPublica = publica["Statement"]!["RateBasedStatement"]!;
        Assert.Equal(300, (int)tasaPublica["Limit"]!);
        Assert.Equal(300, (int)tasaPublica["EvaluationWindowSec"]!);
        Assert.Equal("IP", (string?)tasaPublica["AggregateKeyType"]);
        var alcance = tasaPublica["ScopeDownStatement"]!["ByteMatchStatement"]!;
        Assert.Equal("/api/v1/publico/", (string?)alcance["SearchString"]);
        Assert.Equal("STARTS_WITH", (string?)alcance["PositionalConstraint"]);
        Assert.NotNull(alcance["FieldToMatch"]!["UriPath"]);
        Assert.Equal("""[{"Priority":0,"Type":"LOWERCASE"}]""", alcance["TextTransformations"]!.ToJsonString());

        var tasa = reglas.Single(r => (string?)r["Name"] == "TasaPorIp");
        Assert.NotNull(tasa["Action"]!["Block"]);
        Assert.Equal(1000, (int)tasa["Statement"]!["RateBasedStatement"]!["Limit"]!);
        Assert.Equal("IP", (string?)tasa["Statement"]!["RateBasedStatement"]!["AggregateKeyType"]);

        var cuerpo = reglas.Single(r => (string?)r["Name"] == "CuerpoMaximo")["Statement"]!["SizeConstraintStatement"]!;
        Assert.Equal("GT", (string?)cuerpo["ComparisonOperator"]);
        Assert.Equal(16384, (int)cuerpo["Size"]!);
        Assert.Equal("MATCH", (string?)cuerpo["FieldToMatch"]!["Body"]!["OversizeHandling"]);
    }

    [Fact]
    public void T_029_ExcepcionesSoloEnConteoParaNoBloquearAlBff()
    {
        var reglas = Assert.Single(PlantillaStack.Recursos(PlantillaStack.Json, "AWS::WAFv2::WebACL"))["Properties"]!["Rules"]!.AsArray();

        string[] Contadas(string grupo) => reglas
            .Single(r => (string?)r!["Statement"]!["ManagedRuleGroupStatement"]?["Name"] == grupo)!["Statement"]!["ManagedRuleGroupStatement"]!["RuleActionOverrides"]!
            .AsArray()
            .Select(o => { Assert.NotNull(o!["ActionToUse"]!["Count"]); return (string)o["Name"]!; })
            .ToArray();

        Assert.Equal(["HostingProviderIPList"], Contadas("AWSManagedRulesAnonymousIpList"));
        Assert.Equal(["SizeRestrictions_BODY"], Contadas("AWSManagedRulesCommonRuleSet"));
    }

    [Fact]
    public void T_029_WafAsociadoALaEtapa()
    {
        var asociacion = Assert.Single(PlantillaStack.Recursos(PlantillaStack.Json, "AWS::WAFv2::WebACLAssociation"));
        var props = asociacion["Properties"]!.ToJsonString();

        Assert.Contains("/stages/", props, StringComparison.Ordinal);
        Assert.Contains("Fn::GetAtt", props, StringComparison.Ordinal);
        Assert.NotNull(asociacion["DependsOn"]);
    }

    [Fact]
    public void T_038_GuardrailBloqueaInyeccionYContenidoDanino()
    {
        var guardrail = Assert.Single(PlantillaStack.Recursos(PlantillaStack.Json, "AWS::Bedrock::Guardrail"))["Properties"]!;
        var filtros = guardrail["ContentPolicyConfig"]!["FiltersConfig"]!.AsArray()
            .ToDictionary(f => (string)f!["Type"]!, f => ((string)f!["InputStrength"]!, (string)f["OutputStrength"]!));

        Assert.Equal(("HIGH", "NONE"), filtros["PROMPT_ATTACK"]);
        foreach (var tipo in new[] { "HATE", "INSULTS", "SEXUAL", "VIOLENCE", "MISCONDUCT" })
        {
            Assert.Equal(("MEDIUM", "MEDIUM"), filtros[tipo]);
        }

        Assert.Equal("La descripción contiene contenido no permitido.", (string?)guardrail["BlockedInputMessaging"]);
        Plantilla.AssertCantidad("AWS::Bedrock::GuardrailVersion", 1);
    }

    [Fact]
    public void T_038_LambdaUsaLaVersionFijaDelGuardrailConPermisoAcotado()
    {
        Assert.Contains("Fn::GetAtt", Parametro(PlantillaStack.Json, "BEDROCK_GUARDRAIL_ID").ToJsonString(), StringComparison.Ordinal);
        Assert.Contains("Version", Parametro(PlantillaStack.Json, "BEDROCK_GUARDRAIL_VERSION").ToJsonString(), StringComparison.Ordinal);

        var declaraciones = PlantillaStack.Recursos(PlantillaStack.Json, "AWS::IAM::Policy")
            .SelectMany(p => p["Properties"]!["PolicyDocument"]!["Statement"]!.AsArray())
            .ToList();
        var guardrail = Assert.Single(declaraciones, d => (string?)d!["Sid"] == "AplicarGuardrailDelCopiloto");
        Assert.Equal("bedrock:ApplyGuardrail", (string?)guardrail!["Action"]);
        Assert.Contains("GuardrailArn", guardrail["Resource"]!.ToJsonString(), StringComparison.Ordinal);
    }

    [Fact]
    public void T_039_LambdaRecibeCuotaYTablaDeCache()
    {
        Assert.Equal("30", (string?)Parametro(PlantillaStack.Json, "CUOTA_BORRADORES_POR_HORA"));
        Assert.Contains("Ref", Parametro(PlantillaStack.Json, "CACHE_TABLE_NAME").ToJsonString(), StringComparison.Ordinal);

        var (_, json) = PlantillaStack.Crear(new ConfiguracionStack { CuotaBorradoresPorHora = 5 });
        Assert.Equal("5", (string?)Parametro(json, "CUOTA_BORRADORES_POR_HORA"));
    }

    private static System.Text.Json.Nodes.JsonNode Parametro(System.Text.Json.Nodes.JsonObject json, string clave, string ruta = "/corte-limpio") =>
        PlantillaStack.Recursos(json, "AWS::SSM::Parameter")
            .Single(p => (string?)p["Properties"]!["Name"] == $"{ruta}/{clave}")["Properties"]!["Value"]!;

    [Fact]
    public void Configuracion_TodaEnSsmBajoLaRutaDelProyecto()
    {
        var parametros = PlantillaStack.Recursos(PlantillaStack.Json, "AWS::SSM::Parameter")
            .Select(p => p["Properties"]!.AsObject())
            .ToList();

        Assert.Equal(
            ["BEDROCK_GUARDRAIL_ID", "BEDROCK_GUARDRAIL_VERSION", "BEDROCK_MODEL_ID", "CACHE_TABLE_NAME", "CARGAS_BUCKET", "CARGAS_KMS_KEY_ID", "COGNITO_AUTHORITY", "COGNITO_CLIENT_ID", "CORS_ORIGINS", "CUOTA_BORRADORES_POR_HORA", "IVA_TASA", "TABLE_NAME"],
            parametros.Select(p => ((string)p["Name"]!)["/corte-limpio/".Length..]).Order(StringComparer.Ordinal));
        Assert.All(parametros, p =>
        {
            Assert.Equal("String", (string?)p["Type"]);
            Assert.Equal("Standard", (string?)p["Tier"]);
        });

        Assert.Equal("us.anthropic.claude-haiku-4-5-20251001-v1:0", (string?)Parametro(PlantillaStack.Json, "BEDROCK_MODEL_ID"));
        Assert.Equal("0.16", (string?)Parametro(PlantillaStack.Json, "IVA_TASA"));
        Assert.Equal("http://localhost:3000", (string?)Parametro(PlantillaStack.Json, "CORS_ORIGINS"));
        Assert.Contains("Ref", Parametro(PlantillaStack.Json, "TABLE_NAME").ToJsonString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Configuracion_LambdaDependeDeLosParametros()
    {
        var funcion = Assert.Single(PlantillaStack.Recursos(PlantillaStack.Json, "AWS::Lambda::Function"));
        var dependencias = funcion["DependsOn"]!.AsArray().Select(d => (string)d!).ToList();
        var ids = PlantillaStack.Json.AsObject()["Resources"]!.AsObject()
            .Where(r => (string?)r.Value!["Type"] == "AWS::SSM::Parameter")
            .Select(r => r.Key);

        Assert.All(ids, id => Assert.Contains(id, dependencias));
    }

    [Fact]
    public void Configuracion_PermisoSoloParaLeerLaRutaDelProyecto()
    {
        var declaracion = Assert.Single(
            PlantillaStack.Recursos(PlantillaStack.Json, "AWS::IAM::Policy")
                .SelectMany(p => p["Properties"]!["PolicyDocument"]!["Statement"]!.AsArray()),
            d => (string?)d!["Sid"] == "LeerConfiguracionSsm")!;

        Assert.Equal("ssm:GetParametersByPath", (string?)declaracion["Action"]);
        var recurso = declaracion["Resource"]!.ToJsonString();
        Assert.Contains(":parameter/corte-limpio", recurso, StringComparison.Ordinal);
        Assert.DoesNotContain("*", recurso, StringComparison.Ordinal);
    }

    [Fact]
    public void Configuracion_RutaPersonalizable()
    {
        var (plantilla, json) = PlantillaStack.Crear(new ConfiguracionStack { RutaParametros = "/corte-limpio-demo" });

        plantilla.AssertRecursoCon("AWS::Lambda::Function", new Dictionary<string, object>
        {
            ["Environment"] = new Dictionary<string, object>
            {
                ["Variables"] = Match.ObjectLike(new Dictionary<string, object> { ["CONFIG_SSM_PATH"] = "/corte-limpio-demo" })
            }
        });
        Assert.Equal("0.16", (string?)Parametro(json, "IVA_TASA", "/corte-limpio-demo"));
    }

    [Fact]
    public void ApiGateway_RolDeLogsSoloParaElServicioApiGateway()
    {
        var json = PlantillaStack.Json;
        var cuenta = Assert.Single(PlantillaStack.Recursos(json, "AWS::ApiGateway::Account"));
        var rolId = (string)cuenta["Properties"]!["CloudWatchRoleArn"]!["Fn::GetAtt"]![0]!;
        var rol = json["Resources"]![rolId]!["Properties"]!;
        var confianza = Assert.Single(rol["AssumeRolePolicyDocument"]!["Statement"]!.AsArray())!;

        Assert.Equal("sts:AssumeRole", (string?)confianza["Action"]);
        Assert.Equal("apigateway.amazonaws.com", (string?)confianza["Principal"]!["Service"]);
        var politica = Assert.Single(rol["ManagedPolicyArns"]!.AsArray())!.ToJsonString();
        Assert.Contains("service-role/AmazonAPIGatewayPushToCloudWatchLogs", politica, StringComparison.Ordinal);
        Assert.DoesNotContain(
            PlantillaStack.Recursos(json, "AWS::IAM::Policy"),
            p => p["Properties"]!["Roles"]!.AsArray().Any(r => (string?)r!["Ref"] == rolId));
    }

    [Fact]
    public void ApiGateway_StageEsperaLaConfiguracionDeLogsDeLaCuenta()
    {
        var json = PlantillaStack.Json;
        var cuentaId = Assert.Single(PlantillaStack.RecursosConId(json, "AWS::ApiGateway::Account")).Id;
        var stage = Assert.Single(PlantillaStack.Recursos(json, "AWS::ApiGateway::Stage"));

        Assert.Contains(cuentaId, stage["DependsOn"]!.AsArray().Select(d => (string)d!));
    }

    [Fact]
    public void T_010_005_BusquedaYResumenProtegidosConModeloYRutasLiterales()
    {
        var json = PlantillaStack.Json;
        var recursos = PlantillaStack.RecursosConId(json, "AWS::ApiGateway::Resource").ToList();
        var porId = recursos.ToDictionary(r => r.Id, r => r.Recurso["Properties"]!.AsObject());
        var idV1 = Assert.Single(recursos, r => (string?)r.Recurso["Properties"]!["PathPart"] == "v1").Id;
        var idCotizaciones = Assert.Single(
            recursos,
            r => (string?)r.Recurso["Properties"]!["PathPart"] == "cotizaciones" && (string?)r.Recurso["Properties"]!["ParentId"]!["Ref"] == idV1).Id;

        foreach (var literal in new[] { "busquedas", "resumen" })
        {
            var recurso = Assert.Single(recursos, r => (string?)r.Recurso["Properties"]!["PathPart"] == literal);
            Assert.Equal(idCotizaciones, (string?)porId[recurso.Id]["ParentId"]!["Ref"]);
        }

        var metodos = PlantillaStack.Recursos(json, "AWS::ApiGateway::Method")
            .Select(m => m["Properties"]!.AsObject())
            .Where(p => (string?)p["HttpMethod"] != "OPTIONS")
            .ToList();

        string? Ruta(System.Text.Json.Nodes.JsonObject p) =>
            p["ResourceId"]?["Ref"] is { } refId ? (string?)porId.GetValueOrDefault((string)refId!)?["PathPart"] : null;

        var buscar = Assert.Single(metodos, p => (string?)p["HttpMethod"] == "POST" && Ruta(p) == "busquedas");
        Assert.Equal("COGNITO_USER_POOLS", (string?)buscar["AuthorizationType"]);
        Assert.NotNull(buscar["RequestValidatorId"]);
        Assert.NotNull(buscar["RequestModels"]!["application/json"]);

        var resumen = Assert.Single(metodos, p => (string?)p["HttpMethod"] == "GET" && Ruta(p) == "resumen");
        Assert.Equal("COGNITO_USER_POOLS", (string?)resumen["AuthorizationType"]);
        Assert.NotNull(resumen["AuthorizerId"]);

        Plantilla.AssertRecursoCon("AWS::ApiGateway::Model", new Dictionary<string, object>
        {
            ["Name"] = "BuscarCotizacionesSolicitud",
            ["Schema"] = Match.ObjectLike(new Dictionary<string, object>
            {
                ["additionalProperties"] = false,
                ["properties"] = Match.ObjectLike(new Dictionary<string, object>
                {
                    ["q"] = new Dictionary<string, object> { ["type"] = "string", ["minLength"] = 2, ["maxLength"] = 80 },
                    ["estado"] = new Dictionary<string, object> { ["type"] = "string", ["enum"] = new[] { "todas", "completas", "por_completar" } },
                    ["desde"] = new Dictionary<string, object> { ["type"] = "string", ["pattern"] = "^[0-9]{4}-[0-9]{2}-[0-9]{2}$" },
                    ["hasta"] = new Dictionary<string, object> { ["type"] = "string", ["pattern"] = "^[0-9]{4}-[0-9]{2}-[0-9]{2}$" },
                    ["archivadas"] = new Dictionary<string, object> { ["type"] = "boolean" },
                    ["limite"] = new Dictionary<string, object> { ["type"] = "integer", ["minimum"] = 1, ["maximum"] = 50 },
                    ["cursor"] = new Dictionary<string, object> { ["type"] = "string", ["maxLength"] = 160, ["pattern"] = "^[A-Za-z0-9_-]+$" }
                })
            })
        });
    }

    [Fact]
    public void T_009_ListadoYArchivoProtegidosConParametrosYModeloSinCambiarIam()
    {
        var json = PlantillaStack.Json;
        var recursos = PlantillaStack.RecursosConId(json, "AWS::ApiGateway::Resource")
            .ToDictionary(r => r.Id, r => (string)r.Recurso["Properties"]!["PathPart"]!);

        var metodos = PlantillaStack.Recursos(json, "AWS::ApiGateway::Method")
            .Select(m => m["Properties"]!.AsObject())
            .Where(p => (string?)p["HttpMethod"] != "OPTIONS")
            .ToList();

        var listar = Assert.Single(metodos, p =>
            (string?)p["HttpMethod"] == "GET"
            && p["ResourceId"]?["Ref"] is { } refId
            && recursos.GetValueOrDefault((string)refId!) == "cotizaciones");
        Assert.Equal("COGNITO_USER_POOLS", (string?)listar["AuthorizationType"]);
        var parametros = listar["RequestParameters"]!.AsObject();
        Assert.False((bool)parametros["method.request.querystring.limite"]!);
        Assert.False((bool)parametros["method.request.querystring.cursor"]!);
        Assert.False((bool)parametros["method.request.querystring.archivadas"]!);

        var archivo = Assert.Single(metodos, p =>
            (string?)p["HttpMethod"] == "PUT"
            && p["ResourceId"]?["Ref"] is { } refId
            && recursos.GetValueOrDefault((string)refId!) == "archivo");
        Assert.Equal("COGNITO_USER_POOLS", (string?)archivo["AuthorizationType"]);
        Assert.NotNull(archivo["RequestValidatorId"]);
        Assert.NotNull(archivo["RequestModels"]!["application/json"]);

        Plantilla.AssertRecursoCon("AWS::ApiGateway::Model", new Dictionary<string, object>
        {
            ["Name"] = "CambiarArchivoSolicitud",
            ["Schema"] = Match.ObjectLike(new Dictionary<string, object>
            {
                ["additionalProperties"] = false,
                ["required"] = new[] { "archivada" },
                ["properties"] = new Dictionary<string, object>
                {
                    ["archivada"] = new Dictionary<string, object> { ["type"] = "boolean" }
                }
            })
        });

        Plantilla.AssertRecursoCon("AWS::ApiGateway::GatewayResponse", new Dictionary<string, object>
        {
            ["ResponseType"] = "BAD_REQUEST_BODY",
            ["ResponseTemplates"] = new Dictionary<string, object>
            {
                ["application/json"] = Match.StringLikeRegexp("PARAMETROS_INVALIDOS")
            }
        });

        // Spec 006 (NFR-006-14) partió la sentencia en lectura, escritura acotada a USR# y caché;
        // la única acción nueva es BatchWriteItem, y solo sobre particiones de usuario.
        string[] sids = ["LeerTablaPrincipal", "EscribirSoloParticionesDeUsuario", "LeerYEscribirCache"];
        var accionesDynamo = PlantillaStack.Recursos(json, "AWS::IAM::Policy")
            .SelectMany(p => p["Properties"]!["PolicyDocument"]!["Statement"]!.AsArray())
            .Where(s => sids.Contains((string?)s!["Sid"]))
            .SelectMany(s => s!["Action"]!.AsArray().Select(a => (string)a!))
            .Distinct()
            .OrderBy(a => a, StringComparer.Ordinal)
            .ToList();
        Assert.Equal(
            ["dynamodb:BatchWriteItem", "dynamodb:ConditionCheckItem", "dynamodb:DeleteItem", "dynamodb:GetItem", "dynamodb:PutItem", "dynamodb:Query", "dynamodb:UpdateItem"],
            accionesDynamo);
    }

    [Fact]
    public void CA_007_14_RutasDeCompartirProtegidasYLaPublicaSinAutorizador()
    {
        var json = PlantillaStack.Json;
        var recursos = PlantillaStack.RecursosConId(json, "AWS::ApiGateway::Resource").ToList();
        var porId = recursos.ToDictionary(r => r.Id, r => r.Recurso["Properties"]!.AsObject());

        string RutaDe(string id)
        {
            var partes = new List<string>();
            for (var actual = id; porId.TryGetValue(actual, out var recurso); actual = (string?)recurso["ParentId"]!["Ref"] ?? string.Empty)
            {
                partes.Insert(0, (string)recurso["PathPart"]!);
            }

            return "/" + string.Join('/', partes);
        }

        var metodos = PlantillaStack.Recursos(json, "AWS::ApiGateway::Method")
            .Select(m => m["Properties"]!.AsObject())
            .Where(p => (string?)p["HttpMethod"] != "OPTIONS" && p["ResourceId"]?["Ref"] is not null)
            .Select(p => (Verbo: (string)p["HttpMethod"]!, Ruta: RutaDe((string)p["ResourceId"]!["Ref"]!), Propiedades: p))
            .ToList();

        var publica = Assert.Single(metodos, m => m.Ruta == "/v1/publico/cotizaciones/{token}");
        Assert.Equal("GET", publica.Verbo);
        Assert.Equal("NONE", (string?)publica.Propiedades["AuthorizationType"]);
        Assert.Null(publica.Propiedades["AuthorizerId"]);
        Assert.True((bool)publica.Propiedades["RequestParameters"]!["method.request.path.token"]!);

        (string, string)[] protegidas =
        [
            ("PUT", "/v1/cotizaciones/{id}/cliente"),
            ("GET", "/v1/cotizaciones/{id}/compartido"),
            ("PUT", "/v1/cotizaciones/{id}/compartido"),
            ("DELETE", "/v1/cotizaciones/{id}/compartido"),
            ("GET", "/v1/perfil"),
            ("PUT", "/v1/perfil")
        ];
        foreach (var (verbo, ruta) in protegidas)
        {
            var metodo = Assert.Single(metodos, m => m.Verbo == verbo && m.Ruta == ruta);
            Assert.Equal("COGNITO_USER_POOLS", (string?)metodo.Propiedades["AuthorizationType"]);
            Assert.NotNull(metodo.Propiedades["AuthorizerId"]);
        }

        Assert.NotNull(Assert.Single(metodos, m => m.Verbo == "PUT" && m.Ruta == "/v1/perfil").Propiedades["RequestValidatorId"]);
        Assert.NotNull(Assert.Single(metodos, m => m.Verbo == "PUT" && m.Ruta == "/v1/cotizaciones/{id}/cliente").Propiedades["RequestValidatorId"]);

        Plantilla.AssertRecursoCon("AWS::ApiGateway::Model", new Dictionary<string, object>
        {
            ["Name"] = "GuardarPerfilSolicitud",
            ["Schema"] = Match.ObjectLike(new Dictionary<string, object>
            {
                ["additionalProperties"] = false,
                ["required"] = new[] { "nombreTaller" },
                ["properties"] = Match.ObjectLike(new Dictionary<string, object>
                {
                    ["nombreTaller"] = new Dictionary<string, object> { ["type"] = "string", ["minLength"] = 2, ["maxLength"] = 80 },
                    ["telefono"] = new Dictionary<string, object> { ["type"] = "string", ["pattern"] = "^[0-9]{10}$" },
                    ["correo"] = new Dictionary<string, object> { ["type"] = "string", ["minLength"] = 3, ["maxLength"] = 120 },
                    ["ciudad"] = new Dictionary<string, object> { ["type"] = "string", ["minLength"] = 1, ["maxLength"] = 60 },
                    ["vigenciaDias"] = new Dictionary<string, object> { ["type"] = "integer", ["minimum"] = 1, ["maximum"] = 90 },
                    ["condiciones"] = new Dictionary<string, object> { ["type"] = "string", ["minLength"] = 1, ["maxLength"] = 600 },
                    ["plantillaMensaje"] = new Dictionary<string, object> { ["type"] = "string", ["minLength"] = 1, ["maxLength"] = 600 }
                })
            })
        });
        Plantilla.AssertRecursoCon("AWS::ApiGateway::Model", new Dictionary<string, object>
        {
            ["Name"] = "CambiarClienteSolicitud",
            ["Schema"] = Match.ObjectLike(new Dictionary<string, object>
            {
                ["additionalProperties"] = false,
                ["required"] = new[] { "cliente" },
                ["properties"] = new Dictionary<string, object>
                {
                    ["cliente"] = new Dictionary<string, object> { ["type"] = "string", ["minLength"] = 1, ["maxLength"] = 120 }
                }
            })
        });
    }
}
