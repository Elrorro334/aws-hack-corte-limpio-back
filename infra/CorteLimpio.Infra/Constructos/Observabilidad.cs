using Amazon.CDK;
using Amazon.CDK.AWS.CloudWatch;
using Amazon.CDK.AWS.CloudWatch.Actions;
using Amazon.CDK.AWS.IAM;
using Amazon.CDK.AWS.KMS;
using Amazon.CDK.AWS.Logs;
using Amazon.CDK.AWS.SNS;
using Amazon.CDK.AWS.SNS.Subscriptions;
using Constructs;

namespace CorteLimpio.Infra.Constructos;

public sealed class Observabilidad : Construct
{
    public const double Umbral5xx = 1;
    public const double Umbral4xx = 50;
    public const double UmbralBloqueosWaf = 20;
    public const double UmbralErroresLambda = 1;
    public const double UmbralFallasBedrock = 3;
    public const string EspacioMetricas = "CorteLimpio";
    public const string MetricaFallasBedrock = "FallasBedrock";

    private static readonly Duration Periodo = Duration.Minutes(5);

    public Observabilidad(Construct scope, string id, Api api, Firewall firewall, IKey llave, string? correoAlertas)
        : base(scope, id)
    {
        ArgumentNullException.ThrowIfNull(api);
        ArgumentNullException.ThrowIfNull(firewall);
        ArgumentNullException.ThrowIfNull(llave);

        var stack = Stack.Of(this);

        Alertas = new Topic(this, "Alertas", new TopicProps
        {
            DisplayName = "Corte Limpio: alertas",
            MasterKey = llave,
            EnforceSSL = true
        });

        llave.AddToResourcePolicy(new PolicyStatement(new PolicyStatementProps
        {
            Sid = "PermitirAlarmasCloudWatchEnSns",
            Principals = [new ServicePrincipal("cloudwatch.amazonaws.com")],
            Actions = ["kms:Decrypt", "kms:GenerateDataKey"],
            Resources = ["*"],
            Conditions = new Dictionary<string, object>
            {
                ["StringEquals"] = new Dictionary<string, object> { ["aws:SourceAccount"] = stack.Account }
            }
        }));

        if (!string.IsNullOrWhiteSpace(correoAlertas))
        {
            Alertas.AddSubscription(new EmailSubscription(correoAlertas.Trim()));
        }

        _ = new MetricFilter(this, "FiltroFallasBedrock", new MetricFilterProps
        {
            LogGroup = api.LogsFuncion,
            FilterPattern = FilterPattern.AllTerms("Bedrock", "intento", "falló"),
            MetricNamespace = EspacioMetricas,
            MetricName = MetricaFallasBedrock,
            MetricValue = "1",
            DefaultValue = 0
        });

        Alarma("Errores5xx", "El API respondió errores 5xx.", api.RestApi.MetricServerError(Opciones()), Umbral5xx);
        Alarma("Pico4xx", "Pico de respuestas 4xx en el API.", api.RestApi.MetricClientError(Opciones()), Umbral4xx);
        Alarma("ErroresLambda", "La Lambda del API registró errores.", api.Funcion.MetricErrors(Opciones()), UmbralErroresLambda);
        Alarma(
            "BloqueosWaf",
            "El WAF bloqueó un número alto de solicitudes.",
            new Metric(new MetricProps
            {
                Namespace = "AWS/WAFV2",
                MetricName = "BlockedRequests",
                DimensionsMap = new Dictionary<string, string>
                {
                    ["WebACL"] = firewall.Acl.Name!,
                    ["Region"] = stack.Region,
                    ["Rule"] = "ALL"
                },
                Statistic = Stats.SUM,
                Period = Periodo
            }),
            UmbralBloqueosWaf);
        Alarma(
            "FallasBedrock",
            "Bedrock falló varias veces al interpretar descripciones.",
            new Metric(new MetricProps
            {
                Namespace = EspacioMetricas,
                MetricName = MetricaFallasBedrock,
                Statistic = Stats.SUM,
                Period = Periodo
            }),
            UmbralFallasBedrock);
    }

    public Topic Alertas { get; }

    private static MetricOptions Opciones() => new() { Statistic = Stats.SUM, Period = Periodo };

    private void Alarma(string id, string descripcion, IMetric metrica, double umbral)
    {
        var alarma = new Alarm(this, id, new AlarmProps
        {
            AlarmDescription = descripcion,
            Metric = metrica,
            Threshold = umbral,
            EvaluationPeriods = 1,
            ComparisonOperator = ComparisonOperator.GREATER_THAN_OR_EQUAL_TO_THRESHOLD,
            TreatMissingData = TreatMissingData.NOT_BREACHING
        });
        alarma.AddAlarmAction(new SnsAction(Alertas));
    }
}
