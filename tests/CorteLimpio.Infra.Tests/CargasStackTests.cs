using System.Text.Json.Nodes;
using Amazon.CDK.Assertions;
using Xunit;

namespace CorteLimpio.Infra.Tests;

/// <summary>Plantilla de la spec 008: bucket de cargas, IAM, Guardrail multimodal y rutas (CA-008-16).</summary>
[Collection(PlantillaStack.Coleccion)]
public sealed class CargasStackTests
{
    private static Template Plantilla => PlantillaStack.Plantilla;

    private static List<JsonObject> Sentencias(string tipo, string ruta) =>
        [.. PlantillaStack.Recursos(PlantillaStack.Json, tipo)
            .SelectMany(p => p["Properties"]![ruta]!["Statement"]!.AsArray())
            .Select(s => s!.AsObject())];

    [Fact]
    public void CA_008_16_BucketPrivadoCifradoSinCorsNiVersionesYConCicloDeUnDia()
    {
        Plantilla.AssertCantidad("AWS::S3::Bucket", 1);
        Plantilla.AssertRecursoCon("AWS::S3::Bucket", new Dictionary<string, object>
        {
            ["PublicAccessBlockConfiguration"] = new Dictionary<string, object>
            {
                ["BlockPublicAcls"] = true,
                ["BlockPublicPolicy"] = true,
                ["IgnorePublicAcls"] = true,
                ["RestrictPublicBuckets"] = true
            },
            ["OwnershipControls"] = new Dictionary<string, object>
            {
                ["Rules"] = new[] { new Dictionary<string, object> { ["ObjectOwnership"] = "BucketOwnerEnforced" } }
            },
            ["BucketEncryption"] = new Dictionary<string, object>
            {
                ["ServerSideEncryptionConfiguration"] = new[]
                {
                    new Dictionary<string, object>
                    {
                        ["BucketKeyEnabled"] = true,
                        ["ServerSideEncryptionByDefault"] = Match.ObjectLike(new Dictionary<string, object> { ["SSEAlgorithm"] = "aws:kms" })
                    }
                }
            },
            ["LifecycleConfiguration"] = new Dictionary<string, object>
            {
                ["Rules"] = new[]
                {
                    new Dictionary<string, object>
                    {
                        ["Id"] = "ExpirarCargas",
                        ["Prefix"] = "cargas/",
                        ["ExpirationInDays"] = 1,
                        ["AbortIncompleteMultipartUpload"] = new Dictionary<string, object> { ["DaysAfterInitiation"] = 1 },
                        ["Status"] = "Enabled"
                    }
                }
            }
        });

        var bucket = PlantillaStack.Recursos(PlantillaStack.Json, "AWS::S3::Bucket").Single()["Properties"]!.AsObject();
        Assert.False(bucket.ContainsKey("CorsConfiguration"));
        Assert.False(bucket.ContainsKey("VersioningConfiguration"));
        Assert.Contains("SeguridadLlave", bucket["BucketEncryption"]!.ToJsonString(), StringComparison.Ordinal);
    }

    [Fact]
    public void CA_008_16_PoliticaDelBucketExigeTlsYKms()
    {
        var sentencias = Sentencias("AWS::S3::BucketPolicy", "PolicyDocument");

        var tls = Assert.Single(sentencias, s => s["Condition"]?["Bool"]?["aws:SecureTransport"] is not null);
        Assert.Equal("Deny", (string?)tls["Effect"]);
        Assert.Equal("false", (string?)tls["Condition"]!["Bool"]!["aws:SecureTransport"]);

        var kms = Assert.Single(sentencias, s => (string?)s["Sid"] == "NegarCargasSinKms");
        Assert.Equal("Deny", (string?)kms["Effect"]);
        Assert.Equal("s3:PutObject", (string?)kms["Action"]);
        Assert.Equal("""{"AWS":"*"}""", kms["Principal"]!.ToJsonString());
        Assert.Equal("""{"StringNotEquals":{"s3:x-amz-server-side-encryption":"aws:kms"}}""", kms["Condition"]!.ToJsonString());
    }

    [Fact]
    public void CA_008_16_LambdaSoloTocaCargasYUsaKmsViaS3()
    {
        var sentencias = Sentencias("AWS::IAM::Policy", "PolicyDocument");

        var objetos = Assert.Single(sentencias, s => (string?)s["Sid"] == "CargasTemporalesDeImagenes");
        Assert.Equal(
            ["s3:DeleteObject", "s3:GetObject", "s3:PutObject"],
            objetos["Action"]!.AsArray().Select(a => (string)a!).Order(StringComparer.Ordinal));
        var recurso = objetos["Resource"]!.ToJsonString();
        Assert.Contains("CargasBucket", recurso, StringComparison.Ordinal);
        Assert.EndsWith("""/cargas/*"]]}""", recurso, StringComparison.Ordinal);

        var kms = Assert.Single(sentencias, s => (string?)s["Sid"] == "CifrarCargasViaS3");
        Assert.Equal(["kms:Decrypt", "kms:GenerateDataKey"], kms["Action"]!.AsArray().Select(a => (string)a!).Order(StringComparer.Ordinal));
        Assert.Contains("SeguridadLlave", kms["Resource"]!.ToJsonString(), StringComparison.Ordinal);
        Assert.Equal(
            """{"StringEquals":{"kms:ViaService":"s3.us-east-2.amazonaws.com"}}""",
            kms["Condition"]!.ToJsonString());

        Assert.DoesNotContain(sentencias, s => s["Action"]!.ToJsonString().Contains("s3:*", StringComparison.Ordinal));
    }

    [Fact]
    public void NFR_008_10_GuardrailFiltraTextoEImagenYVersionNueva()
    {
        var guardrail = PlantillaStack.Recursos(PlantillaStack.Json, "AWS::Bedrock::Guardrail").Single()["Properties"]!;
        var filtros = guardrail["ContentPolicyConfig"]!["FiltersConfig"]!.AsArray().Select(f => f!.AsObject()).ToList();

        Assert.Equal(6, filtros.Count);
        Assert.All(filtros, f => Assert.Equal("""["TEXT"]""", f["OutputModalities"]!.ToJsonString()));
        var modalidades = filtros.ToDictionary(f => (string)f["Type"]!, f => f["InputModalities"]!.ToJsonString());
        Assert.Equal("""["TEXT"]""", modalidades["PROMPT_ATTACK"]);
        Assert.Equal("""["TEXT"]""", modalidades["MISCONDUCT"]);
        foreach (var tipo in new[] { "HATE", "INSULTS", "SEXUAL", "VIOLENCE" })
        {
            Assert.Equal("""["TEXT","IMAGE"]""", modalidades[tipo]);
        }

        Plantilla.AssertRecursoCon("AWS::Bedrock::GuardrailVersion", new Dictionary<string, object>
        {
            ["Description"] = "Versión fija usada por la Lambda: filtros de texto e imagen (spec 008)."
        });
    }

    [Fact]
    public void CA_008_RutasNuevasProtegidasConModelos()
    {
        var json = PlantillaStack.Json;
        var porId = PlantillaStack.RecursosConId(json, "AWS::ApiGateway::Resource")
            .ToDictionary(r => r.Id, r => r.Recurso["Properties"]!.AsObject());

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

        (string Verbo, string Ruta, string? Modelo)[] esperadas =
        [
            ("GET", "/v1/cotizaciones/{id}/mensajes", null),
            ("POST", "/v1/cotizaciones/{id}/mensajes", "EnviarMensajeSolicitud"),
            ("POST", "/v1/cargas/imagenes", "SolicitarCargasSolicitud")
        ];

        foreach (var (verbo, ruta, modelo) in esperadas)
        {
            var metodo = Assert.Single(metodos, m => m.Verbo == verbo && m.Ruta == ruta);
            Assert.Equal("COGNITO_USER_POOLS", (string?)metodo.Propiedades["AuthorizationType"]);
            Assert.NotNull(metodo.Propiedades["AuthorizerId"]);
            if (modelo is null)
            {
                Assert.Null(metodo.Propiedades["RequestModels"]);
            }
            else
            {
                Assert.Contains(modelo, metodo.Propiedades["RequestModels"]!.ToJsonString(), StringComparison.Ordinal);
                Assert.NotNull(metodo.Propiedades["RequestValidatorId"]);
            }
        }

        var post = Assert.Single(metodos, m => m.Verbo == "POST" && m.Ruta == "/v1/cotizaciones/{id}/mensajes");
        Assert.True((bool)post.Propiedades["RequestParameters"]!["method.request.header.Idempotency-Key"]!);
    }

    [Fact]
    public void CA_008_ModelosLimitanTextoImagenesYTipos()
    {
        Plantilla.AssertRecursoCon("AWS::ApiGateway::Model", new Dictionary<string, object>
        {
            ["Name"] = "EnviarMensajeSolicitud",
            ["Schema"] = Match.ObjectLike(new Dictionary<string, object>
            {
                ["additionalProperties"] = false,
                ["properties"] = new Dictionary<string, object>
                {
                    ["texto"] = new Dictionary<string, object> { ["type"] = "string", ["maxLength"] = 2000 },
                    ["imagenes"] = new Dictionary<string, object>
                    {
                        ["type"] = "array",
                        ["maxItems"] = 3,
                        ["uniqueItems"] = true,
                        ["items"] = new Dictionary<string, object> { ["type"] = "string", ["pattern"] = "^[0-9A-HJKMNP-TV-Z]{26}$" }
                    }
                }
            })
        });
        Plantilla.AssertRecursoCon("AWS::ApiGateway::Model", new Dictionary<string, object>
        {
            ["Name"] = "SolicitarCargasSolicitud",
            ["Schema"] = Match.ObjectLike(new Dictionary<string, object>
            {
                ["required"] = new[] { "imagenes" },
                ["properties"] = new Dictionary<string, object>
                {
                    ["imagenes"] = Match.ObjectLike(new Dictionary<string, object>
                    {
                        ["minItems"] = 1,
                        ["maxItems"] = 3,
                        ["items"] = Match.ObjectLike(new Dictionary<string, object>
                        {
                            ["required"] = new[] { "tipo", "bytes" },
                            ["additionalProperties"] = false,
                            ["properties"] = new Dictionary<string, object>
                            {
                                ["tipo"] = new Dictionary<string, object> { ["type"] = "string", ["enum"] = new[] { "image/jpeg", "image/png", "image/webp" } },
                                ["bytes"] = new Dictionary<string, object> { ["type"] = "integer", ["minimum"] = 1, ["maximum"] = 1572864 }
                            }
                        })
                    })
                }
            })
        });
    }

    [Fact]
    public void PoliticaDeRecursosDeLaLambda_SinTestInvokeYBajoElLimite()
    {
        var permisos = PlantillaStack.Recursos(PlantillaStack.Json, "AWS::Lambda::Permission")
            .Select(p => p["Properties"]!.AsObject())
            .Where(p => (string?)p["Principal"] == "apigateway.amazonaws.com")
            .ToList();

        Assert.NotEmpty(permisos);
        Assert.DoesNotContain(permisos, p => p["SourceArn"]!.ToJsonString().Contains("test-invoke-stage", StringComparison.Ordinal));

        // Cada sentencia de la política real ocupa unos 435 bytes (48 sumaron 20 864); Lambda limita la política a 20 480.
        Assert.True(permisos.Count * 450 < 20_480, $"{permisos.Count} permisos de API Gateway");
    }
}
