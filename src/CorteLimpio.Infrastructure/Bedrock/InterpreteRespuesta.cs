using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Cotizaciones;

namespace CorteLimpio.Infrastructure.Bedrock;

internal static class InterpreteRespuesta
{
    private const int LongitudMaximaTexto = 80;
    private const int LongitudMaximaNotas = 500;
    private const int MaximoPreguntas = 10;

    public static IReadOnlyList<EspecificacionPartida>? Interpretar(JsonNode? entrada)
    {
        if (entrada is not JsonObject objeto
            || objeto["partidas"] is not JsonArray partidas
            || partidas.Count is 0 or > PromptCopiloto.MaximoPartidas)
        {
            return null;
        }

        var resultado = new List<EspecificacionPartida>(partidas.Count);
        foreach (var nodo in partidas)
        {
            var especificacion = InterpretarPartida(nodo);
            if (especificacion is null)
            {
                return null;
            }

            resultado.Add(especificacion);
        }

        return resultado;
    }

    private static EspecificacionPartida? InterpretarPartida(JsonNode? nodo)
    {
        if (nodo is not JsonObject partida
            || !TiposPieza.TryParse(Cadena(partida["tipoPieza"]), out var tipo))
        {
            return null;
        }

        var nodoCantidad = partida["cantidad"];
        var cantidad = EsNulo(nodoCantidad) ? 1 : Entero(nodoCantidad);
        if (cantidad is null or < 1 or > 1000)
        {
            return null;
        }

        if (!LeerMedida(partida["ancho"], out var ancho) || !LeerMedida(partida["alto"], out var alto))
        {
            return null;
        }

        var preguntas = partida["preguntas"] is JsonArray lista
            ? lista.Select(Cadena).OfType<string>().Take(MaximoPreguntas).Select(p => Recortar(p, LongitudMaximaNotas)).ToList()
            : [];

        return new EspecificacionPartida(
            tipo,
            ancho,
            alto,
            cantidad.Value,
            Clave(partida["lineaAluminio"]),
            Clave(partida["acabado"]),
            Clave(partida["vidrio"]),
            Cadena(partida["notas"]) is { } notas ? Recortar(notas, LongitudMaximaNotas) : null,
            preguntas);
    }

    private static bool LeerMedida(JsonNode? nodo, out Medida? medida)
    {
        medida = null;
        if (EsNulo(nodo))
        {
            return true;
        }

        if (nodo is not JsonObject objeto)
        {
            return false;
        }

        var valor = Decimal(objeto["valor"]);
        var unidad = Cadena(objeto["unidad"])?.ToLowerInvariant() switch
        {
            "mm" => UnidadMedida.Milimetros,
            "cm" => UnidadMedida.Centimetros,
            "m" => UnidadMedida.Metros,
            "in" or "pulgadas" => UnidadMedida.Pulgadas,
            _ => (UnidadMedida?)null
        };

        if (valor is null || unidad is null)
        {
            return valor is null && unidad is null;
        }

        var resultado = Medida.Desde(valor.Value, unidad.Value);
        medida = resultado.EsExitoso ? resultado.Valor : null;
        return true;
    }

    private static bool EsNulo(JsonNode? nodo) =>
        nodo is null || (nodo is JsonValue valor && valor.GetValueKind() == JsonValueKind.Null);

    private static string? Cadena(JsonNode? nodo)
    {
        if (nodo is not JsonValue valor || valor.GetValueKind() != JsonValueKind.String)
        {
            return null;
        }

        var texto = valor.GetValue<string>().Trim();
        return texto.Length == 0 || texto.Equals("null", StringComparison.OrdinalIgnoreCase) ? null : texto;
    }

    private static string? Clave(JsonNode? nodo)
    {
        var texto = Cadena(nodo);
        if (texto is null)
        {
            return null;
        }

        var clave = Material.ClaveNormalizada(texto);
        return clave.Length is 0 or > LongitudMaximaTexto ? null : clave;
    }

    private static int? Entero(JsonNode? nodo)
    {
        var valor = Decimal(nodo);
        return valor is not null && valor == decimal.Truncate(valor.Value) && valor is >= int.MinValue and <= int.MaxValue
            ? (int)valor.Value
            : null;
    }

    private static decimal? Decimal(JsonNode? nodo)
    {
        if (nodo is not JsonValue valor)
        {
            return null;
        }

        return valor.GetValueKind() switch
        {
            JsonValueKind.Number => decimal.TryParse(valor.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var numero)
                ? numero
                : null,
            JsonValueKind.String => decimal.TryParse(valor.GetValue<string>(), NumberStyles.Float, CultureInfo.InvariantCulture, out var texto)
                ? texto
                : null,
            _ => null
        };
    }

    private static string Recortar(string texto, int maximo) => texto.Length <= maximo ? texto : texto[..maximo];
}
