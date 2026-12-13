using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Amazon.Runtime.Documents;

namespace CorteLimpio.Infrastructure.Bedrock;

internal static class ConversorDocumento
{
    public static Document DesdeJson(JsonNode? nodo) => nodo switch
    {
        null => new Document(),
        JsonObject objeto => new Document(objeto.ToDictionary(par => par.Key, par => DesdeJson(par.Value))),
        JsonArray arreglo => new Document(arreglo.Select(DesdeJson).ToList()),
        JsonValue valor => DesdeValor(valor),
        _ => throw new NotSupportedException()
    };

    public static JsonNode? AJson(Document documento)
    {
        if (documento.IsNull())
        {
            return null;
        }

        if (documento.IsDictionary())
        {
            var objeto = new JsonObject();
            foreach (var (clave, valor) in documento.AsDictionary())
            {
                objeto[clave] = AJson(valor);
            }

            return objeto;
        }

        if (documento.IsList())
        {
            return new JsonArray([.. documento.AsList().Select(AJson)]);
        }

        if (documento.IsString())
        {
            return JsonValue.Create(documento.AsString());
        }

        if (documento.IsBool())
        {
            return JsonValue.Create(documento.AsBool());
        }

        if (documento.IsInt())
        {
            return JsonValue.Create(documento.AsInt());
        }

        if (documento.IsLong())
        {
            return JsonValue.Create(documento.AsLong());
        }

        return JsonValue.Create(documento.AsDouble());
    }

    private static Document DesdeValor(JsonValue valor) => valor.GetValueKind() switch
    {
        JsonValueKind.String => new Document(valor.GetValue<string>()),
        JsonValueKind.True => new Document(true),
        JsonValueKind.False => new Document(false),
        JsonValueKind.Number when long.TryParse(valor.ToJsonString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var entero)
            => entero is >= int.MinValue and <= int.MaxValue ? new Document((int)entero) : new Document(entero),
        JsonValueKind.Number => new Document(valor.GetValue<double>()),
        _ => new Document()
    };
}
