using Amazon.CDK.Assertions;
using CorteLimpio.Infra.Constructos;
using Xunit;

namespace CorteLimpio.Infra.Tests;

[Collection(PlantillaStack.Coleccion)]
public sealed class ObservabilidadTests
{
    private static Template Plantilla => PlantillaStack.Plantilla;

    [Fact]
    public void T_031_TemaDeAlertasCifradoConLaLlaveYSoloPorTls()
    {
        Plantilla.AssertCantidad("AWS::SNS::Topic", 1);
        Plantilla.AssertRecursoCon("AWS::SNS::Topic", new Dictionary<string, object>
        {
            ["KmsMasterKeyId"] = Match.ObjectLike(new Dictionary<string, object> { ["Fn::GetAtt"] = Match.ArrayWith([Match.StringLikeRegexp("SeguridadLlave")]) })
        });
        Plantilla.AssertRecursoCon("AWS::SNS::TopicPolicy", new Dictionary<string, object>
        {
            ["PolicyDocument"] = Match.ObjectLike(new Dictionary<string, object>
            {
                ["Statement"] = Match.ArrayWith([Match.ObjectLike(new Dictionary<string, object>
                {
                    ["Effect"] = "Deny",
                    ["Condition"] = new Dictionary<string, object> { ["Bool"] = new Dictionary<string, object> { ["aws:SecureTransport"] = "false" } }
                })])
            })
        });
        Plantilla.AssertCantidad("AWS::SNS::Subscription", 0);
    }

    [Fact]
    public void T_031_LlavePermiteACloudWatchPublicarSoloDeLaCuenta() =>
        Plantilla.AssertRecursoCon("AWS::KMS::Key", new Dictionary<string, object>
        {
            ["KeyPolicy"] = Match.ObjectLike(new Dictionary<string, object>
            {
                ["Statement"] = Match.ArrayWith([new Dictionary<string, object>
                {
                    ["Sid"] = "PermitirAlarmasCloudWatchEnSns",
                    ["Effect"] = "Allow",
                    ["Principal"] = new Dictionary<string, object> { ["Service"] = "cloudwatch.amazonaws.com" },
                    ["Action"] = new[] { "kms:Decrypt", "kms:GenerateDataKey" },
                    ["Resource"] = "*",
                    ["Condition"] = new Dictionary<string, object>
                    {
                        ["StringEquals"] = new Dictionary<string, object> { ["aws:SourceAccount"] = "123456789012" }
                    }
                }])
            })
        });

    [Theory]
    [InlineData("AWS/ApiGateway", "5XXError", 1)]
    [InlineData("AWS/ApiGateway", "4XXError", 50)]
    [InlineData("AWS/Lambda", "Errors", 1)]
    [InlineData("AWS/WAFV2", "BlockedRequests", 20)]
    [InlineData("CorteLimpio", "FallasBedrock", 3)]
    public void T_031_AlarmaPorSenalConAccionSns(string espacio, string metrica, double umbral) =>
        Plantilla.AssertRecursoCon("AWS::CloudWatch::Alarm", new Dictionary<string, object>
        {
            ["Namespace"] = espacio,
            ["MetricName"] = metrica,
            ["Threshold"] = umbral,
            ["Statistic"] = "Sum",
            ["Period"] = 300,
            ["EvaluationPeriods"] = 1,
            ["ComparisonOperator"] = "GreaterThanOrEqualToThreshold",
            ["TreatMissingData"] = "notBreaching",
            ["AlarmActions"] = Match.ArrayWith([Match.ObjectLike(new Dictionary<string, object> { ["Ref"] = Match.StringLikeRegexp("ObservabilidadAlertas") })])
        });

    [Fact]
    public void T_031_CincoAlarmasYWafPorNombreDelAcl()
    {
        Plantilla.AssertCantidad("AWS::CloudWatch::Alarm", 5);
        Plantilla.AssertRecursoCon("AWS::CloudWatch::Alarm", new Dictionary<string, object>
        {
            ["MetricName"] = "BlockedRequests",
            ["Dimensions"] = Match.ArrayWith([
                new Dictionary<string, object> { ["Name"] = "Rule", ["Value"] = "ALL" },
                new Dictionary<string, object> { ["Name"] = "WebACL", ["Value"] = "corte-limpio" }
            ])
        });
    }

    [Fact]
    public void T_031_FiltroDeFallasDeBedrockSobreLosLogsDeLaFuncion()
    {
        Plantilla.AssertCantidad("AWS::Logs::MetricFilter", 1);
        Plantilla.AssertRecursoCon("AWS::Logs::MetricFilter", new Dictionary<string, object>
        {
            ["FilterPattern"] = "\"Bedrock\" \"intento\" \"falló\"",
            ["LogGroupName"] = Match.ObjectLike(new Dictionary<string, object> { ["Ref"] = Match.StringLikeRegexp("ApiLogsFuncion") }),
            ["MetricTransformations"] = new[]
            {
                new Dictionary<string, object>
                {
                    ["MetricNamespace"] = Observabilidad.EspacioMetricas,
                    ["MetricName"] = Observabilidad.MetricaFallasBedrock,
                    ["MetricValue"] = "1",
                    ["DefaultValue"] = 0
                }
            }
        });
    }

    [Fact]
    public void T_031_ConCorreoSuscribePorEmail()
    {
        var (plantilla, _) = PlantillaStack.Crear(new ConfiguracionStack { CorreoAlertas = " alertas@ejemplo.com " });

        plantilla.AssertCantidad("AWS::SNS::Subscription", 1);
        plantilla.AssertRecursoCon("AWS::SNS::Subscription", new Dictionary<string, object>
        {
            ["Protocol"] = "email",
            ["Endpoint"] = "alertas@ejemplo.com"
        });
    }

    [Fact]
    public void T_031_ContextoDelCorreoDeAlertas()
    {
        Assert.Equal("a@ejemplo.com", ContextoCdk.Configuracion(c => c == "alertasCorreo" ? "a@ejemplo.com" : null).CorreoAlertas);
        Assert.Null(ContextoCdk.Configuracion(c => c == "alertasCorreo" ? " " : null).CorreoAlertas);
        Assert.Null(ContextoCdk.Configuracion(_ => null).CorreoAlertas);
    }
}
