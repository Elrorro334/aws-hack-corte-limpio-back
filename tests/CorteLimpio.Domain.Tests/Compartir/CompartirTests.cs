using System.Text.Json;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Catalogo.Personal;
using CorteLimpio.Domain.Compartir;
using CorteLimpio.Domain.Cotizaciones;
using CorteLimpio.Domain.Tests.Cotizaciones;
using Xunit;

namespace CorteLimpio.Domain.Tests.Compartir;

public sealed partial class CompartirTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private const string Id = "01JF000000000000007Q2M9XKD";
    private static readonly DateTimeOffset Ahora = new(2026, 12, 13, 18, 0, 0, TimeSpan.Zero);
    private static readonly TimeZoneInfo Cdmx = ZonaHoraria.CiudadMexico;

    private static PerfilTaller Perfil(string? plantilla = null, string? telefono = "5512345678") =>
        PerfilTaller.Crear("Aluminios Sánchez", telefono, "ventas@taller.mx", "Puebla", null, "Precios con IVA.", plantilla, Ahora).Valor;

    private static Partida Partida(string id, EstadoPartida estado = EstadoPartida.Completa, decimal? importe = 1000m, int cantidad = 3) => new()
    {
        Id = id,
        Especificacion = EspecificacionPruebas.Corrediza(cantidad: cantidad) with { Notas = "nota interna" },
        Estado = estado,
        Preguntas = estado == EstadoPartida.Incompleta ? ["¿Qué vidrio?"] : [],
        MaterialesFaltantes = [],
        AreaVidrioM2 = 5.4m,
        MetrosLinealesPerfil = 10.8m,
        Importe = importe is null ? null : Dinero.Mxn(importe.Value)
    };

    private static Cotizacion Cotizacion(string? cliente, params Partida[] partidas) =>
        Domain.Cotizaciones.Cotizacion.Rehidratar(
            Id, "sub-a", EstadoCotizacion.Borrador, cliente, "descripción secreta",
            partidas, Totales.Calcular(Dinero.Mxn(partidas.Sum(p => p.Importe?.Monto ?? 0m)), 0.16m), Ahora, null);

    private static IReadOnlyList<MaterialPersonal> Vista() =>
        CombinadorCatalogo.Combinar(CatalogoPrueba.Crear(), []).Vista;

    [Fact]
    public void CA_007_01_PerfilMinimoUsaVigenciaYPlantillaPorDefecto()
    {
        var perfil = PerfilTaller.Crear("  Taller  ", null, null, null, null, null, null, Ahora).Valor;

        Assert.Equal("Taller", perfil.NombreTaller);
        Assert.Equal(15, perfil.VigenciaDias);
        Assert.Equal(PlantillaMensaje.PorDefecto, perfil.PlantillaMensaje);
        Assert.Null(perfil.Telefono);
    }

    [Theory]
    [InlineData("Hola {cliente}, sin enlace")]
    [InlineData("Precio {precio} {enlace}")]
    [InlineData("Abre { enlace}")]
    [InlineData("{enlace} }")]
    [InlineData("Hola\n{enlace}")]
    public void CA_007_02_PlantillaInvalida(string plantilla)
    {
        Assert.False(PlantillaMensaje.EsValida(plantilla));
        Assert.Equal("PARAMETROS_INVALIDOS", PerfilTaller.Crear("Taller", null, null, null, null, null, plantilla, Ahora).Error!.Codigo);
    }

    [Fact]
    public void PlantillaDe600AceptaY601Rechaza()
    {
        var base600 = "{enlace}" + new string('a', 592);
        Assert.True(PlantillaMensaje.EsValida(base600));
        Assert.False(PlantillaMensaje.EsValida(base600 + "a"));
        Assert.True(PlantillaMensaje.EsValida(PlantillaMensaje.PorDefecto));
    }

    [Theory]
    [InlineData("551234567", false)]
    [InlineData("5512345678", true)]
    [InlineData("55123456789", false)]
    [InlineData("55 1234567", false)]
    [InlineData("５５12345678", false)]
    public void NFR_007_13_Telefono(string telefono, bool valido) =>
        Assert.Equal(valido, PerfilTaller.EsTelefonoValido(telefono));

    [Theory]
    [InlineData("ventas@taller.mx", true)]
    [InlineData("no-es-correo", false)]
    [InlineData("Ventas <ventas@taller.mx>", false)]
    [InlineData("a b@taller.mx", false)]
    public void NFR_007_13_Correo(string correo, bool valido) =>
        Assert.Equal(valido, PerfilTaller.EsCorreoValido(correo));

    [Fact]
    public void CorreoDeMasDe120Rechaza()
    {
        Assert.True(PerfilTaller.EsCorreoValido(new string('a', 110) + "@taller.mx"));
        Assert.False(PerfilTaller.EsCorreoValido(new string('a', 111) + "@taller.mx"));
    }

    [Theory]
    [InlineData("Taller\u0000")]
    [InlineData("Taller\u202Eoculto")]
    [InlineData("T")]
    public void NombreInvalido(string nombre) =>
        Assert.True(PerfilTaller.Crear(nombre, null, null, null, null, null, null, Ahora).EsFallido);

    [Theory]
    [InlineData(0)]
    [InlineData(91)]
    public void VigenciaFueraDeRango(int dias) =>
        Assert.True(PerfilTaller.Crear("Taller", null, null, null, dias, null, null, Ahora).EsFallido);

    [Fact]
    public void CA_007_03_PendientesEnOrden()
    {
        var cotizacion = Cotizacion(null, Partida("p1", EstadoPartida.Incompleta, null), Partida("p2", EstadoPartida.SinPrecio, null));

        var pendientes = ValidadorCompartir.Pendientes(cotizacion, null);

        Assert.Equal(
            [
                new Pendiente(TipoPendiente.FaltaPerfilTaller),
                new Pendiente(TipoPendiente.FaltaCliente),
                new Pendiente(TipoPendiente.PartidaIncompleta, "p1"),
                new Pendiente(TipoPendiente.PartidaSinPrecio, "p2")
            ],
            pendientes);
    }

    [Fact]
    public void SinPartidasEsPendiente()
    {
        var pendientes = ValidadorCompartir.Pendientes(Cotizacion("Ana"), Perfil());

        Assert.Equal([new Pendiente(TipoPendiente.SinPartidas)], pendientes);
    }

    [Fact]
    public void CompletaNoTienePendientes() =>
        Assert.Empty(ValidadorCompartir.Pendientes(Cotizacion("Ana", Partida("p1")), Perfil()));

    [Fact]
    public void CA_007_10_VenceAlFinDelDiaDeCdmx()
    {
        var a2330 = new DateTimeOffset(2026, 12, 13, 23, 30, 0, TimeSpan.FromHours(-6));

        var hasta = Vigencia.VigenteHasta(a2330, 15, Cdmx);
        var expira = Vigencia.ExpiraEn(hasta, Cdmx);

        Assert.Equal(new DateOnly(2026, 12, 28), hasta);
        Assert.Equal(new DateTimeOffset(2026, 12, 28, 23, 59, 59, 999, TimeSpan.FromHours(-6)), expira);
    }

    [Fact]
    public void MedianocheDeCdmxYaEsElDiaSiguiente()
    {
        var a0000 = new DateTimeOffset(2026, 12, 14, 0, 0, 0, TimeSpan.FromHours(-6));

        Assert.Equal(new DateOnly(2026, 12, 15), Vigencia.VigenteHasta(a0000, 1, Cdmx));
    }

    [Fact]
    public void CA_007_11_PrecioUnitarioRedondeado()
    {
        var instantanea = ConstructorInstantanea.Construir(Cotizacion("Ana", Partida("p1")), Perfil(), Vista(), Ahora, new DateOnly(2026, 12, 28));

        var partida = Assert.Single(instantanea.Partidas);
        Assert.Equal(333.33m, partida.PrecioUnitario);
        Assert.Equal(1000m, partida.Importe);
        Assert.Equal(1160m, instantanea.Totales.Total);
        Assert.Equal("MXN", instantanea.Totales.Moneda);
    }

    [Fact]
    public void CA_007_05_InstantaneaLegibleSinDatosInternos()
    {
        var instantanea = ConstructorInstantanea.Construir(Cotizacion("Ana", Partida("p1")), Perfil(), Vista(), Ahora, new DateOnly(2026, 12, 28));

        var partida = Assert.Single(instantanea.Partidas);
        Assert.Equal("CL-7Q2M9XKD", instantanea.Folio);
        Assert.Equal(1, partida.Numero);
        Assert.Equal("Ventana corrediza", partida.Concepto);
        Assert.Equal("1.50 m × 1.20 m", partida.Medidas);
        Assert.Equal("Vidrio claro 6 mm", partida.Vidrio);
        Assert.Equal("Linea 2", partida.Linea);
        Assert.Equal("Natural", partida.Acabado);
        Assert.Equal("Aluminios Sánchez", instantanea.Taller.Nombre);
        Assert.Equal("Precios con IVA.", instantanea.Condiciones);

        var json = JsonSerializer.Serialize(instantanea, Web);
        foreach (var prohibido in new[] { "\"id\"", "propietario", "descripci", "notas", "nota interna", "preguntas", "claro_6mm", "linea_2", "sub-a" })
        {
            Assert.DoesNotContain(prohibido, json, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void UsaLineaYAcabadoDeUnPerfilPropio()
    {
        var vista = CombinadorCatalogo.Combinar(CatalogoPrueba.Crear(),
        [
            RegistroPersonal.Propio(CategoriaMaterial.Perfil, "euro_negro", "Línea Euro Negro", Dinero.Mxn(300m), true, "Euro", "Negro", Ahora)
        ]).Vista;
        var partida = Partida("p1") with { Especificacion = EspecificacionPruebas.Corrediza(linea: "euro", acabado: "negro") };

        var instantanea = ConstructorInstantanea.Construir(Cotizacion("Ana", partida), Perfil(), vista, Ahora, new DateOnly(2026, 12, 28));

        Assert.Equal("Euro", instantanea.Partidas[0].Linea);
        Assert.Equal("Negro", instantanea.Partidas[0].Acabado);
    }

    [Fact]
    public void NFR_007_08_CincuentaPartidasCabenEn64Kb()
    {
        var partidas = Enumerable.Range(1, 50).Select(i => Partida($"p{i}")).ToArray();

        var instantanea = ConstructorInstantanea.Construir(Cotizacion(new string('C', 120), partidas), Perfil(), Vista(), Ahora, new DateOnly(2026, 12, 28));

        Assert.True(JsonSerializer.SerializeToUtf8Bytes(instantanea, Web).Length < 64 * 1024);
        Assert.Equal(50, instantanea.Partidas[^1].Numero);
    }

    [Fact]
    public void ConPendientesNoSeConstruye() =>
        Assert.Throws<InvalidOperationException>(() =>
            ConstructorInstantanea.Construir(Cotizacion(null, Partida("p1")), Perfil(), Vista(), Ahora, new DateOnly(2026, 12, 28)));

    [Theory]
    [InlineData(TipoPieza.VentanaCorrediza, "Ventana corrediza")]
    [InlineData(TipoPieza.VentanaFija, "Ventana fija")]
    [InlineData(TipoPieza.PuertaAbatible, "Puerta abatible")]
    [InlineData(TipoPieza.CancelBano, "Cancel de baño")]
    [InlineData(TipoPieza.Vitrina, "Vitrina")]
    public void Conceptos(TipoPieza tipo, string concepto) => Assert.Equal(concepto, ConstructorInstantanea.Concepto(tipo));

    [Fact]
    public void TokenYHash()
    {
        var token = new string('a', 42) + "_";

        Assert.True(TokenCompartido.EsFormatoValido(token));
        Assert.False(TokenCompartido.EsFormatoValido(token[..42]));
        Assert.False(TokenCompartido.EsFormatoValido(token[..42] + "="));
        Assert.False(TokenCompartido.EsFormatoValido(null));
        Assert.Matches("^[0-9a-f]{64}$", TokenCompartido.Hash(token));
        Assert.DoesNotContain(token, TokenCompartido.Hash(token), StringComparison.Ordinal);
        Assert.Equal("/c/" + token, TokenCompartido.Ruta(token));
    }

    [Fact]
    public void EnlaceVigenteYDesactualizado()
    {
        var enlace = new EnlaceCompartido("t", "h", Ahora, Ahora, Ahora.AddDays(1));

        Assert.True(enlace.EstaVigente(Ahora));
        Assert.False(enlace.EstaVigente(Ahora.AddDays(1)));
        Assert.False(enlace.EstaDesactualizado(null));
        Assert.False(enlace.EstaDesactualizado(Ahora));
        Assert.True(enlace.EstaDesactualizado(Ahora.AddTicks(1)));
    }
}
