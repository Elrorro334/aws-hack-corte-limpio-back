using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using CorteLimpio.Domain.Cotizaciones;
using CorteLimpio.Infrastructure.Persistencia;
using NSubstitute;
using Xunit;

namespace CorteLimpio.Infrastructure.Tests.Persistencia;

public sealed class CotizacionPersistenciaTests
{
    [Fact]
    public void ClavesTabla_PkConHashDelUsuario()
    {
        var pk = ClavesTabla.PkUsuario("sub-123");

        Assert.StartsWith("USR#", pk, StringComparison.Ordinal);
        Assert.Equal(68, pk.Length);
        Assert.DoesNotContain("sub-123", pk, StringComparison.Ordinal);
        Assert.Equal(pk, ClavesTabla.PkUsuario("sub-123"));
        Assert.NotEqual(pk, ClavesTabla.PkUsuario("sub-124"));
        Assert.Equal("COT#X", ClavesTabla.SkCotizacion("X"));
        Assert.Equal("MAT#vidrio#claro", ClavesTabla.SkMaterial("vidrio", "claro"));
        Assert.ThrowsAny<ArgumentException>(() => ClavesTabla.PkUsuario(" "));
    }

    [Fact]
    public void Mapeo_IdaYVuelta_ConservaLaCotizacion()
    {
        var original = Datos.Cotizacion(new DateTimeOffset(2026, 12, 13, 11, 0, 0, TimeSpan.Zero));

        var item = MapeoCotizacion.AItem(original);
        var leida = MapeoCotizacion.ACotizacion(item, "sub-123");

        Assert.Equal(ClavesTabla.PkUsuario("sub-123"), item["PK"].S);
        Assert.Equal("COT#01JF0000000000000000000001", item["SK"].S);
        Assert.Equal("cotizacion", item["tipo"].S);
        Assert.Equal("borrador", item["estado"].S);
        Assert.Equal(original.CreadaEn.ToString("O", System.Globalization.CultureInfo.InvariantCulture), item["creadaEn"].S);
        Assert.Equal(original.ActualizadaEn!.Value.ToString("O", System.Globalization.CultureInfo.InvariantCulture), item["actualizadaEn"].S);
        Assert.NotNull(item["partidas"].L);
        Assert.NotNull(item["totales"].M);

        Assert.Equal(original.Id, leida.Id);
        Assert.Equal("sub-123", leida.PropietarioId);
        Assert.Equal(original.Cliente, leida.Cliente);
        Assert.Equal(original.Descripcion, leida.Descripcion);
        Assert.Equal(original.CreadaEn, leida.CreadaEn);
        Assert.Equal(original.ActualizadaEn, leida.ActualizadaEn);
        Assert.Equal(original.Totales, leida.Totales);
        Assert.Equal(2, leida.Partidas.Count);

        var completa = leida.Partidas[0];
        Assert.Equal(EstadoPartida.Completa, completa.Estado);
        Assert.Equal(1500, completa.Especificacion.Ancho!.Value.Milimetros);
        Assert.Equal("con mosquitero", completa.Especificacion.Notas);
        Assert.Equal(original.Partidas[0].Importe, completa.Importe);
        Assert.Equal(3.60m, completa.AreaVidrioM2);

        var incompleta = leida.Partidas[1];
        Assert.Equal(EstadoPartida.Incompleta, incompleta.Estado);
        Assert.Equal(TipoPieza.CancelBano, incompleta.Especificacion.TipoPieza);
        Assert.Null(incompleta.Especificacion.Alto);
        Assert.Null(incompleta.Importe);
        Assert.Null(incompleta.Especificacion.Vidrio);
        Assert.Equal(original.Partidas[1].Preguntas, incompleta.Preguntas);
    }

    [Fact]
    public void Mapeo_SinClienteNiActualizacion_OmiteAtributos()
    {
        var item = MapeoCotizacion.AItem(Datos.Cotizacion(cliente: null));
        var leida = MapeoCotizacion.ACotizacion(item, "sub-123");

        Assert.False(item.ContainsKey("cliente"));
        Assert.False(item.ContainsKey("actualizadaEn"));
        Assert.False(item.ContainsKey("archivadaEn"));
        Assert.Null(leida.Cliente);
        Assert.Null(leida.ActualizadaEn);
        Assert.Null(leida.ArchivadaEn);
        Assert.False(leida.EstaArchivada);
    }

    [Fact]
    public void Mapeo_ConArchivadaEn_ConservaFechaUtcYEstadoArchivado()
    {
        var original = Datos.Cotizacion();
        var archivadaEn = new DateTimeOffset(2026, 12, 13, 15, 45, 0, TimeSpan.Zero);
        original.Archivar(archivadaEn);

        var item = MapeoCotizacion.AItem(original);
        var leida = MapeoCotizacion.ACotizacion(item, "sub-123");

        Assert.Equal(archivadaEn.ToString("O", System.Globalization.CultureInfo.InvariantCulture), item["archivadaEn"].S);
        Assert.True(leida.EstaArchivada);
        Assert.Equal(archivadaEn, leida.ArchivadaEn);
    }

    [Fact]
    public void Mapeo_ConAtributoArchivadaEnNull_SeLeeComoActiva()
    {
        var item = MapeoCotizacion.AItem(Datos.Cotizacion());
        item["archivadaEn"] = new AttributeValue { NULL = true };
        item["cliente"] = new AttributeValue { NULL = true };
        item["actualizadaEn"] = new AttributeValue { NULL = true };

        var leida = MapeoCotizacion.ACotizacion(item, "sub-123");

        Assert.False(leida.EstaArchivada);
        Assert.Null(leida.ArchivadaEn);
        Assert.Null(leida.Cliente);
        Assert.Null(leida.ActualizadaEn);
    }

    [Fact]
    public void Mapeo_PartidaSinAnchoYConMaterialesFaltantes_ConservaCampos()
    {
        var sinPrecio = CalculadoraCotizacion.CalcularPartida(
            "P3",
            new EspecificacionPartida(
                TipoPieza.VentanaCorrediza,
                null,
                Medida.EnMilimetros(1200).Valor,
                1,
                "linea_desconocida",
                "natural",
                "vidrio_desconocido",
                null,
                ["¿Cuál es el ancho?"]),
            Datos.Catalogo());
        var cot = Cotizacion.CrearBorrador(
            "01JF0000000000000000000002",
            "sub-123",
            null,
            "ventana sin ancho",
            [sinPrecio],
            CalculadoraCotizacion.CalcularTotales([sinPrecio], 0.16m),
            new DateTimeOffset(2026, 12, 13, 10, 0, 0, TimeSpan.Zero));

        var item = MapeoCotizacion.AItem(cot);
        var leida = MapeoCotizacion.ACotizacion(item, "sub-123");

        var p = Assert.Single(leida.Partidas);
        Assert.Null(p.Especificacion.Ancho);
        Assert.Equal(1200, p.Especificacion.Alto!.Value.Milimetros);
        Assert.Equal(sinPrecio.MaterialesFaltantes, p.MaterialesFaltantes);
        Assert.Equal(sinPrecio.Preguntas, p.Preguntas);
    }

    [Fact]
    public void Mapeo_TipoDesconocido_Lanza()
    {
        var item = MapeoCotizacion.AItem(Datos.Cotizacion());
        item["partidas"].L[0].M["tipoPieza"] = new AttributeValue { S = "domo" };

        Assert.Throws<InvalidOperationException>(() => MapeoCotizacion.ACotizacion(item, "sub-123"));
    }

    [Fact]
    public async Task Repositorio_ObtenerPorUsuarioEId()
    {
        var dynamo = Substitute.For<IAmazonDynamoDB>();
        var item = MapeoCotizacion.AItem(Datos.Cotizacion());
        dynamo.GetItemAsync(Arg.Any<GetItemRequest>(), Arg.Any<CancellationToken>())
            .Returns(new GetItemResponse { Item = item });
        var repositorio = new DynamoCotizacionRepository(dynamo, Datos.Opciones());

        var cotizacion = await repositorio.ObtenerAsync("sub-123", "01JF0000000000000000000001", TestContext.Current.CancellationToken);

        Assert.NotNull(cotizacion);
        await dynamo.Received(1).GetItemAsync(
            Arg.Is<GetItemRequest>(r => r.TableName == "tabla"
                && r.Key["PK"].S == ClavesTabla.PkUsuario("sub-123")
                && r.Key["SK"].S == "COT#01JF0000000000000000000001"
                && r.ConsistentRead == true),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Repositorio_ObtenerInexistente_Nulo()
    {
        var dynamo = Substitute.For<IAmazonDynamoDB>();
        dynamo.GetItemAsync(Arg.Any<GetItemRequest>(), Arg.Any<CancellationToken>())
            .Returns(new GetItemResponse { Item = [] }, new GetItemResponse { Item = null });
        var repositorio = new DynamoCotizacionRepository(dynamo, Datos.Opciones());

        Assert.Null(await repositorio.ObtenerAsync("sub", "id", TestContext.Current.CancellationToken));
        Assert.Null(await repositorio.ObtenerAsync("sub", "id", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Repositorio_AgregarYActualizar_UsanEscrituraCondicional()
    {
        var dynamo = Substitute.For<IAmazonDynamoDB>();
        var repositorio = new DynamoCotizacionRepository(dynamo, Datos.Opciones());
        var cotizacion = Datos.Cotizacion();

        await repositorio.AgregarAsync(cotizacion, TestContext.Current.CancellationToken);
        await repositorio.ActualizarAsync(cotizacion, TestContext.Current.CancellationToken);

        await dynamo.Received(1).PutItemAsync(
            Arg.Is<PutItemRequest>(r => r.TableName == "tabla"
                && r.ConditionExpression == "attribute_not_exists(#pk)"
                && r.ExpressionAttributeNames["#pk"] == "PK"
                && r.Item["id"].S == cotizacion.Id),
            Arg.Any<CancellationToken>());
        await dynamo.Received(1).PutItemAsync(Arg.Any<PutItemRequest>(), Arg.Any<CancellationToken>());
        await Assert.ThrowsAsync<ArgumentNullException>(() => repositorio.AgregarAsync(null!, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentNullException>(() => repositorio.ActualizarAsync(null!, TestContext.Current.CancellationToken));
    }

    private static readonly string[] Opcionales = ["actualizadaEn", "archivadaEn", "cliente"];

    [Fact]
    public async Task Repositorio_ActualizarUsaUpdateItemParaConservarElEnlaceCompartido()
    {
        UpdateItemRequest? enviada = null;
        var dynamo = Substitute.For<IAmazonDynamoDB>();
        dynamo.UpdateItemAsync(Arg.Do<UpdateItemRequest>(r => enviada = r), Arg.Any<CancellationToken>())
            .Returns(new UpdateItemResponse());
        var repositorio = new DynamoCotizacionRepository(dynamo, Datos.Opciones());
        var cotizacion = Datos.Cotizacion();
        var item = MapeoCotizacion.AItem(cotizacion);

        await repositorio.ActualizarAsync(cotizacion, TestContext.Current.CancellationToken);

        Assert.NotNull(enviada);
        Assert.Equal("tabla", enviada.TableName);
        Assert.Equal(item["PK"].S, enviada.Key["PK"].S);
        Assert.Equal(item["SK"].S, enviada.Key["SK"].S);
        Assert.Equal(2, enviada.Key.Count);
        Assert.Equal("attribute_exists(#pk)", enviada.ConditionExpression);
        Assert.Equal("PK", enviada.ExpressionAttributeNames["#pk"]);
        Assert.DoesNotContain("compartido", enviada.ExpressionAttributeNames.Values);
        Assert.DoesNotContain("SK", enviada.ExpressionAttributeNames.Values.Where(v => v != "PK"));

        var asignados = item.Keys.Where(k => k is not "PK" and not "SK").Order(StringComparer.Ordinal).ToList();
        var nombresAsignados = enviada.ExpressionAttributeNames
            .Where(n => n.Key != "#pk" && enviada.ExpressionAttributeValues.ContainsKey(":" + n.Key[1..]))
            .Select(n => n.Value)
            .Order(StringComparer.Ordinal)
            .ToList();
        Assert.Equal(asignados, nombresAsignados);
        foreach (var (nombre, atributo) in enviada.ExpressionAttributeNames.Where(n => n.Key != "#pk"))
        {
            if (enviada.ExpressionAttributeValues.TryGetValue(":" + nombre[1..], out var valor))
            {
                Assert.Contains($"{nombre} = :{nombre[1..]}", enviada.UpdateExpression, StringComparison.Ordinal);
                Assert.Equal(item[atributo].S, valor.S);
            }
        }

        Assert.StartsWith("SET ", enviada.UpdateExpression, StringComparison.Ordinal);
        var quitados = enviada.ExpressionAttributeNames
            .Where(n => n.Key != "#pk" && !enviada.ExpressionAttributeValues.ContainsKey(":" + n.Key[1..]))
            .Select(n => n.Value)
            .Order(StringComparer.Ordinal)
            .ToList();
        Assert.Equal(Opcionales.Where(a => !item.ContainsKey(a)), quitados);
        Assert.Equal(quitados.Count > 0, enviada.UpdateExpression.Contains(" REMOVE ", StringComparison.Ordinal));
        await dynamo.DidNotReceive().PutItemAsync(Arg.Any<PutItemRequest>(), Arg.Any<CancellationToken>());
    }
}
