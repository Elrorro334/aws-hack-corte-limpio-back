using System.Security.Cryptography;
using System.Text;
using CorteLimpio.Application.Catalogo.Personal;
using CorteLimpio.Application.Compartir;
using CorteLimpio.Application.Cotizaciones.CambiarArchivo;
using CorteLimpio.Application.Cotizaciones.CambiarCliente;
using CorteLimpio.Application.Tests.Catalogo.Personal;
using CorteLimpio.Application.Tests.Dobles;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Compartir;
using CorteLimpio.Domain.Cotizaciones;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CorteLimpio.Application.Tests.Compartir;

public sealed class CompartirHandlersTests
{
    private const string Id = "01JF000000000000007Q2M9XKD";
    private const string UsuarioA = "sub-usuario-a";
    private const string UsuarioB = "sub-usuario-b";
    private const string Cliente = "Constructora Norte";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly CotizacionesEnMemoria _cotizaciones = new();
    private readonly PerfilesEnMemoria _perfiles = new();
    private readonly UsuarioFijo _usuario = new(UsuarioA);
    private readonly RelojFijo _reloj = new();
    private readonly GeneradorTokenSecuencial _tokens = new();
    private readonly LoggerCapturado<CompartirHandler> _logCompartir = new();
    private readonly CompartidosEnMemoria _compartidos;

    public CompartirHandlersTests() => _compartidos = new CompartidosEnMemoria(_cotizaciones.Datos);

    private static Partida PartidaCompleta(string id, EspecificacionPartida? especificacion = null) =>
        CalculadoraCotizacion.CalcularPartida(id, especificacion ?? Especificaciones.Corrediza(), CatalogoPrueba.Crear());

    private Cotizacion Guardar(string? cliente = Cliente, IReadOnlyList<Partida>? partidas = null, string propietario = UsuarioA, string id = Id)
    {
        var lista = partidas ?? [PartidaCompleta("p-1")];
        var cotizacion = Cotizacion.CrearBorrador(
            id,
            propietario,
            cliente,
            "Dos ventanas para la oficina",
            lista,
            CalculadoraCotizacion.CalcularTotales(lista, 0.16m),
            _reloj.Ahora.AddHours(-1));
        _cotizaciones.Datos[(propietario, id)] = cotizacion;
        return cotizacion;
    }

    private void GuardarPerfil(int vigencia = 15, string usuario = UsuarioA)
    {
        var perfil = PerfilTaller.Crear("Aluminios Sánchez", "5512345678", "hola@taller.mx", "Puebla", vigencia, "Precios con IVA.", null, _reloj.Ahora);
        _perfiles.Datos[usuario] = perfil.Valor;
    }

    private CompartirHandler Compartir(ICatalogoEfectivo? catalogo = null) =>
        new(_cotizaciones, _perfiles, _compartidos, catalogo ?? new CatalogoFalso(), _tokens, _usuario, _reloj, _logCompartir);

    private Task<CorteLimpio.Domain.Comun.Result<CompartidoDto>> CompartirAsync(int? vigencia = null, bool nuevo = false, string? id = Id) =>
        Compartir().Handle(new CompartirCommand(id, vigencia, nuevo, "req-1"), Ct);

    private static string Hash(string texto) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(texto)));

    // ---------- Perfil ----------

    [Fact]
    public async Task CA_007_01_SinPerfilResponde404YAlGuardarDevuelveLoPorDefecto()
    {
        var obtener = new ObtenerPerfilHandler(_perfiles, _usuario);
        var guardar = new GuardarPerfilHandler(_perfiles, _usuario, _reloj);

        var antes = await obtener.Handle(new ObtenerPerfilQuery(), Ct);
        Assert.Equal("PERFIL_NO_ENCONTRADO", antes.Error!.Codigo);

        var guardado = await guardar.Handle(new GuardarPerfilCommand("  Taller Sur  ", null, null, null, null, null, null), Ct);
        Assert.True(guardado.EsExitoso);
        Assert.Equal(new PerfilTallerDto("Taller Sur", null, null, null, 15, null, PlantillaMensaje.PorDefecto, _reloj.Ahora), guardado.Valor);
        Assert.Equal(1, _perfiles.Guardados);

        var despues = await obtener.Handle(new ObtenerPerfilQuery(), Ct);
        Assert.Equal(guardado.Valor, despues.Valor);
    }

    [Fact]
    public async Task CA_007_02_PerfilInvalidoNoSeGuarda()
    {
        var guardar = new GuardarPerfilHandler(_perfiles, _usuario, _reloj);

        var resultado = await guardar.Handle(new GuardarPerfilCommand("Taller", null, null, null, null, null, "Hola {precio} {enlace}"), Ct);

        Assert.Equal("PARAMETROS_INVALIDOS", resultado.Error!.Codigo);
        Assert.Equal(0, _perfiles.Guardados);
        await Assert.ThrowsAsync<ArgumentNullException>(() => guardar.Handle(null!, Ct));
    }

    [Fact]
    public async Task PerfilCompletoSeDevuelveConTodosLosCampos()
    {
        var guardar = new GuardarPerfilHandler(_perfiles, _usuario, _reloj);

        var resultado = await guardar.Handle(
            new GuardarPerfilCommand("Aluminios Sánchez", "5512345678", "hola@taller.mx", "Puebla", 30, "Precios con IVA.", "Hola {cliente}: {enlace}"),
            Ct);

        Assert.Equal(
            new PerfilTallerDto("Aluminios Sánchez", "5512345678", "hola@taller.mx", "Puebla", 30, "Precios con IVA.", "Hola {cliente}: {enlace}", _reloj.Ahora),
            resultado.Valor);
        Assert.Same(_perfiles.Datos[UsuarioA], _perfiles.Datos[UsuarioA]);
        Assert.Throws<ArgumentNullException>(() => PerfilTallerDto.Desde(null!));
    }

    // ---------- Cliente ----------

    [Fact]
    public async Task CambiarClienteRecortaGuardaYActualizaLaFecha()
    {
        Guardar(cliente: null);
        var handler = new CambiarClienteHandler(_cotizaciones, _usuario, _reloj);

        var resultado = await handler.Handle(new CambiarClienteCommand(Id, "  Doña Mary  "), Ct);

        Assert.True(resultado.EsExitoso);
        Assert.Equal("Doña Mary", resultado.Valor.Cliente);
        Assert.Equal("Doña Mary", _cotizaciones.Datos[(UsuarioA, Id)].Cliente);
        Assert.Equal(_reloj.Ahora, _cotizaciones.Datos[(UsuarioA, Id)].ActualizadaEn);
        Assert.Equal(1, _cotizaciones.Actualizaciones);
    }

    [Theory]
    [InlineData("   ")]
    [InlineData("Cliente\u0007")]
    [InlineData(null)]
    public async Task CambiarClienteInvalidoNoEscribe(string? cliente)
    {
        Guardar();
        var handler = new CambiarClienteHandler(_cotizaciones, _usuario, _reloj);

        var resultado = await handler.Handle(new CambiarClienteCommand(Id, cliente), Ct);

        Assert.Equal("PARAMETROS_INVALIDOS", resultado.Error!.Codigo);
        Assert.Equal(0, _cotizaciones.Actualizaciones);
    }

    [Fact]
    public async Task CambiarClienteDeOtroUsuarioOIdInvalidoResponde404()
    {
        Guardar(propietario: UsuarioB);
        var handler = new CambiarClienteHandler(_cotizaciones, _usuario, _reloj);

        Assert.Equal("COTIZACION_NO_ENCONTRADA", (await handler.Handle(new CambiarClienteCommand(Id, "X"), Ct)).Error!.Codigo);
        Assert.Equal("COTIZACION_NO_ENCONTRADA", (await handler.Handle(new CambiarClienteCommand("no-es-ulid", "X"), Ct)).Error!.Codigo);
        Assert.Equal(1, _cotizaciones.Consultas);
        Assert.Equal(0, _cotizaciones.Actualizaciones);
        await Assert.ThrowsAsync<ArgumentNullException>(() => handler.Handle(null!, Ct));
    }

    [Fact]
    public async Task CambiarClienteDeArchivadaRespondeNoEditable()
    {
        var cotizacion = Guardar();
        cotizacion.Archivar(_reloj.Ahora);
        var handler = new CambiarClienteHandler(_cotizaciones, _usuario, _reloj);

        var resultado = await handler.Handle(new CambiarClienteCommand(Id, "Otro"), Ct);

        Assert.Equal("COTIZACION_NO_EDITABLE", resultado.Error!.Codigo);
        Assert.Equal(0, _cotizaciones.Actualizaciones);
    }

    [Fact]
    public async Task CambiarClienteSeVuelveAsiganarSiYaExiste()
    {
        var reloj = new RelojFijo { Ahora = new DateTimeOffset(2026, 12, 13, 8, 0, 0, TimeSpan.FromHours(-6)) };
        Guardar();
        var handler = new CambiarClienteHandler(_cotizaciones, _usuario, reloj);

        await handler.Handle(new CambiarClienteCommand(Id, "Nuevo"), Ct);

        Assert.Equal(TimeSpan.Zero, _cotizaciones.Datos[(UsuarioA, Id)].ActualizadaEn!.Value.Offset);
    }

    // ---------- Compartir ----------

    [Theory]
    [InlineData(0)]
    [InlineData(91)]
    public async Task VigenciaFueraDeRangoSeRechazaSinLeer(int dias)
    {
        Guardar();
        GuardarPerfil();

        var resultado = await CompartirAsync(dias);

        Assert.Equal("PARAMETROS_INVALIDOS", resultado.Error!.Codigo);
        Assert.Equal("La vigencia debe ser de 1 a 90 días.", resultado.Error.Mensaje);
        Assert.Equal(0, _cotizaciones.Consultas);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(90)]
    public async Task VigenciaEnLosBordesSeAcepta(int dias)
    {
        Guardar();
        GuardarPerfil();

        Assert.True((await CompartirAsync(dias)).EsExitoso);
    }

    [Fact]
    public async Task CompartirSinCotizacionDeOtroUsuarioOConIdInvalidoResponde404()
    {
        Guardar(propietario: UsuarioB);
        GuardarPerfil();

        Assert.Equal("COTIZACION_NO_ENCONTRADA", (await CompartirAsync()).Error!.Codigo);
        Assert.Equal("COTIZACION_NO_ENCONTRADA", (await CompartirAsync(id: "corto")).Error!.Codigo);
        Assert.Equal("COTIZACION_NO_ENCONTRADA", (await CompartirAsync(id: null)).Error!.Codigo);
        Assert.Empty(_compartidos.Publicos);
        await Assert.ThrowsAsync<ArgumentNullException>(() => Compartir().Handle(null!, Ct));
    }

    [Fact]
    public async Task CA_007_09_CompartirUnaArchivadaResponde409()
    {
        Guardar().Archivar(_reloj.Ahora);
        GuardarPerfil();

        var resultado = await CompartirAsync();

        Assert.Equal("COTIZACION_ARCHIVADA", resultado.Error!.Codigo);
        Assert.Empty(_compartidos.Publicos);
    }

    [Fact]
    public async Task CA_007_03_PendientesEnOrdenSinEscribirNada()
    {
        Guardar(
            cliente: null,
            partidas:
            [
                PartidaCompleta("p1", Especificaciones.Corrediza(altoMm: null)),
                PartidaCompleta("p2", Especificaciones.Corrediza(vidrio: "no_existe"))
            ]);

        var resultado = await CompartirAsync();

        Assert.Equal("COTIZACION_INCOMPLETA", resultado.Error!.Codigo);
        Assert.Equal(
            [
                new Pendiente(TipoPendiente.FaltaPerfilTaller),
                new Pendiente(TipoPendiente.FaltaCliente),
                new Pendiente(TipoPendiente.PartidaIncompleta, "p1"),
                new Pendiente(TipoPendiente.PartidaSinPrecio, "p2")
            ],
            resultado.Error.Pendientes!);
        Assert.Empty(_compartidos.Publicos);
        Assert.Equal(0, _compartidos.Escrituras);
        Assert.Empty(_logCompartir.Entradas);
    }

    [Fact]
    public async Task MasDeCincuentaPartidasRespondeDemasiadoGrande()
    {
        Guardar(partidas: [.. Enumerable.Range(1, 51).Select(i => PartidaCompleta($"p{i}"))]);
        GuardarPerfil();

        var resultado = await CompartirAsync();

        Assert.Equal("COTIZACION_DEMASIADO_GRANDE", resultado.Error!.Codigo);
        Assert.Empty(_compartidos.Publicos);
    }

    [Fact]
    public async Task CincuentaPartidasSeComparten()
    {
        Guardar(partidas: [.. Enumerable.Range(1, 50).Select(i => PartidaCompleta($"p{i}"))]);
        GuardarPerfil();

        Assert.True((await CompartirAsync()).EsExitoso);
    }

    [Fact]
    public async Task NFR_007_08_InstantaneaDe64KbOMasRespondeDemasiadoGrande()
    {
        var largo = new string('x', 1400);
        var catalogo = new CatalogoPrecios(
        [
            Material.Crear("claro_6mm", "Vidrio " + largo, CategoriaMaterial.Vidrio, Unidad.M2, Dinero.Mxn(450m)),
            Material.Crear("linea_2_natural", "Perfil " + largo, CategoriaMaterial.Perfil, Unidad.Ml, Dinero.Mxn(180m)),
            Material.Crear("ventana_corrediza", "Mano de obra", CategoriaMaterial.ManoObra, Unidad.Pieza, Dinero.Mxn(600m))
        ]);
        var partidas = Enumerable.Range(1, 50)
            .Select(i => CalculadoraCotizacion.CalcularPartida($"p{i}", Especificaciones.Corrediza(), catalogo))
            .ToList();
        Guardar(partidas: partidas);
        GuardarPerfil();

        var resultado = await Compartir(new CatalogoFalso(catalogo)).Handle(new CompartirCommand(Id, null, false, null), Ct);

        Assert.Equal("COTIZACION_DEMASIADO_GRANDE", resultado.Error!.Codigo);
        Assert.Empty(_compartidos.Publicos);
    }

    [Fact]
    public async Task CA_007_04_Y_CA_007_10_CreaElEnlaceConLaVigenciaDelPerfil()
    {
        var cotizacion = Guardar();
        GuardarPerfil(vigencia: 15);
        _reloj.Ahora = new DateTimeOffset(2026, 12, 14, 5, 30, 0, TimeSpan.Zero); // 13-dic 23:30 en CDMX

        var resultado = await CompartirAsync();

        Assert.True(resultado.EsExitoso);
        var dto = resultado.Valor;
        Assert.Equal(43, dto.Token.Length);
        Assert.Equal("/c/" + dto.Token, dto.Ruta);
        Assert.Equal(_reloj.Ahora, dto.CreadoEn);
        Assert.Equal(_reloj.Ahora, dto.InstantaneaEn);
        Assert.Equal(new DateTimeOffset(2026, 12, 28, 23, 59, 59, 999, TimeSpan.FromHours(-6)), dto.ExpiraEn);
        Assert.Equal(TimeSpan.Zero, dto.ExpiraEn.Offset);
        Assert.Equal(0, dto.Vistas);
        Assert.Null(dto.UltimaVistaEn);
        Assert.False(dto.Desactualizado);
        Assert.Equal(PlantillaMensaje.PorDefecto, dto.PlantillaMensaje);
        Assert.Equal("CL-7Q2M9XKD", dto.Folio);
        Assert.Equal(cotizacion.Totales.Total.Monto, dto.Total);
        Assert.Equal("MXN", dto.Moneda);

        var publico = Assert.Single(_compartidos.Publicos.Values);
        Assert.Equal(TokenCompartido.Hash(dto.Token), publico.TokenHash);
        Assert.Equal(new DateOnly(2026, 12, 28), publico.Instantanea.VigenteHasta);
        Assert.Equal(Cliente, publico.Instantanea.Cliente);
        Assert.Equal(dto.Token, _cotizaciones.Datos[(UsuarioA, Id)].Compartido!.Token);

        var (nivel, mensaje) = Assert.Single(_logCompartir.Entradas);
        Assert.Equal(LogLevel.Information, nivel);
        Assert.Contains("accion=compartir", mensaje, StringComparison.Ordinal);
        Assert.Contains($"usuarioHash={Hash(UsuarioA)}", mensaje, StringComparison.Ordinal);
        Assert.Contains($"enlace={publico.TokenHash[..8]} ", mensaje, StringComparison.Ordinal);
        Assert.Contains("solicitudId=req-1", mensaje, StringComparison.Ordinal);
        Assert.DoesNotContain(dto.Token, mensaje, StringComparison.Ordinal);
        Assert.DoesNotContain(publico.TokenHash, mensaje, StringComparison.Ordinal);
        Assert.DoesNotContain(Cliente, mensaje, StringComparison.Ordinal);
        Assert.DoesNotContain(UsuarioA + " ", mensaje, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LaVigenciaDelCuerpoGanaALaDelPerfil()
    {
        Guardar();
        GuardarPerfil(vigencia: 15);

        var resultado = await CompartirAsync(vigencia: 3);

        Assert.Equal(new DateOnly(2026, 12, 16), Assert.Single(_compartidos.Publicos.Values).Instantanea.VigenteHasta);
        Assert.Equal(new DateTimeOffset(2026, 12, 16, 23, 59, 59, 999, TimeSpan.FromHours(-6)), resultado.Valor.ExpiraEn);
    }

    [Fact]
    public async Task CA_007_06_CompartirDeNuevoConservaElTokenYReportaLasVistas()
    {
        Guardar();
        GuardarPerfil();
        var primero = (await CompartirAsync()).Valor;
        var hash = TokenCompartido.Hash(primero.Token);
        await _compartidos.RegistrarVistaAsync(hash, _reloj.Ahora.AddMinutes(5), Ct);
        _reloj.Ahora = _reloj.Ahora.AddHours(1);

        var segundo = await CompartirAsync(vigencia: 2);

        Assert.True(segundo.EsExitoso);
        Assert.Equal(primero.Token, segundo.Valor.Token);
        Assert.Equal(primero.CreadoEn, segundo.Valor.CreadoEn);
        Assert.Equal(_reloj.Ahora, segundo.Valor.InstantaneaEn);
        Assert.Equal(1, segundo.Valor.Vistas);
        Assert.Equal(_reloj.Ahora.AddMinutes(-55), segundo.Valor.UltimaVistaEn);
        Assert.Single(_compartidos.Publicos);
        Assert.Contains("accion=actualizar", _logCompartir.Mensajes.Last(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ActualizarSinItemPublicoDevuelveCeroVistas()
    {
        Guardar();
        GuardarPerfil();
        var primero = (await CompartirAsync()).Valor;
        _compartidos.QuitarAlActualizar = true;

        var segundo = await CompartirAsync();

        Assert.Equal(primero.Token, segundo.Valor.Token);
        Assert.Equal(0, segundo.Valor.Vistas);
        Assert.Null(segundo.Valor.UltimaVistaEn);
    }

    [Fact]
    public async Task CA_007_08_NuevoEnlaceRevocaElAnterior()
    {
        Guardar();
        GuardarPerfil();
        var primero = (await CompartirAsync()).Valor;

        var segundo = await CompartirAsync(nuevo: true);

        Assert.NotEqual(primero.Token, segundo.Valor.Token);
        Assert.False(_compartidos.Publicos.ContainsKey(TokenCompartido.Hash(primero.Token)));
        Assert.True(_compartidos.Publicos.ContainsKey(TokenCompartido.Hash(segundo.Valor.Token)));
        Assert.Equal(0, segundo.Valor.Vistas);
        Assert.Contains("accion=nuevo_enlace", _logCompartir.Mensajes.Last(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnEnlaceVencidoSeReemplazaPorUnoNuevo()
    {
        Guardar();
        GuardarPerfil(vigencia: 1);
        var primero = (await CompartirAsync()).Valor;
        _reloj.Ahora = primero.ExpiraEn;

        var segundo = await CompartirAsync();

        Assert.NotEqual(primero.Token, segundo.Valor.Token);
        Assert.Contains("accion=nuevo_enlace", _logCompartir.Mensajes.Last(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnEnlaceAunVigenteUnTickAntesSeActualiza()
    {
        Guardar();
        GuardarPerfil(vigencia: 1);
        var primero = (await CompartirAsync()).Valor;
        _reloj.Ahora = primero.ExpiraEn.AddTicks(-1);

        var segundo = await CompartirAsync();

        Assert.Equal(primero.Token, segundo.Valor.Token);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CA_007_15_ConflictoResponde409SinAuditar(bool yaCompartida)
    {
        Guardar();
        GuardarPerfil();
        if (yaCompartida)
        {
            await CompartirAsync();
            _logCompartir.Entradas.Clear();
        }

        _compartidos.ForzarConflicto = true;

        var resultado = await CompartirAsync(nuevo: yaCompartida);

        Assert.Equal("COTIZACION_EN_CONFLICTO", resultado.Error!.Codigo);
        Assert.Empty(_logCompartir.Entradas);
    }

    [Fact]
    public async Task ActualizarConConflictoResponde409()
    {
        Guardar();
        GuardarPerfil();
        await CompartirAsync();
        _compartidos.ForzarConflicto = true;

        Assert.Equal("COTIZACION_EN_CONFLICTO", (await CompartirAsync()).Error!.Codigo);
    }

    [Fact]
    public async Task UnTokenMalFormadoDelGeneradorDetieneLaOperacion()
    {
        Guardar();
        GuardarPerfil();
        var handler = new CompartirHandler(
            _cotizaciones, _perfiles, _compartidos, new CatalogoFalso(), new GeneradorFijo("corto"), _usuario, _reloj);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => handler.Handle(new CompartirCommand(Id, null, false, null), Ct));

        Assert.Equal("El generador devolvió un token con formato inválido.", error.Message);
        Assert.Empty(_compartidos.Publicos);
    }

    [Fact]
    public async Task SinLoggerYSinSolicitudTambienComparte()
    {
        Guardar();
        GuardarPerfil();
        var handler = new CompartirHandler(_cotizaciones, _perfiles, _compartidos, new CatalogoFalso(), _tokens, _usuario, _reloj);

        Assert.True((await handler.Handle(new CompartirCommand(Id, null, false, null), Ct)).EsExitoso);
    }

    // ---------- Consultar ----------

    private ObtenerCompartidoHandler Obtener() => new(_cotizaciones, _perfiles, _compartidos, _usuario, _reloj);

    [Fact]
    public async Task CA_007_06_ConsultaMarcaDesactualizadoTrasEditar()
    {
        var cotizacion = Guardar();
        GuardarPerfil();
        var compartido = (await CompartirAsync()).Valor;

        var vigente = await Obtener().Handle(new ObtenerCompartidoQuery(Id), Ct);
        Assert.False(vigente.Valor.Desactualizado);
        Assert.Equal(compartido.Token, vigente.Valor.Token);

        var actual = _cotizaciones.Datos[(UsuarioA, Id)];
        actual.ReemplazarPartidas(actual.Partidas, actual.Totales, _reloj.Ahora.AddMinutes(1));

        var editada = await Obtener().Handle(new ObtenerCompartidoQuery(Id), Ct);
        Assert.True(editada.Valor.Desactualizado);
        Assert.Equal(cotizacion.Totales.Total.Monto, editada.Valor.Total);
        Assert.Equal(PlantillaMensaje.PorDefecto, editada.Valor.PlantillaMensaje);
    }

    [Fact]
    public async Task ConsultaUsaLaPlantillaDelPerfilOLaPorDefectoSinPerfil()
    {
        Guardar();
        _perfiles.Datos[UsuarioA] = PerfilTaller.Crear("Taller", null, null, null, null, null, "Va: {enlace}", _reloj.Ahora).Valor;
        await CompartirAsync();

        Assert.Equal("Va: {enlace}", (await Obtener().Handle(new ObtenerCompartidoQuery(Id), Ct)).Valor.PlantillaMensaje);

        _perfiles.Datos.Clear();
        Assert.Equal(PlantillaMensaje.PorDefecto, (await Obtener().Handle(new ObtenerCompartidoQuery(Id), Ct)).Valor.PlantillaMensaje);
    }

    [Fact]
    public async Task ConsultaSinEnlaceVencidoOSinItemPublicoResponde404()
    {
        Guardar();
        GuardarPerfil(vigencia: 1);

        Assert.Equal("ENLACE_NO_ENCONTRADO", (await Obtener().Handle(new ObtenerCompartidoQuery(Id), Ct)).Error!.Codigo);

        var dto = (await CompartirAsync()).Valor;
        _reloj.Ahora = dto.ExpiraEn;
        Assert.Equal("ENLACE_NO_ENCONTRADO", (await Obtener().Handle(new ObtenerCompartidoQuery(Id), Ct)).Error!.Codigo);

        _reloj.Ahora = dto.ExpiraEn.AddTicks(-1);
        Assert.True((await Obtener().Handle(new ObtenerCompartidoQuery(Id), Ct)).EsExitoso);

        _compartidos.Publicos.Clear();
        Assert.Equal("ENLACE_NO_ENCONTRADO", (await Obtener().Handle(new ObtenerCompartidoQuery(Id), Ct)).Error!.Codigo);
    }

    [Fact]
    public async Task CA_007_16_OtroUsuarioNoConsultaNiRevocaElEnlace()
    {
        Guardar();
        GuardarPerfil();
        await CompartirAsync();
        _usuario.Id = UsuarioB;

        Assert.Equal("COTIZACION_NO_ENCONTRADA", (await Obtener().Handle(new ObtenerCompartidoQuery(Id), Ct)).Error!.Codigo);
        Assert.Equal("COTIZACION_NO_ENCONTRADA", (await Revocar().Handle(new RevocarCompartidoCommand(Id, null), Ct)).Error!.Codigo);
        Assert.Equal("COTIZACION_NO_ENCONTRADA", (await CompartirAsync()).Error!.Codigo);
        Assert.Single(_compartidos.Publicos);
        await Assert.ThrowsAsync<ArgumentNullException>(() => Obtener().Handle(null!, Ct));
    }

    // ---------- Revocar ----------

    private readonly LoggerCapturado<RevocarCompartidoHandler> _logRevocar = new();

    private RevocarCompartidoHandler Revocar() => new(_cotizaciones, _compartidos, _usuario, _logRevocar);

    [Fact]
    public async Task CA_007_07_RevocarQuitaElEnlaceYEsIdempotente()
    {
        Guardar();
        GuardarPerfil();
        var dto = (await CompartirAsync()).Valor;

        Assert.True((await Revocar().Handle(new RevocarCompartidoCommand(Id, "req-r"), Ct)).EsExitoso);
        Assert.Empty(_compartidos.Publicos);
        Assert.Null(_cotizaciones.Datos[(UsuarioA, Id)].Compartido);
        var (_, mensaje) = Assert.Single(_logRevocar.Entradas);
        Assert.Contains("accion=revocar", mensaje, StringComparison.Ordinal);
        Assert.Contains($"enlace={TokenCompartido.Hash(dto.Token)[..8]} ", mensaje, StringComparison.Ordinal);

        var escrituras = _compartidos.Escrituras;
        Assert.True((await Revocar().Handle(new RevocarCompartidoCommand(Id, null), Ct)).EsExitoso);
        Assert.Equal(escrituras, _compartidos.Escrituras);
        Assert.Single(_logRevocar.Entradas);
    }

    [Fact]
    public async Task RevocarConConflictoOSinCotizacion()
    {
        Guardar();
        GuardarPerfil();
        await CompartirAsync();
        _compartidos.ForzarConflicto = true;

        Assert.Equal("COTIZACION_EN_CONFLICTO", (await Revocar().Handle(new RevocarCompartidoCommand(Id, null), Ct)).Error!.Codigo);
        Assert.Empty(_logRevocar.Entradas);
        Assert.Equal("COTIZACION_NO_ENCONTRADA", (await Revocar().Handle(new RevocarCompartidoCommand("x", null), Ct)).Error!.Codigo);
        await Assert.ThrowsAsync<ArgumentNullException>(() => Revocar().Handle(null!, Ct));
        Assert.True((await new RevocarCompartidoHandler(_cotizaciones, new CompartidosEnMemoria(_cotizaciones.Datos), _usuario)
            .Handle(new RevocarCompartidoCommand(Id, null), Ct)).EsExitoso);
    }

    // ---------- Lectura pública ----------

    private readonly LoggerCapturado<LeerPublicaHandler> _logPublico = new();

    private LeerPublicaHandler Leer() => new(_compartidos, _reloj, _logPublico);

    [Fact]
    public async Task CA_007_05_LecturaPublicaSumaUnaVistaYAudita()
    {
        Guardar();
        GuardarPerfil();
        var dto = (await CompartirAsync()).Valor;
        var hash = TokenCompartido.Hash(dto.Token);

        var resultado = await Leer().Handle(new LeerPublicaQuery(dto.Token), Ct);

        Assert.True(resultado.EsExitoso);
        Assert.Equal("CL-7Q2M9XKD", resultado.Valor.Folio);
        Assert.Equal(1, _compartidos.Publicos[hash].Vistas);
        Assert.Equal(_reloj.Ahora, _compartidos.Publicos[hash].UltimaVistaEn);
        var (nivel, mensaje) = Assert.Single(_logPublico.Entradas);
        Assert.Equal(LogLevel.Information, nivel);
        Assert.Contains("accion=vista_publica usuarioHash=publico", mensaje, StringComparison.Ordinal);
        Assert.Contains("solicitudId=sin-solicitud", mensaje, StringComparison.Ordinal);
        Assert.DoesNotContain(dto.Token, mensaje, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("corto")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public async Task CA_007_07_TokenMalFormadoResponde404SinLeer(string? token)
    {
        var resultado = await Leer().Handle(new LeerPublicaQuery(token), Ct);

        Assert.Equal("ENLACE_NO_DISPONIBLE", resultado.Error!.Codigo);
        Assert.Equal(0, _compartidos.Lecturas);
        Assert.Empty(_logPublico.Entradas);
    }

    [Fact]
    public async Task CA_007_07_InexistenteYVencidoResponden404Iguales()
    {
        Guardar();
        GuardarPerfil(vigencia: 1);
        var dto = (await CompartirAsync()).Valor;

        var inexistente = await Leer().Handle(new LeerPublicaQuery(new string('A', 43)), Ct);
        _reloj.Ahora = dto.ExpiraEn;
        var vencido = await Leer().Handle(new LeerPublicaQuery(dto.Token), Ct);
        _reloj.Ahora = dto.ExpiraEn.AddTicks(-1);
        var vigente = await Leer().Handle(new LeerPublicaQuery(dto.Token), Ct);

        Assert.Equal(inexistente.Error, vencido.Error);
        Assert.Equal("ENLACE_NO_DISPONIBLE", vencido.Error!.Codigo);
        Assert.True(vigente.EsExitoso);
        Assert.Equal(1, _compartidos.Publicos[TokenCompartido.Hash(dto.Token)].Vistas);
        await Assert.ThrowsAsync<ArgumentNullException>(() => Leer().Handle(null!, Ct));
    }

    [Fact]
    public async Task NFR_007_07_SiFallaElContadorLaLecturaSigueYSeAdvierte()
    {
        Guardar();
        GuardarPerfil();
        var dto = (await CompartirAsync()).Valor;
        _compartidos.FallarVista = true;

        var resultado = await Leer().Handle(new LeerPublicaQuery(dto.Token), Ct);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(2, _logPublico.Entradas.Count);
        var (nivel, mensaje) = _logPublico.Entradas[0];
        Assert.Equal(LogLevel.Warning, nivel);
        Assert.Equal($"No se pudo registrar la vista del enlace {TokenCompartido.Hash(dto.Token)[..8]}.", mensaje);
        Assert.True((await new LeerPublicaHandler(_compartidos, _reloj).Handle(new LeerPublicaQuery(dto.Token), Ct)).EsExitoso);
    }

    [Fact]
    public async Task LaCancelacionDelContadorNoSeTraga()
    {
        Guardar();
        GuardarPerfil();
        var dto = (await CompartirAsync()).Valor;
        _compartidos.CancelarVista = true;

        await Assert.ThrowsAsync<OperationCanceledException>(() => Leer().Handle(new LeerPublicaQuery(dto.Token), Ct));
    }

    // ---------- Archivar con enlace ----------

    [Fact]
    public async Task CA_007_09_ArchivarRevocaElEnlaceEnLaMismaOperacion()
    {
        Guardar();
        GuardarPerfil();
        var dto = (await CompartirAsync()).Valor;
        var handler = new CambiarArchivoHandler(_cotizaciones, _compartidos, _usuario, _reloj, new LoggerCapturado<CambiarArchivoHandler>());

        var resultado = await handler.Handle(new CambiarArchivoCommand(Id, true, null), Ct);

        Assert.True(resultado.EsExitoso);
        Assert.True(resultado.Valor.Archivada);
        Assert.Empty(_compartidos.Publicos);
        var guardada = _cotizaciones.Datos[(UsuarioA, Id)];
        Assert.Null(guardada.Compartido);
        Assert.Equal(_reloj.Ahora, guardada.ArchivadaEn);
        Assert.Equal(_reloj.Ahora, guardada.ActualizadaEn);
        Assert.Equal(0, _cotizaciones.CambiosArchivo);
        Assert.Equal("ENLACE_NO_DISPONIBLE", (await Leer().Handle(new LeerPublicaQuery(dto.Token), Ct)).Error!.Codigo);
    }

    [Fact]
    public async Task ArchivarConEnlaceEnConflictoResponde409()
    {
        Guardar();
        GuardarPerfil();
        await CompartirAsync();
        _compartidos.ForzarConflicto = true;
        var handler = new CambiarArchivoHandler(_cotizaciones, _compartidos, _usuario, _reloj, new LoggerCapturado<CambiarArchivoHandler>());

        var resultado = await handler.Handle(new CambiarArchivoCommand(Id, true, null), Ct);

        Assert.Equal("COTIZACION_EN_CONFLICTO", resultado.Error!.Codigo);
        Assert.Single(_compartidos.Publicos);
    }

    // ---------- Auditoría ----------

    [Fact]
    public void AuditoriaValidaArgumentosYRespetaElNivel()
    {
        var logger = new LoggerCapturado<CompartirHandler>();
        var hash = new string('a', 64);

        Assert.Throws<ArgumentNullException>(() => AuditoriaCompartir.Registrar(null!, "x", null, hash, null));
        Assert.Throws<ArgumentNullException>(() => AuditoriaCompartir.Registrar(logger, "x", null, null!, null));

        logger.Habilitado = false;
        AuditoriaCompartir.Registrar(logger, "x", "u", hash, "s");
        Assert.Empty(logger.Entradas);

        logger.Habilitado = true;
        AuditoriaCompartir.Registrar(logger, "revocar", "u", hash, "  ");
        Assert.Equal(
            $"Auditoría compartir: accion=revocar usuarioHash={Hash("u")} enlace=aaaaaaaa solicitudId=sin-solicitud",
            Assert.Single(logger.Mensajes));
    }

    private sealed class GeneradorFijo(string token) : CorteLimpio.Application.Abstractions.Puertos.IGeneradorToken
    {
        public string Generar() => token;
    }
}
