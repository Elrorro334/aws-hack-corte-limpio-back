namespace CorteLimpio.Domain.Compartir;

/// <summary>Plantilla del mensaje de WhatsApp con marcadores en lista blanca (FR-007-03, FR-007-04).</summary>
public static class PlantillaMensaje
{
    public const string PorDefecto =
        "Hola {cliente}, te comparto la cotización {folio} de {taller} por {total}. Puedes verla y descargar el PDF aquí: {enlace}";

    public const string MarcadorEnlace = "{enlace}";

    public static IReadOnlyList<string> Marcadores { get; } = ["{cliente}", "{folio}", "{taller}", "{total}", MarcadorEnlace];

    public static bool EsValida(string? plantilla)
    {
        if (!TextoPerfil.EsValido(plantilla, MarcadorEnlace.Length, PerfilTaller.TextoLargoMaximo)
            || !plantilla!.Contains(MarcadorEnlace, StringComparison.Ordinal))
        {
            return false;
        }

        var sinMarcadores = Marcadores.Aggregate(plantilla, (texto, marcador) => texto.Replace(marcador, string.Empty, StringComparison.Ordinal));
        return !sinMarcadores.Contains('{', StringComparison.Ordinal) && !sinMarcadores.Contains('}', StringComparison.Ordinal);
    }
}
