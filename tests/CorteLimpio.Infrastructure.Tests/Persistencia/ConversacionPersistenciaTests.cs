using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using CorteLimpio.Domain.Conversacion;
using CorteLimpio.Domain.Cotizaciones;
using CorteLimpio.Infrastructure.Persistencia;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace CorteLimpio.Infrastructure.Tests.Persistencia;

/// <summary>Forma de las solicitudes del repositorio de conversación (spec 008).</summary>
public sealed class ConversacionPersistenciaTests
{
    private static readonly DateTimeOffset Fecha = new(2026, 12, 14, 10, 0, 0, TimeSpan.FromHours(-6));

    private readonly IAmazonDynamoDB _dynamo = Substitute.For<IAmazonDynamoDB>();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private DynamoConversacionRepository Repositorio() => new(_dynamo, Datos.Opciones());

    internal static Turno Turno(int numero = 2) =>
        new(numero, "agrega un cancel", 2, "Listo.", new ResumenCambios(["P3"], ["P1"], ["P2"]), Fecha) { TokensEntrada = 1200, TokensSalida = 90 };

    private TransactWriteItemsRequest? _transaccion;

    private void Capturar() =>
        _dynamo.TransactWriteItemsAsync(Arg.Do<TransactWriteItemsRequest>(r => _transaccion = r), Arg.Any<CancellationToken>())
            .Returns(new TransactWriteItemsResponse());

    [Fact]
    public void MapeoTurno_IdaYVueltaSinTokensEnElDominio()
    {
        var cotizacion = Datos.Cotizacion();
        var item = MapeoTurno.AItem(cotizacion, Turno(7));

        Assert.Equal(ClavesTabla.PkUsuario("sub-123"), item["PK"].S);
        Assert.Equal("CONV#01JF0000000000000000000001#007", item["SK"].S);
        Assert.Equal("turno", item["tipo"].S);
        Assert.Equal("7", item["turno"].N);
        Assert.Equal("2", item["imagenes"].N);
        Assert.Equal("1200", item["tokensEntrada"].N);
        Assert.Equal("90", item["tokensSalida"].N);
        Assert.Equal("2026-12-14T10:00:00.0000000-06:00", item["creadoEn"].S);
        Assert.Equal(["P3"], item["agregadas"].L.Select(v => v.S));

        var turno = MapeoTurno.ATurno(item);
        Assert.Equal(7, turno.Numero);
        Assert.Equal("agrega un cancel", turno.Texto);
        Assert.Equal(2, turno.Imagenes);
        Assert.Equal("Listo.", turno.Respuesta);
        Assert.Equal(["P3"], turno.Cambios.Agregadas);
        Assert.Equal(["P1"], turno.Cambios.Actualizadas);
        Assert.Equal(["P2"], turno.Cambios.Eliminadas);
        Assert.Equal(Fecha, turno.CreadoEn);
        Assert.Equal(Fecha.Offset, turno.CreadoEn.Offset);

        var sinTokens = MapeoTurno.AItem(cotizacion, new Turno(1, "", 0, "", ResumenCambios.Vacio, Fecha));
        Assert.Equal("0", sinTokens["tokensEntrada"].N);
        Assert.Equal("0", sinTokens["tokensSalida"].N);
        sinTokens.Remove("agregadas");
        sinTokens["actualizadas"] = new AttributeValue { S = "no-lista" };
        Assert.Empty(MapeoTurno.ATurno(sinTokens).Cambios.Agregadas);
        Assert.Empty(MapeoTurno.ATurno(sinTokens).Cambios.Actualizadas);
    }

    [Theory]
    [InlineData("SET", "SET #t = :t")]
    [InlineData("SET #a = :a", "SET #a = :a, #t = :t")]
    [InlineData("SET #a = :a REMOVE #c", "SET #a = :a, #t = :t REMOVE #c")]
    [InlineData("SET #a = :a REMOVE #c REMOVE #d", "SET #a = :a, #t = :t REMOVE #c REMOVE #d")]
    public void AgregarAsignacion_VaAntesDelRemove(string expresion, string esperada) =>
        Assert.Equal(esperada, DynamoConversacionRepository.AgregarAsignacion(expresion, "#t = :t"));

    [Fact]
    public async Task ListarAsync_PaginaConLecturaConsistenteYOrdena()
    {
        var cotizacion = Datos.Cotizacion();
        var siguiente = new Dictionary<string, AttributeValue> { ["PK"] = new() { S = "x" } };
        var solicitudes = new List<QueryRequest>();
        _dynamo.QueryAsync(Arg.Do<QueryRequest>(solicitudes.Add), Arg.Any<CancellationToken>()).Returns(
            new QueryResponse { Items = [MapeoTurno.AItem(cotizacion, Turno(3))], LastEvaluatedKey = siguiente },
            new QueryResponse { Items = [MapeoTurno.AItem(cotizacion, Turno(1)), MapeoTurno.AItem(cotizacion, Turno(2))], LastEvaluatedKey = [] },
            new QueryResponse { Items = null });

        var turnos = await Repositorio().ListarAsync("sub-123", cotizacion.Id, Ct);

        Assert.Equal([1, 2, 3], turnos.Select(t => t.Numero));
        Assert.Equal(2, solicitudes.Count);
        Assert.All(solicitudes, s =>
        {
            Assert.Equal("tabla", s.TableName);
            Assert.True(s.ConsistentRead);
            Assert.Equal("#pk = :pk AND begins_with(#sk, :prefijo)", s.KeyConditionExpression);
            Assert.Equal("PK", s.ExpressionAttributeNames["#pk"]);
            Assert.Equal("SK", s.ExpressionAttributeNames["#sk"]);
            Assert.Equal(ClavesTabla.PkUsuario("sub-123"), s.ExpressionAttributeValues[":pk"].S);
            Assert.Equal("CONV#01JF0000000000000000000001#", s.ExpressionAttributeValues[":prefijo"].S);
        });
        Assert.Null(solicitudes[0].ExclusiveStartKey);
        Assert.Same(siguiente, solicitudes[1].ExclusiveStartKey);

        _dynamo.QueryAsync(Arg.Any<QueryRequest>(), Arg.Any<CancellationToken>()).Returns(new QueryResponse { Items = null });
        Assert.Empty(await Repositorio().ListarAsync("sub-123", cotizacion.Id, Ct));
    }

    [Fact]
    public async Task CrearAsync_TransaccionConCotizacionYTurnoNuevos()
    {
        Capturar();
        var cotizacion = Datos.Cotizacion();

        await Repositorio().CrearAsync(cotizacion, Turno(1), Ct);

        var puts = _transaccion!.TransactItems.Select(t => t.Put).ToList();
        Assert.Equal(2, puts.Count);
        Assert.All(puts, p =>
        {
            Assert.Equal("tabla", p.TableName);
            Assert.Equal("attribute_not_exists(#pk)", p.ConditionExpression);
            Assert.Equal("PK", p.ExpressionAttributeNames["#pk"]);
        });
        Assert.Equal(ClavesTabla.SkCotizacion(cotizacion.Id), puts[0].Item["SK"].S);
        Assert.Equal("1", puts[0].Item["turnos"].N);
        Assert.Equal("CONV#01JF0000000000000000000001#001", puts[1].Item["SK"].S);
        await Assert.ThrowsAsync<ArgumentNullException>(() => Repositorio().CrearAsync(null!, Turno(1), Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => Repositorio().CrearAsync(cotizacion, null!, Ct));
    }

    [Fact]
    public async Task NFR_008_07_GuardarTurnoSinCambios_SoloMueveElContadorConCondicion()
    {
        Capturar();
        var cotizacion = Datos.Cotizacion();

        Assert.True(await Repositorio().GuardarTurnoAsync(cotizacion, Turno(3), 2, false, Ct));

        var update = _transaccion!.TransactItems[0].Update;
        Assert.Equal("tabla", update.TableName);
        Assert.Equal("SET #turnos = :turnos", update.UpdateExpression);
        Assert.Equal("attribute_exists(#pk) AND #turnos = :leidos", update.ConditionExpression);
        Assert.Equal("turnos", update.ExpressionAttributeNames["#turnos"]);
        Assert.Equal("PK", update.ExpressionAttributeNames["#pk"]);
        Assert.Equal("3", update.ExpressionAttributeValues[":turnos"].N);
        Assert.Equal("2", update.ExpressionAttributeValues[":leidos"].N);
        Assert.Equal(ClavesTabla.PkUsuario("sub-123"), update.Key["PK"].S);
        Assert.Equal(ClavesTabla.SkCotizacion(cotizacion.Id), update.Key["SK"].S);
        Assert.Equal(2, update.ExpressionAttributeNames.Count);
        Assert.Equal(2, update.ExpressionAttributeValues.Count);
        var put = _transaccion.TransactItems[1].Put;
        Assert.Equal("CONV#01JF0000000000000000000001#003", put.Item["SK"].S);
        Assert.Equal("attribute_not_exists(#pk)", put.ConditionExpression);
    }

    [Fact]
    public async Task NFR_008_07_GuardarTurnoConCambios_ActualizaPartidasYAgregaElContador()
    {
        Capturar();
        var cotizacion = Datos.Cotizacion(actualizada: Fecha);
        var completa = DynamoCotizacionRepository.Actualizacion(cotizacion);

        Assert.True(await Repositorio().GuardarTurnoAsync(cotizacion, Turno(2), 0, true, Ct));

        var update = _transaccion!.TransactItems[0].Update;
        Assert.Equal(DynamoConversacionRepository.AgregarAsignacion(completa.Expresion, "#turnos = :turnos"), update.UpdateExpression);
        Assert.Contains("#turnos = :turnos", update.UpdateExpression, StringComparison.Ordinal);
        Assert.Equal("attribute_exists(#pk) AND attribute_not_exists(#turnos)", update.ConditionExpression);
        Assert.False(update.ExpressionAttributeValues.ContainsKey(":leidos"));
        Assert.Equal("2", update.ExpressionAttributeValues[":turnos"].N);
        Assert.True(update.ExpressionAttributeValues.Count > 2);
    }

    [Fact]
    public async Task CA_008_12_TransaccionCancelada_DevuelveFalse()
    {
        _dynamo.TransactWriteItemsAsync(Arg.Any<TransactWriteItemsRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new TransactionCanceledException("cancelada"));
        var cotizacion = Datos.Cotizacion();

        Assert.False(await Repositorio().GuardarTurnoAsync(cotizacion, Turno(2), 1, false, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => Repositorio().GuardarTurnoAsync(null!, Turno(2), 1, false, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => Repositorio().GuardarTurnoAsync(cotizacion, null!, 1, false, Ct));
    }

    [Fact]
    public void MapeoCotizacion_LeeTurnosYNoLosEscribe()
    {
        var item = MapeoCotizacion.AItem(Datos.Cotizacion());

        Assert.False(item.ContainsKey("turnos"));
        Assert.Equal(0, MapeoCotizacion.ACotizacion(item, "sub-123").Turnos);
        item["turnos"] = new AttributeValue { N = "12" };
        Assert.Equal(12, MapeoCotizacion.ACotizacion(item, "sub-123").Turnos);
    }
}

/// <summary>Pruebas reales contra DynamoDB Local (obligatorias en CI) de la conversación (CA-008-12).</summary>
public sealed class ConversacionDynamoLocalTests(DynamoDbLocal dynamoLocal) : IClassFixture<DynamoDbLocal>
{
    private const string MotivoOmision = "Define DYNAMODB_LOCAL_URL para correr contra DynamoDB Local (en CI es obligatorio).";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private IOptions<Infrastructure.Configuracion.OpcionesCorteLimpio> Opciones()
    {
        Assert.SkipUnless(dynamoLocal.Disponible, MotivoOmision);
        var opciones = Datos.Opciones().Value;
        opciones.TableName = dynamoLocal.Tabla;
        return Options.Create(opciones);
    }

    private DynamoConversacionRepository Conversaciones() => new(dynamoLocal.Cliente!, Opciones());

    private DynamoCotizacionRepository Cotizaciones() => new(dynamoLocal.Cliente!, Opciones());

    private static Cotizacion Propia(string usuario, string? id = null)
    {
        var c = Datos.Cotizacion();
        return Cotizacion.Rehidratar(id ?? c.Id, usuario, c.Estado, c.Cliente, c.Descripcion, c.Partidas, c.Totales, c.CreadaEn, null);
    }

    [Fact]
    public async Task CA_008_12_DosTurnosConcurrentes_SoloUnoGana()
    {
        var usuario = $"sub-{Guid.NewGuid():N}";
        var cotizacion = Propia(usuario);
        await Conversaciones().CrearAsync(cotizacion, ConversacionPersistenciaTests.Turno(1), Ct);

        var a = (await Cotizaciones().ObtenerAsync(usuario, cotizacion.Id, Ct))!;
        var b = (await Cotizaciones().ObtenerAsync(usuario, cotizacion.Id, Ct))!;
        Assert.Equal(1, a.Turnos);
        a.RegistrarTurno(2);
        b.RegistrarTurno(2);

        var resultados = await Task.WhenAll(
            Conversaciones().GuardarTurnoAsync(a, ConversacionPersistenciaTests.Turno(2), 1, false, Ct),
            Conversaciones().GuardarTurnoAsync(b, ConversacionPersistenciaTests.Turno(2), 1, false, Ct));

        Assert.Single(resultados, r => r);
        var turnos = await Conversaciones().ListarAsync(usuario, cotizacion.Id, Ct);
        Assert.Equal([1, 2], turnos.Select(t => t.Numero));
        Assert.Equal(2, (await Cotizaciones().ObtenerAsync(usuario, cotizacion.Id, Ct))!.Turnos);
    }

    [Fact]
    public async Task CotizacionAnterior_SinContador_AceptaElPrimerTurnoUnaVez()
    {
        var usuario = $"sub-{Guid.NewGuid():N}";
        var cotizacion = Propia(usuario);
        await Cotizaciones().AgregarAsync(cotizacion, Ct);
        var leida = (await Cotizaciones().ObtenerAsync(usuario, cotizacion.Id, Ct))!;
        Assert.Equal(0, leida.Turnos);
        leida.RegistrarTurno(2);

        Assert.True(await Conversaciones().GuardarTurnoAsync(leida, ConversacionPersistenciaTests.Turno(2), 0, false, Ct));
        Assert.False(await Conversaciones().GuardarTurnoAsync(leida, ConversacionPersistenciaTests.Turno(3), 0, false, Ct));
        Assert.Equal(2, (await Cotizaciones().ObtenerAsync(usuario, cotizacion.Id, Ct))!.Turnos);
    }

    [Fact]
    public async Task TurnoConCambios_GuardaPartidasYNoApareceEnElListado()
    {
        var usuario = $"sub-{Guid.NewGuid():N}";
        var cotizacion = Propia(usuario);
        await Conversaciones().CrearAsync(cotizacion, ConversacionPersistenciaTests.Turno(1), Ct);
        var leida = (await Cotizaciones().ObtenerAsync(usuario, cotizacion.Id, Ct))!;
        var partidas = leida.Partidas.Take(1).ToList();
        Assert.True(leida.ReemplazarPartidas(partidas, CalculadoraCotizacion.CalcularTotales(partidas, 0.16m), DateTimeOffset.UtcNow).EsExitoso);
        leida.RegistrarTurno(2);

        Assert.True(await Conversaciones().GuardarTurnoAsync(leida, ConversacionPersistenciaTests.Turno(2), 1, true, Ct));

        var guardada = (await Cotizaciones().ObtenerAsync(usuario, cotizacion.Id, Ct))!;
        Assert.Single(guardada.Partidas);
        Assert.Equal(2, guardada.Turnos);
        var pagina = await Cotizaciones().ListarAsync(usuario, false, 50, null, Ct);
        Assert.Equal([cotizacion.Id], pagina.Elementos.Select(c => c.Id));
        Assert.False(await Conversaciones().GuardarTurnoAsync(Propia(usuario, "01JF0000000000000000000077"), ConversacionPersistenciaTests.Turno(2), 1, false, Ct));
    }
}
