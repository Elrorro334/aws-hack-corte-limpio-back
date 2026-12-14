using System.Globalization;
using System.Text.Json;
using Amazon.DynamoDBv2.Model;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Domain.Compartir;
using DocumentoDynamo = Amazon.DynamoDBv2.DocumentModel.Document;

namespace CorteLimpio.Infrastructure.Persistencia;

/// <summary>Mapeo estricto del perfil, del enlace y de la instantánea; datos inválidos se leen como ausentes.</summary>
internal static class MapeoCompartir
{
    public const string Compartido = "compartido";
    public const string SkPublico = "COMP";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true
    };

    public static Dictionary<string, AttributeValue> AItem(PerfilTaller perfil)
    {
        var item = new Dictionary<string, AttributeValue>
        {
            ["tipo"] = new() { S = "perfil" },
            ["nombreTaller"] = new() { S = perfil.NombreTaller },
            ["vigenciaDias"] = new() { N = perfil.VigenciaDias.ToString(CultureInfo.InvariantCulture) },
            ["plantillaMensaje"] = new() { S = perfil.PlantillaMensaje },
            ["actualizadoEn"] = new() { S = Fecha(perfil.ActualizadoEn) }
        };
        Opcional(item, "telefono", perfil.Telefono);
        Opcional(item, "correo", perfil.Correo);
        Opcional(item, "ciudad", perfil.Ciudad);
        Opcional(item, "condiciones", perfil.Condiciones);
        return item;
    }

    public static PerfilTaller? APerfil(Dictionary<string, AttributeValue> item)
    {
        if (!int.TryParse(Texto(item, "vigenciaDias", numero: true), NumberStyles.None, CultureInfo.InvariantCulture, out var vigencia)
            || LeerFecha(Texto(item, "actualizadoEn")) is not { } actualizado)
        {
            return null;
        }

        return PerfilTaller.Rehidratar(
            Texto(item, "nombreTaller"),
            Texto(item, "telefono"),
            Texto(item, "correo"),
            Texto(item, "ciudad"),
            vigencia,
            Texto(item, "condiciones"),
            Texto(item, "plantillaMensaje"),
            actualizado);
    }

    public static AttributeValue AMapa(EnlaceCompartido enlace) => new()
    {
        M = new Dictionary<string, AttributeValue>
        {
            ["token"] = new() { S = enlace.Token },
            ["tokenHash"] = new() { S = enlace.TokenHash },
            ["creadoEn"] = new() { S = Fecha(enlace.CreadoEn) },
            ["instantaneaEn"] = new() { S = Fecha(enlace.InstantaneaEn) },
            ["expiraEn"] = new() { S = Fecha(enlace.ExpiraEn) }
        }
    };

    public static EnlaceCompartido? AEnlace(Dictionary<string, AttributeValue> item)
    {
        if (!item.TryGetValue(Compartido, out var valor) || valor.M is not { Count: > 0 } mapa)
        {
            return null;
        }

        var token = Texto(mapa, "token");
        var hash = Texto(mapa, "tokenHash");
        if (!TokenCompartido.EsFormatoValido(token)
            || !string.Equals(hash, TokenCompartido.Hash(token!), StringComparison.Ordinal)
            || LeerFecha(Texto(mapa, "creadoEn")) is not { } creado
            || LeerFecha(Texto(mapa, "instantaneaEn")) is not { } instantanea
            || LeerFecha(Texto(mapa, "expiraEn")) is not { } expira)
        {
            return null;
        }

        return new EnlaceCompartido(token!, hash!, creado, instantanea, expira);
    }

    public static Dictionary<string, AttributeValue> AItemPublico(
        string propietarioId,
        string cotizacionId,
        EnlaceCompartido enlace,
        InstantaneaPublica instantanea) => new()
        {
            [ClavesTabla.Pk] = new() { S = ClavesTabla.PkPublico(enlace.TokenHash) },
            [ClavesTabla.Sk] = new() { S = SkPublico },
            ["tipo"] = new() { S = "enlace" },
            ["propietarioPk"] = new() { S = ClavesTabla.PkUsuario(propietarioId) },
            ["cotizacionId"] = new() { S = cotizacionId },
            ["instantanea"] = AInstantanea(instantanea),
            ["creadoEn"] = new() { S = Fecha(enlace.CreadoEn) },
            ["instantaneaEn"] = new() { S = Fecha(enlace.InstantaneaEn) },
            [ClavesTabla.ExpiraEn] = Epoca(enlace.ExpiraEn),
            ["vistas"] = new() { N = "0" }
        };

    public static AttributeValue AInstantanea(InstantaneaPublica instantanea) =>
        new() { M = DocumentoDynamo.FromJson(JsonSerializer.Serialize(instantanea, Json)).ToAttributeMap() };

    public static AttributeValue Epoca(DateTimeOffset instante) =>
        new() { N = instante.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture) };

    public static EnlacePublico? APublico(Dictionary<string, AttributeValue> item, string tokenHash)
    {
        if (!item.TryGetValue("instantanea", out var valor)
            || valor.M is not { Count: > 0 } mapa
            || !long.TryParse(Texto(item, ClavesTabla.ExpiraEn, numero: true), NumberStyles.None, CultureInfo.InvariantCulture, out var expira)
            || !long.TryParse(Texto(item, "vistas", numero: true) ?? "0", NumberStyles.None, CultureInfo.InvariantCulture, out var vistas)
            || Texto(item, "cotizacionId") is not { } cotizacionId
            || item.ContainsKey("revocadoEn"))
        {
            return null;
        }

        InstantaneaPublica? instantanea;
        try
        {
            instantanea = JsonSerializer.Deserialize<InstantaneaPublica>(DocumentoDynamo.FromAttributeMap(mapa).ToJson(), Json);
        }
        catch (JsonException)
        {
            return null;
        }

        return instantanea is null
            ? null
            : new EnlacePublico(
                tokenHash,
                cotizacionId,
                instantanea,
                DateTimeOffset.FromUnixTimeSeconds(expira),
                vistas,
                LeerFecha(Texto(item, "ultimaVistaEn")));
    }

    public static string Fecha(DateTimeOffset instante) =>
        instante.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

    private static DateTimeOffset? LeerFecha(string? texto) =>
        DateTimeOffset.TryParse(texto, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var fecha) ? fecha : null;

    private static string? Texto(Dictionary<string, AttributeValue> item, string clave, bool numero = false) =>
        item.TryGetValue(clave, out var valor) && valor.NULL != true ? (numero ? valor.N : valor.S) : null;

    private static void Opcional(Dictionary<string, AttributeValue> item, string clave, string? valor)
    {
        if (valor is not null)
        {
            item[clave] = new AttributeValue { S = valor };
        }
    }
}
