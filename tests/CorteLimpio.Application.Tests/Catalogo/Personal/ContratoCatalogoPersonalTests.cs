using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Catalogo.ObtenerCatalogo;
using CorteLimpio.Application.Catalogo.Personal;
using CorteLimpio.Application.Tests.Dobles;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Catalogo.Personal;
using CorteLimpio.Domain.Comun;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CorteLimpio.Application.Tests.Catalogo.Personal;

/// <summary>
/// Códigos, mensajes y validaciones que el front muestra tal cual (contrato 0.6.0), y los casos límite del catálogo personal.
/// </summary>
public sealed class ContratoCatalogoPersonalTests
{
    private const string Usuario = "sub-usuario-a";
    private const string Clave = "5f0c1f8e-8c2b-4a51-9a59-0f3f5d1b2c3d";
    private static readonly DateTimeOffset Antes = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly CatalogoFalso _base = new();
    private readonly CapaPersonalEnMemoria _capa = new();
    private readonly UsuarioFijo _usuario = new(Usuario);
    private readonly RelojFijo _reloj = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private CatalogoEfectivo Efectivo() => new(_base, _capa, _usuario);

    private CrearMaterialHandler Crear() => new(Efectivo(), _capa, _usuario, _reloj);

    private ActualizarMaterialHandler Actualizar(LoggerCapturado<ActualizarMaterialHandler>? log = null) =>
        new(_base, _capa, _usuario, _reloj, log);

    private AplicarAjusteMasivoHandler Ajustar(LoggerCapturado<AplicarAjusteMasivoHandler>? log = null) =>
        new(Efectivo(), _capa, new IdempotenciaFalsa(), _usuario, _reloj, log);

    public static TheoryData<string, string, TipoError, Error> ErroresFijos => new()
    {
        { "CATEGORIA_NO_PERMITIDA", "La mano de obra no se crea como material propio; solo se ajusta su precio.", TipoError.Validacion, ErroresCatalogo.CategoriaNoPermitida },
        { "MATERIAL_DUPLICADO", "Ya existe un material con esa clave en tu catálogo.", TipoError.Conflicto, ErroresCatalogo.MaterialDuplicado },
        { "MATERIAL_NO_ENCONTRADO", "No encontramos ese material en tu catálogo.", TipoError.NoEncontrado, ErroresCatalogo.MaterialNoEncontrado },
        { "CATALOGO_NO_DISPONIBLE", "No pudimos guardar el ajuste. No se cambió ningún precio; intenta de nuevo.", TipoError.NoDisponible, ErroresCatalogo.CatalogoNoDisponible },
        { "LIMITE_MATERIALES", "Alcanzaste el máximo de 200 materiales propios.", TipoError.Conflicto, ErroresCatalogo.LimiteMateriales(200) },
        { "PARAMETROS_INVALIDOS", "La categoría o la clave del material no tienen el formato esperado.", TipoError.Validacion, RutaMaterial.Invalida },
    };

    [Theory]
    [MemberData(nameof(ErroresFijos))]
    public void ErroresDelContrato(string codigo, string mensaje, TipoError tipo, Error error)
    {
        Assert.Equal(codigo, error.Codigo);
        Assert.Equal(mensaje, error.Mensaje);
        Assert.Equal(tipo, error.Tipo);
    }

    public static TheoryData<CrearMaterialCommand, string> CreacionesInvalidas => new()
    {
        { new CrearMaterialCommand("puerta", "Algo", null, null, 10m, null), "La categoría debe ser vidrio o perfil." },
        { new CrearMaterialCommand("vidrio", "Filtrasol", null, null, 0m, null), "El precio debe estar entre 0.01 y 999999.99, con hasta 2 decimales." },
        { new CrearMaterialCommand("vidrio", "Filtrasol", null, null, null, null), "El precio debe estar entre 0.01 y 999999.99, con hasta 2 decimales." },
        { new CrearMaterialCommand("vidrio", "F", null, null, 10m, null), "El nombre debe tener entre 2 y 60 caracteres válidos." },
        { new CrearMaterialCommand("vidrio", null, null, null, 10m, null), "El vidrio necesita un nombre." },
        { new CrearMaterialCommand("vidrio", "Filtrasol", "Euro", null, 10m, null), "La línea y el acabado solo aplican a perfiles." },
        { new CrearMaterialCommand("vidrio", "Filtrasol", null, "Negro", 10m, null), "La línea y el acabado solo aplican a perfiles." },
        { new CrearMaterialCommand("vidrio", "(--)", null, null, 10m, null), "El nombre no genera una clave válida." },
        { new CrearMaterialCommand("perfil", null, "Euro", null, 10m, null), "El perfil necesita línea y acabado de 1 a 40 caracteres válidos." },
        { new CrearMaterialCommand("perfil", null, null, "Negro", 10m, null), "El perfil necesita línea y acabado de 1 a 40 caracteres válidos." },
        { new CrearMaterialCommand("perfil", null, "()", "--", 10m, null), "La línea y el acabado no generan una clave válida." },
    };

    [Theory]
    [MemberData(nameof(CreacionesInvalidas))]
    public async Task CrearRespondeElMensajeDelContratoSinEscribir(CrearMaterialCommand comando, string mensaje)
    {
        var resultado = await Crear().Handle(comando, Ct);

        Assert.Equal("PARAMETROS_INVALIDOS", resultado.Error!.Codigo);
        Assert.Equal(mensaje, resultado.Error.Mensaje);
        Assert.Equal(0, _capa.Escrituras);
    }

    public static TheoryData<ActualizarMaterialCommand, string> ActualizacionesInvalidas => new()
    {
        { new ActualizarMaterialCommand("vidrio", "claro_6mm", null, null, null, null), "Envía al menos precioUnitario, activo, nombre, linea o acabado." },
        { new ActualizarMaterialCommand("vidrio", "claro_6mm", 1_000_000m, null, null, null), "El precio debe estar entre 0.01 y 999999.99, con hasta 2 decimales." },
        { new ActualizarMaterialCommand("vidrio", "claro_6mm", null, null, "<b>", null), "El nombre debe tener entre 2 y 60 caracteres válidos." },
        { new ActualizarMaterialCommand("vidrio", "claro_6mm", null, null, "Claro nuevo", null), "El nombre de un material base no se puede cambiar." },
    };

    [Theory]
    [MemberData(nameof(ActualizacionesInvalidas))]
    public async Task ActualizarRespondeElMensajeDelContratoSinEscribir(ActualizarMaterialCommand comando, string mensaje)
    {
        var resultado = await Actualizar().Handle(comando, Ct);

        Assert.Equal("PARAMETROS_INVALIDOS", resultado.Error!.Codigo);
        Assert.Equal(mensaje, resultado.Error.Mensaje);
        Assert.Equal(0, _capa.Escrituras);
    }

    [Fact]
    public async Task AjusteMasivoInvalidoRespondeElMensajeDelContrato()
    {
        var resultado = await Ajustar().Handle(new AplicarAjusteMasivoCommand("perfil", 0m, Clave, null), Ct);

        Assert.Equal("PARAMETROS_INVALIDOS", resultado.Error!.Codigo);
        Assert.Equal(
            "Envía una categoría válida y un porcentaje de -50 a 100, con hasta 2 decimales y distinto de 0.",
            resultado.Error.Mensaje);
    }

    [Fact]
    public async Task AjusteMasivoQueDesbordaRespondeElMensajeDelContrato()
    {
        _capa.Sembrar(Usuario, RegistroPersonal.Ajuste(CategoriaMaterial.Perfil, "linea_2_natural", Dinero.Mxn(999_999m), true, Antes));

        var resultado = await Ajustar().Handle(new AplicarAjusteMasivoCommand("perfil", 1m, Clave, null), Ct);

        Assert.Equal("El ajuste deja precios por encima de 999999.99. No se cambió nada.", resultado.Error!.Mensaje);
    }

    [Fact]
    public async Task AjusteMasivoDejaActivosLosMaterialesYConservaFechasAlRevertir()
    {
        _capa.Sembrar(Usuario, RegistroPersonal.Ajuste(CategoriaMaterial.Perfil, "linea_2_natural", Dinero.Mxn(300m), true, Antes));
        _capa.Sembrar(Usuario, RegistroPersonal.Propio(CategoriaMaterial.Perfil, "euro_negro", "Euro negro", Dinero.Mxn(100m), true, "Euro", "Negro", Antes));
        _capa.Sembrar(Usuario, RegistroPersonal.Propio(CategoriaMaterial.Perfil, "euro_gris", "Euro gris", Dinero.Mxn(50m), true, "Euro", "Gris", Antes));

        var aplicado = await Ajustar().Handle(new AplicarAjusteMasivoCommand("perfil", 10m, Clave, null), Ct);

        Assert.Equal(3, aplicado.Valor.Actualizados);
        Assert.All(_capa.De(Usuario), r => Assert.True(r.Activo));
        Assert.All(_capa.De(Usuario), r => Assert.Equal(_reloj.Ahora, r.ActualizadoEn));

        _capa.NoProcesadosPorLote[2] = 1;
        var revertido = await Ajustar().Handle(new AplicarAjusteMasivoCommand("perfil", 10m, "6f0c1f8e-8c2b-4a51-9a59-0f3f5d1b2c3d", null), Ct);

        Assert.Equal("CATALOGO_NO_DISPONIBLE", revertido.Error!.Codigo);
        Assert.All(_capa.De(Usuario), r => Assert.True(r.Activo));
        Assert.All(_capa.De(Usuario), r => Assert.Equal(_reloj.Ahora, r.ActualizadoEn));
    }

    [Fact]
    public async Task ReversionConservaLaFechaOriginalDeCadaRegistro()
    {
        _capa.Sembrar(Usuario, RegistroPersonal.Ajuste(CategoriaMaterial.Perfil, "linea_2_natural", Dinero.Mxn(300m), true, Antes));
        _capa.Sembrar(Usuario, RegistroPersonal.Propio(CategoriaMaterial.Perfil, "euro_negro", "Euro negro", Dinero.Mxn(100m), true, "Euro", "Negro", Antes));
        _capa.Sembrar(Usuario, RegistroPersonal.Propio(CategoriaMaterial.Perfil, "euro_gris", "Euro gris", Dinero.Mxn(50m), true, "Euro", "Gris", Antes));
        _capa.NoProcesadosPorLote[1] = 1;

        var resultado = await Ajustar().Handle(new AplicarAjusteMasivoCommand("perfil", 10m, Clave, null), Ct);

        Assert.Equal("CATALOGO_NO_DISPONIBLE", resultado.Error!.Codigo);
        Assert.All(_capa.De(Usuario), r => Assert.Equal(Antes, r.ActualizadoEn));
        Assert.All(_capa.De(Usuario), r => Assert.True(r.Activo));
    }

    [Fact]
    public async Task SiNingunaEscrituraEntroNoSeAuditaReversionFallida()
    {
        var log = new LoggerCapturado<AplicarAjusteMasivoHandler>();
        _capa.NoProcesadosPorLote[1] = 1;

        var resultado = await Ajustar(log).Handle(new AplicarAjusteMasivoCommand("perfil", 10m, Clave, null), Ct);

        Assert.Equal("CATALOGO_NO_DISPONIBLE", resultado.Error!.Codigo);
        Assert.Empty(log.Entradas);
    }

    [Fact]
    public async Task AjustarUnBaseIgnoraUnPropioConLaMismaClave()
    {
        _capa.Sembrar(Usuario, RegistroPersonal.Propio(CategoriaMaterial.Vidrio, "claro_6mm", "Claro mío", Dinero.Mxn(10m), false, null, null, Antes));

        var resultado = await Actualizar().Handle(new ActualizarMaterialCommand("vidrio", "claro_6mm", 500m, null, null, null), Ct);

        var material = resultado.Valor;
        Assert.Equal("ajustado", material.Origen);
        Assert.True(material.Activo);
        Assert.Equal(500m, material.PrecioUnitario);
        Assert.Equal(450m, material.PrecioBase);
        Assert.Equal("Vidrio claro 6 mm", material.Nombre);
    }

    [Fact]
    public async Task ActivarUnBaseQueNuncaSeDesactivoSeAuditaComoAjuste()
    {
        var log = new LoggerCapturado<ActualizarMaterialHandler>();

        await Actualizar(log).Handle(new ActualizarMaterialCommand("vidrio", "claro_6mm", 500m, true, null, null), Ct);

        Assert.Contains("accion=ajustar ", Assert.Single(log.Mensajes), StringComparison.Ordinal);
    }

    [Fact]
    public async Task CrearGuardaElVidrioActivo()
    {
        await Crear().Handle(new CrearMaterialCommand("vidrio", "Filtrasol 6 mm", null, null, 700m, null), Ct);

        Assert.True(Assert.Single(_capa.De(Usuario)).Activo);
    }

    [Theory]
    [InlineData("Euro", "Negro", "Línea Euro Negro")]
    [InlineData("1234567890123456789012345678901234567890", "abcdefghijklmn", "Línea 1234567890123456789012345678901234567890 abcdefghijklm")]
    [InlineData("1234567890123456789012345678901234567890", "abcdefghijkl m", "Línea 1234567890123456789012345678901234567890 abcdefghijkl")]
    public void NombrePorDefectoSeRecortaA60(string linea, string acabado, string esperado)
    {
        Assert.Equal(esperado, CrearMaterialHandler.NombrePorDefecto(linea, acabado));
    }

    [Fact]
    public async Task ObtenerCatalogoOrdenaPorNombreYLuegoPorClave()
    {
        _capa.Sembrar(Usuario, RegistroPersonal.Propio(CategoriaMaterial.Vidrio, "vidrio_claro_6_mm", "Vidrio claro 6 mm", Dinero.Mxn(1m), true, null, null, Antes));
        _capa.Sembrar(Usuario, RegistroPersonal.Propio(CategoriaMaterial.Vidrio, "aaa", "zeta", Dinero.Mxn(1m), true, null, null, Antes));
        _capa.Sembrar(Usuario, RegistroPersonal.Propio(CategoriaMaterial.Vidrio, "zzz", "Alfa", Dinero.Mxn(1m), true, null, null, Antes));

        var catalogo = (await new ObtenerCatalogoHandler(Efectivo()).Handle(new ObtenerCatalogoQuery(), Ct)).Valor;

        Assert.Equal(
            ["zzz", "claro_6mm", "vidrio_claro_6_mm", "aaa"],
            catalogo.Materiales.Where(m => m.Categoria == "vidrio").Select(m => m.Clave));
    }

    [Fact]
    public void ClavesDeCategoria()
    {
        Assert.Equal("vidrio", CategoriasCatalogo.Clave(CategoriaMaterial.Vidrio));
        Assert.Equal("perfil", CategoriasCatalogo.Clave(CategoriaMaterial.Perfil));
        Assert.Equal("mano_obra", CategoriasCatalogo.Clave(CategoriaMaterial.ManoObra));
    }

    [Fact]
    public async Task ComandosNulosSonUnErrorDeProgramacion()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => Crear().Handle(null!, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => Actualizar().Handle(null!, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => new BorrarMaterialHandler(_capa, _usuario).Handle(null!, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => Ajustar().Handle(null!, Ct));
        Assert.Throws<ArgumentNullException>(() => MaterialPersonalDto.Desde(null!));
        Assert.Throws<ArgumentNullException>(() => OperacionLote.Escribir(null!));
        Assert.Throws<ArgumentNullException>(() =>
            AuditoriaCatalogo.Registrar(null!, AuditoriaCatalogo.AccionCrear, Usuario, CategoriaMaterial.Vidrio, "x", 1, null));
    }

    [Theory]
    [InlineData(AuditoriaCatalogo.AccionCrear, LogLevel.Information)]
    [InlineData(AuditoriaCatalogo.AccionAjusteMasivo, LogLevel.Information)]
    [InlineData(AuditoriaCatalogo.AccionReversion, LogLevel.Error)]
    public void AuditoriaUsaElNivelDeLaAccion(string accion, LogLevel nivel)
    {
        var log = new LoggerCapturado<ContratoCatalogoPersonalTests>();

        AuditoriaCatalogo.Registrar(log, accion, Usuario, CategoriaMaterial.Perfil, "euro_negro", 3, "req-9");

        var entrada = Assert.Single(log.Entradas);
        Assert.Equal(nivel, entrada.Nivel);
        Assert.Contains($"accion={accion} ", entrada.Mensaje, StringComparison.Ordinal);
        Assert.Contains("categoria=perfil clave=euro_negro afectados=3 solicitudId=req-9", entrada.Mensaje, StringComparison.Ordinal);
        Assert.DoesNotContain(Usuario, entrada.Mensaje, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void AuditoriaSinSolicitudNiClaveUsaMarcadores(string? solicitud)
    {
        var log = new LoggerCapturado<ContratoCatalogoPersonalTests>();

        AuditoriaCatalogo.Registrar(log, AuditoriaCatalogo.AccionAjusteMasivo, Usuario, CategoriaMaterial.Vidrio, null, 0, solicitud);

        Assert.EndsWith("clave=* afectados=0 solicitudId=sin-solicitud", Assert.Single(log.Mensajes), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(typeof(ICommandHandler<CrearMaterialCommand, MaterialPersonalDto>), typeof(CrearMaterialHandler))]
    [InlineData(typeof(ICommandHandler<ActualizarMaterialCommand, MaterialPersonalDto>), typeof(ActualizarMaterialHandler))]
    [InlineData(typeof(ICommandHandler<BorrarMaterialCommand, Borrado>), typeof(BorrarMaterialHandler))]
    [InlineData(typeof(ICommandHandler<AplicarAjusteMasivoCommand, AjusteMasivoDto>), typeof(AplicarAjusteMasivoHandler))]
    [InlineData(typeof(IQueryHandler<ObtenerCatalogoPersonalQuery, CatalogoPersonalDto>), typeof(ObtenerCatalogoPersonalHandler))]
    [InlineData(typeof(ICatalogoEfectivo), typeof(CatalogoEfectivo))]
    public void AddApplicationRegistraLosHandlersDelCatalogo(Type servicio, Type implementacion)
    {
        var servicios = new ServiceCollection().AddApplication();

        var registro = Assert.Single(servicios, d => d.ServiceType == servicio);
        Assert.Equal(implementacion, registro.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, registro.Lifetime);
    }
}
