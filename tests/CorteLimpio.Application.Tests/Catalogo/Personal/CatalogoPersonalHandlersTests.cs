using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Catalogo.ObtenerCatalogo;
using CorteLimpio.Application.Catalogo.Personal;
using CorteLimpio.Application.Cotizaciones.GenerarBorrador;
using CorteLimpio.Application.Tests.Dobles;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Catalogo.Personal;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Cotizaciones;
using Xunit;

namespace CorteLimpio.Application.Tests.Catalogo.Personal;

public sealed class CatalogoPersonalHandlersTests
{
    private const string UsuarioA = "sub-usuario-a";
    private const string UsuarioB = "sub-usuario-b";

    private readonly CatalogoFalso _base = new();
    private readonly CapaPersonalEnMemoria _capa = new();
    private readonly UsuarioFijo _usuario = new(UsuarioA);
    private readonly RelojFijo _reloj = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private CatalogoEfectivo Efectivo(LoggerCapturado<CatalogoEfectivo>? logger = null) => new(_base, _capa, _usuario, logger);

    private CrearMaterialHandler Crear(LoggerCapturado<CrearMaterialHandler>? logger = null) =>
        new(Efectivo(), _capa, _usuario, _reloj, logger);

    private ActualizarMaterialHandler Actualizar(LoggerCapturado<ActualizarMaterialHandler>? logger = null) =>
        new(_base, _capa, _usuario, _reloj, logger);

    private BorrarMaterialHandler Borrar(LoggerCapturado<BorrarMaterialHandler>? logger = null) => new(_capa, _usuario, logger);

    private async Task<CatalogoDto> CatalogoDe(string usuario)
    {
        var anterior = _usuario.Id;
        _usuario.Id = usuario;
        var resultado = await new ObtenerCatalogoHandler(Efectivo()).Handle(new ObtenerCatalogoQuery(), Ct);
        _usuario.Id = anterior;
        return resultado.Valor;
    }

    private static CrearMaterialCommand Vidrio(string? nombre = "Filtrasol 6 mm", decimal? precio = 700m) =>
        new CrearMaterialCommand("vidrio", nombre, null, null, precio, "req-1");

    private static CrearMaterialCommand Perfil(string? linea = "Eurovent 35", string? acabado = "Negro", decimal? precio = 365m, string? nombre = null) =>
        new CrearMaterialCommand("perfil", nombre, linea, acabado, precio, "req-1");

    private static RegistroPersonal Propio(CategoriaMaterial categoria, string clave, decimal precio, bool activo = true) =>
        RegistroPersonal.Propio(categoria, clave, $"Material {clave.Replace('_', ' ')}", Dinero.Mxn(precio), activo,
            categoria == CategoriaMaterial.Perfil ? "Linea" : null, categoria == CategoriaMaterial.Perfil ? "x" : null,
            new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task CA_006_01_UsuarioNuevoRecibeElCatalogoBaseCompleto()
    {
        var catalogo = await CatalogoDe(UsuarioA);

        Assert.Equal(["claro_6mm", "linea_2_natural", "cancel_bano", "ventana_corrediza"], catalogo.Materiales.Select(m => m.Clave));
    }

    [Fact]
    public async Task FR_006_04_CreaVidrioPropioConUnidadM2()
    {
        var log = new LoggerCapturado<CrearMaterialHandler>();

        var resultado = await Crear(log).Handle(Vidrio(), Ct);

        var material = resultado.Valor;
        Assert.Equal("filtrasol_6_mm", material.Clave);
        Assert.Equal("Filtrasol 6 mm", material.Nombre);
        Assert.Equal("vidrio", material.Categoria);
        Assert.Equal("m2", material.Unidad);
        Assert.Equal(700m, material.PrecioUnitario);
        Assert.Equal("MXN", material.Moneda);
        Assert.Equal("propio", material.Origen);
        Assert.True(material.Activo);
        Assert.Null(material.PrecioBase);
        Assert.Equal(_reloj.Ahora, material.ActualizadoEn);
        Assert.Single(_capa.De(UsuarioA));
        var mensaje = Assert.Single(log.Mensajes);
        Assert.Contains("accion=crear", mensaje, StringComparison.Ordinal);
        Assert.Contains("categoria=vidrio", mensaje, StringComparison.Ordinal);
        Assert.Contains("solicitudId=req-1", mensaje, StringComparison.Ordinal);
        Assert.DoesNotContain("Filtrasol", mensaje, StringComparison.Ordinal);
        Assert.DoesNotContain("700", mensaje, StringComparison.Ordinal);
        Assert.DoesNotContain(UsuarioA, mensaje, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FR_006_05_CreaPerfilConClaveDeLineaYAcabadoYNombrePorDefecto()
    {
        var material = (await Crear().Handle(Perfil(), Ct)).Valor;

        Assert.Equal("eurovent_35_negro", material.Clave);
        Assert.Equal("Línea Eurovent 35 Negro", material.Nombre);
        Assert.Equal("ml", material.Unidad);
        Assert.Equal("Eurovent 35", material.Linea);
        Assert.Equal("Negro", material.Acabado);
    }

    [Fact]
    public async Task PerfilConNombrePropioLoConserva()
    {
        var material = (await Crear().Handle(Perfil(nombre: " Euro negro "), Ct)).Valor;

        Assert.Equal("Euro negro", material.Nombre);
    }

    [Fact]
    public void NombrePorDefectoSeRecortaA60()
    {
        var nombre = CrearMaterialHandler.NombrePorDefecto(new string('a', 40), new string('b', 40));

        Assert.Equal(60, nombre.Length);
        Assert.StartsWith("Línea ", nombre, StringComparison.Ordinal);
        Assert.Equal("Línea x y", CrearMaterialHandler.NombrePorDefecto("x", "y"));
        Assert.Equal("Línea " + new string('a', 53), CrearMaterialHandler.NombrePorDefecto(new string('a', 53), "b"));
    }

    [Fact]
    public async Task CA_006_05_ClaveBaseExistenteEsDuplicado()
    {
        var resultado = await Crear().Handle(Vidrio("Claro 6mm"), Ct);

        Assert.Equal("MATERIAL_DUPLICADO", resultado.Error!.Codigo);
        Assert.Equal(TipoError.Conflicto, resultado.Error.Tipo);
        Assert.Equal(0, _capa.Escrituras);
    }

    [Fact]
    public async Task FR_006_06_PropioRepetidoEsDuplicado()
    {
        await Crear().Handle(Perfil(), Ct);

        var resultado = await Crear().Handle(Perfil(linea: "eurovent  35", acabado: "NEGRO"), Ct);

        Assert.Equal("MATERIAL_DUPLICADO", resultado.Error!.Codigo);
        Assert.Equal(1, _capa.Escrituras);
    }

    [Fact]
    public async Task CreacionConcurrenteQuePierdeLaCondicionEsDuplicado()
    {
        var resultado = await new CrearMaterialHandler(new CatalogoFalso(), _capa, _usuario, _reloj).Handle(Vidrio(), Ct);
        Assert.True(resultado.EsExitoso);

        var otraVez = await new CrearMaterialHandler(new CatalogoFalso(), _capa, _usuario, _reloj).Handle(Vidrio(), Ct);

        Assert.Equal("MATERIAL_DUPLICADO", otraVez.Error!.Codigo);
    }

    [Fact]
    public async Task CA_006_06_ManoDeObraNoSeCrea()
    {
        var resultado = await Crear().Handle(new CrearMaterialCommand("mano_obra", "Instalación", null, null, 100m, null), Ct);

        Assert.Equal("CATEGORIA_NO_PERMITIDA", resultado.Error!.Codigo);
        Assert.Equal(TipoError.Validacion, resultado.Error.Tipo);
    }

    public static TheoryData<CrearMaterialCommand> Invalidos() =>
    [
        new CrearMaterialCommand("x", "Vidrio", null, null, 1m, null),
        new CrearMaterialCommand(null, "Vidrio", null, null, 1m, null),
        Vidrio(precio: 0m),
        Vidrio(precio: 1_000_000m),
        Vidrio(precio: 10.001m),
        Vidrio(precio: null),
        Vidrio("A"),
        Vidrio(new string('a', 61)),
        Vidrio("<script>"),
        Vidrio("Vidrio 😀"),
        Vidrio(null),
        Vidrio("()"),
        new CrearMaterialCommand("vidrio", "Vidrio claro", "Linea", null, 1m, null),
        new CrearMaterialCommand("vidrio", "Vidrio claro", null, "Negro", 1m, null),
        Perfil(acabado: null),
        Perfil(linea: null),
        Perfil(linea: new string('a', 41)),
        Perfil(acabado: "<b>"),
        Perfil(linea: "()"),
        Perfil(acabado: "()"),
        Perfil(nombre: "x")
    ];

    [Theory]
    [MemberData(nameof(Invalidos))]
    public async Task CA_006_11_EntradasInvalidasNoEscriben(CrearMaterialCommand command)
    {
        var resultado = await Crear().Handle(command, Ct);

        Assert.Equal("PARAMETROS_INVALIDOS", resultado.Error!.Codigo);
        Assert.Equal(0, _capa.Escrituras);
        Assert.Equal(0, _base.Lecturas);
    }

    [Fact]
    public async Task CA_006_12_ConDoscientosPropiosElSiguienteEsLimite()
    {
        for (var i = 0; i < 200; i++)
        {
            _capa.Sembrar(UsuarioA, Propio(CategoriaMaterial.Vidrio, $"v{i}", 1m));
        }

        var resultado = await Crear().Handle(Vidrio(), Ct);

        Assert.Equal("LIMITE_MATERIALES", resultado.Error!.Codigo);
        Assert.Contains("200", resultado.Error.Mensaje, StringComparison.Ordinal);
        Assert.Equal(0, _capa.Escrituras);

        _capa.Datos.Remove((UsuarioA, CategoriaMaterial.Vidrio, "v0"));
        Assert.True((await Crear().Handle(Vidrio(), Ct)).EsExitoso);
    }

    [Fact]
    public async Task CA_006_02_AjusteDeAEsInvisibleParaB()
    {
        var log = new LoggerCapturado<ActualizarMaterialHandler>();

        var resultado = await Actualizar(log).Handle(new ActualizarMaterialCommand("vidrio", "claro_6mm", 520.50m, null, null, "req-2"), Ct);

        var material = resultado.Valor;
        Assert.Equal("ajustado", material.Origen);
        Assert.Equal(520.50m, material.PrecioUnitario);
        Assert.Equal(450m, material.PrecioBase);
        Assert.Equal(_reloj.Ahora, material.ActualizadoEn);
        Assert.Equal(520.50m, (await CatalogoDe(UsuarioA)).Materiales.Single(m => m.Clave == "claro_6mm").PrecioUnitario);
        Assert.Equal(450m, (await CatalogoDe(UsuarioB)).Materiales.Single(m => m.Clave == "claro_6mm").PrecioUnitario);
        Assert.Empty(_capa.De(UsuarioB));
        var mensaje = Assert.Single(log.Mensajes);
        Assert.Contains("accion=ajustar", mensaje, StringComparison.Ordinal);
        Assert.DoesNotContain("520", mensaje, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FR_006_08_DesactivarYReactivarUnBase()
    {
        var log = new LoggerCapturado<ActualizarMaterialHandler>();

        var desactivado = (await Actualizar(log).Handle(new ActualizarMaterialCommand("perfil", "linea_2_natural", null, false, null, null), Ct)).Valor;

        Assert.False(desactivado.Activo);
        Assert.Equal(180m, desactivado.PrecioUnitario);
        Assert.Equal("ajustado", desactivado.Origen);
        Assert.DoesNotContain((await CatalogoDe(UsuarioA)).Materiales, m => m.Clave == "linea_2_natural");

        var reactivado = (await Actualizar(log).Handle(new ActualizarMaterialCommand("perfil", "linea_2_natural", null, true, null, null), Ct)).Valor;

        Assert.True(reactivado.Activo);
        Assert.Equal("base", reactivado.Origen);
        Assert.Null(reactivado.PrecioBase);
        Assert.Null(reactivado.ActualizadoEn);
        Assert.Empty(_capa.De(UsuarioA));
        Assert.Contains("accion=desactivar", log.Mensajes.First(), StringComparison.Ordinal);
        Assert.Contains("accion=activar", log.Mensajes.Last(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task CambiarSoloEstadoConservaElPrecioAjustado()
    {
        await Actualizar().Handle(new ActualizarMaterialCommand("vidrio", "claro_6mm", 500m, null, null, null), Ct);

        var material = (await Actualizar().Handle(new ActualizarMaterialCommand("vidrio", "claro_6mm", null, false, null, null), Ct)).Valor;

        Assert.Equal(500m, material.PrecioUnitario);
        Assert.False(material.Activo);
    }

    [Fact]
    public async Task FR_006_08_NombreEnBaseEsInvalido()
    {
        var resultado = await Actualizar().Handle(new ActualizarMaterialCommand("vidrio", "claro_6mm", null, null, "Otro nombre", null), Ct);

        Assert.Equal("PARAMETROS_INVALIDOS", resultado.Error!.Codigo);
        Assert.Equal(0, _capa.Escrituras);
    }

    [Fact]
    public async Task FR_006_09_ActualizaPropioSinCambiarSuClave()
    {
        await Crear().Handle(Perfil(), Ct);

        var material = (await Actualizar().Handle(
            new ActualizarMaterialCommand("perfil", "eurovent_35_negro", 400m, false, "Euro negro mate", null), Ct)).Valor;

        Assert.Equal("eurovent_35_negro", material.Clave);
        Assert.Equal("Euro negro mate", material.Nombre);
        Assert.Equal(400m, material.PrecioUnitario);
        Assert.False(material.Activo);
        Assert.Equal("propio", material.Origen);
        Assert.Equal("Eurovent 35", material.Linea);

        var soloPrecio = (await Actualizar().Handle(new ActualizarMaterialCommand("perfil", "eurovent_35_negro", 410m, null, null, null), Ct)).Valor;
        Assert.Equal("Euro negro mate", soloPrecio.Nombre);
        Assert.False(soloPrecio.Activo);
    }

    [Fact]
    public async Task RenombrarLineaCambiaLaClaveConservaPrecioYEstadoYAudita()
    {
        await Crear().Handle(Perfil(), Ct);
        await Actualizar().Handle(new ActualizarMaterialCommand("perfil", "eurovent_35_negro", 400m, false, null, null), Ct);
        var log = new LoggerCapturado<ActualizarMaterialHandler>();

        var resultado = await Actualizar(log).Handle(
            new ActualizarMaterialCommand("perfil", "eurovent_35_negro", null, null, null, "req-7") { Linea = "Eurovent 45" }, Ct);

        var material = resultado.Valor;
        Assert.Equal("eurovent_45_negro", material.Clave);
        Assert.Equal("Eurovent 45", material.Linea);
        Assert.Equal("Negro", material.Acabado);
        Assert.Equal("Línea Eurovent 45 Negro", material.Nombre);
        Assert.Equal(400m, material.PrecioUnitario);
        Assert.False(material.Activo);
        Assert.Equal("propio", material.Origen);
        var registro = Assert.Single(_capa.De(UsuarioA));
        Assert.Equal("eurovent_45_negro", registro.Clave);
        Assert.Equal(_reloj.Ahora, registro.ActualizadoEn);
        Assert.Contains(log.Mensajes, m => m.Contains("accion=renombrar", StringComparison.Ordinal)
            && m.Contains("clave=eurovent_45_negro", StringComparison.Ordinal)
            && m.Contains("solicitudId=req-7", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RenombrarAcabadoConNombrePrecioYActivoExplicitos()
    {
        await Crear().Handle(Perfil(), Ct);

        var material = (await Actualizar().Handle(
            new ActualizarMaterialCommand("perfil", "eurovent_35_negro", 380m, false, "Euro mate", null) { Acabado = "Negro mate" }, Ct)).Valor;

        Assert.Equal("eurovent_35_negro_mate", material.Clave);
        Assert.Equal("Euro mate", material.Nombre);
        Assert.Equal("Eurovent 35", material.Linea);
        Assert.Equal("Negro mate", material.Acabado);
        Assert.Equal(380m, material.PrecioUnitario);
        Assert.False(material.Activo);
    }

    [Fact]
    public async Task RenombrarSinCambiarLaClaveSoloActualizaLosTextos()
    {
        await Crear().Handle(Perfil(), Ct);

        var material = (await Actualizar().Handle(
            new ActualizarMaterialCommand("perfil", "eurovent_35_negro", null, null, null, null) { Linea = " EUROVENT 35 ", Acabado = "negro" }, Ct)).Valor;

        Assert.Equal("eurovent_35_negro", material.Clave);
        Assert.Equal("EUROVENT 35", material.Linea);
        Assert.Equal("negro", material.Acabado);
        Assert.Equal("Línea EUROVENT 35 negro", material.Nombre);
        Assert.Equal(365m, material.PrecioUnitario);
        Assert.True(material.Activo);
        Assert.Single(_capa.De(UsuarioA));
    }

    [Fact]
    public async Task RenombrarHaciaUnaClaveOcupadaEsDuplicado()
    {
        await Crear().Handle(Perfil(), Ct);
        await Crear().Handle(Perfil(acabado: "Blanco"), Ct);

        var propia = await Actualizar().Handle(
            new ActualizarMaterialCommand("perfil", "eurovent_35_negro", null, null, null, null) { Acabado = "Blanco" }, Ct);
        await Crear().Handle(Perfil(linea: "Uno", acabado: "Natural"), Ct);
        var deBase = await Actualizar().Handle(
            new ActualizarMaterialCommand("perfil", "uno_natural", null, null, null, null) { Linea = "Linea 2" }, Ct);

        Assert.Equal("MATERIAL_DUPLICADO", propia.Error!.Codigo);
        Assert.Equal("MATERIAL_DUPLICADO", deBase.Error!.Codigo);
        Assert.Equal(3, _capa.De(UsuarioA).Count);
        Assert.Contains(_capa.De(UsuarioA), r => r.Clave == "eurovent_35_negro");
    }

    [Fact]
    public async Task RenombrarFallaSiElRepositorioRechazaLaTransaccion()
    {
        await Crear().Handle(Perfil(), Ct);
        _capa.Sembrar(UsuarioB, Propio(CategoriaMaterial.Perfil, "eurovent_45_negro", 1m));
        _capa.RechazarRenombrado = true;

        var resultado = await Actualizar().Handle(
            new ActualizarMaterialCommand("perfil", "eurovent_35_negro", null, null, null, null) { Linea = "Eurovent 45" }, Ct);

        Assert.Equal("MATERIAL_DUPLICADO", resultado.Error!.Codigo);
        Assert.Equal("eurovent_35_negro", Assert.Single(_capa.De(UsuarioA)).Clave);
    }

    [Fact]
    public async Task RenombrarUnMaterialBaseOUnVidrioSeRechaza()
    {
        await Crear().Handle(Vidrio(), Ct);

        var deBase = await Actualizar().Handle(
            new ActualizarMaterialCommand("perfil", "linea_2_natural", null, null, null, null) { Linea = "Otra" }, Ct);
        var acabadoBase = await Actualizar().Handle(
            new ActualizarMaterialCommand("perfil", "linea_2_natural", null, null, null, null) { Acabado = "Otro" }, Ct);
        var vidrio = await Actualizar().Handle(
            new ActualizarMaterialCommand("vidrio", "filtrasol_6_mm", null, null, null, null) { Linea = "Otra" }, Ct);

        Assert.Equal("El nombre de un material base no se puede cambiar.", deBase.Error!.Mensaje);
        Assert.Equal("PARAMETROS_INVALIDOS", acabadoBase.Error!.Codigo);
        Assert.Equal("La línea y el acabado solo aplican a perfiles.", vidrio.Error!.Mensaje);
        Assert.DoesNotContain(_capa.De(UsuarioA), r => r.Categoria == CategoriaMaterial.Perfil);
    }

    [Theory]
    [InlineData("", "Negro")]
    [InlineData("Eurovent", "   ")]
    [InlineData("<script>", "Negro")]
    [InlineData("Eurovent", "--")]
    public async Task RenombrarConPartesInvalidasSeRechaza(string linea, string acabado)
    {
        await Crear().Handle(Perfil(), Ct);

        var resultado = await Actualizar().Handle(
            new ActualizarMaterialCommand("perfil", "eurovent_35_negro", null, null, null, null) { Linea = linea, Acabado = acabado }, Ct);

        Assert.Equal("PARAMETROS_INVALIDOS", resultado.Error!.Codigo);
        Assert.Equal("eurovent_35_negro", Assert.Single(_capa.De(UsuarioA)).Clave);
    }

    [Fact]
    public async Task SoloLineaOAcabadoBastanComoCambio()
    {
        await Crear().Handle(Perfil(), Ct);

        var soloLinea = await Actualizar().Handle(
            new ActualizarMaterialCommand("perfil", "eurovent_35_negro", null, null, null, null) { Linea = "Eurovent 35" }, Ct);
        var soloAcabado = await Actualizar().Handle(
            new ActualizarMaterialCommand("perfil", "eurovent_35_negro", null, null, null, null) { Acabado = "Negro" }, Ct);
        var nada = await Actualizar().Handle(new ActualizarMaterialCommand("perfil", "eurovent_35_negro", null, null, null, null), Ct);

        Assert.True(soloLinea.EsExitoso);
        Assert.True(soloAcabado.EsExitoso);
        Assert.Equal("Envía al menos precioUnitario, activo, nombre, linea o acabado.", nada.Error!.Mensaje);
    }

    [Theory]
    [InlineData("Línea 3", "Nogal", "Línea 3 Nogal")]
    [InlineData("linea 3", "Nogal", "linea 3 Nogal")]
    [InlineData("3", "Blanco", "Línea 3 Blanco")]
    [InlineData("Lineal", "Blanco", "Línea Lineal Blanco")]
    [InlineData("Española 4600", "Negro", "Línea Española 4600 Negro")]
    public void NombrePorDefectoNoRepiteLaPalabraLinea(string linea, string acabado, string esperado) =>
        Assert.Equal(esperado, CrearMaterialHandler.NombrePorDefecto(linea, acabado));

    [Fact]
    public void NombrePorDefectoExigeLinea() =>
        Assert.Throws<ArgumentNullException>(() => CrearMaterialHandler.NombrePorDefecto(null!, "x"));

    [Fact]
    public async Task ActualizarInexistenteEsNoEncontrado()
    {
        var resultado = await Actualizar().Handle(new ActualizarMaterialCommand("vidrio", "no_existe", 1m, null, null, null), Ct);

        Assert.Equal("MATERIAL_NO_ENCONTRADO", resultado.Error!.Codigo);
        Assert.Equal(TipoError.NoEncontrado, resultado.Error.Tipo);
    }

    [Fact]
    public async Task NFR_006_02_UnUsuarioNoActualizaLosPropiosDeOtro()
    {
        _capa.Sembrar(UsuarioB, Propio(CategoriaMaterial.Vidrio, "secreto_b", 10m));

        var resultado = await Actualizar().Handle(new ActualizarMaterialCommand("vidrio", "secreto_b", 1m, null, null, null), Ct);
        var borrado = await Borrar().Handle(new BorrarMaterialCommand("vidrio", "secreto_b", null), Ct);

        Assert.Equal("MATERIAL_NO_ENCONTRADO", resultado.Error!.Codigo);
        Assert.Equal("MATERIAL_NO_ENCONTRADO", borrado.Error!.Codigo);
        Assert.Equal(10m, _capa.De(UsuarioB).Single().Precio!.Value.Monto);
    }

    public static TheoryData<ActualizarMaterialCommand> ActualizacionesInvalidas() =>
    [
        new ActualizarMaterialCommand("x", "claro_6mm", 1m, null, null, null),
        new ActualizarMaterialCommand("vidrio", "ABC", 1m, null, null, null),
        new ActualizarMaterialCommand("vidrio", "../x", 1m, null, null, null),
        new ActualizarMaterialCommand("vidrio", null, 1m, null, null, null),
        new ActualizarMaterialCommand("vidrio", "claro_6mm", null, null, null, null),
        new ActualizarMaterialCommand("vidrio", "claro_6mm", 0m, null, null, null),
        new ActualizarMaterialCommand("vidrio", "claro_6mm", 10.001m, null, null, null),
        new ActualizarMaterialCommand("vidrio", "claro_6mm", null, null, "<script>", null)
    ];

    [Theory]
    [MemberData(nameof(ActualizacionesInvalidas))]
    public async Task NFR_006_04_ValidaAntesDeLeer(ActualizarMaterialCommand command)
    {
        var resultado = await Actualizar().Handle(command, Ct);

        Assert.Equal("PARAMETROS_INVALIDOS", resultado.Error!.Codigo);
        Assert.Equal(0, _base.Lecturas);
        Assert.Equal(0, _capa.Escrituras);
    }

    [Fact]
    public async Task CA_006_07_BorrarAjustePropioYBaseSinAjuste()
    {
        var log = new LoggerCapturado<BorrarMaterialHandler>();
        await Actualizar().Handle(new ActualizarMaterialCommand("vidrio", "claro_6mm", 520m, null, null, null), Ct);
        await Crear().Handle(Vidrio(), Ct);

        Assert.True((await Borrar(log).Handle(new BorrarMaterialCommand("vidrio", "claro_6mm", "req-b"), Ct)).EsExitoso);
        Assert.True((await Borrar(log).Handle(new BorrarMaterialCommand("vidrio", "filtrasol_6_mm", null), Ct)).EsExitoso);
        var sinAjuste = await Borrar(log).Handle(new BorrarMaterialCommand("vidrio", "claro_6mm", null), Ct);

        Assert.Equal("MATERIAL_NO_ENCONTRADO", sinAjuste.Error!.Codigo);
        var catalogo = await CatalogoDe(UsuarioA);
        Assert.Equal(450m, catalogo.Materiales.Single(m => m.Clave == "claro_6mm").PrecioUnitario);
        Assert.DoesNotContain(catalogo.Materiales, m => m.Clave == "filtrasol_6_mm");
        Assert.Equal(2, log.Mensajes.Count());
        Assert.All(log.Mensajes, m => Assert.Contains("accion=borrar", m, StringComparison.Ordinal));
        Assert.Contains("solicitudId=req-b", log.Mensajes.First(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("x", "claro_6mm")]
    [InlineData("vidrio", "Claro")]
    [InlineData(null, null)]
    public async Task BorrarConRutaInvalidaNoToca(string? categoria, string? clave)
    {
        var resultado = await Borrar().Handle(new BorrarMaterialCommand(categoria, clave, null), Ct);

        Assert.Equal("PARAMETROS_INVALIDOS", resultado.Error!.Codigo);
    }

    [Fact]
    public async Task FR_006_03_VistaPersonalConLimites()
    {
        await Actualizar().Handle(new ActualizarMaterialCommand("vidrio", "claro_6mm", 520m, null, null, null), Ct);
        await Crear().Handle(Perfil(), Ct);

        var vista = (await new ObtenerCatalogoPersonalHandler(Efectivo()).Handle(new ObtenerCatalogoPersonalQuery(), Ct)).Valor;

        Assert.Equal(5, vista.Materiales.Count);
        Assert.Equal(1, vista.Propios);
        Assert.Equal(200, vista.MaximoPropios);
        Assert.Equal("ajustado", vista.Materiales.Single(m => m.Clave == "claro_6mm").Origen);
        Assert.Equal("propio", vista.Materiales.Single(m => m.Clave == "eurovent_35_negro").Origen);
        Assert.Equal(3, vista.Materiales.Count(m => m.Origen == "base"));
    }

    [Fact]
    public async Task ConflictoDeClaveSeAuditaYGanaElBase()
    {
        _capa.Sembrar(UsuarioA, Propio(CategoriaMaterial.Vidrio, "claro_6mm", 1m));
        var log = new LoggerCapturado<CatalogoEfectivo>();

        var combinado = await Efectivo(log).ObtenerAsync(Ct);

        Assert.Equal(450m, combinado.Efectivo.Buscar(CategoriaMaterial.Vidrio, "claro_6mm")!.PrecioUnitario.Monto);
        Assert.Contains("accion=conflicto_clave", Assert.Single(log.Mensajes), StringComparison.Ordinal);
    }

    [Fact]
    public async Task CA_006_03_MaterialDesactivadoDejaLaPartidaSinPrecio()
    {
        await Actualizar().Handle(new ActualizarMaterialCommand("perfil", "linea_2_natural", null, false, null, null), Ct);
        var copiloto = new CopilotoFalso { Respuesta = Result.Exito<IReadOnlyList<EspecificacionPartida>>([Especificaciones.Corrediza()]) };

        var cotizacion = (await Borrador(copiloto).Handle(new GenerarBorradorCommand("ventana línea 2 natural", null, null, null), Ct)).Valor;

        var partida = Assert.Single(cotizacion.Partidas);
        Assert.Equal("sin_precio", partida.Estado);
        Assert.Contains(partida.MaterialesFaltantes, m => m.Contains("linea_2_natural", StringComparison.Ordinal));
    }

    [Fact]
    public async Task CA_006_04_LineaPropiaCotizaConSuPrecio()
    {
        await Crear().Handle(Perfil("Eurovent 35", "natural", 310m), Ct);
        await Crear().Handle(Perfil("Eurovent 35", "negro", 365m), Ct);
        var especificacion = new EspecificacionPartida(
            TipoPieza.VentanaCorrediza,
            Medida.EnMilimetros(1200).Valor,
            Medida.EnMilimetros(1000).Valor,
            1,
            "eurovent_35",
            "negro",
            "claro_6mm",
            null,
            []);
        var copiloto = new CopilotoFalso { Respuesta = Result.Exito<IReadOnlyList<EspecificacionPartida>>([especificacion]) };

        var cotizacion = (await Borrador(copiloto).Handle(
            new GenerarBorradorCommand("ventana corrediza 1.20 x 1.00 eurovent 35 negro vidrio claro 6mm", null, null, null), Ct)).Valor;

        var partida = Assert.Single(cotizacion.Partidas);
        Assert.Equal("completa", partida.Estado);
        Assert.Empty(partida.MaterialesFaltantes);
        Assert.NotNull(partida.Importe);
        Assert.Equal(1.2m, partida.AreaVidrioM2);
        var perfil = partida.MetrosLinealesPerfil!.Value;
        Assert.Equal(Math.Round((1.2m * 450m) + (perfil * 365m) + 600m, 2, MidpointRounding.AwayFromZero), partida.Importe);
    }

    private GenerarBorradorHandler Borrador(CopilotoFalso copiloto) => Fabrica.Borrador(
        copiloto, Efectivo(), new CotizacionesEnMemoria(), new GeneradorSecuencial(), _reloj, _usuario, new ParametrosFijos());
}
