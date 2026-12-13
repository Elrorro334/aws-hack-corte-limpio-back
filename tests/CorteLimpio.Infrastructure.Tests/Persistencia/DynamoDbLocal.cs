using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using Amazon.Runtime;
using Xunit;

namespace CorteLimpio.Infrastructure.Tests.Persistencia;

public sealed class DynamoDbLocal : IAsyncLifetime
{
    public const string VariableUrl = "DYNAMODB_LOCAL_URL";

    public ClienteContador? Cliente { get; private set; }

    public string Tabla { get; } = $"pruebas-{Guid.NewGuid():N}";

    public bool Disponible => Cliente is not null;

    public async ValueTask InitializeAsync()
    {
        var url = Environment.GetEnvironmentVariable(VariableUrl);
        if (string.IsNullOrWhiteSpace(url))
        {
            if (string.Equals(Environment.GetEnvironmentVariable("CI"), "true", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"En CI la variable {VariableUrl} es obligatoria: las pruebas de persistencia corren contra DynamoDB Local.");
            }

            return;
        }

        Cliente = new ClienteContador(
            new BasicAWSCredentials("local", "local"),
            new AmazonDynamoDBConfig { ServiceURL = url, AuthenticationRegion = "us-east-2" });

        await Cliente.CreateTableAsync(
            new CreateTableRequest
            {
                TableName = Tabla,
                BillingMode = BillingMode.PAY_PER_REQUEST,
                AttributeDefinitions =
                [
                    new AttributeDefinition("PK", ScalarAttributeType.S),
                    new AttributeDefinition("SK", ScalarAttributeType.S)
                ],
                KeySchema =
                [
                    new KeySchemaElement("PK", KeyType.HASH),
                    new KeySchemaElement("SK", KeyType.RANGE)
                ]
            });
    }

    public async ValueTask DisposeAsync()
    {
        if (Cliente is null)
        {
            return;
        }

        await Cliente.DeleteTableAsync(Tabla);
        Cliente.Dispose();
    }

    public sealed class ClienteContador(AWSCredentials credenciales, AmazonDynamoDBConfig configuracion)
        : AmazonDynamoDBClient(credenciales, configuracion)
    {
        private int consultas;

        public int Consultas => Volatile.Read(ref consultas);

        public void ReiniciarConteo() => Interlocked.Exchange(ref consultas, 0);

        public override Task<QueryResponse> QueryAsync(QueryRequest request, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref consultas);
            return base.QueryAsync(request, cancellationToken);
        }
    }
}
