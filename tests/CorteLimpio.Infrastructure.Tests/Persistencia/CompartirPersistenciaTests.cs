using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using CorteLimpio.Domain.Compartir;
using CorteLimpio.Infrastructure.Comun;
using CorteLimpio.Infrastructure.Configuracion;
using CorteLimpio.Infrastructure.Persistencia;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace CorteLimpio.Infrastructure.Tests.Persistencia;

/// <summary>Forma exacta de las solicitudes y del mapeo de la spec 007; el comportamiento real se prueba contra DynamoDB Local.</summary>
public sealed class CompartirPersistenciaTests
{
    private const string Usuario = "sub-123";
    private const string CotizacionId = "01JF000000000000007Q2M9XKD";
    private static readonly DateTimeOffset Fecha = new(2026, 12, 13, 18, 30, 15, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    internal static EnlaceCompartido Enlace(string? token = null, DateTimeOffset? instantaneaEn = null)
    {
        var valor = token ?? new string('A', 43);
        return new EnlaceCompartido(valor, TokenCompartido.Hash(valor), Fecha, instantaneaEn ?? Fecha, Fecha.AddDays(15));
    }

    internal static InstantaneaPublica Instantanea(string cliente = "Constructora Norte") => new(
        "CL-7Q2M9XKD",
        Fecha,
        new DateOnly(2026, 12, 28),
        new TallerPublico("Aluminios Sánchez", "5512345678", null, "Puebla"),
        cliente,
        null,
        [new PartidaPublica(1, "Ventana corrediza", 3, 1500, 1200, "1.50 m × 1.20 m", "Linea 2", "Natural", "Vidrio claro", 5.4m, 10.8m, 333.33m, 1000m)],
        new TotalesPublicos(1000m, 0.16m, 160m, 1160m, "MXN"));

    private static (IAmazonDynamoDB Dynamo, Func<TransactWriteItemsRequest> Solicitud) Dynamo()
    {
        var dynamo = Substitute.For<IAmazonDynamoDB>();
        TransactWriteItemsRequest? capturada = null;
        dynamo.TransactWriteItemsAsync(Arg.Do<TransactWriteItemsRequest>(r => capturada = r), Arg.Any<CancellationToken>())
            .Returns(new TransactWriteItemsResponse());
        return (dynamo, () => capturada!);
    }

    private static DynamoCompartidoRepository Repositorio(IAmazonDynamoDB dynamo) => new(dynamo, Datos.Opciones());

    // ---------- Mapeo del perfil ----------

    [Fact]
    public void Perfil_IdaYVueltaConOpcionales()
    {
        var perfil = PerfilTaller.Crear("Aluminios Sánchez", "5512345678", "hola@taller.mx", "Puebla", 30, "Contado", "Va {enlace}", Fecha).Valor;

        var item = MapeoCompartir.AItem(perfil);

        Assert.Equal("perfil", item["tipo"].S);
        Assert.Equal("30", item["vigenciaDias"].N);
        Assert.Equal("2026-12-13T18:30:15.0000000+00:00", item["actualizadoEn"].S);
        Assert.Equal("5512345678", item["telefono"].S);
        Assert.Equal("hola@taller.mx", item["correo"].S);
        Assert.Equal("Puebla", item["ciudad"].S);
        Assert.Equal("Contado", item["condiciones"].S);
        var leido = MapeoCompartir.APerfil(item)!;
        Assert.Equal(perfil.NombreTaller, leido.NombreTaller);
        Assert.Equal(perfil.Telefono, leido.Telefono);
        Assert.Equal(perfil.Correo, leido.Correo);
        Assert.Equal(perfil.Ciudad, leido.Ciudad);
        Assert.Equal(30, leido.VigenciaDias);
        Assert.Equal("Contado", leido.Condiciones);
        Assert.Equal("Va {enlace}", leido.PlantillaMensaje);
        Assert.Equal(Fecha, leido.ActualizadoEn);
    }

    [Fact]
    public void Perfil_SinOpcionalesNoEscribeAtributosVacios()
    {
        var item = MapeoCompartir.AItem(PerfilTaller.Crear("Taller", null, null, null, null, null, null, Fecha).Valor);

        Assert.Equal(["actualizadoEn", "nombreTaller", "plantillaMensaje", "tipo", "vigenciaDias"], item.Keys.Order(StringComparer.Ordinal));
        Assert.Null(MapeoCompartir.APerfil(item)!.Telefono);
    }

    [Theory]
    [InlineData("vigenciaDias", null)]
    [InlineData("vigenciaDias", "-1")]
    [InlineData("vigenciaDias", "1.5")]
    [InlineData("actualizadoEn", null)]
    [InlineData("actualizadoEn", "ayer")]
    [InlineData("nombreTaller", null)]
    [InlineData("vigenciaDias", "91")]
    public void Perfil_DatosInvalidosSeLeenComoAusentes(string atributo, string? valor)
    {
        var item = MapeoCompartir.AItem(PerfilTaller.Crear("Taller", null, null, null, null, null, null, Fecha).Valor);
        if (valor is null)
        {
            item.Remove(atributo);
        }
        else if (atributo == "vigenciaDias")
        {
            item[atributo] = new AttributeValue { N = valor };
        }
        else
        {
            item[atributo] = new AttributeValue { S = valor };
        }

        Assert.Null(MapeoCompartir.APerfil(item));
    }

    [Fact]
    public void Perfil_AtributoNuloSeIgnora()
    {
        var item = MapeoCompartir.AItem(PerfilTaller.Crear("Taller", null, null, null, null, null, null, Fecha).Valor);
        item["telefono"] = new AttributeValue { NULL = true };

        Assert.Null(MapeoCompartir.APerfil(item)!.Telefono);
    }

    // ---------- Mapeo del enlace ----------

    [Fact]
    public void Enlace_IdaYVuelta()
    {
        var enlace = Enlace();
        var item = new Dictionary<string, AttributeValue> { [MapeoCompartir.Compartido] = MapeoCompartir.AMapa(enlace) };

        Assert.Equal(enlace, MapeoCompartir.AEnlace(item));
        Assert.Equal(
            ["creadoEn", "expiraEn", "instantaneaEn", "token", "tokenHash"],
            item[MapeoCompartir.Compartido].M.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("2026-12-28T18:30:15.0000000+00:00", item[MapeoCompartir.Compartido].M["expiraEn"].S);
    }

    [Theory]
    [InlineData("token", "corto")]
    [InlineData("tokenHash", "0000")]
    [InlineData("creadoEn", "x")]
    [InlineData("instantaneaEn", "x")]
    [InlineData("expiraEn", "x")]
    [InlineData("token", null)]
    public void Enlace_AlteradoSeLeeComoAusente(string atributo, string? valor)
    {
        var mapa = MapeoCompartir.AMapa(Enlace());
        if (valor is null)
        {
            mapa.M.Remove(atributo);
        }
        else
        {
            mapa.M[atributo] = new AttributeValue { S = valor };
        }

        Assert.Null(MapeoCompartir.AEnlace(new Dictionary<string, AttributeValue> { [MapeoCompartir.Compartido] = mapa }));
    }

    [Fact]
    public void Enlace_AusenteOVacio()
    {
        Assert.Null(MapeoCompartir.AEnlace([]));
        Assert.Null(MapeoCompartir.AEnlace(new Dictionary<string, AttributeValue> { [MapeoCompartir.Compartido] = new() { M = [] } }));
        Assert.Null(MapeoCompartir.AEnlace(new Dictionary<string, AttributeValue> { [MapeoCompartir.Compartido] = new() { S = "x" } }));
    }

    // ---------- Mapeo del ítem público ----------

    [Fact]
    public void Publico_NoGuardaElTokenEnClaroNiDatosDelDueno()
    {
        var enlace = Enlace();

        var item = MapeoCompartir.AItemPublico(Usuario, CotizacionId, enlace, Instantanea());

        Assert.Equal("COMP#" + enlace.TokenHash, item["PK"].S);
        Assert.Equal("COMP", item["SK"].S);
        Assert.Equal("enlace", item["tipo"].S);
        Assert.Equal(ClavesTabla.PkUsuario(Usuario), item["propietarioPk"].S);
        Assert.Equal(CotizacionId, item["cotizacionId"].S);
        Assert.Equal(Fecha.AddDays(15).ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture), item["expiraEn"].N);
        Assert.Equal("0", item["vistas"].N);
        Assert.Equal("2026-12-13T18:30:15.0000000+00:00", item["creadoEn"].S);
        Assert.Equal("2026-12-13T18:30:15.0000000+00:00", item["instantaneaEn"].S);
        var serializado = string.Join('|', item.Values.Select(v => v.S ?? v.N ?? string.Empty));
        Assert.DoesNotContain(enlace.Token, serializado, StringComparison.Ordinal);
        Assert.DoesNotContain(Usuario, serializado, StringComparison.Ordinal);
    }

    [Fact]
    public void Publico_IdaYVueltaConDecimalesYNulos()
    {
        var enlace = Enlace();
        var item = MapeoCompartir.AItemPublico(Usuario, CotizacionId, enlace, Instantanea());
        item["vistas"] = new AttributeValue { N = "4" };
        item["ultimaVistaEn"] = new AttributeValue { S = MapeoCompartir.Fecha(Fecha.AddHours(1)) };

        var publico = MapeoCompartir.APublico(item, enlace.TokenHash)!;

        Assert.Equal(enlace.TokenHash, publico.TokenHash);
        Assert.Equal(CotizacionId, publico.CotizacionId);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(Fecha.AddDays(15).ToUnixTimeSeconds()), publico.ExpiraEn);
        Assert.Equal(4, publico.Vistas);
        Assert.Equal(Fecha.AddHours(1), publico.UltimaVistaEn);
        var esperada = Instantanea();
        Assert.Equal(esperada with { Partidas = [], Taller = esperada.Taller }, publico.Instantanea with { Partidas = [] });
        Assert.Equal(esperada.Partidas.Single(), publico.Instantanea.Partidas.Single());
        Assert.Equal(333.33m, publico.Instantanea.Partidas[0].PrecioUnitario);
        Assert.Null(publico.Instantanea.Taller.Correo);
    }

    [Fact]
    public void Publico_SinVistasCuentaCero()
    {
        var enlace = Enlace();
        var item = MapeoCompartir.AItemPublico(Usuario, CotizacionId, enlace, Instantanea());
        item.Remove("vistas");

        Assert.Equal(0, MapeoCompartir.APublico(item, enlace.TokenHash)!.Vistas);
    }

    [Theory]
    [InlineData("instantanea")]
    [InlineData("expiraEn")]
    [InlineData("cotizacionId")]
    [InlineData("revocadoEn")]
    [InlineData("vistas")]
    [InlineData("json")]
    [InlineData("vacia")]
    [InlineData("nula")]
    public void Publico_AlteradoORevocadoSeLeeComoAusente(string caso)
    {
        var enlace = Enlace();
        var item = MapeoCompartir.AItemPublico(Usuario, CotizacionId, enlace, Instantanea());
        switch (caso)
        {
            case "revocadoEn":
                item["revocadoEn"] = new AttributeValue { S = "2026-12-13" };
                break;
            case "vistas":
                item["vistas"] = new AttributeValue { N = "-1" };
                break;
            case "json":
                item["instantanea"].M["partidas"] = new AttributeValue { S = "no es lista" };
                break;
            case "vacia":
                item["instantanea"] = new AttributeValue { M = [] };
                break;
            case "nula":
                item["instantanea"].M.Remove("cliente");
                break;
            default:
                item.Remove(caso);
                break;
        }

        Assert.Null(MapeoCompartir.APublico(item, enlace.TokenHash));
    }

    // ---------- Repositorio del perfil ----------

    [Fact]
    public async Task RepositorioPerfil_LeeConsistenteYEscribeEnLaParticionDelUsuario()
    {
        var dynamo = Substitute.For<IAmazonDynamoDB>();
        var perfil = PerfilTaller.Crear("Taller", null, null, null, null, null, null, Fecha).Valor;
        dynamo.GetItemAsync(Arg.Any<GetItemRequest>(), Arg.Any<CancellationToken>())
            .Returns(new GetItemResponse { Item = MapeoCompartir.AItem(perfil) }, new GetItemResponse { Item = [] }, new GetItemResponse { Item = null });
        var repositorio = new DynamoPerfilTallerRepository(dynamo, Datos.Opciones());

        Assert.Equal("Taller", (await repositorio.ObtenerAsync(Usuario, Ct))!.NombreTaller);
        Assert.Null(await repositorio.ObtenerAsync(Usuario, Ct));
        Assert.Null(await repositorio.ObtenerAsync(Usuario, Ct));
        await repositorio.GuardarAsync(Usuario, perfil, Ct);

        await dynamo.Received(3).GetItemAsync(
            Arg.Is<GetItemRequest>(r => r.TableName == "tabla"
                && r.Key["PK"].S == ClavesTabla.PkUsuario(Usuario)
                && r.Key["SK"].S == "PERFIL"
                && r.ConsistentRead == true),
            Arg.Any<CancellationToken>());
        await dynamo.Received(1).PutItemAsync(
            Arg.Is<PutItemRequest>(r => r.TableName == "tabla"
                && r.Item["PK"].S == ClavesTabla.PkUsuario(Usuario)
                && r.Item["SK"].S == "PERFIL"
                && r.Item["nombreTaller"].S == "Taller"
                && r.ConditionExpression == null),
            Arg.Any<CancellationToken>());
        await Assert.ThrowsAsync<ArgumentNullException>(() => repositorio.GuardarAsync(Usuario, null!, Ct));
    }

    // ---------- Repositorio del enlace ----------

    [Fact]
    public async Task Crear_EscribeElBloqueYElItemPublicoEnUnaTransaccion()
    {
        var (dynamo, solicitud) = Dynamo();
        var enlace = Enlace();

        Assert.True(await Repositorio(dynamo).CrearAsync(Usuario, CotizacionId, Fecha, enlace, Instantanea(), Ct));

        var items = solicitud().TransactItems;
        Assert.Equal(2, items.Count);
        var cotizacion = items[0].Update;
        Assert.Equal("tabla", cotizacion.TableName);
        Assert.Equal(ClavesTabla.PkUsuario(Usuario), cotizacion.Key["PK"].S);
        Assert.Equal("COT#" + CotizacionId, cotizacion.Key["SK"].S);
        Assert.Equal("SET #comp = :c", cotizacion.UpdateExpression);
        Assert.Equal("attribute_exists(#pk) AND attribute_not_exists(#comp) AND #act = :leida", cotizacion.ConditionExpression);
        Assert.Equal(
            new Dictionary<string, string> { ["#pk"] = "PK", ["#comp"] = "compartido", ["#act"] = "actualizadaEn" },
            cotizacion.ExpressionAttributeNames);
        Assert.Equal(MapeoCompartir.Fecha(Fecha), cotizacion.ExpressionAttributeValues[":leida"].S);
        Assert.Equal(enlace.Token, cotizacion.ExpressionAttributeValues[":c"].M["token"].S);

        var publico = items[1].Put;
        Assert.Equal("tabla", publico.TableName);
        Assert.Equal("COMP#" + enlace.TokenHash, publico.Item["PK"].S);
        Assert.Equal("attribute_not_exists(#pk)", publico.ConditionExpression);
        Assert.Equal(new Dictionary<string, string> { ["#pk"] = "PK" }, publico.ExpressionAttributeNames);
    }

    [Fact]
    public async Task Crear_SinActualizacionPreviaExigeQueNoExista()
    {
        var (dynamo, solicitud) = Dynamo();

        await Repositorio(dynamo).CrearAsync(Usuario, CotizacionId, null, Enlace(), Instantanea(), Ct);

        var update = solicitud().TransactItems[0].Update;
        Assert.Equal("attribute_exists(#pk) AND attribute_not_exists(#comp) AND attribute_not_exists(#act)", update.ConditionExpression);
        Assert.False(update.ExpressionAttributeValues.ContainsKey(":leida"));
    }

    [Fact]
    public async Task Actualizar_ConservaElTokenYRenuevaLaInstantanea()
    {
        var (dynamo, solicitud) = Dynamo();
        var enlace = Enlace(instantaneaEn: Fecha.AddHours(2));

        Assert.True(await Repositorio(dynamo).ActualizarAsync(Usuario, CotizacionId, Fecha, enlace, Instantanea("Otro"), Ct));

        var items = solicitud().TransactItems;
        Assert.Equal(2, items.Count);
        var cotizacion = items[0].Update;
        Assert.Equal("SET #comp.#ie = :ie, #comp.#ex = :ex", cotizacion.UpdateExpression);
        Assert.Equal("attribute_exists(#pk) AND #comp.#th = :h AND #act = :leida", cotizacion.ConditionExpression);
        Assert.Equal(
            new Dictionary<string, string>
            {
                ["#pk"] = "PK", ["#comp"] = "compartido", ["#act"] = "actualizadaEn", ["#th"] = "tokenHash",
                ["#ie"] = "instantaneaEn", ["#ex"] = "expiraEn"
            },
            cotizacion.ExpressionAttributeNames);
        Assert.Equal(enlace.TokenHash, cotizacion.ExpressionAttributeValues[":h"].S);
        Assert.Equal(MapeoCompartir.Fecha(Fecha.AddHours(2)), cotizacion.ExpressionAttributeValues[":ie"].S);
        Assert.Equal(MapeoCompartir.Fecha(Fecha.AddDays(15)), cotizacion.ExpressionAttributeValues[":ex"].S);

        var publico = items[1].Update;
        Assert.Equal("COMP#" + enlace.TokenHash, publico.Key["PK"].S);
        Assert.Equal("COMP", publico.Key["SK"].S);
        Assert.Equal("SET #inst = :inst, #ie = :ie, #ex = :ex", publico.UpdateExpression);
        Assert.Equal("attribute_exists(#pk) AND attribute_not_exists(#rev)", publico.ConditionExpression);
        Assert.Equal(
            new Dictionary<string, string>
            {
                ["#pk"] = "PK", ["#inst"] = "instantanea", ["#ie"] = "instantaneaEn", ["#ex"] = "expiraEn", ["#rev"] = "revocadoEn"
            },
            publico.ExpressionAttributeNames);
        Assert.Equal("Otro", publico.ExpressionAttributeValues[":inst"].M["cliente"].S);
        Assert.Equal(MapeoCompartir.Epoca(Fecha.AddDays(15)).N, publico.ExpressionAttributeValues[":ex"].N);
        Assert.Equal(MapeoCompartir.Fecha(Fecha.AddHours(2)), publico.ExpressionAttributeValues[":ie"].S);
    }

    [Fact]
    public async Task Reemplazar_BorraElAnteriorYCreaElNuevo()
    {
        var (dynamo, solicitud) = Dynamo();
        var anterior = Enlace();
        var nuevo = Enlace(new string('B', 43));

        Assert.True(await Repositorio(dynamo).ReemplazarAsync(Usuario, CotizacionId, Fecha, anterior.TokenHash, nuevo, Instantanea(), Ct));

        var items = solicitud().TransactItems;
        Assert.Equal(3, items.Count);
        var cotizacion = items[0].Update;
        Assert.Equal("SET #comp = :c", cotizacion.UpdateExpression);
        Assert.Equal("attribute_exists(#pk) AND #comp.#th = :h AND #act = :leida", cotizacion.ConditionExpression);
        Assert.Equal(anterior.TokenHash, cotizacion.ExpressionAttributeValues[":h"].S);
        Assert.Equal(nuevo.Token, cotizacion.ExpressionAttributeValues[":c"].M["token"].S);
        Assert.Equal(
            new Dictionary<string, string> { ["#pk"] = "PK", ["#comp"] = "compartido", ["#act"] = "actualizadaEn", ["#th"] = "tokenHash" },
            cotizacion.ExpressionAttributeNames);
        Assert.Equal("COMP#" + anterior.TokenHash, items[1].Delete.Key["PK"].S);
        Assert.Equal("COMP", items[1].Delete.Key["SK"].S);
        Assert.Equal("tabla", items[1].Delete.TableName);
        Assert.Equal("COMP#" + nuevo.TokenHash, items[2].Put.Item["PK"].S);
    }

    [Fact]
    public async Task Revocar_QuitaElBloqueYBorraElPublico()
    {
        var (dynamo, solicitud) = Dynamo();
        var hash = Enlace().TokenHash;

        Assert.True(await Repositorio(dynamo).RevocarAsync(Usuario, CotizacionId, hash, Ct));

        var items = solicitud().TransactItems;
        Assert.Equal(2, items.Count);
        Assert.Equal("REMOVE #comp", items[0].Update.UpdateExpression);
        Assert.Equal("attribute_exists(#pk) AND #comp.#th = :h", items[0].Update.ConditionExpression);
        Assert.Equal(
            new Dictionary<string, string> { ["#pk"] = "PK", ["#comp"] = "compartido", ["#th"] = "tokenHash" },
            items[0].Update.ExpressionAttributeNames);
        Assert.Equal(hash, items[0].Update.ExpressionAttributeValues[":h"].S);
        Assert.Equal("COMP#" + hash, items[1].Delete.Key["PK"].S);
    }

    [Fact]
    public async Task Archivar_ConEnlaceLoQuitaEnLaMismaTransaccion()
    {
        var (dynamo, solicitud) = Dynamo();
        var hash = Enlace().TokenHash;

        Assert.True(await Repositorio(dynamo).ArchivarConEnlaceAsync(Usuario, CotizacionId, Fecha, hash, Ct));

        var items = solicitud().TransactItems;
        Assert.Equal(2, items.Count);
        var update = items[0].Update;
        Assert.Equal("COT#" + CotizacionId, update.Key["SK"].S);
        Assert.Equal("SET #act = :f, #arch = :f REMOVE #comp", update.UpdateExpression);
        Assert.Equal("attribute_exists(#pk) AND #comp.#th = :h", update.ConditionExpression);
        Assert.Equal(
            new Dictionary<string, string>
            {
                ["#pk"] = "PK", ["#comp"] = "compartido", ["#act"] = "actualizadaEn", ["#arch"] = "archivadaEn", ["#th"] = "tokenHash"
            },
            update.ExpressionAttributeNames);
        Assert.Equal(MapeoCompartir.Fecha(Fecha), update.ExpressionAttributeValues[":f"].S);
        Assert.Equal(hash, update.ExpressionAttributeValues[":h"].S);
        Assert.Equal("COMP#" + hash, items[1].Delete.Key["PK"].S);
    }

    [Fact]
    public async Task UnaTransaccionCanceladaDevuelveFalso()
    {
        var dynamo = Substitute.For<IAmazonDynamoDB>();
        dynamo.TransactWriteItemsAsync(Arg.Any<TransactWriteItemsRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new TransactionCanceledException("condición"));
        var repositorio = Repositorio(dynamo);
        var enlace = Enlace();

        Assert.False(await repositorio.CrearAsync(Usuario, CotizacionId, Fecha, enlace, Instantanea(), Ct));
        Assert.False(await repositorio.ActualizarAsync(Usuario, CotizacionId, Fecha, enlace, Instantanea(), Ct));
        Assert.False(await repositorio.ReemplazarAsync(Usuario, CotizacionId, Fecha, enlace.TokenHash, enlace, Instantanea(), Ct));
        Assert.False(await repositorio.RevocarAsync(Usuario, CotizacionId, enlace.TokenHash, Ct));
        Assert.False(await repositorio.ArchivarConEnlaceAsync(Usuario, CotizacionId, Fecha, enlace.TokenHash, Ct));
    }

    [Fact]
    public async Task OtrosErroresDeDynamoNoSeTragan()
    {
        var dynamo = Substitute.For<IAmazonDynamoDB>();
        dynamo.TransactWriteItemsAsync(Arg.Any<TransactWriteItemsRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new ProvisionedThroughputExceededException("lento"));

        await Assert.ThrowsAsync<ProvisionedThroughputExceededException>(
            () => Repositorio(dynamo).RevocarAsync(Usuario, CotizacionId, "h", Ct));
    }

    [Fact]
    public async Task ArgumentosNulosSeRechazan()
    {
        var repositorio = Repositorio(Substitute.For<IAmazonDynamoDB>());

        await Assert.ThrowsAsync<ArgumentNullException>(() => repositorio.CrearAsync(Usuario, CotizacionId, Fecha, null!, Instantanea(), Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => repositorio.ActualizarAsync(Usuario, CotizacionId, Fecha, null!, Instantanea(), Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => repositorio.ReemplazarAsync(Usuario, CotizacionId, Fecha, "h", null!, Instantanea(), Ct));
    }

    [Fact]
    public async Task SinNombreDeTablaFallaAntesDeEscribir()
    {
        var dynamo = Substitute.For<IAmazonDynamoDB>();
        var repositorio = new DynamoCompartidoRepository(dynamo, Options.Create(new OpcionesCorteLimpio()));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => repositorio.ObtenerAsync("h", Ct));

        Assert.Equal("Falta el nombre de la tabla.", error.Message);
        await dynamo.DidNotReceiveWithAnyArgs().GetItemAsync(default(GetItemRequest)!, Ct);
    }

    [Fact]
    public async Task Obtener_LeeConsistenteElItemPublico()
    {
        var dynamo = Substitute.For<IAmazonDynamoDB>();
        var enlace = Enlace();
        dynamo.GetItemAsync(Arg.Any<GetItemRequest>(), Arg.Any<CancellationToken>())
            .Returns(
                new GetItemResponse { Item = MapeoCompartir.AItemPublico(Usuario, CotizacionId, enlace, Instantanea()) },
                new GetItemResponse { Item = [] },
                new GetItemResponse { Item = null });
        var repositorio = Repositorio(dynamo);

        Assert.Equal(CotizacionId, (await repositorio.ObtenerAsync(enlace.TokenHash, Ct))!.CotizacionId);
        Assert.Null(await repositorio.ObtenerAsync(enlace.TokenHash, Ct));
        Assert.Null(await repositorio.ObtenerAsync(enlace.TokenHash, Ct));
        await dynamo.Received(3).GetItemAsync(
            Arg.Is<GetItemRequest>(r => r.TableName == "tabla"
                && r.Key["PK"].S == "COMP#" + enlace.TokenHash
                && r.Key["SK"].S == "COMP"
                && r.ConsistentRead == true),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegistrarVista_SumaConAddYCondicion()
    {
        var dynamo = Substitute.For<IAmazonDynamoDB>();
        UpdateItemRequest? capturada = null;
        dynamo.UpdateItemAsync(Arg.Do<UpdateItemRequest>(r => capturada = r), Arg.Any<CancellationToken>()).Returns(new UpdateItemResponse());

        await Repositorio(dynamo).RegistrarVistaAsync("abc", Fecha, Ct);

        Assert.NotNull(capturada);
        Assert.Equal("tabla", capturada.TableName);
        Assert.Equal("COMP#abc", capturada.Key["PK"].S);
        Assert.Equal("COMP", capturada.Key["SK"].S);
        Assert.Equal("ADD #vistas :uno SET #ultima = :ahora", capturada.UpdateExpression);
        Assert.Equal("attribute_exists(#pk) AND attribute_not_exists(#rev)", capturada.ConditionExpression);
        Assert.Equal(
            new Dictionary<string, string> { ["#pk"] = "PK", ["#vistas"] = "vistas", ["#ultima"] = "ultimaVistaEn", ["#rev"] = "revocadoEn" },
            capturada.ExpressionAttributeNames);
        Assert.Equal("1", capturada.ExpressionAttributeValues[":uno"].N);
        Assert.Equal(MapeoCompartir.Fecha(Fecha), capturada.ExpressionAttributeValues[":ahora"].S);
    }

    [Fact]
    public async Task RegistrarVista_SiYaNoExisteNoFallaPeroOtrosErroresSi()
    {
        var dynamo = Substitute.For<IAmazonDynamoDB>();
        dynamo.UpdateItemAsync(Arg.Any<UpdateItemRequest>(), Arg.Any<CancellationToken>())
            .Returns(
                _ => Task.FromException<UpdateItemResponse>(new ConditionalCheckFailedException("no existe")),
                _ => Task.FromException<UpdateItemResponse>(new ProvisionedThroughputExceededException("lento")));
        var repositorio = Repositorio(dynamo);

        await repositorio.RegistrarVistaAsync("abc", Fecha, Ct);
        await Assert.ThrowsAsync<ProvisionedThroughputExceededException>(() => repositorio.RegistrarVistaAsync("abc", Fecha, Ct));
    }

    [Fact]
    public void SoloUsados_QuitaLosNombresSinUsoYDevuelveNuloSiNoQueda()
    {
        var nombres = new Dictionary<string, string> { ["#a"] = "a", ["#b_1"] = "b", ["#c"] = "c" };

        Assert.Equal(
            new Dictionary<string, string> { ["#a"] = "a", ["#b_1"] = "b" },
            DynamoCompartidoRepository.SoloUsados(nombres, "SET #a = :x", null, "#b_1 = :y"));
        Assert.Null(DynamoCompartidoRepository.SoloUsados(nombres, "SET x = :x"));
        Assert.Null(DynamoCompartidoRepository.SoloUsados(null, "SET #a = :x"));
        Assert.Equal(
            new Dictionary<string, string> { ["#c"] = "c" },
            DynamoCompartidoRepository.SoloUsados(nombres, "#cc", "#c"));
    }

    [Fact]
    public void Leida_UsaLaFechaLeidaOExigeQueNoExista()
    {
        var (conFecha, valores) = DynamoCompartidoRepository.Leida(Fecha.ToOffset(TimeSpan.FromHours(-6)));
        Assert.Equal("#act = :leida", conFecha);
        Assert.Equal("2026-12-13T18:30:15.0000000+00:00", Assert.Single(valores).Value.S);

        var (sinFecha, vacios) = DynamoCompartidoRepository.Leida(null);
        Assert.Equal("attribute_not_exists(#act)", sinFecha);
        Assert.Empty(vacios);
    }

    // ---------- Generador del token ----------

    [Fact]
    public void NFR_007_01_TokenDe256BitsEnBase64UrlSinRelleno()
    {
        var generador = new GeneradorTokenSeguro();

        var tokens = Enumerable.Range(0, 1000).Select(_ => generador.Generar()).ToList();

        Assert.All(tokens, t =>
        {
            Assert.Equal(43, t.Length);
            Assert.True(TokenCompartido.EsFormatoValido(t));
        });
        Assert.Equal(1000, tokens.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(32, GeneradorTokenSeguro.Bytes);
    }

    [Fact]
    public void Base64UrlCambiaLosCaracteresYQuitaElRelleno()
    {
        Assert.Equal("-__8", GeneradorTokenSeguro.Base64Url([0xFB, 0xFF, 0xFC]));
        Assert.Equal("-w", GeneradorTokenSeguro.Base64Url([0xFB]));
        Assert.Equal("_w", GeneradorTokenSeguro.Base64Url([0xFF]));
    }
}
