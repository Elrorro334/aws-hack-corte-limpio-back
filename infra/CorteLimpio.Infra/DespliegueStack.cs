using Amazon.CDK;
using Amazon.CDK.AWS.IAM;
using Constructs;

namespace CorteLimpio.Infra;

public sealed class DespliegueStack : Stack
{
    public const string EmisorGitHub = "token.actions.githubusercontent.com";
    public const string QualifierCdk = "hnb659fds";

    public DespliegueStack(Construct scope, string id, IStackProps props, string repositorio, string entorno) : base(scope, id, props)
    {
        if (string.IsNullOrWhiteSpace(repositorio) || repositorio.Split('/').Length != 2)
        {
            throw new ArgumentException("El repositorio debe tener la forma propietario/nombre o, con sujeto inmutable, propietario@id/nombre@id.", nameof(repositorio));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(entorno);

        var proveedor = new OidcProviderNative(this, "GitHub", new OidcProviderNativeProps
        {
            Url = $"https://{EmisorGitHub}",
            ClientIds = ["sts.amazonaws.com"]
        });

        Rol = new Role(this, "RolDespliegue", new RoleProps
        {
            RoleName = "corte-limpio-despliegue-github",
            Description = $"cdk deploy desde GitHub Actions, solo para {repositorio} en el entorno {entorno}.",
            MaxSessionDuration = Duration.Hours(1),
            AssumedBy = new WebIdentityPrincipal(proveedor.OidcProviderArn, new Dictionary<string, object>
            {
                ["StringEquals"] = new Dictionary<string, object>
                {
                    [$"{EmisorGitHub}:aud"] = "sts.amazonaws.com",
                    [$"{EmisorGitHub}:sub"] = $"repo:{repositorio}:environment:{entorno}"
                }
            })
        });

        Rol.AddToPolicy(new PolicyStatement(new PolicyStatementProps
        {
            Sid = "AsumirRolesDeBootstrapDeCdk",
            Actions = ["sts:AssumeRole"],
            Resources =
            [
                $"arn:{Partition}:iam::{Account}:role/cdk-{QualifierCdk}-deploy-role-{Account}-{Region}",
                $"arn:{Partition}:iam::{Account}:role/cdk-{QualifierCdk}-file-publishing-role-{Account}-{Region}",
                $"arn:{Partition}:iam::{Account}:role/cdk-{QualifierCdk}-lookup-role-{Account}-{Region}"
            ]
        }));

        _ = new CfnOutput(this, "RolDespliegueArn", new CfnOutputProps
        {
            Value = Rol.RoleArn,
            Description = "Valor de la variable AWS_DEPLOY_ROLE_ARN del entorno de GitHub."
        });
    }

    public Role Rol { get; }
}
