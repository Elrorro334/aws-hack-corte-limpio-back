using System.Globalization;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Cotizaciones.BuscarCotizaciones;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Application.Cotizaciones.ObtenerResumen;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Cotizaciones;
using CorteLimpio.Infrastructure.Persistencia;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace CorteLimpio.Infrastructure.Tests.Persistencia;

public sealed class BusquedaResumenDynamoLocalTests(DynamoDbLocal dynamoLocal) : IClassFixture<DynamoDbLocal>
{
    private const string MotivoOmision = "Define DYNAMODB_LOCAL_URL para correr contra DynamoDB Local (en CI es obligatorio).";
    private static readonly TimeZoneInfo Cdmx = ZonaHoraria.CiudadMexico;
    private static readonly DateTimeOffset Ahora = new(2026, 12, 13, 18, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task NFR_005_04_RangoDeFechasConsultaConBetweenYEnOrdenDescendente()
    {
        var repo = Repositorio();
        var usuario = Usuario();
        var noviembre = IdDelDia(new DateOnly(2026, 11, 30), 1, ultimoMilisegundo: true);
        var diciembre1 = IdDelDia(new DateOnly(2026, 12, 1), 1);
        var diciembre2 = IdDelDia(new DateOnly(2026, 12, 2), 1);
        var diciembre3 = IdDelDia(new DateOnly(2026, 12, 3), 1);
        foreach (var id in new[] { noviembre, diciembre1, diciembre2, diciembre3 })
        {
            await repo.AgregarAsync(Crear(id, usuario), Ct);
        }

        var rango = RangoUlid.Para(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 2), Cdmx);
        var lectura = await repo.LeerAsync(usuario, rango, null, 10, Ct);

        Assert.Equal([diciembre2, diciembre1], lectura.Elementos.Select(c => c.Id));
        Assert.Null(lectura.UltimoIdEvaluado);

        var todo = await repo.LeerAsync(usuario, null, null, 10, Ct);
        Assert.Equal([diciembre3, diciembre2, diciembre1, noviembre], todo.Elementos.Select(c => c.Id));
    }

    [Fact]
    public async Task LecturaPaginadaContinuaDesdeElUltimoEvaluado()
    {
        var repo = Repositorio();
        var usuario = Usuario();
        var ids = Enumerable.Range(1, 5).Select(n => IdDelDia(new DateOnly(2026, 12, 5), n)).ToList();
        foreach (var id in ids)
        {
            await repo.AgregarAsync(Crear(id, usuario), Ct);
        }

        var primera = await repo.LeerAsync(usuario, null, null, 2, Ct);
        var segunda = await repo.LeerAsync(usuario, null, primera.UltimoIdEvaluado, 2, Ct);
        var tercera = await repo.LeerAsync(usuario, null, segunda.UltimoIdEvaluado, 2, Ct);

        Assert.Equal([ids[4], ids[3]], primera.Elementos.Select(c => c.Id));
        Assert.Equal(ids[3], primera.UltimoIdEvaluado);
        Assert.Equal([ids[2], ids[1]], segunda.Elementos.Select(c => c.Id));
        Assert.Equal([ids[0]], tercera.Elementos.Select(c => c.Id));
        Assert.Null(tercera.UltimoIdEvaluado);
        Assert.All(primera.Elementos, c => Assert.Equal(usuario, c.PropietarioId));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.LeerAsync(usuario, null, null, 0, Ct));
    }

    [Fact]
    public async Task CA_005_07_ElCursorNoCambiaLaParticion()
    {
        var repo = Repositorio();
        var usuarioA = Usuario();
        var usuarioB = Usuario();
        var idB = IdDelDia(new DateOnly(2026, 12, 4), 1);
        await repo.AgregarAsync(Crear(idB, usuarioB, cliente: "Sra. Martínez"), Ct);

        var lectura = await repo.LeerAsync(usuarioA, null, "7ZZZZZZZZZZZZZZZZZZZZZZZZZ", 10, Ct);

        Assert.Empty(lectura.Elementos);
        var resultado = await Busqueda(repo, usuarioA).Handle(new BuscarCotizacionesQuery(Q: "martinez"), Ct);
        Assert.Empty(resultado.Valor.Cotizaciones);
    }

    [Fact]
    public async Task CA_005_01_CA_005_03_BusquedaDeTextoYFechasContraDynamoDbLocal()
    {
        var repo = Repositorio();
        var usuario = Usuario();
        var finNoviembre = IdDelDia(new DateOnly(2026, 11, 30), 1, ultimoMilisegundo: true);
        var inicioDiciembre = IdDelDia(new DateOnly(2026, 12, 1), 1);
        await repo.AgregarAsync(Crear(finNoviembre, usuario, cliente: "Sra. Martínez"), Ct);
        await repo.AgregarAsync(Crear(inicioDiciembre, usuario, cliente: "Sra. Martínez"), Ct);
        await repo.AgregarAsync(Crear(IdDelDia(new DateOnly(2026, 12, 2), 1), usuario, descripcion: "Cancel de baño"), Ct);

        var handler = Busqueda(repo, usuario);
        var porTexto = await handler.Handle(new BuscarCotizacionesQuery(Q: "MARTINEZ"), Ct);
        var porFecha = await handler.Handle(new BuscarCotizacionesQuery(Q: "martínez", Desde: "2026-12-01"), Ct);
        var porDescripcion = await handler.Handle(new BuscarCotizacionesQuery(Q: "cancel de bano"), Ct);

        Assert.Equal(2, porTexto.Valor.Cotizaciones.Count);
        Assert.Equal([inicioDiciembre], porFecha.Valor.Cotizaciones.Select(c => c.Id));
        Assert.Single(porDescripcion.Valor.Cotizaciones);
    }

    [Fact]
    public async Task CA_005_06_TopeDeDiezLecturasYCursorTerminaLaRevision()
    {
        var repo = Repositorio();
        var usuario = Usuario();
        var buscada = IdDelDia(new DateOnly(2026, 12, 1), 1);
        await repo.AgregarAsync(Crear(buscada, usuario, cliente: "Poco Frecuente"), Ct);
        for (var n = 2; n <= 60; n++)
        {
            await repo.AgregarAsync(Crear(IdDelDia(new DateOnly(2026, 12, 1), n), usuario, cliente: "Otro"), Ct);
        }

        var limites = new LimitesRecorrido(10, 5, 5);
        dynamoLocal.Cliente!.ReiniciarConteo();
        var primera = (await Busqueda(repo, usuario, limites).Handle(new BuscarCotizacionesQuery(Q: "frecuente"), Ct)).Valor;

        Assert.Equal(10, dynamoLocal.Cliente.Consultas);
        Assert.Empty(primera.Cotizaciones);
        Assert.False(primera.RevisionCompleta);
        Assert.NotNull(primera.SiguienteCursor);

        var segunda = (await Busqueda(repo, usuario, limites)
            .Handle(new BuscarCotizacionesQuery(Q: "frecuente", Cursor: primera.SiguienteCursor), Ct)).Valor;

        Assert.Equal([buscada], segunda.Cotizaciones.Select(c => c.Id));
        Assert.True(segunda.RevisionCompleta);
        Assert.Null(segunda.SiguienteCursor);
    }

    [Fact]
    public async Task CA_005_09_CA_005_10_ResumenConTotalesGuardadosYArchivado()
    {
        var repo = Repositorio();
        var usuario = Usuario();
        decimal[] totalesMes = [10000.10m, 15000.20m, 9999.70m, 10000.00m];
        for (var n = 1; n <= 12; n++)
        {
            var delMes = n <= totalesMes.Length;
            var dia = delMes ? new DateOnly(2026, 12, 2) : new DateOnly(2026, 11, 15);
            await repo.AgregarAsync(
                Crear(IdDelDia(dia, n), usuario, total: delMes ? totalesMes[n - 1] : 800m, pendientes: n is 5 or 6 or 7, dia: dia),
                Ct);
        }

        var archivadaUno = IdDelDia(new DateOnly(2026, 12, 3), 1);
        var archivadaDos = IdDelDia(new DateOnly(2026, 12, 3), 2);
        await repo.AgregarAsync(Crear(archivadaUno, usuario, total: 500m, dia: new DateOnly(2026, 12, 3)), Ct);
        await repo.AgregarAsync(Crear(archivadaDos, usuario, total: 500m, dia: new DateOnly(2026, 12, 3)), Ct);
        await repo.GuardarArchivoAsync(usuario, archivadaUno, Ahora, Ahora, Ct);
        await repo.GuardarArchivoAsync(usuario, archivadaDos, Ahora, Ahora, Ct);

        var resumen = (await Resumen(repo, usuario).Handle(new ObtenerResumenQuery(), Ct)).Valor;

        Assert.Equal(12, resumen.Activas);
        Assert.Equal(2, resumen.Archivadas);
        Assert.Equal(3, resumen.PorCompletar);
        Assert.Equal(new ResumenMensual("2026-12", 4, 45000.00m, Dinero.MonedaMxn), resumen.Mes);
        Assert.True(resumen.Completo);

        await repo.GuardarArchivoAsync(usuario, archivadaUno, null, Ahora, Ct);
        var restaurado = (await Resumen(repo, usuario).Handle(new ObtenerResumenQuery(), Ct)).Valor;
        Assert.Equal(45500.00m, restaurado.Mes.TotalCotizado);
        Assert.Equal(5, restaurado.Mes.Cotizaciones);
    }

    [Fact]
    public async Task CA_005_11_ResumenQueExcedeElTopeNoEsCompleto()
    {
        var repo = Repositorio();
        var usuario = Usuario();
        for (var n = 1; n <= 21; n++)
        {
            await repo.AgregarAsync(Crear(IdDelDia(new DateOnly(2026, 12, 1), n), usuario), Ct);
        }

        dynamoLocal.Cliente!.ReiniciarConteo();
        var resumen = (await Resumen(repo, usuario, new LimitesRecorrido(10, 2, 2)).Handle(new ObtenerResumenQuery(), Ct)).Valor;

        Assert.False(resumen.Completo);
        Assert.Equal(20, resumen.Activas);
        Assert.Equal(10, dynamoLocal.Cliente.Consultas);
    }

    [Fact]
    public async Task CA_005_12_UsuarioNuevoEnCeros()
    {
        var repo = Repositorio();

        var resumen = (await Resumen(repo, Usuario()).Handle(new ObtenerResumenQuery(), Ct)).Valor;

        Assert.Equal(new ResumenCotizaciones(0, 0, 0, new ResumenMensual("2026-12", 0, 0m, Dinero.MonedaMxn), true), resumen);
    }

    private DynamoCotizacionRepository Repositorio()
    {
        Assert.SkipUnless(dynamoLocal.Disponible, MotivoOmision);
        var opciones = Datos.Opciones().Value;
        opciones.TableName = dynamoLocal.Tabla;
        return new DynamoCotizacionRepository(dynamoLocal.Cliente!, Options.Create(opciones));
    }

    private static BuscarCotizacionesHandler Busqueda(ICotizacionRepository repo, string usuario, LimitesRecorrido? limites = null) =>
        new(repo, new UsuarioPrueba(usuario), new Reloj(), limites ?? LimitesRecorrido.PorDefecto, NullLogger<BuscarCotizacionesHandler>.Instance);

    private static ObtenerResumenHandler Resumen(ICotizacionRepository repo, string usuario, LimitesRecorrido? limites = null) =>
        new(repo, new UsuarioPrueba(usuario), new Reloj(), limites ?? LimitesRecorrido.PorDefecto);

    private static string Usuario() => $"usuario-{Guid.NewGuid():N}";

    private static string IdDelDia(DateOnly dia, int numero, bool ultimoMilisegundo = false)
    {
        var prefijo = ultimoMilisegundo ? RangoUlid.MaximoDelDia(dia, Cdmx) : RangoUlid.MinimoDelDia(dia, Cdmx);
        return prefijo[..10] + numero.ToString("D16", CultureInfo.InvariantCulture);
    }

    private static Cotizacion Crear(
        string id,
        string propietario,
        string? cliente = null,
        string descripcion = "Ventana corrediza",
        decimal total = 100m,
        bool pendientes = false,
        DateOnly? dia = null)
    {
        var catalogo = Datos.Catalogo();
        var partidas = new List<Partida> { CalculadoraCotizacion.CalcularPartida("P1", Especificacion(1200), catalogo) };
        if (pendientes)
        {
            partidas.Add(CalculadoraCotizacion.CalcularPartida("P2", Especificacion(null), catalogo));
        }

        var creada = dia is { } d
            ? new DateTimeOffset(d.ToDateTime(new TimeOnly(12, 0)), TimeSpan.FromHours(-6))
            : Ahora;
        var totales = new Totales(Dinero.Mxn(total), 0m, Dinero.Cero, Dinero.Mxn(total));
        return Cotizacion.CrearBorrador(id, propietario, cliente, descripcion, partidas, totales, creada);
    }

    private static EspecificacionPartida Especificacion(int? altoMm) => new(
        TipoPieza.VentanaCorrediza,
        Medida.EnMilimetros(1500).Valor,
        altoMm is null ? null : Medida.EnMilimetros(altoMm.Value).Valor,
        1,
        "linea_2",
        "natural",
        "claro_6mm",
        null,
        []);

    private sealed class UsuarioPrueba(string id) : IUsuarioActual
    {
        public string Id { get; } = id;
    }

    private sealed class Reloj : IReloj
    {
        public DateTimeOffset Ahora => BusquedaResumenDynamoLocalTests.Ahora;
    }
}
