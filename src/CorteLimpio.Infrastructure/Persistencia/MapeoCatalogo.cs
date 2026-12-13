using System.Globalization;
using Amazon.DynamoDBv2.Model;
using CorteLimpio.Domain.Catalogo;

namespace CorteLimpio.Infrastructure.Persistencia;

internal static class MapeoCatalogo
{
    public static Material? AMaterial(Dictionary<string, AttributeValue> item)
    {
        if (!Texto(item, "categoria", out var categoriaTexto)
            || !Texto(item, "clave", out var clave)
            || !Texto(item, "nombre", out var nombre)
            || !Texto(item, "unidad", out var unidadTexto)
            || !item.TryGetValue("precioUnitario", out var precio)
            || !decimal.TryParse(precio.N, NumberStyles.Number, CultureInfo.InvariantCulture, out var monto)
            || monto < 0m)
        {
            return null;
        }

        var categoria = categoriaTexto switch
        {
            "vidrio" => CategoriaMaterial.Vidrio,
            "perfil" => CategoriaMaterial.Perfil,
            "mano_obra" => CategoriaMaterial.ManoObra,
            _ => (CategoriaMaterial?)null
        };

        var unidad = unidadTexto switch
        {
            "m2" => Unidad.M2,
            "ml" => Unidad.Ml,
            "pieza" => Unidad.Pieza,
            _ => (Unidad?)null
        };

        if (categoria is null || unidad is null || Material.UnidadDe(categoria.Value) != unidad)
        {
            return null;
        }

        return Material.Crear(clave, nombre, categoria.Value, unidad.Value, Dinero.Mxn(monto));
    }

    private static bool Texto(Dictionary<string, AttributeValue> item, string nombre, out string valor)
    {
        valor = item.TryGetValue(nombre, out var atributo) ? atributo.S ?? string.Empty : string.Empty;
        return !string.IsNullOrWhiteSpace(valor);
    }
}
