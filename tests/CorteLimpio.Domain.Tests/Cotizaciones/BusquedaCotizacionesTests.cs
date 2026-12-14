using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Cotizaciones;
using Xunit;

namespace CorteLimpio.Domain.Tests.Cotizaciones;

public sealed class BusquedaCotizacionesTests
{
    private static readonly TimeZoneInfo Cdmx = ZonaHoraria.CiudadMexico;
    private static readonly DateTimeOffset Ahora = new(2026, 12, 13, 18, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("Sra. Martínez", "sra. martinez")]
    [InlineData("PÉREZ", "perez")]
    [InlineData("Cancel de BAÑO", "cancel de bano")]
    [InlineData("  ventana \t\t corrediza  \n ", "ventana corrediza")]
    [InlineData("Ünico Ça", "unico ca")]
    [InlineData("", "")]
    [InlineData("   ", "")]
    [InlineData("vidrio 🪟 templado", "vidrio 🪟 templado")]
    public void CA_005_01_Normalizar_QuitaAcentosMayusculasYEspacios(string entrada, string esperado) =>
        Assert.Equal(esperado, TextoBusqueda.Normalizar(entrada));

    [Fact]
    public void Normalizar_Texto80Caracteres_ConservaLongitud()
    {
        var texto = new string('a', 80);
        Assert.Equal(texto, TextoBusqueda.Normalizar(texto));
    }

    [Fact]
    public void Normalizar_Nulo_Lanza() =>
        Assert.Throws<ArgumentNullException>(() => TextoBusqueda.Normalizar(null!));

    [Fact]
    public void ZonaHoraria_SinBaseDeZonas_UsaDesfaseFijoDeCiudadDeMexico()
    {
        var zona = ZonaHoraria.Resolver(_ => throw new TimeZoneNotFoundException());

        Assert.Equal(ZonaHoraria.IdCiudadMexico, zona.Id);
        Assert.Equal(TimeSpan.FromHours(-6), zona.BaseUtcOffset);
    }

    [Fact]
    public void ZonaHoraria_ZonaInvalida_UsaDesfaseFijo() =>
        Assert.Equal(TimeSpan.FromHours(-6), ZonaHoraria.Resolver(_ => throw new InvalidTimeZoneException()).BaseUtcOffset);

    [Fact]
    public void ZonaHoraria_ConBaseDeZonas_DevuelveLaDelSistema()
    {
        var utc = TimeZoneInfo.Utc;
        Assert.Same(utc, ZonaHoraria.Resolver(_ => utc));
        Assert.Throws<ArgumentNullException>(() => ZonaHoraria.Resolver(null!));
    }

    [Fact]
    public void ZonaHoraria_CiudadMexico_EstaEnUtcMenosSeis() =>
        Assert.Equal(TimeSpan.FromHours(-6), Cdmx.GetUtcOffset(Ahora));

    [Fact]
    public void FechaLocal_ConvierteAMedianocheDeCiudadDeMexico()
    {
        Assert.Equal(new DateOnly(2026, 11, 30), ZonaHoraria.FechaLocal(new DateTimeOffset(2026, 12, 1, 5, 59, 59, TimeSpan.Zero), Cdmx));
        Assert.Equal(new DateOnly(2026, 12, 1), ZonaHoraria.FechaLocal(new DateTimeOffset(2026, 12, 1, 6, 0, 0, TimeSpan.Zero), Cdmx));
        Assert.Throws<ArgumentNullException>(() => ZonaHoraria.FechaLocal(Ahora, null!));
    }

    [Fact]
    public void CA_005_03_RangoUlid_LimitesDelDiaEnCiudadDeMexico()
    {
        var dia = new DateOnly(2026, 12, 1);

        Assert.Equal("01M8R30HR00000000000000000", RangoUlid.MinimoDelDia(dia, Cdmx));
        Assert.Equal("01M8TND8QZZZZZZZZZZZZZZZZZ", RangoUlid.MaximoDelDia(dia, Cdmx));
    }

    [Fact]
    public void CA_005_03_RangoUlid_MedianocheSeparaNoviembreDeDiciembre()
    {
        var rango = RangoUlid.Para(new DateOnly(2026, 12, 1), null, Cdmx)!;

        Assert.False(rango.Contiene("01M8R30HQZZZZZZZZZZZZZZZZZ"));
        Assert.True(rango.Contiene("01M8R30HR00000000000000000"));
        Assert.True(rango.Contiene("01M8R30HR0ABCDEFGHJKMNPQRS"));
        Assert.Equal("7ZZZZZZZZZZZZZZZZZZZZZZZZZ", rango.Maximo);
    }

    [Fact]
    public void RangoUlid_SoloHasta_EmpiezaEnCeroYCierraAlFinalDelDia()
    {
        var rango = RangoUlid.Para(null, new DateOnly(2026, 12, 31), Cdmx)!;

        Assert.Equal("00000000000000000000000000", rango.Minimo);
        Assert.Equal("01MB7XATQZZZZZZZZZZZZZZZZZ", rango.Maximo);
        Assert.True(rango.Contiene("01MB7XATQZ0000000000000000"));
        Assert.False(rango.Contiene("01MB7XATR00000000000000000"));
    }

    [Fact]
    public void RangoUlid_SinFechas_EsNulo()
    {
        Assert.Null(RangoUlid.Para(null, null, Cdmx));
        Assert.Throws<ArgumentNullException>(() => RangoUlid.Para(null, null, null!));
        Assert.Throws<ArgumentNullException>(() => RangoUlid.MinimoDelDia(new DateOnly(2026, 1, 1), null!));
        Assert.Throws<ArgumentNullException>(() => new RangoUlid("0", "1").Contiene(null!));
    }

    [Fact]
    public void RangoUlid_LimitesSonInclusivos()
    {
        var rango = new RangoUlid("01B", "01D");

        Assert.True(rango.Contiene("01B"));
        Assert.True(rango.Contiene("01D"));
        Assert.False(rango.Contiene("01A"));
        Assert.False(rango.Contiene("01E"));
    }

    [Theory]
    [InlineData("martinez", "01")]
    [InlineData("PÉREZ", "02")]
    [InlineData("cancel de bano", "03")]
    public void CA_005_01_Cumple_TextoEnClienteODescripcion(string texto, string esperado)
    {
        var cotizaciones = new[]
        {
            Crear("01", "Sra. Martínez", "Ventana de sala"),
            Crear("02", "Juan Pérez", "Puerta de patio"),
            Crear("03", null, "Cancel de baño templado")
        };

        var filtro = FiltroCotizaciones.Crear(texto, EstadoBusqueda.Todas, null, null, false);

        Assert.Equal([esperado], cotizaciones.Where(filtro.Cumple).Select(c => c.Id));
    }

    [Fact]
    public void CA_005_02_Cumple_PorEstado()
    {
        var cotizaciones = new[]
        {
            Crear("01", pendientes: false),
            Crear("02", pendientes: false),
            Crear("03", pendientes: true),
            Crear("04", pendientes: true),
            Crear("05", pendientes: true)
        };

        Assert.Equal(2, cotizaciones.Count(FiltroCotizaciones.Crear(null, EstadoBusqueda.Completas, null, null, false).Cumple));
        Assert.Equal(3, cotizaciones.Count(FiltroCotizaciones.Crear(null, EstadoBusqueda.PorCompletar, null, null, false).Cumple));
        Assert.Equal(5, cotizaciones.Count(FiltroCotizaciones.Crear(null, EstadoBusqueda.Todas, null, null, false).Cumple));
    }

    [Fact]
    public void CA_005_04_Cumple_CombinaTextoEstadoYArchivadas()
    {
        var filtro = FiltroCotizaciones.Crear("martinez", EstadoBusqueda.PorCompletar, null, null, true);

        Assert.True(filtro.Cumple(Crear("01", "Martínez", pendientes: true, archivada: true)));
        Assert.False(filtro.Cumple(Crear("02", "Martínez", pendientes: true, archivada: false)));
        Assert.False(filtro.Cumple(Crear("03", "Martínez", pendientes: false, archivada: true)));
        Assert.False(filtro.Cumple(Crear("04", "López", pendientes: true, archivada: true)));
        Assert.Throws<ArgumentNullException>(() => filtro.Cumple(null!));
    }

    [Fact]
    public void Crear_TextoSoloEspacios_EquivaleASinTexto()
    {
        var filtro = FiltroCotizaciones.Crear("   ", EstadoBusqueda.Todas, null, null, false);

        Assert.Null(filtro.Texto);
        Assert.Equal(FiltroCotizaciones.Crear(null, EstadoBusqueda.Todas, null, null, false).Huella(), filtro.Huella());
    }

    [Fact]
    public void NFR_005_03_Huella_DependeDeCadaFiltroYNoDeMayusculas()
    {
        var desde = new DateOnly(2026, 12, 1);
        var hasta = new DateOnly(2026, 12, 13);
        var base_ = FiltroCotizaciones.Crear("Martínez", EstadoBusqueda.Completas, desde, hasta, false).Huella();

        Assert.Equal(16, base_.Length);
        Assert.Matches("^[0-9a-f]{16}$", base_);
        Assert.Equal(base_, FiltroCotizaciones.Crear("  MARTINEZ ", EstadoBusqueda.Completas, desde, hasta, false).Huella());
        Assert.NotEqual(base_, FiltroCotizaciones.Crear("perez", EstadoBusqueda.Completas, desde, hasta, false).Huella());
        Assert.NotEqual(base_, FiltroCotizaciones.Crear("martinez", EstadoBusqueda.Todas, desde, hasta, false).Huella());
        Assert.NotEqual(base_, FiltroCotizaciones.Crear("martinez", EstadoBusqueda.Completas, null, hasta, false).Huella());
        Assert.NotEqual(base_, FiltroCotizaciones.Crear("martinez", EstadoBusqueda.Completas, desde, null, false).Huella());
        Assert.NotEqual(base_, FiltroCotizaciones.Crear("martinez", EstadoBusqueda.Completas, desde, hasta, true).Huella());
        Assert.NotEqual(
            FiltroCotizaciones.Crear(null, EstadoBusqueda.Todas, desde, null, false).Huella(),
            FiltroCotizaciones.Crear(null, EstadoBusqueda.Todas, null, desde, false).Huella());
    }

    [Fact]
    public void Filtro_ExponeValoresNormalizados()
    {
        var filtro = FiltroCotizaciones.Crear("ÁRBOL", EstadoBusqueda.PorCompletar, new DateOnly(2026, 1, 2), new DateOnly(2026, 1, 3), true);

        Assert.Equal("arbol", filtro.Texto);
        Assert.Equal(EstadoBusqueda.PorCompletar, filtro.Estado);
        Assert.Equal(new DateOnly(2026, 1, 2), filtro.Desde);
        Assert.Equal(new DateOnly(2026, 1, 3), filtro.Hasta);
        Assert.True(filtro.Archivadas);
        Assert.Throws<ArgumentNullException>(() => FiltroCotizaciones.TienePendientes(null!));
    }

    [Fact]
    public void CA_005_09_Resumen_CuentaYSumaElMesConRedondeo()
    {
        var acumulador = new AcumuladorResumen(Ahora, Cdmx);
        var esteMes = new DateTimeOffset(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
        var mesPasado = new DateTimeOffset(2026, 11, 5, 12, 0, 0, TimeSpan.Zero);
        decimal[] totalesMes = [10000.10m, 15000.20m, 9999.70m, 10000.00m];

        for (var i = 0; i < 12; i++)
        {
            var delMes = i < totalesMes.Length;
            acumulador.Agregar(Crear(
                $"{i:D2}",
                pendientes: i is 4 or 5 or 6,
                creadaEn: delMes ? esteMes : mesPasado,
                total: delMes ? totalesMes[i] : 777m));
        }

        acumulador.Agregar(Crear("A1", archivada: true, creadaEn: esteMes, total: 1000m));
        acumulador.Agregar(Crear("A2", archivada: true, pendientes: true, creadaEn: esteMes, total: 1000m));

        var resumen = acumulador.Resultado(completo: true);

        Assert.Equal(12, resumen.Activas);
        Assert.Equal(2, resumen.Archivadas);
        Assert.Equal(3, resumen.PorCompletar);
        Assert.Equal(new ResumenMensual("2026-12", 4, 45000.00m, Dinero.MonedaMxn), resumen.Mes);
        Assert.True(resumen.Completo);
    }

    [Fact]
    public void Resumen_RedondeaAlejandoseDeCero()
    {
        var acumulador = new AcumuladorResumen(Ahora, Cdmx);
        acumulador.Agregar(Crear("01", total: 0.125m));

        Assert.Equal(0.13m, acumulador.Resultado(true).Mes.TotalCotizado);
    }

    [Fact]
    public void CA_005_12_Resumen_SinCotizaciones_EnCeros()
    {
        var resumen = new AcumuladorResumen(Ahora, Cdmx).Resultado(completo: false);

        Assert.Equal(new ResumenCotizaciones(0, 0, 0, new ResumenMensual("2026-12", 0, 0m, Dinero.MonedaMxn), false), resumen);
    }

    [Fact]
    public void Resumen_CambioDeMesALaMedianocheDeCiudadDeMexico()
    {
        var finNoviembre = new DateTimeOffset(2026, 12, 1, 5, 59, 59, 999, TimeSpan.Zero);
        var inicioDiciembre = new DateTimeOffset(2026, 12, 1, 6, 0, 0, TimeSpan.Zero);

        Assert.Equal("2026-11", new AcumuladorResumen(finNoviembre, Cdmx).Periodo);
        Assert.Equal("2026-12", new AcumuladorResumen(inicioDiciembre, Cdmx).Periodo);

        var acumulador = new AcumuladorResumen(inicioDiciembre, Cdmx);
        acumulador.Agregar(Crear("01", creadaEn: finNoviembre, total: 50m));
        acumulador.Agregar(Crear("02", creadaEn: inicioDiciembre, total: 70m));
        acumulador.Agregar(Crear("03", creadaEn: new DateTimeOffset(2025, 12, 10, 12, 0, 0, TimeSpan.Zero), total: 90m));

        Assert.Equal(new ResumenMensual("2026-12", 1, 70m, Dinero.MonedaMxn), acumulador.Resultado(true).Mes);
    }

    [Fact]
    public void Resumen_ValidaArgumentos()
    {
        Assert.Throws<ArgumentNullException>(() => new AcumuladorResumen(Ahora, null!));
        Assert.Throws<ArgumentNullException>(() => new AcumuladorResumen(Ahora, Cdmx).Agregar(null!));
    }

    private static Cotizacion Crear(
        string id,
        string? cliente = null,
        string descripcion = "Ventana",
        bool pendientes = false,
        bool archivada = false,
        DateTimeOffset? creadaEn = null,
        decimal total = 100m)
    {
        var catalogo = CatalogoPrueba.Crear();
        var partidas = new List<Partida> { CalculadoraCotizacion.CalcularPartida("P1", EspecificacionPruebas.Corrediza(), catalogo) };
        if (pendientes)
        {
            partidas.Add(CalculadoraCotizacion.CalcularPartida("P2", EspecificacionPruebas.Corrediza(altoMm: null), catalogo));
        }

        var creada = creadaEn ?? Ahora;
        var totales = new Totales(Dinero.Mxn(total), 0m, Dinero.Cero, Dinero.Mxn(total));
        return Cotizacion.Rehidratar(
            id, "usuario-a", EstadoCotizacion.Borrador, cliente, descripcion, partidas, totales, creada, null,
            archivada ? creada.AddHours(1) : null);
    }
}
