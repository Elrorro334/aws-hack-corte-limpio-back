using System.Globalization;
using Amazon.DynamoDBv2.Model;
using CorteLimpio.Application.Catalogo.Personal;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Catalogo.Personal;

namespace CorteLimpio.Infrastructure.Persistencia;

internal static class MapeoCatalogoPersonal
{
    public const string Origen = "origen";
    public const string OrigenAjuste = "ajuste";
    public const string OrigenPropio = "propio";
    private const string Nombre = "nombre";
    private const string Precio = "precio";
    private const string Activo = "activo";
    private const string Linea = "linea";
    private const string Acabado = "acabado";
    private const string ActualizadoEn = "actualizadoEn";

    public static Dictionary<string, AttributeValue> Llave(string propietarioId, CategoriaMaterial categoria, string clave) => new()
    {
        [ClavesTabla.Pk] = new AttributeValue { S = ClavesTabla.PkUsuario(propietarioId) },
        [ClavesTabla.Sk] = new AttributeValue { S = ClavesTabla.SkMaterial(CategoriasCatalogo.Clave(categoria), clave) }
    };

    public static Dictionary<string, AttributeValue> AItem(string propietarioId, RegistroPersonal registro)
    {
        ArgumentNullException.ThrowIfNull(registro);

        var item = Llave(propietarioId, registro.Categoria, registro.Clave);
        item[Origen] = new AttributeValue { S = registro.EsPropio ? OrigenPropio : OrigenAjuste };
        item[Activo] = new AttributeValue { BOOL = registro.Activo };
        item[ActualizadoEn] = new AttributeValue { S = registro.ActualizadoEn.UtcDateTime.ToString("O", CultureInfo.InvariantCulture) };
        if (registro.Precio is { } precio)
        {
            item[Precio] = new AttributeValue { N = precio.Monto.ToString("0.00", CultureInfo.InvariantCulture) };
        }

        Opcional(item, Nombre, registro.Nombre);
        Opcional(item, Linea, registro.Linea);
        Opcional(item, Acabado, registro.Acabado);
        return item;
    }

    public static RegistroPersonal? ARegistro(Dictionary<string, AttributeValue> item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (!item.TryGetValue(ClavesTabla.Sk, out var sk) || sk.S is not { } textoSk
            || textoSk.Split('#') is not [_, var textoCategoria, var clave]
            || !CategoriasCatalogo.TryParse(textoCategoria, out var categoria)
            || !NombreMaterial.EsClaveValida(clave)
            || !item.TryGetValue(Activo, out var activo) || activo.BOOL is not { } estaActivo
            || !item.TryGetValue(ActualizadoEn, out var fecha)
            || !DateTimeOffset.TryParse(fecha.S, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var actualizadoEn))
        {
            return null;
        }

        Dinero? precio = null;
        if (item.TryGetValue(Precio, out var atributoPrecio))
        {
            if (!decimal.TryParse(atributoPrecio.N, NumberStyles.Number, CultureInfo.InvariantCulture, out var monto)
                || !AjusteMasivo.EsPrecioValido(monto))
            {
                return null;
            }

            precio = Dinero.Mxn(monto);
        }

        var origen = item.TryGetValue(Origen, out var atributoOrigen) ? atributoOrigen.S : null;
        switch (origen)
        {
            case OrigenAjuste:
                return RegistroPersonal.Ajuste(categoria, clave, precio, estaActivo, actualizadoEn);

            case OrigenPropio when categoria != CategoriaMaterial.ManoObra
                && precio is { } precioPropio
                && Texto(item, Nombre) is { } nombre
                && NombreMaterial.EsNombreValido(nombre):
                return RegistroPersonal.Propio(
                    categoria, clave, nombre, precioPropio, estaActivo, Texto(item, Linea), Texto(item, Acabado), actualizadoEn);

            default:
                return null;
        }
    }

    private static void Opcional(Dictionary<string, AttributeValue> item, string nombre, string? valor)
    {
        if (valor is not null)
        {
            item[nombre] = new AttributeValue { S = valor };
        }
    }

    private static string? Texto(Dictionary<string, AttributeValue> item, string nombre) =>
        item.TryGetValue(nombre, out var atributo) && !string.IsNullOrWhiteSpace(atributo.S) ? atributo.S : null;
}
