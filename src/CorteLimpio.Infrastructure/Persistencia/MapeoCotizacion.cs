using System.Globalization;
using System.Text.Json;
using Amazon.DynamoDBv2.Model;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Cotizaciones;
using DocumentoDynamo = Amazon.DynamoDBv2.DocumentModel.Document;

namespace CorteLimpio.Infrastructure.Persistencia;

internal static class MapeoCotizacion
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Número de turnos de conversación (spec 008); lo escriben solo las transacciones de la conversación.</summary>
    public const string Turnos = "turnos";

    public static Dictionary<string, AttributeValue> AItem(Cotizacion cotizacion)
    {
        var contenido = new ContenidoCotizacion(
            [.. cotizacion.Partidas.Select(APersistida)],
            new TotalesPersistidos(
                cotizacion.Totales.Subtotal.Monto,
                cotizacion.Totales.IvaTasa,
                cotizacion.Totales.Iva.Monto,
                cotizacion.Totales.Total.Monto));

        var item = DocumentoDynamo.FromJson(JsonSerializer.Serialize(contenido, Json)).ToAttributeMap();
        item[ClavesTabla.Pk] = new AttributeValue { S = ClavesTabla.PkUsuario(cotizacion.PropietarioId) };
        item[ClavesTabla.Sk] = new AttributeValue { S = ClavesTabla.SkCotizacion(cotizacion.Id) };
        item["tipo"] = new AttributeValue { S = "cotizacion" };
        item["id"] = new AttributeValue { S = cotizacion.Id };
        item["estado"] = new AttributeValue { S = "borrador" };
        item["descripcion"] = new AttributeValue { S = cotizacion.Descripcion };
        item["creadaEn"] = new AttributeValue { S = cotizacion.CreadaEn.ToString("O", CultureInfo.InvariantCulture) };

        if (cotizacion.Cliente is not null)
        {
            item["cliente"] = new AttributeValue { S = cotizacion.Cliente };
        }

        if (cotizacion.ActualizadaEn is not null)
        {
            item["actualizadaEn"] = new AttributeValue
            {
                S = cotizacion.ActualizadaEn.Value.ToString("O", CultureInfo.InvariantCulture)
            };
        }

        if (cotizacion.ArchivadaEn is not null)
        {
            item["archivadaEn"] = new AttributeValue
            {
                S = cotizacion.ArchivadaEn.Value.ToString("O", CultureInfo.InvariantCulture)
            };
        }

        return item;
    }

    public static Cotizacion ACotizacion(Dictionary<string, AttributeValue> item, string propietarioId)
    {
        var contenidoItem = new Dictionary<string, AttributeValue>
        {
            ["partidas"] = item["partidas"],
            ["totales"] = item["totales"]
        };

        var contenido = JsonSerializer.Deserialize<ContenidoCotizacion>(
                DocumentoDynamo.FromAttributeMap(contenidoItem).ToJson(),
                Json)
            ?? throw new InvalidOperationException("La cotización persistida no tiene contenido.");

        var totales = new Totales(
            Dinero.Mxn(contenido.Totales.Subtotal),
            contenido.Totales.IvaTasa,
            Dinero.Mxn(contenido.Totales.Iva),
            Dinero.Mxn(contenido.Totales.Total));

        return Cotizacion.Rehidratar(
            item["id"].S,
            propietarioId,
            EstadoCotizacion.Borrador,
            item.TryGetValue("cliente", out var cliente) && cliente.NULL != true ? cliente.S : null,
            item["descripcion"].S,
            [.. contenido.Partidas.Select(APartida)],
            totales,
            DateTimeOffset.Parse(item["creadaEn"].S, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
            FechaOpcional(item, "actualizadaEn"),
            FechaOpcional(item, "archivadaEn"),
            MapeoCompartir.AEnlace(item),
            item.TryGetValue(Turnos, out var turnos) && turnos.N is { } numero ? int.Parse(numero, CultureInfo.InvariantCulture) : 0);
    }

    private static DateTimeOffset? FechaOpcional(Dictionary<string, AttributeValue> item, string clave) =>
        item.TryGetValue(clave, out var valor) && valor.NULL != true && !string.IsNullOrEmpty(valor.S)
            ? DateTimeOffset.Parse(valor.S, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
            : null;

    private static PartidaPersistida APersistida(Partida partida)
    {
        var e = partida.Especificacion;
        return new PartidaPersistida(
            partida.Id,
            e.TipoPieza.Clave(),
            e.Ancho?.Milimetros,
            e.Alto?.Milimetros,
            e.Cantidad,
            e.LineaAluminio,
            e.Acabado,
            e.Vidrio,
            e.Notas,
            partida.Estado.ToString(),
            partida.Preguntas,
            partida.MaterialesFaltantes,
            partida.AreaVidrioM2,
            partida.MetrosLinealesPerfil,
            partida.Importe?.Monto);
    }

    private static Partida APartida(PartidaPersistida p)
    {
        if (!TiposPieza.TryParse(p.TipoPieza, out var tipo))
        {
            throw new InvalidOperationException("Tipo de pieza persistido desconocido.");
        }

        var especificacion = new EspecificacionPartida(
            tipo,
            p.AnchoMm is null ? null : Medida.EnMilimetros(p.AnchoMm.Value).Valor,
            p.AltoMm is null ? null : Medida.EnMilimetros(p.AltoMm.Value).Valor,
            p.Cantidad,
            p.LineaAluminio,
            p.Acabado,
            p.Vidrio,
            p.Notas,
            p.Preguntas ?? []);

        return new Partida
        {
            Id = p.Id,
            Especificacion = especificacion,
            Estado = Enum.Parse<EstadoPartida>(p.Estado),
            Preguntas = p.Preguntas ?? [],
            MaterialesFaltantes = p.MaterialesFaltantes ?? [],
            AreaVidrioM2 = p.AreaVidrioM2,
            MetrosLinealesPerfil = p.MetrosLinealesPerfil,
            Importe = p.Importe is null ? null : Dinero.Mxn(p.Importe.Value)
        };
    }
}
