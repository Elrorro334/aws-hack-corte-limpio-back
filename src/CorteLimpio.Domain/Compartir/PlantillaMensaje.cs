namespace CorteLimpio.Domain.Compartir;

/// <summary>Plantilla del mensaje de WhatsApp con marcadores en lista blanca (FR-007-03, FR-007-04).</summary>
public static class PlantillaMensaje
{
    public const string PorDefecto =
        "Hola {cliente}, te comparto la cotización {folio} de {taller} por {total}. Puedes verla y descargar el PDF aquí: {enlace}";

    public const string MarcadorEnlace = "{enlace}";

    public static IReadOnlyList<string> Marcadores => ["{cliente}", "{folio}", "{taller}", "{total}", MarcadorEnlace];

    public static bool EsValida(string? plantilla)
    {
        if (!TextoPerfil.EsValido(plantilla, MarcadorEnlace.Length, PerfilTaller.TextoLargoMaximo)
            || !plantilla!.Contains(MarcadorEnlace, StringComparison.Ordinal))
        {
            return false;
        }

        // Cada llave debe abrir un marcador conocido; una llave de cierre suelta invalida la plantilla.
        for (var i = 0; i < plantilla.Length; i++)
        {
            if (plantilla[i] == '}')
            {
                return false;
            }

            if (plantilla[i] == '{')
            {
                var posicion = i;
                var marcador = Marcadores.FirstOrDefault(m => string.CompareOrdinal(plantilla, posicion, m, 0, m.Length) == 0);
                if (marcador is null)
                {
                    return false;
                }

                i += marcador.Length - 1;
            }
        }

        return true;
    }
}
