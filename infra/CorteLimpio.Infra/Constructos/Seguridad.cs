using Amazon.CDK;
using Amazon.CDK.AWS.IAM;
using Amazon.CDK.AWS.KMS;
using Constructs;

namespace CorteLimpio.Infra.Constructos;

public sealed class Seguridad : Construct
{
    public Seguridad(Construct scope, string id, bool conservar) : base(scope, id)
    {
        var stack = Stack.Of(this);

        Llave = new Key(this, "Llave", new KeyProps
        {
            Description = "Corte Limpio: cifrado de tablas, caché y logs",
            EnableKeyRotation = true,
            RemovalPolicy = conservar ? RemovalPolicy.RETAIN : RemovalPolicy.DESTROY
        });

        Llave.AddToResourcePolicy(new PolicyStatement(new PolicyStatementProps
        {
            Sid = "PermitirCloudWatchLogs",
            Principals = [new ServicePrincipal($"logs.{stack.Region}.amazonaws.com")],
            Actions = ["kms:Encrypt*", "kms:Decrypt*", "kms:ReEncrypt*", "kms:GenerateDataKey*", "kms:Describe*"],
            Resources = ["*"],
            Conditions = new Dictionary<string, object>
            {
                ["ArnLike"] = new Dictionary<string, object>
                {
                    ["kms:EncryptionContext:aws:logs:arn"] = $"arn:{stack.Partition}:logs:{stack.Region}:{stack.Account}:log-group:*"
                }
            }
        }));
    }

    public Key Llave { get; }
}
