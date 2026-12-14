using System.Text.Json.Nodes;
using CorteLimpio.Domain.Conversacion;
using CorteLimpio.Domain.Cotizaciones;

namespace CorteLimpio.Infrastructure.Bedrock;

internal sealed record InterpretacionCambios(string Respuesta, CambiosCotizacion Cambios);

/// <summary>Valida la salida de <c>aplicar_cambios</c> como no confiable (NFR-008-08, NFR-T-16).</summary>
internal static class InterpreteCambios
{
    private const int LongitudMaximaId = 80;

    public static InterpretacionCambios? Interpretar(JsonNode? entrada, out string? error)
    {
        error = null;
        if (entrada is not JsonObject objeto)
        {
            error = "La entrada de aplicar_cambios debe ser un objeto.";
            return null;
        }

        var respuesta = InterpreteRespuesta.Cadena(objeto["respuesta"]);
        if (respuesta is null || respuesta.Length > ReglasConversacion.LongitudMaximaRespuesta)
        {
            error = $"respuesta debe tener de 1 a {ReglasConversacion.LongitudMaximaRespuesta} caracteres.";
            return null;
        }

        if (!Lista(objeto["agregar"], PromptConversacion.MaximoAgregar, out var agregar)
            || !Lista(objeto["actualizar"], PromptConversacion.MaximoActualizar, out var actualizar)
            || !Lista(objeto["eliminar"], PromptConversacion.MaximoEliminar, out var eliminar))
        {
            error = $"agregar, actualizar y eliminar deben ser listas de a lo más {PromptConversacion.MaximoAgregar}, {PromptConversacion.MaximoActualizar} y {PromptConversacion.MaximoEliminar} elementos.";
            return null;
        }

        var nuevas = agregar.Select(InterpreteRespuesta.InterpretarPartida).ToList();
        if (nuevas.Contains(null))
        {
            error = "Una partida de agregar no cumple el esquema.";
            return null;
        }

        var actualizaciones = actualizar.Select(Actualizacion).ToList();
        if (actualizaciones.Contains(null))
        {
            error = "Una operación de actualizar no cumple el esquema.";
            return null;
        }

        var ids = eliminar.Select(Id).ToList();
        if (ids.Contains(null))
        {
            error = "eliminar debe contener solo ids de partida.";
            return null;
        }

        return new InterpretacionCambios(
            respuesta,
            new CambiosCotizacion(
                [.. nuevas.OfType<EspecificacionPartida>()],
                [.. actualizaciones.OfType<ActualizacionPartida>()],
                [.. ids.OfType<string>()]));
    }

    private static bool Lista(JsonNode? nodo, int maximo, out IReadOnlyList<JsonNode?> elementos)
    {
        elementos = [];
        if (InterpreteRespuesta.EsNulo(nodo))
        {
            return true;
        }

        if (nodo is not JsonArray lista || lista.Count > maximo)
        {
            return false;
        }

        elementos = [.. lista];
        return true;
    }

    private static string? Id(JsonNode? nodo) =>
        InterpreteRespuesta.Cadena(nodo) is { Length: <= LongitudMaximaId } id ? id : null;

    private static ActualizacionPartida? Actualizacion(JsonNode? nodo)
    {
        if (nodo is not JsonObject operacion || Id(operacion["partidaId"]) is not { } id || operacion["campos"] is not JsonObject campos)
        {
            return null;
        }

        var actualizacion = new ActualizacionPartida(id);
        if (campos.ContainsKey("tipoPieza"))
        {
            if (!TiposPieza.TryParse(InterpreteRespuesta.Cadena(campos["tipoPieza"]), out var tipo))
            {
                return null;
            }

            actualizacion = actualizacion with { TipoPieza = Opcional.Con(tipo) };
        }

        if (campos.ContainsKey("cantidad"))
        {
            if (InterpreteRespuesta.Entero(campos["cantidad"]) is not { } cantidad || cantidad is < 1 or > 1000)
            {
                return null;
            }

            actualizacion = actualizacion with { Cantidad = Opcional.Con(cantidad) };
        }

        if (!Medida(campos, "ancho", out var ancho) || !Medida(campos, "alto", out var alto))
        {
            return null;
        }

        return actualizacion with
        {
            Ancho = ancho,
            Alto = alto,
            LineaAluminio = Texto(campos, "lineaAluminio", InterpreteRespuesta.Clave),
            Acabado = Texto(campos, "acabado", InterpreteRespuesta.Clave),
            Vidrio = Texto(campos, "vidrio", InterpreteRespuesta.Clave),
            Notas = Texto(campos, "notas", Notas),
            Preguntas = campos.ContainsKey("preguntas") ? Opcional.Con(Preguntas(campos["preguntas"])) : default
        };
    }

    private static bool Medida(JsonObject campos, string nombre, out Opcional<Medida?> medida)
    {
        medida = default;
        if (!campos.ContainsKey(nombre))
        {
            return true;
        }

        if (!InterpreteRespuesta.LeerMedida(campos[nombre], out var valor))
        {
            return false;
        }

        medida = Opcional.Con(valor);
        return true;
    }

    private static Opcional<string?> Texto(JsonObject campos, string nombre, Func<JsonNode?, string?> leer) =>
        campos.ContainsKey(nombre) ? Opcional.Con(leer(campos[nombre])) : default;

    private static string? Notas(JsonNode? nodo) =>
        InterpreteRespuesta.Cadena(nodo) is { } notas ? InterpreteRespuesta.Recortar(notas, InterpreteRespuesta.LongitudMaximaNotas) : null;

    private static IReadOnlyList<string> Preguntas(JsonNode? nodo) =>
        nodo is JsonArray lista
            ? [.. lista.Select(InterpreteRespuesta.Cadena).OfType<string>().Take(InterpreteRespuesta.MaximoPreguntas)
                .Select(p => InterpreteRespuesta.Recortar(p, InterpreteRespuesta.LongitudMaximaNotas))]
            : [];
}
