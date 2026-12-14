using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Cotizaciones;
using CorteLimpio.Infrastructure.Bedrock;
using CorteLimpio.Infrastructure.Persistencia;
using CorteLimpio.Infrastructure.Tests.Caching;
using Microsoft.Extensions.Options;
using Xunit;

namespace CorteLimpio.Infrastructure.Tests.Bedrock;

public sealed class CopilotoEnCacheTests
{
    private const string Descripcion = "Ventana corrediza de 1.50 x 1.20 en línea 2 natural con vidrio claro de 6 mm";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task CA_001_18_MismaDescripcion_NoInvocaBedrockDeNuevo()
    {
        using var proveedor = CacheReal.Proveedor();
        var origen = new CopilotoContador();
        var copiloto = Crear(origen, CacheReal.Cache(proveedor), "usuario-a");

        var primero = await copiloto.InterpretarAsync(Descripcion, Datos.Catalogo(), Ct);
        var segundo = await copiloto.InterpretarAsync("  " + Descripcion.Replace(" ", "   ", StringComparison.Ordinal) + "\n", Datos.Catalogo(), Ct);

        Assert.Equal(1, origen.Llamadas);
        Assert.True(segundo.EsExitoso);
        Assert.Equal(Huella(primero.Valor), Huella(segundo.Valor));
    }

    [Fact]
    public async Task CA_001_18_LosImportesSeRecalculanConElCatalogoVigente()
    {
        using var proveedor = CacheReal.Proveedor();
        var copiloto = Crear(new CopilotoContador(), CacheReal.Cache(proveedor), "usuario-a");
        var vigente = Datos.Catalogo();

        _ = await copiloto.InterpretarAsync(Descripcion, vigente, Ct);
        var especificacion = (await copiloto.InterpretarAsync(Descripcion, vigente, Ct)).Valor.Single();
        var conPrecioNuevo = new CatalogoPrecios(vigente.Materiales.Select(m =>
            Material.Crear(m.Clave, m.Nombre, m.Categoria, m.Unidad, Dinero.Mxn(m.PrecioUnitario.Monto * 2))));

        var antes = CalculadoraCotizacion.CalcularPartida("P1", especificacion, vigente);
        var despues = CalculadoraCotizacion.CalcularPartida("P1", especificacion, conPrecioNuevo);

        Assert.NotNull(antes.Importe);
        Assert.Equal(antes.Importe.Value.Monto * 2, despues.Importe!.Value.Monto);
    }

    [Fact]
    public async Task OtroUsuario_NoReutilizaLaInterpretacion()
    {
        using var proveedor = CacheReal.Proveedor();
        var cache = CacheReal.Cache(proveedor);
        var origen = new CopilotoContador();

        _ = await Crear(origen, cache, "usuario-a").InterpretarAsync(Descripcion, Datos.Catalogo(), Ct);
        _ = await Crear(origen, cache, "usuario-b").InterpretarAsync(Descripcion, Datos.Catalogo(), Ct);

        Assert.Equal(2, origen.Llamadas);
    }

    [Fact]
    public async Task OtraDescripcion_InvocaBedrock()
    {
        using var proveedor = CacheReal.Proveedor();
        var origen = new CopilotoContador();
        var copiloto = Crear(origen, CacheReal.Cache(proveedor), "usuario-a");

        _ = await copiloto.InterpretarAsync(Descripcion, Datos.Catalogo(), Ct);
        _ = await copiloto.InterpretarAsync(Descripcion + " y mosquitero", Datos.Catalogo(), Ct);

        Assert.Equal(2, origen.Llamadas);
    }

    [Fact]
    public async Task FallaDelModelo_NoSeGuardaEnCache()
    {
        using var proveedor = CacheReal.Proveedor();
        var origen = new CopilotoContador { Fallar = true };
        var copiloto = Crear(origen, CacheReal.Cache(proveedor), "usuario-a");

        var primero = await copiloto.InterpretarAsync(Descripcion, Datos.Catalogo(), Ct);
        origen.Fallar = false;
        var segundo = await copiloto.InterpretarAsync(Descripcion, Datos.Catalogo(), Ct);

        Assert.Equal(ErroresAplicacion.CopilotoNoDisponible, primero.Error);
        Assert.True(segundo.EsExitoso);
        Assert.Equal(2, origen.Llamadas);
    }

    [Fact]
    public async Task CacheSinValor_ConsultaElOrigen()
    {
        var origen = new CopilotoContador();
        var copiloto = Crear(origen, new CacheVacia(), "usuario-a");

        var resultado = await copiloto.InterpretarAsync(Descripcion, Datos.Catalogo(), Ct);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(1, origen.Llamadas);
    }

    [Fact]
    public async Task ArgumentosInvalidos_Fallan()
    {
        using var proveedor = CacheReal.Proveedor();
        var copiloto = Crear(new CopilotoContador(), CacheReal.Cache(proveedor), "usuario-a");

        await Assert.ThrowsAsync<ArgumentException>(() => copiloto.InterpretarAsync(" ", Datos.Catalogo(), Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => copiloto.InterpretarAsync(Descripcion, null!, Ct));
    }

    [Fact]
    public void LaClaveCambiaConModeloCatalogoYUsuarioYNoContieneLaDescripcion()
    {
        var catalogo = Datos.Catalogo();
        var reducido = new CatalogoPrecios(catalogo.Materiales.Skip(1));
        var baseClave = CopilotoEnCache.Clave("usuario-a", "modelo-1", Descripcion, catalogo);

        Assert.StartsWith($"copiloto:{ClavesTabla.HashUsuario("usuario-a")}:", baseClave, StringComparison.Ordinal);
        Assert.Matches("^copiloto:[0-9a-f]{64}:[0-9a-f]{64}$", baseClave);
        Assert.DoesNotContain("Ventana", baseClave, StringComparison.OrdinalIgnoreCase);
        Assert.NotEqual(baseClave, CopilotoEnCache.Clave("usuario-a", "modelo-2", Descripcion, catalogo));
        Assert.NotEqual(baseClave, CopilotoEnCache.Clave("usuario-a", null, Descripcion, catalogo));
        Assert.NotEqual(baseClave, CopilotoEnCache.Clave("usuario-a", "modelo-1", Descripcion, reducido));
        Assert.NotEqual(baseClave, CopilotoEnCache.Clave("usuario-b", "modelo-1", Descripcion, catalogo));
        Assert.Equal(baseClave, CopilotoEnCache.Clave("usuario-a", "modelo-1", " " + Descripcion + "\t", catalogo));
        Assert.Equal(baseClave, CopilotoEnCache.Clave("usuario-a", "modelo-1", Descripcion, new CatalogoPrecios(catalogo.Materiales.Reverse())));
    }

    [Fact]
    public void NormalizarColapsaEspaciosYConservaMayusculas() =>
        Assert.Equal("Ventana DE 1.50", CopilotoEnCache.Normalizar("  Ventana \t\n DE   1.50 "));

    [Fact]
    public void PoliticaDeVeinticuatroHorasEnL2() =>
        Assert.Equal((TimeSpan.FromMinutes(10), TimeSpan.FromHours(24)), (CopilotoEnCache.Politica.Memoria, CopilotoEnCache.Politica.Distribuida));

    [Fact]
    public void LaCopiaConservaTodasLasPropiedades()
    {
        var original = new EspecificacionPartida(TipoPieza.VentanaCorrediza, Medida.EnMilimetros(1500).Valor, null, 2, "linea_2", "natural", "claro_6mm", "con mosquitero", ["¿Lleva jaladera?"]);

        var restaurada = CopiaInterpretacion.Desde([original]).AEspecificaciones().Single();

        Assert.Equal(Huella([original]), Huella([restaurada]));
        Assert.Null(restaurada.Alto);
    }

    private static CopilotoEnCache Crear(ICopilotoCotizacion origen, ICache cache, string usuario)
    {
        var opciones = Datos.Opciones().Value;
        opciones.BedrockModelId = "modelo-1";
        return new CopilotoEnCache(origen, cache, new Usuario(usuario), Options.Create(opciones));
    }

    private static string Huella(IReadOnlyList<EspecificacionPartida> partidas) =>
        string.Join('|', partidas.Select(p =>
            $"{p.TipoPieza};{p.Ancho?.Milimetros};{p.Alto?.Milimetros};{p.Cantidad};{p.LineaAluminio};{p.Acabado};{p.Vidrio};{p.Notas};{string.Join(',', p.Preguntas)}"));

    private sealed record Usuario(string Id) : IUsuarioActual;

    private sealed class CacheVacia : ICache
    {
        public ValueTask<T?> ObtenerOCrearAsync<T>(string clave, Func<CancellationToken, ValueTask<T?>> fabrica, PoliticaCache politica, CancellationToken cancellationToken)
            where T : class => ValueTask.FromResult<T?>(null);
    }

    private sealed class CopilotoContador : ICopilotoCotizacion
    {
        public int Llamadas { get; private set; }

        public bool Fallar { get; set; }

        public Task<Result<IReadOnlyList<EspecificacionPartida>>> InterpretarAsync(string descripcion, CatalogoPrecios catalogo, CancellationToken cancellationToken)
        {
            Llamadas++;
            Result<IReadOnlyList<EspecificacionPartida>> resultado = Fallar
                ? ErroresAplicacion.CopilotoNoDisponible
                : Result.Exito<IReadOnlyList<EspecificacionPartida>>(
                [
                    new EspecificacionPartida(TipoPieza.VentanaCorrediza, Medida.EnMilimetros(1500).Valor, Medida.EnMilimetros(1200).Valor, 1, "linea_2", "natural", "claro_6mm", null, [])
                ]);
            return Task.FromResult(resultado);
        }
    }
}
