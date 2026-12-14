using CorteLimpio.Application.Abstractions.Puertos;
using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using CorteLimpio.Infrastructure.Persistencia;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace CorteLimpio.Infrastructure.Tests.Persistencia;

public sealed class ProteccionPersistenciaTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 13, 10, 45, 30, TimeSpan.Zero);
    private readonly IAmazonDynamoDB _dynamo = Substitute.For<IAmazonDynamoDB>();
    private readonly RelojFijo _reloj = new(Ahora);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private DynamoAlmacenIdempotencia Idempotencia() => new(_dynamo, Datos.Opciones(), _reloj);

    private DynamoControlCuotas Cuotas() => new(_dynamo, Datos.Opciones(), _reloj);

    [Fact]
    public void Claves_UsanHashDelUsuarioYVentanaHoraria()
    {
        var idem = ClavesTabla.PkIdempotencia("sub-1", "clave");
        var cuota = ClavesTabla.PkCuota("sub-1", Ahora);

        Assert.Equal($"IDEM#{ClavesTabla.HashUsuario("sub-1")}#clave", idem);
        Assert.Equal($"CUOTA#{ClavesTabla.HashUsuario("sub-1")}#2026121310", cuota);
        Assert.DoesNotContain("sub-1", idem, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Reservar_Nueva_GuardaConTtlDe24HorasYCondicion()
    {
        PutItemRequest? enviada = null;
        _dynamo.PutItemAsync(Arg.Do<PutItemRequest>(r => enviada = r), Arg.Any<CancellationToken>())
            .Returns(new PutItemResponse());

        var previo = await Idempotencia().ReservarAsync("sub-1", "clave", "huella", Ct);

        Assert.Null(previo);
        Assert.Equal("cache", enviada!.TableName);
        Assert.Equal(ClavesTabla.PkIdempotencia("sub-1", "clave"), enviada.Item["PK"].S);
        Assert.Equal("huella", enviada.Item["huella"].S);
        Assert.Equal(Ahora.AddHours(24).ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture), enviada.Item["expiraEn"].N);
        Assert.Equal("attribute_not_exists(#pk) OR #expira < :ahora", enviada.ConditionExpression);
        Assert.Equal(Ahora.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture), enviada.ExpressionAttributeValues[":ahora"].N);
        Assert.Equal(ReturnValuesOnConditionCheckFailure.ALL_OLD, enviada.ReturnValuesOnConditionCheckFailure);
        Assert.Equal(new Dictionary<string, string> { ["#pk"] = "PK", ["#expira"] = "expiraEn" }, enviada.ExpressionAttributeNames);
    }

    [Fact]
    public async Task Reservar_Existente_DevuelveRegistroPrevio()
    {
        _dynamo.PutItemAsync(Arg.Any<PutItemRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new ConditionalCheckFailedException("existe")
            {
                Item = new() { ["huella"] = new AttributeValue { S = "h" }, ["cotizacionId"] = new AttributeValue { S = "C1" } }
            });

        var previo = await Idempotencia().ReservarAsync("sub-1", "clave", "h", Ct);

        Assert.Equal("h", previo!.Huella);
        Assert.Equal("C1", previo.CotizacionId);
    }

    [Fact]
    public async Task Reservar_ExistenteSinDatos_DevuelveEnProceso()
    {
        _dynamo.PutItemAsync(Arg.Any<PutItemRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new ConditionalCheckFailedException("existe"));

        var previo = await Idempotencia().ReservarAsync("sub-1", "clave", "h", Ct);

        Assert.Equal(string.Empty, previo!.Huella);
        Assert.Null(previo.CotizacionId);
    }

    [Fact]
    public async Task Reservar_ExistenteSinHuella_DevuelveHuellaVacia()
    {
        _dynamo.PutItemAsync(Arg.Any<PutItemRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new ConditionalCheckFailedException("existe")
            {
                Item = new() { ["huella"] = new AttributeValue { N = "1" } }
            });

        var previo = await Idempotencia().ReservarAsync("sub-1", "clave", "h", Ct);

        Assert.Equal(string.Empty, previo!.Huella);
        Assert.Null(previo.CotizacionId);
    }

    [Fact]
    public async Task Completar_GuardaElIdDeLaCotizacion()
    {
        UpdateItemRequest? enviada = null;
        _dynamo.UpdateItemAsync(Arg.Do<UpdateItemRequest>(r => enviada = r), Arg.Any<CancellationToken>())
            .Returns(new UpdateItemResponse());

        await Idempotencia().CompletarAsync("sub-1", "clave", "C1", Ct);

        Assert.Equal(ClavesTabla.PkIdempotencia("sub-1", "clave"), enviada!.Key["PK"].S);
        Assert.Equal("SET #cot = :cot", enviada.UpdateExpression);
        Assert.Equal("attribute_exists(#pk)", enviada.ConditionExpression);
        Assert.Equal("C1", enviada.ExpressionAttributeValues[":cot"].S);
        Assert.Equal(new Dictionary<string, string> { ["#cot"] = "cotizacionId", ["#pk"] = "PK" }, enviada.ExpressionAttributeNames);
    }

    [Fact]
    public async Task Liberar_BorraSoloSiNoSeCompleto()
    {
        DeleteItemRequest? enviada = null;
        _dynamo.DeleteItemAsync(Arg.Do<DeleteItemRequest>(r => enviada = r), Arg.Any<CancellationToken>())
            .Returns(new DeleteItemResponse());

        await Idempotencia().LiberarAsync("sub-1", "clave", Ct);

        Assert.Equal(ClavesTabla.PkIdempotencia("sub-1", "clave"), enviada!.Key["PK"].S);
        Assert.Equal("attribute_not_exists(#cot)", enviada.ConditionExpression);
        Assert.Equal(new Dictionary<string, string> { ["#cot"] = "cotizacionId" }, enviada.ExpressionAttributeNames);
    }

    [Fact]
    public async Task Liberar_YaCompletado_NoFalla()
    {
        _dynamo.DeleteItemAsync(Arg.Any<DeleteItemRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new ConditionalCheckFailedException("completado"));

        var error = await Record.ExceptionAsync(() => Idempotencia().LiberarAsync("sub-1", "clave", Ct));

        Assert.Null(error);
        await _dynamo.Received(1).DeleteItemAsync(
            Arg.Is<DeleteItemRequest>(r => r.Key["PK"].S == ClavesTabla.PkIdempotencia("sub-1", "clave")
                && r.ConditionExpression == "attribute_not_exists(#cot)"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Cuota_Disponible_IncrementaConLimiteYTtl()
    {
        UpdateItemRequest? enviada = null;
        _dynamo.UpdateItemAsync(Arg.Do<UpdateItemRequest>(r => enviada = r), Arg.Any<CancellationToken>())
            .Returns(new UpdateItemResponse());

        var resultado = await ((IControlCuotas)Cuotas()).ConsumirAsync("sub-1", Ct);

        Assert.True(resultado.Permitido);
        Assert.Equal(TimeSpan.Zero, resultado.ReintentarEn);
        Assert.Equal("cache", enviada!.TableName);
        Assert.Equal(ClavesTabla.PkCuota("sub-1", Ahora), enviada.Key["PK"].S);
        Assert.Equal("ADD #conteo :unidades SET #expira = if_not_exists(#expira, :expira)", enviada.UpdateExpression);
        Assert.Equal("attribute_not_exists(#conteo) OR #conteo <= :maximo", enviada.ConditionExpression);
        Assert.Equal("1", enviada.ExpressionAttributeValues[":unidades"].N);
        Assert.Equal(new Dictionary<string, string> { ["#conteo"] = "conteo", ["#expira"] = "expiraEn" }, enviada.ExpressionAttributeNames);
        Assert.Equal("2", enviada.ExpressionAttributeValues[":maximo"].N);
        var finMasUnaHora = new DateTimeOffset(2026, 12, 13, 12, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();
        Assert.Equal(finMasUnaHora.ToString(System.Globalization.CultureInfo.InvariantCulture), enviada.ExpressionAttributeValues[":expira"].N);
    }

    [Fact]
    public async Task Cuota_Agotada_DevuelveTiempoHastaLaSiguienteVentana()
    {
        _dynamo.UpdateItemAsync(Arg.Any<UpdateItemRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new ConditionalCheckFailedException("agotada"));

        var resultado = await ((IControlCuotas)Cuotas()).ConsumirAsync("sub-1", Ct);

        Assert.False(resultado.Permitido);
        Assert.Equal(TimeSpan.FromSeconds((14 * 60) + 30), resultado.ReintentarEn);
    }

    [Fact]
    public async Task Cuota_PonderadaPorImagenes_ReservaLasUnidadesBajoElLimite()
    {
        UpdateItemRequest? enviada = null;
        _dynamo.UpdateItemAsync(Arg.Do<UpdateItemRequest>(r => enviada = r), Arg.Any<CancellationToken>())
            .Returns(new UpdateItemResponse());

        var resultado = await Cuotas().ConsumirAsync("sub-1", 3, AmbitoCuota.Copiloto, Ct);

        Assert.True(resultado.Permitido);
        Assert.Equal("3", enviada!.ExpressionAttributeValues[":unidades"].N);
        Assert.Equal("0", enviada.ExpressionAttributeValues[":maximo"].N);
    }

    [Fact]
    public async Task Cuota_DeCargas_UsaSuPropiaLlaveYTopeDe30()
    {
        UpdateItemRequest? enviada = null;
        _dynamo.UpdateItemAsync(Arg.Do<UpdateItemRequest>(r => enviada = r), Arg.Any<CancellationToken>())
            .Returns(new UpdateItemResponse());

        var resultado = await Cuotas().ConsumirAsync("sub-1", 2, AmbitoCuota.Cargas, Ct);

        Assert.True(resultado.Permitido);
        Assert.Equal(ClavesTabla.PkCuotaCargas("sub-1", Ahora), enviada!.Key["PK"].S);
        Assert.StartsWith("CUOTACARGA#", enviada.Key["PK"].S, StringComparison.Ordinal);
        Assert.Equal("28", enviada.ExpressionAttributeValues[":maximo"].N);
    }

    [Fact]
    public async Task Cuota_MasUnidadesQueElLimite_SeNiegaSinEscribir()
    {
        var resultado = await Cuotas().ConsumirAsync("sub-1", 4, AmbitoCuota.Copiloto, Ct);

        Assert.False(resultado.Permitido);
        Assert.Equal(TimeSpan.FromSeconds((14 * 60) + 30), resultado.ReintentarEn);
        await _dynamo.DidNotReceive().UpdateItemAsync(Arg.Any<UpdateItemRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Cuota_ConCeroUnidades_LanzaExcepcion()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Cuotas().ConsumirAsync("sub-1", 0, AmbitoCuota.Copiloto, Ct));
    }
}

internal sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => ahora;
}
