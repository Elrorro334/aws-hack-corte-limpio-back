using Amazon.DynamoDBv2.Model;
using CorteLimpio.Domain.Compartir;
using CorteLimpio.Domain.Cotizaciones;
using CorteLimpio.Infrastructure.Persistencia;
using Microsoft.Extensions.Options;
using Xunit;

namespace CorteLimpio.Infrastructure.Tests.Persistencia;

/// <summary>Pruebas reales contra DynamoDB Local (obligatorias en CI) del perfil y del enlace público (spec 007).</summary>
public sealed class CompartirDynamoLocalTests(DynamoDbLocal dynamoLocal) : IClassFixture<DynamoDbLocal>
{
    private const string MotivoOmision = "Define DYNAMODB_LOCAL_URL para correr contra DynamoDB Local (en CI es obligatorio).";
    private static readonly DateTimeOffset Fecha = new(2026, 12, 13, 18, 30, 15, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Usuario() => $"sub-{Guid.NewGuid():N}";

    private static string Token() => GeneradorDeToken.Generar();

    private static readonly Infrastructure.Comun.GeneradorTokenSeguro GeneradorDeToken = new();

    private IOptions<Infrastructure.Configuracion.OpcionesCorteLimpio> Opciones()
    {
        Assert.SkipUnless(dynamoLocal.Disponible, MotivoOmision);
        var opciones = Datos.Opciones().Value;
        opciones.TableName = dynamoLocal.Tabla;
        return Options.Create(opciones);
    }

    private DynamoCompartidoRepository Compartidos() => new(dynamoLocal.Cliente!, Opciones());

    private DynamoCotizacionRepository Cotizaciones() => new(dynamoLocal.Cliente!, Opciones());

    private DynamoPerfilTallerRepository Perfiles() => new(dynamoLocal.Cliente!, Opciones());

    private static EnlaceCompartido Enlace(string? token = null, DateTimeOffset? instantaneaEn = null) =>
        CompartirPersistenciaTests.Enlace(token ?? Token(), instantaneaEn);

    private async Task<Cotizacion> GuardarCotizacion(string usuario)
    {
        var cotizacion = Datos.Cotizacion();
        var propia = Cotizacion.Rehidratar(
            cotizacion.Id, usuario, cotizacion.Estado, cotizacion.Cliente, cotizacion.Descripcion, cotizacion.Partidas,
            cotizacion.Totales, cotizacion.CreadaEn, null);
        await Cotizaciones().AgregarAsync(propia, Ct);
        return propia;
    }

    private async Task<Dictionary<string, AttributeValue>> Item(string pk, string sk) =>
        (await dynamoLocal.Cliente!.GetItemAsync(
            dynamoLocal.Tabla,
            new Dictionary<string, AttributeValue> { ["PK"] = new() { S = pk }, ["SK"] = new() { S = sk } },
            true,
            Ct)).Item ?? [];

    [Fact]
    public async Task Perfil_SeGuardaReemplazaYSoloLoLeeSuDueno()
    {
        var repo = Perfiles();
        var usuario = Usuario();

        Assert.Null(await repo.ObtenerAsync(usuario, Ct));
        await repo.GuardarAsync(usuario, PerfilTaller.Crear("Taller Uno", "5512345678", "a@taller.mx", "Puebla", 20, "Contado", null, Fecha).Valor, Ct);
        await repo.GuardarAsync(usuario, PerfilTaller.Crear("Taller Dos", null, null, null, null, null, null, Fecha.AddHours(1)).Valor, Ct);

        var leido = await repo.ObtenerAsync(usuario, Ct);
        Assert.NotNull(leido);
        Assert.Equal("Taller Dos", leido.NombreTaller);
        Assert.Null(leido.Telefono);
        Assert.Null(leido.Condiciones);
        Assert.Equal(15, leido.VigenciaDias);
        Assert.Equal(Fecha.AddHours(1), leido.ActualizadoEn);
        Assert.Null(await repo.ObtenerAsync(Usuario(), Ct));

        var item = await Item(ClavesTabla.PkUsuario(usuario), "PERFIL");
        Assert.False(item.ContainsKey("telefono"));
        Assert.DoesNotContain(usuario, item["PK"].S, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CA_007_04_CrearEscribeAmbosItemsSinElTokenEnClaroEnElPublico()
    {
        var usuario = Usuario();
        var cotizacion = await GuardarCotizacion(usuario);
        var enlace = Enlace();

        Assert.True(await Compartidos().CrearAsync(usuario, cotizacion.Id, cotizacion.ActualizadaEn, enlace, CompartirPersistenciaTests.Instantanea(), Ct));

        var leida = await Cotizaciones().ObtenerAsync(usuario, cotizacion.Id, Ct);
        Assert.Equal(enlace, leida!.Compartido);
        var publico = await Compartidos().ObtenerAsync(enlace.TokenHash, Ct);
        Assert.NotNull(publico);
        Assert.Equal(cotizacion.Id, publico.CotizacionId);
        Assert.Equal(0, publico.Vistas);
        Assert.Equal(333.33m, publico.Instantanea.Partidas[0].PrecioUnitario);
        Assert.Equal(new DateOnly(2026, 12, 28), publico.Instantanea.VigenteHasta);

        var item = await Item("COMP#" + enlace.TokenHash, "COMP");
        var crudo = string.Join('|', item.Values.Select(v => v.S ?? v.N ?? string.Empty));
        Assert.DoesNotContain(enlace.Token, crudo, StringComparison.Ordinal);
        Assert.DoesNotContain(usuario, crudo, StringComparison.Ordinal);
        Assert.Equal(enlace.ExpiraEn.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture), item["expiraEn"].N);

        // Un segundo enlace sobre la misma cotización no se crea: la condición attribute_not_exists(#comp) lo impide.
        Assert.False(await Compartidos().CrearAsync(usuario, cotizacion.Id, cotizacion.ActualizadaEn, Enlace(), CompartirPersistenciaTests.Instantanea(), Ct));
    }

    [Fact]
    public async Task CA_007_15_CrearConLecturaVencidaOSinCotizacionNoEscribeNada()
    {
        var usuario = Usuario();
        var cotizacion = await GuardarCotizacion(usuario);
        var enlace = Enlace();

        Assert.False(await Compartidos().CrearAsync(usuario, cotizacion.Id, Fecha, enlace, CompartirPersistenciaTests.Instantanea(), Ct));
        Assert.False(await Compartidos().CrearAsync(Usuario(), cotizacion.Id, null, enlace, CompartirPersistenciaTests.Instantanea(), Ct));

        Assert.Null(await Compartidos().ObtenerAsync(enlace.TokenHash, Ct));
        Assert.Null((await Cotizaciones().ObtenerAsync(usuario, cotizacion.Id, Ct))!.Compartido);
    }

    [Fact]
    public async Task CA_007_06_ActualizarConservaTokenYVistas()
    {
        var usuario = Usuario();
        var cotizacion = await GuardarCotizacion(usuario);
        var enlace = Enlace();
        await Compartidos().CrearAsync(usuario, cotizacion.Id, null, enlace, CompartirPersistenciaTests.Instantanea(), Ct);
        await Compartidos().RegistrarVistaAsync(enlace.TokenHash, Fecha.AddMinutes(1), Ct);
        await Compartidos().RegistrarVistaAsync(enlace.TokenHash, Fecha.AddMinutes(2), Ct);
        var nuevo = enlace with { InstantaneaEn = Fecha.AddHours(1), ExpiraEn = Fecha.AddDays(3) };

        Assert.True(await Compartidos().ActualizarAsync(usuario, cotizacion.Id, null, nuevo, CompartirPersistenciaTests.Instantanea("Otro"), Ct));

        var publico = await Compartidos().ObtenerAsync(enlace.TokenHash, Ct);
        Assert.Equal(2, publico!.Vistas);
        Assert.Equal(Fecha.AddMinutes(2), publico.UltimaVistaEn);
        Assert.Equal("Otro", publico.Instantanea.Cliente);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(Fecha.AddDays(3).ToUnixTimeSeconds()), publico.ExpiraEn);
        Assert.Equal(nuevo, (await Cotizaciones().ObtenerAsync(usuario, cotizacion.Id, Ct))!.Compartido);

        // Con un hash distinto al guardado la transacción se cancela.
        Assert.False(await Compartidos().ActualizarAsync(usuario, cotizacion.Id, null, Enlace(), CompartirPersistenciaTests.Instantanea(), Ct));
    }

    [Fact]
    public async Task EditarLaCotizacionConservaElEnlaceYHaceFallarLaLecturaVieja()
    {
        var usuario = Usuario();
        var cotizacion = await GuardarCotizacion(usuario);
        var enlace = Enlace();
        await Compartidos().CrearAsync(usuario, cotizacion.Id, null, enlace, CompartirPersistenciaTests.Instantanea(), Ct);

        var leida = (await Cotizaciones().ObtenerAsync(usuario, cotizacion.Id, Ct))!;
        Assert.True(leida.CambiarCliente("Cliente nuevo", Fecha.AddHours(1)).EsExitoso);
        await Cotizaciones().ActualizarAsync(leida, Ct);

        var editada = (await Cotizaciones().ObtenerAsync(usuario, cotizacion.Id, Ct))!;
        Assert.Equal(enlace, editada.Compartido);
        Assert.Equal("Cliente nuevo", editada.Cliente);
        Assert.True(editada.Compartido!.EstaDesactualizado(editada.ActualizadaEn));
        Assert.False(await Compartidos().ActualizarAsync(usuario, cotizacion.Id, null, enlace, CompartirPersistenciaTests.Instantanea(), Ct));
        Assert.True(await Compartidos().ActualizarAsync(usuario, cotizacion.Id, editada.ActualizadaEn, enlace, CompartirPersistenciaTests.Instantanea(), Ct));
    }

    [Fact]
    public async Task CA_007_08_ReemplazarBorraElAnteriorYReiniciaLasVistas()
    {
        var usuario = Usuario();
        var cotizacion = await GuardarCotizacion(usuario);
        var anterior = Enlace();
        await Compartidos().CrearAsync(usuario, cotizacion.Id, null, anterior, CompartirPersistenciaTests.Instantanea(), Ct);
        await Compartidos().RegistrarVistaAsync(anterior.TokenHash, Fecha, Ct);
        var nuevo = Enlace();

        Assert.True(await Compartidos().ReemplazarAsync(usuario, cotizacion.Id, null, anterior.TokenHash, nuevo, CompartirPersistenciaTests.Instantanea(), Ct));

        Assert.Null(await Compartidos().ObtenerAsync(anterior.TokenHash, Ct));
        Assert.Equal(0, (await Compartidos().ObtenerAsync(nuevo.TokenHash, Ct))!.Vistas);
        Assert.Equal(nuevo, (await Cotizaciones().ObtenerAsync(usuario, cotizacion.Id, Ct))!.Compartido);
        Assert.False(await Compartidos().ReemplazarAsync(usuario, cotizacion.Id, null, anterior.TokenHash, Enlace(), CompartirPersistenciaTests.Instantanea(), Ct));
    }

    [Fact]
    public async Task CA_007_07_RevocarQuitaAmbosYSoloConElHashVigente()
    {
        var usuario = Usuario();
        var cotizacion = await GuardarCotizacion(usuario);
        var enlace = Enlace();
        await Compartidos().CrearAsync(usuario, cotizacion.Id, null, enlace, CompartirPersistenciaTests.Instantanea(), Ct);

        Assert.False(await Compartidos().RevocarAsync(usuario, cotizacion.Id, new string('0', 64), Ct));
        Assert.False(await Compartidos().RevocarAsync(Usuario(), cotizacion.Id, enlace.TokenHash, Ct));
        Assert.NotNull(await Compartidos().ObtenerAsync(enlace.TokenHash, Ct));

        Assert.True(await Compartidos().RevocarAsync(usuario, cotizacion.Id, enlace.TokenHash, Ct));

        Assert.Null(await Compartidos().ObtenerAsync(enlace.TokenHash, Ct));
        Assert.Null((await Cotizaciones().ObtenerAsync(usuario, cotizacion.Id, Ct))!.Compartido);
        Assert.Empty(await Item("COMP#" + enlace.TokenHash, "COMP"));

        // Tras revocar, una vista tardía no recrea el ítem.
        await Compartidos().RegistrarVistaAsync(enlace.TokenHash, Fecha, Ct);
        Assert.Empty(await Item("COMP#" + enlace.TokenHash, "COMP"));
    }

    [Fact]
    public async Task CA_007_09_ArchivarConEnlaceLoRevocaYArchivarSinEnlaceEsCondicional()
    {
        var usuario = Usuario();
        var cotizacion = await GuardarCotizacion(usuario);
        var enlace = Enlace();
        await Compartidos().CrearAsync(usuario, cotizacion.Id, null, enlace, CompartirPersistenciaTests.Instantanea(), Ct);

        Assert.False(await Cotizaciones().GuardarArchivoAsync(usuario, cotizacion.Id, Fecha, Fecha, Ct));
        Assert.False(await Compartidos().ArchivarConEnlaceAsync(usuario, cotizacion.Id, Fecha, new string('0', 64), Ct));

        Assert.True(await Compartidos().ArchivarConEnlaceAsync(usuario, cotizacion.Id, Fecha, enlace.TokenHash, Ct));

        var archivada = (await Cotizaciones().ObtenerAsync(usuario, cotizacion.Id, Ct))!;
        Assert.True(archivada.EstaArchivada);
        Assert.Equal(Fecha, archivada.ArchivadaEn);
        Assert.Equal(Fecha, archivada.ActualizadaEn);
        Assert.Null(archivada.Compartido);
        Assert.Null(await Compartidos().ObtenerAsync(enlace.TokenHash, Ct));
    }

    [Fact]
    public async Task NFR_007_07_LasVistasSeSumanAtomicamente()
    {
        var usuario = Usuario();
        var cotizacion = await GuardarCotizacion(usuario);
        var enlace = Enlace();
        await Compartidos().CrearAsync(usuario, cotizacion.Id, null, enlace, CompartirPersistenciaTests.Instantanea(), Ct);

        await Task.WhenAll(Enumerable.Range(0, 10).Select(i => Compartidos().RegistrarVistaAsync(enlace.TokenHash, Fecha.AddSeconds(i), Ct)));

        Assert.Equal(10, (await Compartidos().ObtenerAsync(enlace.TokenHash, Ct))!.Vistas);
        await Compartidos().RegistrarVistaAsync(new string('f', 64), Fecha, Ct);
        Assert.Empty(await Item("COMP#" + new string('f', 64), "COMP"));
    }
}
