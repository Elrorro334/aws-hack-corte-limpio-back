using Amazon.DynamoDBv2.Model;
using CorteLimpio.Domain.Cotizaciones;
using CorteLimpio.Infrastructure.Configuracion;
using CorteLimpio.Infrastructure.Persistencia;
using Microsoft.Extensions.Options;
using Xunit;

namespace CorteLimpio.Infrastructure.Tests.Persistencia;

public sealed class CotizacionListadoDynamoLocalTests(DynamoDbLocal dynamoLocal) : IClassFixture<DynamoDbLocal>
{
    private const string MotivoOmision = "Define DYNAMODB_LOCAL_URL para correr contra DynamoDB Local (en CI es obligatorio).";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly DateTimeOffset Archivo = new(2026, 12, 13, 18, 0, 0, TimeSpan.Zero);

    private DynamoCotizacionRepository Repositorio()
    {
        Assert.SkipUnless(dynamoLocal.Disponible, MotivoOmision);
        var opciones = Datos.Opciones().Value;
        opciones.TableName = dynamoLocal.Tabla;
        return new DynamoCotizacionRepository(dynamoLocal.Cliente!, Options.Create(opciones));
    }

    private static string Usuario() => $"usuario-{Guid.NewGuid():N}";

    private static string Id(int numero) => $"01JF{numero:D22}";

    private static Cotizacion CrearCotizacion(string propietarioId, int numero)
    {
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
        return Cotizacion.CrearBorrador(
            Id(numero),
            propietarioId,
            $"Cliente {numero}",
            $"Ventana #{numero}",
            [partida],
            totales,
            new DateTimeOffset(2026, 12, 13, 10, 0, 0, TimeSpan.Zero).AddMinutes(numero));
    }

    private static async Task Guardar(DynamoCotizacionRepository repo, string propietarioId, IEnumerable<int> numeros)
    {
        foreach (var numero in numeros)
        {
            await repo.AgregarAsync(CrearCotizacion(propietarioId, numero), Ct);
        }
    }

    [Fact]
    public async Task CA_004_01_ListaSoloLasDelUsuarioEnOrdenDescendente()
    {
        var repo = Repositorio();
        var a = Usuario();
        var b = Usuario();
        await Guardar(repo, a, [1, 2, 3]);
        await Guardar(repo, b, [4, 5]);

        var pagina = await repo.ListarAsync(a, archivadas: false, limite: 20, idDesde: null, Ct);

        Assert.Equal([Id(3), Id(2), Id(1)], pagina.Elementos.Select(e => e.Id));
        Assert.False(pagina.HayMas);
        Assert.Null(pagina.UltimoIdEvaluado);
    }

    [Fact]
    public async Task CA_004_02_Pagina45EnBloquesDe20_20Y5SinRepetirNiOmitir()
    {
        var repo = Repositorio();
        var a = Usuario();
        await Guardar(repo, a, Enumerable.Range(1, 45));

        var p1 = await repo.ListarAsync(a, false, 20, null, Ct);
        var p2 = await repo.ListarAsync(a, false, 20, p1.UltimoIdEvaluado, Ct);
        var p3 = await repo.ListarAsync(a, false, 20, p2.UltimoIdEvaluado, Ct);

        Assert.Equal([20, 20, 5], new[] { p1.Elementos.Count, p2.Elementos.Count, p3.Elementos.Count });
        Assert.True(p1.HayMas);
        Assert.True(p2.HayMas);
        Assert.False(p3.HayMas);
        Assert.Null(p3.UltimoIdEvaluado);
        var ids = p1.Elementos.Concat(p2.Elementos).Concat(p3.Elementos).Select(e => e.Id).ToList();
        Assert.Equal(Enumerable.Range(1, 45).Reverse().Select(Id), ids);
    }

    [Fact]
    public async Task CA_004_10_UsuarioSinCotizacionesDevuelveVacioSinCursor()
    {
        var repo = Repositorio();

        var pagina = await repo.ListarAsync(Usuario(), false, 20, null, Ct);

        Assert.Empty(pagina.Elementos);
        Assert.False(pagina.HayMas);
        Assert.Null(pagina.UltimoIdEvaluado);
    }

    [Fact]
    public async Task CA_004_11_ItemsAnterioresSinAtributoOConNullSeListanComoActivos()
    {
        var repo = Repositorio();
        var a = Usuario();
        var sinAtributo = MapeoCotizacion.AItem(CrearCotizacion(a, 1));
        sinAtributo.Remove("archivadaEn");
        var conNull = MapeoCotizacion.AItem(CrearCotizacion(a, 2));
        conNull["archivadaEn"] = new AttributeValue { NULL = true };
        await dynamoLocal.Cliente!.PutItemAsync(new PutItemRequest { TableName = dynamoLocal.Tabla, Item = sinAtributo }, Ct);
        await dynamoLocal.Cliente.PutItemAsync(new PutItemRequest { TableName = dynamoLocal.Tabla, Item = conNull }, Ct);

        var activas = await repo.ListarAsync(a, false, 20, null, Ct);
        var archivadas = await repo.ListarAsync(a, true, 20, null, Ct);

        Assert.Equal([Id(2), Id(1)], activas.Elementos.Select(e => e.Id));
        Assert.All(activas.Elementos, e => Assert.False(e.Archivada));
        Assert.Empty(archivadas.Elementos);
    }

    [Fact]
    public async Task CA_004_12_TreintaActivasIntercaladasConTreintaArchivadasDevuelveVeinteEnMaximoCincoLecturas()
    {
        var repo = Repositorio();
        var a = Usuario();
        await Guardar(repo, a, Enumerable.Range(1, 60));
        foreach (var numero in Enumerable.Range(1, 60).Where(n => n % 2 == 0))
        {
            Assert.True(await repo.GuardarArchivoAsync(a, Id(numero), Archivo, Archivo, Ct));
        }

        dynamoLocal.Cliente!.ReiniciarConteo();
        var pagina = await repo.ListarAsync(a, false, 20, null, Ct);

        Assert.Equal(20, pagina.Elementos.Count);
        Assert.All(pagina.Elementos, e => Assert.False(e.Archivada));
        Assert.Equal(Enumerable.Range(1, 60).Where(n => n % 2 == 1).Reverse().Take(20).Select(Id), pagina.Elementos.Select(e => e.Id));
        Assert.True(pagina.HayMas);
        Assert.InRange(dynamoLocal.Cliente.Consultas, 1, DynamoCotizacionRepository.MaximoLecturasListado);
    }

    [Fact]
    public async Task CA_004_04_ArchivarYRestaurarMueveLaCotizacionEntreVistas()
    {
        var repo = Repositorio();
        var a = Usuario();
        await Guardar(repo, a, [1, 2]);

        Assert.True(await repo.GuardarArchivoAsync(a, Id(1), Archivo, Archivo, Ct));
        var activas = await repo.ListarAsync(a, false, 20, null, Ct);
        var archivadas = await repo.ListarAsync(a, true, 20, null, Ct);
        Assert.Equal([Id(2)], activas.Elementos.Select(e => e.Id));
        Assert.Equal([Id(1)], archivadas.Elementos.Select(e => e.Id));
        Assert.Equal(Archivo, (await repo.ObtenerAsync(a, Id(1), Ct))!.ArchivadaEn);

        Assert.True(await repo.GuardarArchivoAsync(a, Id(1), null, Archivo.AddMinutes(1), Ct));
        var restaurada = await repo.ObtenerAsync(a, Id(1), Ct);
        Assert.Null(restaurada!.ArchivadaEn);
        Assert.Equal([Id(2), Id(1)], (await repo.ListarAsync(a, false, 20, null, Ct)).Elementos.Select(e => e.Id));
    }

    [Fact]
    public async Task CA_004_07_OtroUsuarioNoPuedeLeerNiArchivarNiCrearUnaCotizacionAjena()
    {
        var repo = Repositorio();
        var a = Usuario();
        var b = Usuario();
        await Guardar(repo, a, [1]);

        Assert.Null(await repo.ObtenerAsync(b, Id(1), Ct));
        Assert.False(await repo.GuardarArchivoAsync(b, Id(1), Archivo, Archivo, Ct));
        Assert.Empty((await repo.ListarAsync(b, false, 20, null, Ct)).Elementos);
        Assert.Empty((await repo.ListarAsync(b, true, 20, null, Ct)).Elementos);

        var deA = await repo.ObtenerAsync(a, Id(1), Ct);
        Assert.NotNull(deA);
        Assert.Null(deA.ArchivadaEn);
    }

    [Fact]
    public async Task CursorDeUnaCotizacionAjenaNoExponeDatosDeOtroUsuario()
    {
        var repo = Repositorio();
        var a = Usuario();
        var b = Usuario();
        await Guardar(repo, a, [1, 2, 3]);
        await Guardar(repo, b, [10, 11]);

        var pagina = await repo.ListarAsync(b, false, 20, idDesde: Id(3), Ct);

        Assert.All(pagina.Elementos, e => Assert.Contains(e.Id, new[] { Id(10), Id(11) }));
    }
}
