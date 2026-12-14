using Amazon.CDK;
using Amazon.CDK.AWS.DynamoDB;
using Amazon.CDK.AWS.KMS;
using Constructs;

namespace CorteLimpio.Infra.Constructos;

public sealed class Datos : Construct
{
    public const string AtributoExpiracion = "expiraEn";

    public Datos(Construct scope, string id, IKey llave, bool conservar) : base(scope, id)
    {
        Principal = new TableV2(this, "Principal", new TablePropsV2
        {
            PartitionKey = new Amazon.CDK.AWS.DynamoDB.Attribute { Name = "PK", Type = AttributeType.STRING },
            SortKey = new Amazon.CDK.AWS.DynamoDB.Attribute { Name = "SK", Type = AttributeType.STRING },
            Billing = Billing.OnDemand(),
            Encryption = TableEncryptionV2.CustomerManagedKey(llave),
            // NFR-007-06: solo los ítems COMP# llevan expiraEn numérico; DynamoDB los borra al vencer.
            TimeToLiveAttribute = AtributoExpiracion,
            PointInTimeRecoverySpecification = new PointInTimeRecoverySpecification { PointInTimeRecoveryEnabled = true },
            DeletionProtection = conservar,
            RemovalPolicy = conservar ? RemovalPolicy.RETAIN : RemovalPolicy.DESTROY
        });

        Cache = new TableV2(this, "Cache", new TablePropsV2
        {
            PartitionKey = new Amazon.CDK.AWS.DynamoDB.Attribute { Name = "PK", Type = AttributeType.STRING },
            Billing = Billing.OnDemand(),
            Encryption = TableEncryptionV2.CustomerManagedKey(llave),
            TimeToLiveAttribute = AtributoExpiracion,
            PointInTimeRecoverySpecification = new PointInTimeRecoverySpecification { PointInTimeRecoveryEnabled = true },
            RemovalPolicy = RemovalPolicy.DESTROY
        });
    }

    public TableV2 Principal { get; }

    public TableV2 Cache { get; }
}
