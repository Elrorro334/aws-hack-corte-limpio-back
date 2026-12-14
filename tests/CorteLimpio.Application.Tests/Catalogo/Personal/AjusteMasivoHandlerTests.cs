using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Catalogo.Personal;
using CorteLimpio.Application.Tests.Dobles;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Catalogo.Personal;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CorteLimpio.Application.Tests.Catalogo.Personal;

public sealed class AjusteMasivoHandlerTests
{
    private const string Usuario = "sub-usuario-a";
    private const string Clave = "5f0c1f8e-8c2b-4a51-9a59-0f3f5d1b2c3d";
    private static readonly DateTimeOffset Antes = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly CatalogoFalso _base = new();
    private readonly CapaPersonalEnMemoria _capa = new();
    private readonly IdempotenciaFalsa _idempotencia = new();
    private readonly UsuarioFijo _usuario = new(Usuario);
    private readonly RelojFijo _reloj = new();
    private readonly LoggerCapturado<AplicarAjusteMasivoHandler> _log = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private AplicarAjusteMasivoHandler Handler() =>
        new(new CatalogoEfectivo(_base, _capa, _usuario), _capa, _idempotencia, _usuario, _reloj, _log);

    private static AplicarAjusteMasivoCommand Comando(string? categoria = "perfil", decimal? porcentaje = 8m, string? clave = Clave) =>
        new(categoria, porcentaje, clave, "req-masivo");

    private static RegistroPersonal Perfil(string clave, decimal precio, bool activo = true) =>
        RegistroPersonal.Propio(CategoriaMaterial.Perfil, clave, $"Perfil {clave.Replace('_', ' ')}", Dinero.Mxn(precio), activo, "Linea", "x", Antes);

    private decimal PrecioEfectivo(CategoriaMaterial categoria, string clave) =>
        CombinadorCatalogo.Combinar(CatalogoPrueba.Crear(), _capa.De(Usuario)).Vista
            .Single(m => m.Categoria == categoria && m.Clave == clave).PrecioUnitario.Monto;

    private void SembrarCa008()
    {
        _capa.Sembrar(Usuario, RegistroPersonal.Ajuste(CategoriaMaterial.Perfil, "linea_2_natural", Dinero.Mxn(300m), true, Antes));
        _capa.Sembrar(Usuario, Perfil("euro_negro", 333.33m));
        _capa.Sembrar(Usuario, Perfil("euro_blanco", 100m, activo: false));
    }

    [Fact]
    public async Task CA_006_08_AjustaSoloActivosYRedondea()
    {
        SembrarCa008();

        var resultado = await Handler().Handle(Comando(), Ct);

        Assert.Equal(new AjusteMasivoDto("perfil", 8m, 2), resultado.Valor);
        Assert.Equal(324.00m, PrecioEfectivo(CategoriaMaterial.Perfil, "linea_2_natural"));
        Assert.Equal(360.00m, PrecioEfectivo(CategoriaMaterial.Perfil, "euro_negro"));
        Assert.Equal(100.00m, PrecioEfectivo(CategoriaMaterial.Perfil, "euro_blanco"));
        Assert.Equal(450m, PrecioEfectivo(CategoriaMaterial.Vidrio, "claro_6mm"));
        Assert.Equal(["reservar:sub-usuario-a:ajuste-masivo:" + Clave, "completar:ajuste:2"], _idempotencia.Eventos);
        var mensaje = Assert.Single(_log.Mensajes);
        Assert.Contains("accion=ajuste_masivo", mensaje, StringComparison.Ordinal);
        Assert.Contains("afectados=2", mensaje, StringComparison.Ordinal);
        Assert.DoesNotContain("324", mensaje, StringComparison.Ordinal);
        Assert.DoesNotContain("Perfil euro", mensaje, StringComparison.Ordinal);
    }

    [Fact]
    public async Task BaseSinAjusteRecibeUnAjusteYElPropioConservaSusDatos()
    {
        _capa.Sembrar(Usuario, Perfil("euro_negro", 100m));

        await Handler().Handle(Comando(porcentaje: -10m), Ct);

        var ajuste = _capa.De(Usuario).Single(r => r.Clave == "linea_2_natural");
        Assert.False(ajuste.EsPropio);
        Assert.Equal(162m, ajuste.Precio!.Value.Monto);
        Assert.True(ajuste.Activo);
        Assert.Equal(_reloj.Ahora, ajuste.ActualizadoEn);
        var propio = _capa.De(Usuario).Single(r => r.Clave == "euro_negro");
        Assert.Equal("Perfil euro negro", propio.Nombre);
        Assert.Equal("Linea", propio.Linea);
        Assert.Equal(90m, propio.Precio!.Value.Monto);
    }

    [Fact]
    public async Task SinMaterialesActivosNoEscribe()
    {
        _capa.Sembrar(Usuario, RegistroPersonal.Ajuste(CategoriaMaterial.Vidrio, "claro_6mm", null, false, Antes));

        var resultado = await Handler().Handle(Comando("vidrio"), Ct);

        Assert.Equal(0, resultado.Valor.Actualizados);
        Assert.Equal(0, _capa.LotesEscritos);
    }

    [Fact]
    public async Task PrecioResultanteFueraDeRangoNoEscribeNada()
    {
        _capa.Sembrar(Usuario, Perfil("caro", 600_000m));

        var resultado = await Handler().Handle(Comando(porcentaje: 100m), Ct);

        Assert.Equal("PARAMETROS_INVALIDOS", resultado.Error!.Codigo);
        Assert.Equal(0, _capa.LotesEscritos);
        Assert.Equal("liberar", _idempotencia.Eventos[^1]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("no-es-uuid")]
    public async Task NFR_006_09_ExigeIdempotencyKey(string? clave)
    {
        var resultado = await Handler().Handle(Comando(clave: clave), Ct);

        Assert.Equal("PARAMETROS_INVALIDOS", resultado.Error!.Codigo);
        Assert.Empty(_idempotencia.Eventos);
    }

    [Theory]
    [InlineData("x", 8)]
    [InlineData(null, 8)]
    [InlineData("perfil", 0)]
    [InlineData("perfil", -50.01)]
    [InlineData("perfil", 100.01)]
    [InlineData("perfil", 1.005)]
    public async Task EntradasInvalidasNoReservan(string? categoria, double porcentaje)
    {
        var resultado = await Handler().Handle(Comando(categoria, (decimal)porcentaje), Ct);

        Assert.Equal("PARAMETROS_INVALIDOS", resultado.Error!.Codigo);
        Assert.Empty(_idempotencia.Eventos);
        Assert.Equal(0, _base.Lecturas);
    }

    [Fact]
    public async Task PorcentajeNuloEsInvalido()
    {
        var resultado = await Handler().Handle(Comando(porcentaje: null), Ct);

        Assert.Equal("PARAMETROS_INVALIDOS", resultado.Error!.Codigo);
    }

    [Fact]
    public async Task NFR_006_09_ClaveRepetidaDevuelveElResultadoSinReaplicar()
    {
        SembrarCa008();
        _idempotencia.Previo = new RegistroIdempotencia(AplicarAjusteMasivoHandler.Huella(CategoriaMaterial.Perfil, 8m), "ajuste:2");

        var resultado = await Handler().Handle(Comando(), Ct);

        Assert.Equal(new AjusteMasivoDto("perfil", 8m, 2), resultado.Valor);
        Assert.Equal(0, _capa.LotesEscritos);
        Assert.Equal(300m, PrecioEfectivo(CategoriaMaterial.Perfil, "linea_2_natural"));
        Assert.DoesNotContain("liberar", _idempotencia.Eventos);
    }

    [Theory]
    [InlineData("otra", "ajuste:2")]
    [InlineData(null, null)]
    [InlineData(null, "01JF0000000000000000000001")]
    [InlineData(null, "ajuste:x")]
    [InlineData(null, "ajuste:-1")]
    public async Task ClaveRepetidaConOtraSolicitudOEnCursoEsConflicto(string? huella, string? guardado)
    {
        _idempotencia.Previo = new RegistroIdempotencia(huella ?? AplicarAjusteMasivoHandler.Huella(CategoriaMaterial.Perfil, 8m), guardado);

        var resultado = await Handler().Handle(Comando(), Ct);

        Assert.Equal("IDEMPOTENCIA_EN_CONFLICTO", resultado.Error!.Codigo);
        Assert.Equal(0, _capa.LotesEscritos);
    }

    [Fact]
    public void HuellaDistingueCategoriaYPorcentaje()
    {
        var huella = AplicarAjusteMasivoHandler.Huella(CategoriaMaterial.Perfil, 8m);

        Assert.Equal(huella, AplicarAjusteMasivoHandler.Huella(CategoriaMaterial.Perfil, 8.00m));
        Assert.NotEqual(huella, AplicarAjusteMasivoHandler.Huella(CategoriaMaterial.Vidrio, 8m));
        Assert.NotEqual(huella, AplicarAjusteMasivoHandler.Huella(CategoriaMaterial.Perfil, 8.01m));
        Assert.Equal(64, huella.Length);
    }

    [Fact]
    public async Task NFR_006_09_EscrituraParcialSeRevierteYResponde503()
    {
        SembrarCa008();
        _capa.Sembrar(Usuario, Perfil("euro_gris", 50m));
        _capa.NoProcesadosPorLote[1] = 1;
        var antes = _capa.De(Usuario).ToDictionary(r => r.Clave);

        var resultado = await Handler().Handle(Comando(), Ct);

        Assert.Equal("CATALOGO_NO_DISPONIBLE", resultado.Error!.Codigo);
        Assert.Equal(2, _capa.LotesEscritos);
        Assert.Equal(300m, PrecioEfectivo(CategoriaMaterial.Perfil, "linea_2_natural"));
        Assert.Equal(333.33m, PrecioEfectivo(CategoriaMaterial.Perfil, "euro_negro"));
        Assert.Equal(50m, PrecioEfectivo(CategoriaMaterial.Perfil, "euro_gris"));
        Assert.Equal(antes.Keys.Order(), _capa.De(Usuario).Select(r => r.Clave).Order());
        Assert.Equal("liberar", _idempotencia.Eventos[^1]);
        Assert.DoesNotContain(_log.Mensajes, m => m.Contains("accion=ajuste_masivo", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ReversionDeUnBaseSinAjusteQuitaElAjuste()
    {
        _capa.NoProcesadosPorLote[1] = 0;
        _capa.Sembrar(Usuario, Perfil("euro_negro", 10m));
        _capa.NoProcesadosPorLote[1] = 1;

        var resultado = await Handler().Handle(Comando(), Ct);

        Assert.Equal("CATALOGO_NO_DISPONIBLE", resultado.Error!.Codigo);
        Assert.DoesNotContain(_capa.De(Usuario), r => r.Clave == "linea_2_natural");
        Assert.Equal(10m, PrecioEfectivo(CategoriaMaterial.Perfil, "euro_negro"));
    }

    [Fact]
    public async Task SiNadaSeEscribioNoHayQueRevertir()
    {
        _capa.NoProcesadosPorLote[1] = 1;

        var resultado = await Handler().Handle(Comando(), Ct);

        Assert.Equal("CATALOGO_NO_DISPONIBLE", resultado.Error!.Codigo);
        Assert.Equal(1, _capa.LotesEscritos);
    }

    [Fact]
    public async Task ReversionFallidaSeRegistraComoError()
    {
        SembrarCa008();
        _capa.NoProcesadosPorLote[1] = 1;
        _capa.NoProcesadosPorLote[2] = 1;

        var resultado = await Handler().Handle(Comando(), Ct);

        Assert.Equal("CATALOGO_NO_DISPONIBLE", resultado.Error!.Codigo);
        var entrada = Assert.Single(_log.Entradas);
        Assert.Equal(LogLevel.Error, entrada.Nivel);
        Assert.Contains("accion=reversion_fallida", entrada.Mensaje, StringComparison.Ordinal);
        Assert.Contains("afectados=1", entrada.Mensaje, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AjusteAlPrecioBaseSeRevierteSinPrecio()
    {
        _capa.Sembrar(Usuario, RegistroPersonal.Ajuste(CategoriaMaterial.Perfil, "linea_2_natural", Dinero.Mxn(180m), true, Antes));
        _capa.Sembrar(Usuario, Perfil("euro_negro", 10m));
        _capa.NoProcesadosPorLote[1] = 1;

        await Handler().Handle(Comando(), Ct);

        var ajuste = _capa.De(Usuario).Single(r => r.Clave == "linea_2_natural");
        Assert.Null(ajuste.Precio);
        Assert.Equal(180m, PrecioEfectivo(CategoriaMaterial.Perfil, "linea_2_natural"));
    }

    [Fact]
    public async Task AuditoriaDeshabilitadaNoEscribe()
    {
        _log.Habilitado = false;

        var resultado = await Handler().Handle(Comando(), Ct);

        Assert.True(resultado.EsExitoso);
        Assert.Empty(_log.Entradas);
    }
}
