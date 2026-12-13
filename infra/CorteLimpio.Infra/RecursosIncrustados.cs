using System.Text.Json;

namespace CorteLimpio.Infra;

public static class RecursosIncrustados
{
    public static byte[] Bytes(string nombre)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nombre);

        using var flujo = typeof(RecursosIncrustados).Assembly.GetManifestResourceStream(nombre)
            ?? throw new InvalidOperationException($"No se encontró el recurso incrustado '{nombre}'.");
        using var memoria = new MemoryStream();
        flujo.CopyTo(memoria);
        return memoria.ToArray();
    }

    public static Dictionary<string, object> Json(string nombre)
    {
        using var documento = JsonDocument.Parse(Bytes(nombre));
        return ConvertirObjeto(documento.RootElement);
    }

    private static Dictionary<string, object> ConvertirObjeto(JsonElement elemento)
    {
        var diccionario = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var propiedad in elemento.EnumerateObject())
        {
            diccionario[propiedad.Name] = ConvertirValor(propiedad.Value);
        }

        return diccionario;
    }

    private static object ConvertirValor(JsonElement elemento) => elemento.ValueKind switch
    {
        JsonValueKind.Object => ConvertirObjeto(elemento),
        JsonValueKind.Array => elemento.EnumerateArray().Select(ConvertirValor).ToArray(),
        JsonValueKind.String => elemento.GetString()!,
        JsonValueKind.Number => elemento.GetDouble(),
        JsonValueKind.True or JsonValueKind.False => elemento.GetBoolean(),
        _ => throw new InvalidOperationException($"Tipo JSON no soportado: {elemento.ValueKind}.")
    };
}
