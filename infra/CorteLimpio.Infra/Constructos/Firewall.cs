using Amazon.CDK;
using Amazon.CDK.AWS.APIGateway;
using Amazon.CDK.AWS.WAFv2;
using Constructs;

namespace CorteLimpio.Infra.Constructos;

public sealed class Firewall : Construct
{
    public const int LimiteCuerpoBytes = 16 * 1024;
    public const int SolicitudesPorIpEnCincoMinutos = 1000;
    public const int SolicitudesPublicasPorIpEnCincoMinutos = 300;
    public const string PrefijoRutaPublica = "/api/v1/publico/";

    public Firewall(Construct scope, string id, RestApi api) : base(scope, id)
    {
        ArgumentNullException.ThrowIfNull(api);

        var reglas = new List<object>
        {
            Administrada("ReputacionIp", 0, "AWSManagedRulesAmazonIpReputationList"),
            Administrada("IpAnonimas", 1, "AWSManagedRulesAnonymousIpList", "HostingProviderIPList"),
            Administrada("ReglasComunes", 2, "AWSManagedRulesCommonRuleSet", "SizeRestrictions_BODY"),
            Administrada("EntradasMaliciosas", 3, "AWSManagedRulesKnownBadInputsRuleSet"),
            // NFR-007-03: la ruta pública tiene su propio límite, evaluado antes del general.
            new CfnWebACL.RuleProperty
            {
                Name = "TasaPublica",
                Priority = 4,
                Action = new CfnWebACL.RuleActionProperty { Block = new CfnWebACL.BlockActionProperty() },
                Statement = new CfnWebACL.StatementProperty
                {
                    RateBasedStatement = new CfnWebACL.RateBasedStatementProperty
                    {
                        Limit = SolicitudesPublicasPorIpEnCincoMinutos,
                        EvaluationWindowSec = 300,
                        AggregateKeyType = "IP",
                        ScopeDownStatement = new CfnWebACL.StatementProperty
                        {
                            ByteMatchStatement = new CfnWebACL.ByteMatchStatementProperty
                            {
                                SearchString = PrefijoRutaPublica,
                                PositionalConstraint = "STARTS_WITH",
                                FieldToMatch = new CfnWebACL.FieldToMatchProperty { UriPath = new Dictionary<string, object>() },
                                TextTransformations = new object[]
                                {
                                    new CfnWebACL.TextTransformationProperty { Priority = 0, Type = "LOWERCASE" }
                                }
                            }
                        }
                    }
                },
                VisibilityConfig = Visibilidad("TasaPublica")
            },
            new CfnWebACL.RuleProperty
            {
                Name = "TasaPorIp",
                Priority = 5,
                Action = new CfnWebACL.RuleActionProperty { Block = new CfnWebACL.BlockActionProperty() },
                Statement = new CfnWebACL.StatementProperty
                {
                    RateBasedStatement = new CfnWebACL.RateBasedStatementProperty
                    {
                        Limit = SolicitudesPorIpEnCincoMinutos,
                        EvaluationWindowSec = 300,
                        AggregateKeyType = "IP"
                    }
                },
                VisibilityConfig = Visibilidad("TasaPorIp")
            },
            new CfnWebACL.RuleProperty
            {
                Name = "CuerpoMaximo",
                Priority = 6,
                Action = new CfnWebACL.RuleActionProperty { Block = new CfnWebACL.BlockActionProperty() },
                Statement = new CfnWebACL.StatementProperty
                {
                    SizeConstraintStatement = new CfnWebACL.SizeConstraintStatementProperty
                    {
                        ComparisonOperator = "GT",
                        Size = LimiteCuerpoBytes,
                        FieldToMatch = new CfnWebACL.FieldToMatchProperty
                        {
                            Body = new CfnWebACL.BodyProperty { OversizeHandling = "MATCH" }
                        },
                        TextTransformations = new object[]
                        {
                            new CfnWebACL.TextTransformationProperty { Priority = 0, Type = "NONE" }
                        }
                    }
                },
                VisibilityConfig = Visibilidad("CuerpoMaximo")
            }
        };

        Acl = new CfnWebACL(this, "Acl", new CfnWebACLProps
        {
            Name = "corte-limpio",
            Scope = "REGIONAL",
            DefaultAction = new CfnWebACL.DefaultActionProperty { Allow = new CfnWebACL.AllowActionProperty() },
            AssociationConfig = new CfnWebACL.AssociationConfigProperty
            {
                RequestBody = new Dictionary<string, object>
                {
                    ["API_GATEWAY"] = new CfnWebACL.RequestBodyAssociatedResourceTypeConfigProperty
                    {
                        DefaultSizeInspectionLimit = "KB_16"
                    }
                }
            },
            Rules = reglas.ToArray(),
            VisibilityConfig = Visibilidad("corte-limpio")
        });

        var asociacion = new CfnWebACLAssociation(this, "Asociacion", new CfnWebACLAssociationProps
        {
            ResourceArn = api.DeploymentStage.StageArn,
            WebAclArn = Acl.AttrArn
        });
        asociacion.Node.AddDependency(api.DeploymentStage);
    }

    public CfnWebACL Acl { get; }

    private static CfnWebACL.RuleProperty Administrada(string nombre, int prioridad, string grupo, params string[] soloContar) => new()
    {
        Name = nombre,
        Priority = prioridad,
        OverrideAction = new CfnWebACL.OverrideActionProperty { None = new Dictionary<string, object>() },
        Statement = new CfnWebACL.StatementProperty
        {
            ManagedRuleGroupStatement = new CfnWebACL.ManagedRuleGroupStatementProperty
            {
                VendorName = "AWS",
                Name = grupo,
                RuleActionOverrides = soloContar.Length == 0
                    ? null
                    : soloContar.Select(regla => (object)new CfnWebACL.RuleActionOverrideProperty
                    {
                        Name = regla,
                        ActionToUse = new CfnWebACL.RuleActionProperty { Count = new CfnWebACL.CountActionProperty() }
                    }).ToArray()
            }
        },
        VisibilityConfig = Visibilidad(nombre)
    };

    private static CfnWebACL.VisibilityConfigProperty Visibilidad(string metrica) => new()
    {
        CloudWatchMetricsEnabled = true,
        SampledRequestsEnabled = true,
        MetricName = metrica
    };
}
