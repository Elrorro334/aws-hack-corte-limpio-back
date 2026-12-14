using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using Amazon.Runtime;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Catalogo.Personal;
using CorteLimpio.Infrastructure.Persistencia;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace CorteLimpio.Infrastructure.Tests.Persistencia;

/// <summary>Pruebas reales contra DynamoDB Local (obligatorias en CI) del catálogo personal (T-004).</summary>
public sealed class CatalogoPersonalDynamoLocalTests(DynamoDbLocal dynamoLocal) : IClassFixture<DynamoDbLocal>
{
    private const string MotivoOmision = "Define DYNAMODB_LOCAL_URL para correr contra DynamoDB Local (en CI es obligatorio).";
    private static readonly DateTimeOffset Fecha = new(2026, 12, 13, 18, 30, 15, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Usuario() => $"sub-{Guid.NewGuid():N}";

    private IOptions<CorteLimpio.Infrastructure.Configuracion.OpcionesCorteLimpio> Opciones()
    {
        Assert.SkipUnless(dynamoLocal.Disponible, MotivoOmision);
        var opciones = Datos.Opciones().Value;
        opciones.TableName = dynamoLocal.Tabla;
        return Options.Create(opciones);
    }

    private DynamoCatalogoPersonalRepository Repositorio(IAmazonDynamoDB? cliente = null) => new(
        cliente ?? dynamoLocal.Cliente!,
        Opciones(),
        NullLogger<DynamoCatalogoPersonalRepository>.Instance)
    {
        EsperaBase = TimeSpan.FromMilliseconds(1)
    };

    private static RegistroPersonal Propio(string clave, decimal precio = 310m, CategoriaMaterial categoria = CategoriaMaterial.Perfil) =>
        RegistroPersonal.Propio(categoria, clave, $"Línea {clave.Replace('_', ' ')}", Dinero.Mxn(precio), true,
            categoria == CategoriaMaterial.Perfil ? "Eurovent 35" : null,
            categoria == CategoriaMaterial.Perfil ? "Negro" : null,
            Fecha);

    [Fact]
    public async Task NFR_006_01_GuardaEnLaParticionDelUsuarioYLeeSoloSuPrefijo()
    {
        var repo = Repositorio();
        var usuario = Usuario();
        var ajuste = RegistroPersonal.Ajuste(CategoriaMaterial.Vidrio, "claro_6mm", Dinero.Mxn(520.5m), true, Fecha);
        var desactivado = RegistroPersonal.Ajuste(CategoriaMaterial.Perfil, "linea_2_natural", null, false, Fecha);

        await repo.GuardarAsync(usuario, ajuste, Ct);
        await repo.GuardarAsync(usuario, desactivado, Ct);
        Assert.True(await repo.CrearAsync(usuario, Propio("eurovent_35_negro"), Ct));

        var leidos = await repo.ObtenerAsync(usuario, Ct);

        Assert.Equal(3, leidos.Count);
        var vidrio = leidos.Single(r => r.Clave == "claro_6mm");
        Assert.False(vidrio.EsPropio);
        Assert.Equal(520.50m, vidrio.Precio!.Value.Monto);
        Assert.Equal(Fecha, vidrio.ActualizadoEn);
        Assert.Null(leidos.Single(r => r.Clave == "linea_2_natural").Precio);
        var propio = leidos.Single(r => r.EsPropio);
        Assert.Equal("Línea eurovent 35 negro", propio.Nombre);
        Assert.Equal("Eurovent 35", propio.Linea);
        Assert.Equal("Negro", propio.Acabado);

        var item = await dynamoLocal.Cliente!.GetItemAsync(
            dynamoLocal.Tabla,
            new Dictionary<string, AttributeValue>
            {
                ["PK"] = new() { S = ClavesTabla.PkUsuario(usuario) },
                ["SK"] = new() { S = "MAT#vidrio#claro_6mm" }
            },
            Ct);
        Assert.Equal("ajuste", item.Item["origen"].S);
        Assert.Equal(520.50m, decimal.Parse(item.Item["precio"].N, System.Globalization.CultureInfo.InvariantCulture));
        Assert.DoesNotContain(usuario, item.Item["PK"].S, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NFR_006_02_UnUsuarioNoVeNiBorraLoDeOtro()
    {
        var repo = Repositorio();
        var a = Usuario();
        var b = Usuario();
        await repo.CrearAsync(b, Propio("secreto_b"), Ct);

        Assert.Empty(await repo.ObtenerAsync(a, Ct));
        Assert.False(await repo.BorrarAsync(a, CategoriaMaterial.Perfil, "secreto_b", Ct));
        Assert.Single(await repo.ObtenerAsync(b, Ct));

        var catalogo = await dynamoLocal.Cliente!.QueryAsync(
            new QueryRequest
            {
                TableName = dynamoLocal.Tabla,
                KeyConditionExpression = "PK = :pk",
                ExpressionAttributeValues = new() { [":pk"] = new AttributeValue { S = "CATALOGO" } }
            },
            Ct);
        Assert.Empty(catalogo.Items);
    }

    [Fact]
    public async Task FR_006_06_CrearEsCondicionalYBorrarExigeExistencia()
    {
        var repo = Repositorio();
        var usuario = Usuario();

        Assert.True(await repo.CrearAsync(usuario, Propio("filtrasol", 700m, CategoriaMaterial.Vidrio), Ct));
        Assert.False(await repo.CrearAsync(usuario, Propio("filtrasol", 1m, CategoriaMaterial.Vidrio), Ct));
        Assert.Equal(700m, (await repo.ObtenerAsync(usuario, Ct)).Single().Precio!.Value.Monto);

        Assert.True(await repo.BorrarAsync(usuario, CategoriaMaterial.Vidrio, "filtrasol", Ct));
        Assert.False(await repo.BorrarAsync(usuario, CategoriaMaterial.Vidrio, "filtrasol", Ct));
        Assert.Empty(await repo.ObtenerAsync(usuario, Ct));
    }

    [Fact]
    public async Task RenombrarMueveLaClaveEnUnaTransaccionCondicional()
    {
        var repo = Repositorio();
        var usuario = Usuario();
        Assert.True(await repo.CrearAsync(usuario, Propio("eurovent_35_negro"), Ct));
        Assert.True(await repo.CrearAsync(usuario, Propio("eurovent_35_blanco"), Ct));

        Assert.True(await repo.RenombrarAsync(usuario, "eurovent_35_negro", Propio("eurovent_45_negro", 330m), Ct));

        var claves = (await repo.ObtenerAsync(usuario, Ct)).Select(r => r.Clave).Order().ToList();
        Assert.Equal(["eurovent_35_blanco", "eurovent_45_negro"], claves);
        Assert.Equal(330m, (await repo.ObtenerAsync(usuario, Ct)).Single(r => r.Clave == "eurovent_45_negro").Precio!.Value.Monto);

        Assert.False(await repo.RenombrarAsync(usuario, "eurovent_45_negro", Propio("eurovent_35_blanco", 1m), Ct));
        Assert.False(await repo.RenombrarAsync(usuario, "no_existe", Propio("otra_clave"), Ct));
        Assert.False(await repo.RenombrarAsync(Usuario(), "eurovent_45_negro", Propio("robada"), Ct));

        var finales = await repo.ObtenerAsync(usuario, Ct);
        Assert.Equal(2, finales.Count);
        Assert.Equal(310m, finales.Single(r => r.Clave == "eurovent_35_blanco").Precio!.Value.Monto);
    }

    [Fact]
    public async Task LosMaterialesNoAparecenEnElListadoDeCotizaciones()
    {
        var repo = Repositorio();
        var usuario = Usuario();
        await repo.CrearAsync(usuario, Propio("eurovent_35_negro"), Ct);
        var cotizaciones = new DynamoCotizacionRepository(dynamoLocal.Cliente!, Opciones());
        var cotizacion = Datos.Cotizacion();
        var propia = Domain.Cotizaciones.Cotizacion.CrearBorrador(
            cotizacion.Id, usuario, cotizacion.Cliente, cotizacion.Descripcion, [.. cotizacion.Partidas], cotizacion.Totales, cotizacion.CreadaEn);
        await cotizaciones.AgregarAsync(propia, Ct);

        var pagina = await cotizaciones.ListarAsync(usuario, false, 10, null, Ct);

        Assert.Equal([cotizacion.Id], pagina.Elementos.Select(c => c.Id));
        Assert.Single(await repo.ObtenerAsync(usuario, Ct));
    }

    [Fact]
    public async Task NFR_006_09_LoteGrandeSeEscribeEnGruposDe25()
    {
        var repo = Repositorio();
        var usuario = Usuario();
        var operaciones = Enumerable.Range(0, 60).Select(i => OperacionLote.Escribir(Propio($"p{i:D2}", 10m + i))).ToList();

        var pendientes = await repo.EscribirLoteAsync(usuario, operaciones, Ct);

        Assert.Empty(pendientes);
        var leidos = await repo.ObtenerAsync(usuario, Ct);
        Assert.Equal(60, leidos.Count);
        Assert.Equal(69m, leidos.Single(r => r.Clave == "p59").Precio!.Value.Monto);

        var quitar = await repo.EscribirLoteAsync(
            usuario,
            [.. Enumerable.Range(0, 30).Select(i => OperacionLote.Quitar(CategoriaMaterial.Perfil, $"p{i:D2}"))],
            Ct);
        Assert.Empty(quitar);
        Assert.Equal(30, (await repo.ObtenerAsync(usuario, Ct)).Count);
    }

    [Fact]
    public async Task NFR_006_09_ReintentaNoProcesadosHastaEscribirlos()
    {
        using var cliente = Parcial(fallasPorLote: 2);
        var repo = Repositorio(cliente);
        var usuario = Usuario();
        var operaciones = Enumerable.Range(0, 5).Select(i => OperacionLote.Escribir(Propio($"r{i}"))).ToList();

        var pendientes = await repo.EscribirLoteAsync(usuario, operaciones, Ct);

        Assert.Empty(pendientes);
        Assert.Equal(3, cliente.Llamadas);
        Assert.Equal(5, (await repo.ObtenerAsync(usuario, Ct)).Count);
    }

    [Fact]
    public async Task NFR_006_09_DevuelveLoQueNoSeEscribioTrasTresReintentos()
    {
        using var cliente = Parcial(fallasPorLote: int.MaxValue);
        var repo = Repositorio(cliente);
        var usuario = Usuario();
        var operaciones = Enumerable.Range(0, 4).Select(i => OperacionLote.Escribir(Propio($"f{i}"))).ToList();

        var pendientes = await repo.EscribirLoteAsync(usuario, operaciones, Ct);

        Assert.Equal(4, cliente.Llamadas);
        Assert.Equal(["f3"], pendientes.Select(p => p.Clave));
        Assert.Same(operaciones[3], pendientes[0]);
        Assert.Equal(["f0", "f1", "f2"], (await repo.ObtenerAsync(usuario, Ct)).Select(r => r.Clave).Order());
    }

    [Fact]
    public async Task NFR_006_05_LeeComoMaximoDosPaginas()
    {
        var semilla = Repositorio();
        using var cliente = new ClientePaginado(dynamoLocal, limite: 2);
        var repo = Repositorio(cliente);
        var usuario = Usuario();
        await semilla.EscribirLoteAsync(usuario, [.. Enumerable.Range(0, 6).Select(i => OperacionLote.Escribir(Propio($"g{i}")))], Ct);

        var leidos = await repo.ObtenerAsync(usuario, Ct);

        Assert.Equal(4, leidos.Count);
        Assert.Equal(2, cliente.Consultas);
    }

    [Fact]
    public async Task IgnoraItemsMalFormados()
    {
        var repo = Repositorio();
        var usuario = Usuario();
        await repo.CrearAsync(usuario, Propio("bueno"), Ct);
        await dynamoLocal.Cliente!.PutItemAsync(
            dynamoLocal.Tabla,
            new Dictionary<string, AttributeValue>
            {
                ["PK"] = new() { S = ClavesTabla.PkUsuario(usuario) },
                ["SK"] = new() { S = "MAT#perfil#malo" },
                ["origen"] = new() { S = "otro" }
            },
            Ct);

        Assert.Equal(["bueno"], (await repo.ObtenerAsync(usuario, Ct)).Select(r => r.Clave));
    }

    private ClienteParcial Parcial(int fallasPorLote)
    {
        Assert.SkipUnless(dynamoLocal.Disponible, MotivoOmision);
        return new ClienteParcial(dynamoLocal, fallasPorLote);
    }

    /// <summary>
    /// Cliente real de DynamoDB Local que escribe todo menos el último elemento de cada lote
    /// durante las primeras <c>fallasPorLote</c> llamadas y lo devuelve como no procesado,
    /// igual que DynamoDB cuando hay límite de capacidad.
    /// </summary>
    private sealed class ClienteParcial(DynamoDbLocal local, int fallasPorLote)
        : AmazonDynamoDBClient(new BasicAWSCredentials("local", "local"), new AmazonDynamoDBConfig
        {
            ServiceURL = local.Cliente!.Config.ServiceURL,
            AuthenticationRegion = "us-east-2"
        })
    {
        public int Llamadas { get; private set; }

        public override async Task<BatchWriteItemResponse> BatchWriteItemAsync(
            BatchWriteItemRequest request,
            CancellationToken cancellationToken = default)
        {
            Llamadas++;
            if (Llamadas > fallasPorLote)
            {
                return await base.BatchWriteItemAsync(request, cancellationToken).ConfigureAwait(false);
            }

            var (tabla, solicitudes) = request.RequestItems.Single();
            if (solicitudes.Count > 1)
            {
                await base.BatchWriteItemAsync(
                    new BatchWriteItemRequest { RequestItems = new() { [tabla] = solicitudes[..^1] } },
                    cancellationToken).ConfigureAwait(false);
            }

            return new BatchWriteItemResponse { UnprocessedItems = new() { [tabla] = [solicitudes[^1]] } };
        }
    }

    /// <summary>Cliente real que fuerza páginas pequeñas para probar el tope de páginas.</summary>
    private sealed class ClientePaginado(DynamoDbLocal local, int limite)
        : AmazonDynamoDBClient(new BasicAWSCredentials("local", "local"), new AmazonDynamoDBConfig
        {
            ServiceURL = local.Cliente!.Config.ServiceURL,
            AuthenticationRegion = "us-east-2"
        })
    {
        public int Consultas { get; private set; }

        public override Task<QueryResponse> QueryAsync(QueryRequest request, CancellationToken cancellationToken = default)
        {
            Consultas++;
            request.Limit = limite;
            return base.QueryAsync(request, cancellationToken);
        }
    }
}

public sealed class MapeoCatalogoPersonalTests
{
    private static readonly DateTimeOffset Fecha = new(2026, 12, 13, 18, 30, 15, TimeSpan.Zero);

    [Fact]
    public void IdaYVueltaDeAjusteYPropio()
    {
        var ajuste = RegistroPersonal.Ajuste(CategoriaMaterial.ManoObra, "cancel_bano", Dinero.Mxn(950m), false, Fecha);
        var propio = RegistroPersonal.Propio(CategoriaMaterial.Vidrio, "filtrasol", "Filtrasol", Dinero.Mxn(700.1m), true, null, null, Fecha);

        var itemAjuste = MapeoCatalogoPersonal.AItem("sub", ajuste);
        var itemPropio = MapeoCatalogoPersonal.AItem("sub", propio);

        Assert.Equal(ajuste, MapeoCatalogoPersonal.ARegistro(itemAjuste));
        Assert.Equal(propio, MapeoCatalogoPersonal.ARegistro(itemPropio));
        Assert.Equal("MAT#mano_obra#cancel_bano", itemAjuste["SK"].S);
        Assert.Equal("700.10", itemPropio["precio"].N);
        Assert.False(itemAjuste.ContainsKey("nombre"));
        Assert.False(itemPropio.ContainsKey("linea"));
        Assert.Equal("2026-12-13T18:30:15.0000000Z", itemAjuste["actualizadoEn"].S);
    }

    public static TheoryData<string, string?, string?, string?> Invalidos() => new()
    {
        { "MAT#vidrio", "ajuste", "1.00", "Nombre" },
        { "MAT#herraje#x", "ajuste", "1.00", "Nombre" },
        { "MAT#vidrio#ABC", "ajuste", "1.00", "Nombre" },
        { "MAT#vidrio#x#y", "ajuste", "1.00", "Nombre" },
        { "MAT#vidrio#x", "otro", "1.00", "Nombre" },
        { "MAT#vidrio#x", null, "1.00", "Nombre" },
        { "MAT#vidrio#x", "ajuste", "abc", "Nombre" },
        { "MAT#vidrio#x", "ajuste", "0", "Nombre" },
        { "MAT#vidrio#x", "propio", null, "Nombre" },
        { "MAT#vidrio#x", "propio", "1.00", null },
        { "MAT#vidrio#x", "propio", "1.00", "<script>" },
        { "MAT#mano_obra#x", "propio", "1.00", "Nombre" }
    };

    [Theory]
    [MemberData(nameof(Invalidos))]
    public void ItemsInvalidosSeDescartan(string sk, string? origen, string? precio, string? nombre)
    {
        var item = new Dictionary<string, AttributeValue>
        {
            ["SK"] = new() { S = sk },
            ["activo"] = new() { BOOL = true },
            ["actualizadoEn"] = new() { S = "2026-12-13T18:30:15Z" }
        };
        if (origen is not null)
        {
            item["origen"] = new() { S = origen };
        }

        if (precio is not null)
        {
            item["precio"] = new() { N = precio };
        }

        if (nombre is not null)
        {
            item["nombre"] = new() { S = nombre };
        }

        Assert.Null(MapeoCatalogoPersonal.ARegistro(item));
    }

    [Fact]
    public void FaltanSkActivoOFechaEsInvalido()
    {
        var completo = MapeoCatalogoPersonal.AItem(
            "sub", RegistroPersonal.Ajuste(CategoriaMaterial.Vidrio, "x", null, true, Fecha));

        foreach (var atributo in new[] { "SK", "activo", "actualizadoEn" })
        {
            var item = new Dictionary<string, AttributeValue>(completo);
            item.Remove(atributo);
            Assert.Null(MapeoCatalogoPersonal.ARegistro(item));
        }

        var fechaMala = new Dictionary<string, AttributeValue>(completo) { ["actualizadoEn"] = new() { S = "ayer" } };
        Assert.Null(MapeoCatalogoPersonal.ARegistro(fechaMala));
    }
}
