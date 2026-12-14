using Amazon.CDK;
using Amazon.CDK.AWS.IAM;
using Amazon.CDK.AWS.KMS;
using Amazon.CDK.AWS.S3;
using Constructs;

namespace CorteLimpio.Infra.Constructos;

/// <summary>
/// Bucket temporal de imágenes de la conversación (spec 008, NFR-008-01): privado, SSE-KMS con la CMK del stack,
/// solo TLS, sin CORS ni versionado y con expiración de <c>cargas/</c> a 1 día.
/// </summary>
public sealed class Cargas : Construct
{
    public const string Prefijo = "cargas/";

    public Cargas(Construct scope, string id, IKey llave) : base(scope, id)
    {
        ArgumentNullException.ThrowIfNull(llave);

        Bucket = new Bucket(this, "Bucket", new BucketProps
        {
            BlockPublicAccess = BlockPublicAccess.BLOCK_ALL,
            ObjectOwnership = ObjectOwnership.BUCKET_OWNER_ENFORCED,
            Encryption = BucketEncryption.KMS,
            EncryptionKey = llave,
            BucketKeyEnabled = true,
            EnforceSSL = true,
            Versioned = false,
            LifecycleRules =
            [
                new LifecycleRule
                {
                    Id = "ExpirarCargas",
                    Prefix = Prefijo,
                    Expiration = Duration.Days(1),
                    AbortIncompleteMultipartUploadAfter = Duration.Days(1)
                }
            ],
            RemovalPolicy = RemovalPolicy.DESTROY
        });

        Bucket.AddToResourcePolicy(new PolicyStatement(new PolicyStatementProps
        {
            Sid = "NegarCargasSinKms",
            Effect = Effect.DENY,
            Principals = [new AnyPrincipal()],
            Actions = ["s3:PutObject"],
            Resources = [Bucket.ArnForObjects("*")],
            Conditions = new Dictionary<string, object>
            {
                ["StringNotEquals"] = new Dictionary<string, object> { ["s3:x-amz-server-side-encryption"] = "aws:kms" }
            }
        }));
    }

    public Bucket Bucket { get; }
}
