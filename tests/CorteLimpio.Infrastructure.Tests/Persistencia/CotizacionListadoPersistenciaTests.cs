using System.Globalization;
using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using CorteLimpio.Domain.Cotizaciones;
using CorteLimpio.Infrastructure.Persistencia;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace CorteLimpio.Infrastructure.Tests.Persistencia;

public sealed class CotizacionListadoPersistenciaTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Cotizacion CrearCotizacion(
        string propietarioId,
        int numero,
        DateTimeOffset? archivadaEn = null,
        string? descripcion = null)
    {
        var id = $"01JF{numero:D22}";
        var catalogo = Datos.Catalogo();
        var partida = CalculadoraCotizacion.CalcularPartida("P1", new EspecificacionPartida(
            TipoPieza.VentanaCorrediza,
            Medida.EnMilimetros(1500).Valor,
            Medida.EnMilimetros(1200).Valor,
            1,
            "linea_2",
            "natural",
            "claro_6mm",
            null,
            []), catalogo);
        var totales = CalculadoraCotizacion.CalcularTotales([partida], 0.16m);
        var creada = new DateTimeOffset(2026, 12, 13, 10, 0, 0, TimeSpan.Zero).AddMinutes(numero);
        var cotizacion = Cotizacion.CrearBorrador(
            id,
            propietarioId,
            $"Cliente {numero}",
            descripcion ?? $"Ventana #{numero}",
            [partida],
            totales,
            creada);

        if (archivadaEn is not null)
        {
            cotizacion.Archivar(archivadaEn.Value);
        }

        return cotizacion;
    }

    private static (IAmazonDynamoDB Dynamo, List<QueryRequest> Consultas, List<Dictionary<string, AttributeValue>> Tabla)
        CrearDynamoSimulado(params Cotizacion[] cotizaciones)
    {
        var tabla = cotizaciones.Select(MapeoCotizacion.AItem).ToList();
        var consultas = new List<QueryRequest>();
        var dynamo = Substitute.For<IAmazonDynamoDB>();

        dynamo.QueryAsync(Arg.Any<QueryRequest>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var req = call.Arg<QueryRequest>();
                consultas.Add(req);

                var pk = req.ExpressionAttributeValues[":pk"].S;
                var prefijoSk = req.ExpressionAttributeValues[":cot"].S;
                var descendente = req.ScanIndexForward == false;

                var particion = tabla
                    .Where(i => i["PK"].S == pk && i["SK"].S.StartsWith(prefijoSk, StringComparison.Ordinal))
                    .OrderBy(i => i["SK"].S, StringComparer.Ordinal)
                    .ToList();

                if (descendente)
                {
                    particion.Reverse();
                }

                if (req.ExclusiveStartKey is { Count: > 0 } inicio)
                {
                    var skInicio = inicio["SK"].S;
                    particion = particion
                        .Where(i => descendente
                            ? string.CompareOrdinal(i["SK"].S, skInicio) < 0
                            : string.CompareOrdinal(i["SK"].S, skInicio) > 0)
                        .ToList();
                }

                var limite = req.Limit ?? particion.Count;
                var evaluados = particion.Take(limite).ToList();
                var quedanMas = particion.Count > evaluados.Count;

                var filtrados = evaluados
                    .Where(i => CumpleFiltro(i, req.FilterExpression))
                    .Select(i => Proyectar(i, req.ProjectionExpression))
                    .ToList();

                Dictionary<string, AttributeValue>? ultimaClave = quedanMas && evaluados.Count > 0
                    ? new()
                    {
                        ["PK"] = evaluados[^1]["PK"],
                        ["SK"] = evaluados[^1]["SK"]
                    }
                    : null;

                return new QueryResponse
                {
                    Items = filtrados,
                    LastEvaluatedKey = ultimaClave
                };
            });

        return (dynamo, consultas, tabla);
    }

    private static bool CumpleFiltro(Dictionary<string, AttributeValue> item, string? filtro)
    {
        var esArchivada = item.TryGetValue("archivadaEn", out var val) && val.NULL != true && !string.IsNullOrEmpty(val.S);
        if (filtro is null)
        {
            return true;
        }

        if (filtro.Contains("attribute_not_exists", StringComparison.Ordinal))
        {
            return !esArchivada;
        }

        return !filtro.Contains("attribute_exists", StringComparison.Ordinal) || esArchivada;
    }

    private static Dictionary<string, AttributeValue> Proyectar(Dictionary<string, AttributeValue> item, string? proyeccion)
    {
        if (string.IsNullOrWhiteSpace(proyeccion))
        {
            return new(item);
        }

        return proyeccion
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Distinct(StringComparer.Ordinal)
            .Select(campo => (Campo: campo, Existe: item.TryGetValue(campo, out var valor), Valor: valor))
            .Where(par => par.Existe)
            .ToDictionary(par => par.Campo, par => par.Valor!, StringComparer.Ordinal);
    }

    [Fact]
    public async Task CA_004_01_ListaSoloCotizacionesDelUsuarioEnOrdenDescendenteSinScan()
    {
        var (dynamo, consultas, _) = CrearDynamoSimulado(
            CrearCotizacion("usuario-a", 1),
            CrearCotizacion("usuario-a", 2),
            CrearCotizacion("usuario-a", 3),
            CrearCotizacion("usuario-b", 4),
            CrearCotizacion("usuario-b", 5));

        var repo = new DynamoCotizacionRepository(dynamo, Datos.Opciones());

        var pagina = await repo.ListarAsync("usuario-a", archivadas: false, limite: 20, idDesde: null, Ct);

        Assert.Equal(
            ["01JF0000000000000000000003", "01JF0000000000000000000002", "01JF0000000000000000000001"],
            pagina.Elementos.Select(e => e.Id));
        Assert.False(pagina.HayMas);
        Assert.Null(pagina.UltimoIdEvaluado);

        var consulta = Assert.Single(consultas);
        Assert.Equal("tabla", consulta.TableName);
        Assert.False(consulta.ScanIndexForward);
        Assert.Equal(21, consulta.Limit);
        Assert.Equal("#pk = :pk AND begins_with(#sk, :cot)", consulta.KeyConditionExpression);
        Assert.Equal("attribute_not_exists(#arch) OR #arch = :nulo", consulta.FilterExpression);
        Assert.Equal("PK", consulta.ExpressionAttributeNames["#pk"]);
        Assert.Equal("SK", consulta.ExpressionAttributeNames["#sk"]);
        Assert.Equal("archivadaEn", consulta.ExpressionAttributeNames["#arch"]);
        Assert.Equal(ClavesTabla.PkUsuario("usuario-a"), consulta.ExpressionAttributeValues[":pk"].S);
        Assert.Equal("COT#", consulta.ExpressionAttributeValues[":cot"].S);
        Assert.True(consulta.ExpressionAttributeValues[":nulo"].NULL);
        Assert.Equal(
            "id, cliente, descripcion, estado, partidas, totales, creadaEn, actualizadaEn, archivadaEn",
            consulta.ProjectionExpression);
        Assert.Null(consulta.ExclusiveStartKey);

        await dynamo.DidNotReceive().ScanAsync(Arg.Any<ScanRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CA_004_02_Pagina45CotizacionesEnBloquesDe20_20Y5SinRepetirNiOmitir()
    {
        var todas = Enumerable.Range(1, 45).Select(i => CrearCotizacion("usuario-a", i)).ToArray();
        var (dynamo, consultas, _) = CrearDynamoSimulado(todas);
        var repo = new DynamoCotizacionRepository(dynamo, Datos.Opciones());

        var p1 = await repo.ListarAsync("usuario-a", archivadas: false, limite: 20, idDesde: null, Ct);
        var p2 = await repo.ListarAsync("usuario-a", archivadas: false, limite: 20, idDesde: p1.UltimoIdEvaluado, Ct);
        var p3 = await repo.ListarAsync("usuario-a", archivadas: false, limite: 20, idDesde: p2.UltimoIdEvaluado, Ct);

        Assert.Equal(20, p1.Elementos.Count);
        Assert.True(p1.HayMas);
        Assert.Equal(p1.Elementos[^1].Id, p1.UltimoIdEvaluado);

        Assert.Equal(20, p2.Elementos.Count);
        Assert.True(p2.HayMas);
        Assert.Equal(p2.Elementos[^1].Id, p2.UltimoIdEvaluado);

        Assert.Equal(5, p3.Elementos.Count);
        Assert.False(p3.HayMas);
        Assert.Null(p3.UltimoIdEvaluado);

        var ids = p1.Elementos.Concat(p2.Elementos).Concat(p3.Elementos).Select(e => e.Id).ToList();
        Assert.Equal(45, ids.Distinct().Count());
        var esperados = Enumerable.Range(1, 45).Reverse().Select(i => $"01JF{i:D22}").ToList();
        Assert.Equal(esperados, ids);

        Assert.Equal(ClavesTabla.PkUsuario("usuario-a"), consultas[1].ExclusiveStartKey["PK"].S);
        Assert.Equal($"COT#{p1.UltimoIdEvaluado}", consultas[1].ExclusiveStartKey["SK"].S);
    }

    [Fact]
    public async Task CA_004_10_UsuarioSinCotizacionesDevuelveVacioSinCursor()
    {
        var (dynamo, _, _) = CrearDynamoSimulado();
        var repo = new DynamoCotizacionRepository(dynamo, Datos.Opciones());

        var pagina = await repo.ListarAsync("usuario-vacio", archivadas: false, limite: 20, idDesde: null, Ct);

        Assert.Empty(pagina.Elementos);
        Assert.False(pagina.HayMas);
        Assert.Null(pagina.UltimoIdEvaluado);
    }

    [Fact]
    public async Task CA_004_11_ItemSinAtributoONullSeListaComoActivoYNoComoArchivado()
    {
        var c1 = CrearCotizacion("usuario-a", 1);
        var c2 = CrearCotizacion("usuario-a", 2);
        var c3 = CrearCotizacion("usuario-a", 3, archivadaEn: new DateTimeOffset(2026, 12, 13, 16, 0, 0, TimeSpan.Zero));
        var (dynamo, _, tabla) = CrearDynamoSimulado(c1, c2, c3);
        tabla[1]["archivadaEn"] = new AttributeValue { NULL = true };

        var repo = new DynamoCotizacionRepository(dynamo, Datos.Opciones());

        var activas = await repo.ListarAsync("usuario-a", archivadas: false, limite: 20, idDesde: null, Ct);
        var archivadas = await repo.ListarAsync("usuario-a", archivadas: true, limite: 20, idDesde: null, Ct);

        Assert.Equal(["01JF0000000000000000000002", "01JF0000000000000000000001"], activas.Elementos.Select(e => e.Id));
        Assert.All(activas.Elementos, e => Assert.False(e.Archivada));

        var unicaArchivada = Assert.Single(archivadas.Elementos);
        Assert.Equal("01JF0000000000000000000003", unicaArchivada.Id);
        Assert.True(unicaArchivada.Archivada);
    }

    [Fact]
    public async Task CA_004_12_TreintaActivasIntercaladasConTreintaArchivadasDevuelveVeinteEnMaximoCincoLecturas()
    {
        var fechaArchivo = new DateTimeOffset(2026, 12, 13, 18, 0, 0, TimeSpan.Zero);
        var cotizaciones = Enumerable.Range(1, 60)
            .Select(i => CrearCotizacion("usuario-a", i, archivadaEn: i % 2 == 0 ? fechaArchivo : null))
            .ToArray();
        var (dynamo, consultas, _) = CrearDynamoSimulado(cotizaciones);
        var repo = new DynamoCotizacionRepository(dynamo, Datos.Opciones());

        var pagina = await repo.ListarAsync("usuario-a", archivadas: false, limite: 20, idDesde: null, Ct);

        Assert.Equal(20, pagina.Elementos.Count);
        Assert.True(pagina.HayMas);
        Assert.All(pagina.Elementos, e => Assert.False(e.Archivada));
        Assert.InRange(consultas.Count, 1, 5);
    }

    [Fact]
    public async Task TopeDeCincoLecturasSinResultadosDevuelveCursorDesdeLastEvaluatedKey()
    {
        var fechaArchivo = new DateTimeOffset(2026, 12, 13, 18, 0, 0, TimeSpan.Zero);
        var cotizaciones = Enumerable.Range(1, 30)
            .Select(i => CrearCotizacion("usuario-a", i, archivadaEn: i == 1 ? null : fechaArchivo))
            .ToArray();
        var (dynamo, consultas, _) = CrearDynamoSimulado(cotizaciones);
        var repo = new DynamoCotizacionRepository(dynamo, Datos.Opciones());

        var pagina = await repo.ListarAsync("usuario-a", archivadas: false, limite: 2, idDesde: null, Ct);

        Assert.Equal(5, consultas.Count);
        Assert.Empty(pagina.Elementos);
        Assert.True(pagina.HayMas);
        Assert.Equal("01JF0000000000000000000016", pagina.UltimoIdEvaluado);
    }

    [Fact]
    public async Task TopeDeCincoLecturasConResultadosParcialesDevuelveUltimoElementoDevuelto()
    {
        var fechaArchivo = new DateTimeOffset(2026, 12, 13, 18, 0, 0, TimeSpan.Zero);
        var cotizaciones = Enumerable.Range(1, 30)
            .Select(i => CrearCotizacion("usuario-a", i, archivadaEn: i == 25 || i == 1 ? null : fechaArchivo))
            .ToArray();
        var (dynamo, consultas, _) = CrearDynamoSimulado(cotizaciones);
        var repo = new DynamoCotizacionRepository(dynamo, Datos.Opciones());

        var pagina = await repo.ListarAsync("usuario-a", archivadas: false, limite: 2, idDesde: null, Ct);

        Assert.Equal(5, consultas.Count);
        var unica = Assert.Single(pagina.Elementos);
        Assert.Equal("01JF0000000000000000000025", unica.Id);
        Assert.True(pagina.HayMas);
        Assert.Equal("01JF0000000000000000000025", pagina.UltimoIdEvaluado);
    }

    [Fact]
    public async Task CantidadExactaIgualAlLimiteNoEmiteCursor()
    {
        var cotizaciones = Enumerable.Range(1, 5).Select(i => CrearCotizacion("usuario-a", i)).ToArray();
        var (dynamo, _, _) = CrearDynamoSimulado(cotizaciones);
        var repo = new DynamoCotizacionRepository(dynamo, Datos.Opciones());

        var pagina = await repo.ListarAsync("usuario-a", archivadas: false, limite: 5, idDesde: null, Ct);

        Assert.Equal(5, pagina.Elementos.Count);
        Assert.False(pagina.HayMas);
        Assert.Null(pagina.UltimoIdEvaluado);
    }

    [Fact]
    public async Task LastEvaluatedKeyVacioONoValidoTerminaPaginacionSinCursor()
    {
        var dynamo = Substitute.For<IAmazonDynamoDB>();
        dynamo.QueryAsync(Arg.Any<QueryRequest>(), Arg.Any<CancellationToken>())
            .Returns(new QueryResponse { Items = [], LastEvaluatedKey = [] });
        var repo = new DynamoCotizacionRepository(dynamo, Datos.Opciones());

        var paginaVacia = await repo.ListarAsync("usuario-a", archivadas: true, limite: 5, idDesde: null, Ct);

        Assert.Empty(paginaVacia.Elementos);
        Assert.False(paginaVacia.HayMas);
        Assert.Null(paginaVacia.UltimoIdEvaluado);
        await dynamo.Received(1).QueryAsync(
            Arg.Is<QueryRequest>(r => r.FilterExpression == "attribute_exists(#arch) AND #arch <> :nulo"),
            Arg.Any<CancellationToken>());

        var dynamoSkInvalida = Substitute.For<IAmazonDynamoDB>();
        dynamoSkInvalida.QueryAsync(Arg.Any<QueryRequest>(), Arg.Any<CancellationToken>())
            .Returns(new QueryResponse
            {
                Items = [],
                LastEvaluatedKey = new() { ["PK"] = new AttributeValue { S = "USR#x" }, ["SK"] = new AttributeValue { S = "OTRO#1" } }
            });
        var repoSkInvalida = new DynamoCotizacionRepository(dynamoSkInvalida, Datos.Opciones());

        var paginaSinPrefijo = await repoSkInvalida.ListarAsync("usuario-a", archivadas: false, limite: 2, idDesde: null, Ct);

        Assert.False(paginaSinPrefijo.HayMas);
        Assert.Null(paginaSinPrefijo.UltimoIdEvaluado);

        var dynamoSinSk = Substitute.For<IAmazonDynamoDB>();
        dynamoSinSk.QueryAsync(Arg.Any<QueryRequest>(), Arg.Any<CancellationToken>())
            .Returns(new QueryResponse
            {
                Items = [],
                LastEvaluatedKey = new() { ["PK"] = new AttributeValue { S = "USR#x" } }
            });
        var repoSinSk = new DynamoCotizacionRepository(dynamoSinSk, Datos.Opciones());

        var paginaSinSk = await repoSinSk.ListarAsync("usuario-a", archivadas: false, limite: 2, idDesde: null, Ct);

        Assert.False(paginaSinSk.HayMas);
        Assert.Null(paginaSinSk.UltimoIdEvaluado);
    }

    [Fact]
    public async Task SiDynamoDevuelveMasElementosQueElObjetivoRecortaAlLimite()
    {
        var items = Enumerable.Range(1, 5).Reverse().Select(i => MapeoCotizacion.AItem(CrearCotizacion("usuario-a", i))).ToList();
        var dynamo = Substitute.For<IAmazonDynamoDB>();
        dynamo.QueryAsync(Arg.Any<QueryRequest>(), Arg.Any<CancellationToken>())
            .Returns(new QueryResponse { Items = items, LastEvaluatedKey = null });
        var repo = new DynamoCotizacionRepository(dynamo, Datos.Opciones());

        var pagina = await repo.ListarAsync("usuario-a", archivadas: false, limite: 2, idDesde: null, Ct);

        Assert.Equal(2, pagina.Elementos.Count);
        Assert.True(pagina.HayMas);
        Assert.Equal("01JF0000000000000000000004", pagina.UltimoIdEvaluado);
    }

    [Fact]
    public async Task GuardarArchivo_ArchivarUsaUpdateCondicionadoYDevuelveTrue()
    {
        UpdateItemRequest? enviada = null;
        var dynamo = Substitute.For<IAmazonDynamoDB>();
        dynamo.UpdateItemAsync(Arg.Do<UpdateItemRequest>(r => enviada = r), Arg.Any<CancellationToken>())
            .Returns(new UpdateItemResponse());

        var repo = new DynamoCotizacionRepository(dynamo, Datos.Opciones());
        var arch = new DateTimeOffset(2026, 12, 13, 18, 0, 0, TimeSpan.Zero);
        var act = new DateTimeOffset(2026, 12, 13, 18, 0, 0, TimeSpan.Zero);

        var ok = await repo.GuardarArchivoAsync("sub-123", "01JF0000000000000000000001", arch, act, Ct);

        Assert.True(ok);
        Assert.Equal("tabla", enviada!.TableName);
        Assert.Equal(ClavesTabla.PkUsuario("sub-123"), enviada.Key["PK"].S);
        Assert.Equal("COT#01JF0000000000000000000001", enviada.Key["SK"].S);
        Assert.Equal("attribute_exists(#pk) AND attribute_not_exists(#comp)", enviada.ConditionExpression);
        Assert.Equal("compartido", enviada.ExpressionAttributeNames["#comp"]);
        Assert.Equal("SET #act = :act, #arch = :arch", enviada.UpdateExpression);
        Assert.Equal(arch.ToString("O", CultureInfo.InvariantCulture), enviada.ExpressionAttributeValues[":arch"].S);
        Assert.Equal(act.ToString("O", CultureInfo.InvariantCulture), enviada.ExpressionAttributeValues[":act"].S);
        Assert.Equal("PK", enviada.ExpressionAttributeNames["#pk"]);
        Assert.Equal("actualizadaEn", enviada.ExpressionAttributeNames["#act"]);
        Assert.Equal("archivadaEn", enviada.ExpressionAttributeNames["#arch"]);
    }

    [Fact]
    public async Task GuardarArchivo_RestaurarQuitaArchivadaEnYCondicionaExistencia()
    {
        UpdateItemRequest? enviada = null;
        var dynamo = Substitute.For<IAmazonDynamoDB>();
        dynamo.UpdateItemAsync(Arg.Do<UpdateItemRequest>(r => enviada = r), Arg.Any<CancellationToken>())
            .Returns(new UpdateItemResponse());

        var repo = new DynamoCotizacionRepository(dynamo, Datos.Opciones());
        var act = new DateTimeOffset(2026, 12, 13, 19, 0, 0, TimeSpan.Zero);

        var ok = await repo.GuardarArchivoAsync("sub-123", "01JF0000000000000000000001", null, act, Ct);

        Assert.True(ok);
        Assert.Equal("SET #act = :act REMOVE #arch", enviada!.UpdateExpression);
        Assert.Equal("attribute_exists(#pk)", enviada.ConditionExpression);
        Assert.False(enviada.ExpressionAttributeNames.ContainsKey("#comp"));
        Assert.False(enviada.ExpressionAttributeValues.ContainsKey(":arch"));
        Assert.Equal(act.ToString("O", CultureInfo.InvariantCulture), enviada.ExpressionAttributeValues[":act"].S);
    }

    [Fact]
    public async Task GuardarArchivo_ConditionalCheckFailedSeTraduceAFalse()
    {
        var dynamo = Substitute.For<IAmazonDynamoDB>();
        dynamo.UpdateItemAsync(Arg.Any<UpdateItemRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new ConditionalCheckFailedException("no existe"));

        var repo = new DynamoCotizacionRepository(dynamo, Datos.Opciones());
        var act = new DateTimeOffset(2026, 12, 13, 19, 0, 0, TimeSpan.Zero);

        var ok = await repo.GuardarArchivoAsync("sub-123", "01JF0000000000000000000001", act, act, Ct);

        Assert.False(ok);
    }
}
