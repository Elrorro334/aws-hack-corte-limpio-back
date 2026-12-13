using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Infrastructure.Persistencia;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace CorteLimpio.Infrastructure.Tests.Persistencia;

public sealed class CatalogoPersistenciaTests
{
    private static Dictionary<string, AttributeValue> Item(
        string categoria = "vidrio",
        string clave = "claro_6mm",
        string unidad = "m2",
        string precio = "450.50",
        string? nombre = "Vidrio claro") => new()
    {
        ["PK"] = new AttributeValue { S = "CATALOGO" },
        ["SK"] = new AttributeValue { S = $"MAT#{categoria}#{clave}" },
        ["categoria"] = new AttributeValue { S = categoria },
        ["clave"] = new AttributeValue { S = clave },
        ["nombre"] = new AttributeValue { S = nombre },
        ["unidad"] = new AttributeValue { S = unidad },
        ["precioUnitario"] = new AttributeValue { N = precio }
    };

    [Theory]
    [InlineData("vidrio", "m2", CategoriaMaterial.Vidrio)]
    [InlineData("perfil", "ml", CategoriaMaterial.Perfil)]
    [InlineData("mano_obra", "pieza", CategoriaMaterial.ManoObra)]
    public void AMaterial_MapeaItemValido(string categoria, string unidad, CategoriaMaterial esperada)
    {
        var material = MapeoCatalogo.AMaterial(Item(categoria, unidad: unidad));

        Assert.NotNull(material);
        Assert.Equal(esperada, material.Categoria);
        Assert.Equal("claro_6mm", material.Clave);
        Assert.Equal("Vidrio claro", material.Nombre);
        Assert.Equal(450.50m, material.PrecioUnitario.Monto);
    }

    public static TheoryData<Dictionary<string, AttributeValue>> ItemsInvalidos()
    {
        var sinPrecio = Item();
        sinPrecio.Remove("precioUnitario");
        var sinClave = Item();
        sinClave.Remove("clave");

        return
        [
            Item(categoria: "herraje"),
            Item(unidad: "kg"),
            Item(unidad: "ml"),
            Item(precio: "-1"),
            Item(precio: "abc"),
            Item(nombre: null),
            sinPrecio,
            sinClave
        ];
    }

    [Theory]
    [MemberData(nameof(ItemsInvalidos), DisableDiscoveryEnumeration = true)]
    public void AMaterial_ItemInvalido_Nulo(Dictionary<string, AttributeValue> item)
    {
        Assert.Null(MapeoCatalogo.AMaterial(item));
    }

    [Fact]
    public async Task Repositorio_PaginaYDescartaInvalidos()
    {
        var dynamo = Substitute.For<IAmazonDynamoDB>();
        var siguiente = new Dictionary<string, AttributeValue> { ["PK"] = new() { S = "CATALOGO" } };
        dynamo.QueryAsync(Arg.Is<QueryRequest>(q => q.ExclusiveStartKey == null), Arg.Any<CancellationToken>())
            .Returns(new QueryResponse { Items = [Item(), Item(categoria: "otro")], LastEvaluatedKey = siguiente });
        dynamo.QueryAsync(Arg.Is<QueryRequest>(q => q.ExclusiveStartKey == siguiente), Arg.Any<CancellationToken>())
            .Returns(new QueryResponse { Items = [Item("perfil", "linea_2_natural", "ml")] });
        var repositorio = new DynamoCatalogoRepository(dynamo, Datos.Opciones(), NullLogger<DynamoCatalogoRepository>.Instance);

        var catalogo = await repositorio.ObtenerAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["claro_6mm", "linea_2_natural"], catalogo.Materiales.Select(m => m.Clave));
        await dynamo.Received(2).QueryAsync(
            Arg.Is<QueryRequest>(q => q.TableName == "tabla"
                && q.KeyConditionExpression == "#pk = :pk AND begins_with(#sk, :sk)"
                && q.ExpressionAttributeNames["#pk"] == "PK"
                && q.ExpressionAttributeNames["#sk"] == "SK"
                && q.ExpressionAttributeValues[":pk"].S == "CATALOGO"
                && q.ExpressionAttributeValues[":sk"].S == "MAT#"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Repositorio_SinItems_CatalogoVacio()
    {
        var dynamo = Substitute.For<IAmazonDynamoDB>();
        dynamo.QueryAsync(Arg.Any<QueryRequest>(), Arg.Any<CancellationToken>())
            .Returns(new QueryResponse { Items = null, LastEvaluatedKey = [] });
        var repositorio = new DynamoCatalogoRepository(dynamo, Datos.Opciones(), NullLogger<DynamoCatalogoRepository>.Instance);

        var catalogo = await repositorio.ObtenerAsync(TestContext.Current.CancellationToken);

        Assert.Empty(catalogo.Materiales);
    }
}
