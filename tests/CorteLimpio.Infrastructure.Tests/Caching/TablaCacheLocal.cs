using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using Amazon.Runtime;
using CorteLimpio.Infrastructure.Tests.Persistencia;
using Xunit;

namespace CorteLimpio.Infrastructure.Tests.Caching;

/// <summary>Tabla de caché real en DynamoDB Local, con la misma forma que la del stack (solo PK).</summary>
public sealed class TablaCacheLocal : IAsyncLifetime
{
    public AmazonDynamoDBClient? Cliente { get; private set; }

    public string Tabla { get; } = $"cache-{Guid.NewGuid():N}";

    public bool Disponible => Cliente is not null;

    public async ValueTask InitializeAsync()
    {
        var url = Environment.GetEnvironmentVariable(DynamoDbLocal.VariableUrl);
        if (string.IsNullOrWhiteSpace(url))
        {
            if (string.Equals(Environment.GetEnvironmentVariable("CI"), "true", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"En CI la variable {DynamoDbLocal.VariableUrl} es obligatoria: las pruebas de caché corren contra DynamoDB Local.");
            }

            return;
        }

        Cliente = new AmazonDynamoDBClient(
            new BasicAWSCredentials("local", "local"),
            new AmazonDynamoDBConfig { ServiceURL = url, AuthenticationRegion = "us-east-2" });

        await Cliente.CreateTableAsync(new CreateTableRequest
        {
            TableName = Tabla,
            BillingMode = BillingMode.PAY_PER_REQUEST,
            AttributeDefinitions = [new AttributeDefinition("PK", ScalarAttributeType.S)],
            KeySchema = [new KeySchemaElement("PK", KeyType.HASH)]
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
}
