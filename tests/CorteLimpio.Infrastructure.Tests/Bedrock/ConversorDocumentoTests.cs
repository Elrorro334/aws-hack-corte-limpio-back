using System.Text.Json.Nodes;
using Amazon.Runtime.Documents;
using CorteLimpio.Infrastructure.Bedrock;
using Xunit;

namespace CorteLimpio.Infrastructure.Tests.Bedrock;

public sealed class ConversorDocumentoTests
{
    [Fact]
    public void IdaYVuelta_ConservaEstructura()
    {
        var json = JsonNode.Parse("""
            {"texto":"a","entero":3,"largo":9000000000,"decimal":1.5,"verdadero":true,"falso":false,"nulo":null,"lista":[1,"b",{"x":null}]}
            """);

        var documento = ConversorDocumento.DesdeJson(json);
        var vuelta = ConversorDocumento.AJson(documento);

        Assert.True(documento.AsDictionary()["entero"].IsInt());
        Assert.True(documento.AsDictionary()["largo"].IsLong());
        Assert.True(documento.AsDictionary()["decimal"].IsDouble());
        Assert.True(JsonNode.DeepEquals(json, vuelta));
    }

    [Fact]
    public void NodoNulo_EsDocumentoNulo()
    {
        Assert.True(ConversorDocumento.DesdeJson(null).IsNull());
        Assert.Null(ConversorDocumento.AJson(new Document()));
    }
}
