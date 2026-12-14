using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Catalogo.Personal;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Compartir;
using CorteLimpio.Domain.Cotizaciones;
using CorteLimpio.Domain.Tests.Cotizaciones;
using Xunit;

namespace CorteLimpio.Domain.Tests.Compartir;

/// <summary>Bordes, mensajes y argumentos de la spec 007 que fija el contrato de errores.</summary>
public sealed partial class CompartirTests
{
    public static TheoryData<Error, string, string, TipoError> Errores => new()
    {
        { ErroresCompartir.PerfilNoEncontrado, "PERFIL_NO_ENCONTRADO", "Todavía no guardas los datos de tu taller.", TipoError.NoEncontrado },
        { ErroresCompartir.EnlaceNoEncontrado, "ENLACE_NO_ENCONTRADO", "Esta cotización no tiene un enlace activo.", TipoError.NoEncontrado },
        {
            ErroresCompartir.EnlaceNoDisponible, "ENLACE_NO_DISPONIBLE",
            "Este enlace no existe, venció o fue desactivado. Pide uno nuevo a tu taller.", TipoError.NoEncontrado
        },
        {
            ErroresCompartir.CotizacionArchivada, "COTIZACION_ARCHIVADA",
            "La cotización está archivada. Restáurala para compartirla.", TipoError.Conflicto
        },
        {
            ErroresCompartir.CotizacionEnConflicto, "COTIZACION_EN_CONFLICTO",
            "La cotización cambió mientras la compartías. Vuelve a intentarlo.", TipoError.Conflicto
        },
        {
            ErroresCompartir.CotizacionDemasiadoGrande, "COTIZACION_DEMASIADO_GRANDE",
            "La cotización es demasiado grande para compartirla. Divídela en cotizaciones de hasta 50 partidas.", TipoError.Conflicto
        },
        {
            ErroresCompartir.CotizacionIncompleta([]), "COTIZACION_INCOMPLETA",
            "Completa los pendientes antes de compartir la cotización.", TipoError.Conflicto
        },
        { ErroresCompartir.Perfil("detalle"), "PARAMETROS_INVALIDOS", "detalle", TipoError.Validacion },
        {
            ErroresCotizacion.MedidaInvalida, "PARTIDAS_INVALIDAS",
            $"Las medidas deben estar entre 1 y {Medida.MaximoMm} milímetros.", TipoError.Validacion
        },
        {
            ErroresCotizacion.NoEditable, "COTIZACION_NO_EDITABLE",
            "Solo se pueden editar cotizaciones en estado borrador.", TipoError.Conflicto
        },
        {
            ErroresCotizacion.ClienteInvalido, "PARAMETROS_INVALIDOS",
            "El cliente debe tener de 1 a 120 caracteres, sin caracteres de control.", TipoError.Validacion
        },
        {
            ErroresCotizacion.NoEncontrada, "COTIZACION_NO_ENCONTRADA",
            "No existe una cotización con ese identificador.", TipoError.NoEncontrado
        }
    };

    [Theory]
    [MemberData(nameof(Errores))]
    public void LosErroresConservanCodigoMensajeYTipo(Error error, string codigo, string mensaje, TipoError tipo)
    {
        Assert.Equal(codigo, error.Codigo);
        Assert.Equal(mensaje, error.Mensaje);
        Assert.Equal(tipo, error.Tipo);
    }

    [Fact]
    public void CotizacionIncompletaLlevaLosPendientes()
    {
        Pendiente[] pendientes = [new(TipoPendiente.FaltaCliente)];

        Assert.Same(pendientes, ErroresCompartir.CotizacionIncompleta(pendientes).Pendientes);
        Assert.Null(ErroresCompartir.CotizacionArchivada.Pendientes);
    }

    public static TheoryData<string?, string?, string?, string?, int?, string?, string?, string> PerfilesInvalidos => new()
    {
        { "T", null, null, null, null, null, null, "El nombre del taller debe tener entre 2 y 80 caracteres, sin caracteres de control." },
        { "Taller", "55 1234 5678", null, null, null, null, null, "El teléfono debe tener 10 dígitos." },
        { "Taller", null, "sin-arroba", null, null, null, null, "El correo no es válido o pasa de 120 caracteres." },
        { "Taller", null, null, new string('c', 61), null, null, null, "La ciudad debe tener como máximo 60 caracteres, sin caracteres de control." },
        { "Taller", null, null, null, 0, null, null, "La vigencia debe ser de 1 a 90 días." },
        { "Taller", null, null, null, null, new string('c', 601), null, "Las condiciones deben tener como máximo 600 caracteres, sin caracteres de control." },
        {
            "Taller", null, null, null, null, null, "sin marcador",
            "La plantilla debe incluir {enlace}, usar solo {cliente}, {folio}, {taller}, {total} y {enlace}, y tener como máximo 600 caracteres."
        }
    };

    [Theory]
    [MemberData(nameof(PerfilesInvalidos))]
    public void CadaCampoInvalidoDelPerfilExplicaQueFalla(
        string? nombre, string? telefono, string? correo, string? ciudad, int? vigencia, string? condiciones, string? plantilla, string mensaje)
    {
        var resultado = PerfilTaller.Crear(nombre, telefono, correo, ciudad, vigencia, condiciones, plantilla, Ahora);

        Assert.Equal("PARAMETROS_INVALIDOS", resultado.Error!.Codigo);
        Assert.Equal(mensaje, resultado.Error.Mensaje);
        Assert.Null(PerfilTaller.Rehidratar(nombre, telefono, correo, ciudad, vigencia ?? 15, condiciones, plantilla, Ahora));
    }

    [Fact]
    public void RehidratarUnPerfilValidoConservaLosCamposEnUtc()
    {
        var perfil = PerfilTaller.Rehidratar(
            "Taller", "5512345678", "a@taller.mx", " Puebla ", 30, " Contado ", "Va {enlace}", Ahora.ToOffset(TimeSpan.FromHours(-6)));

        Assert.NotNull(perfil);
        Assert.Equal("Puebla", perfil.Ciudad);
        Assert.Equal("Contado", perfil.Condiciones);
        Assert.Equal("a@taller.mx", perfil.Correo);
        Assert.Equal(30, perfil.VigenciaDias);
        Assert.Equal("Va {enlace}", perfil.PlantillaMensaje);
        Assert.Equal(Ahora, perfil.ActualizadoEn);
        Assert.Equal(TimeSpan.Zero, perfil.ActualizadoEn.Offset);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(90, true)]
    [InlineData(91, false)]
    public void VigenciaDeUnoANoventa(int dias, bool valida) => Assert.Equal(valida, PerfilTaller.EsVigenciaValida(dias));

    [Theory]
    [InlineData("a@b", true)]
    [InlineData("ab", false)]
    [InlineData("\"a b\"@taller.mx", false)]
    [InlineData("a\u202E@taller.mx", false)]
    [InlineData("Taller <a@taller.mx>", false)]
    [InlineData("hola@taller.mx", true)]
    public void CorreoSinEspaciosNiNombreVisible(string correo, bool valido) => Assert.Equal(valido, PerfilTaller.EsCorreoValido(correo));

    [Theory]
    [InlineData("ab", 2, 3, true)]
    [InlineData("abc", 2, 3, true)]
    [InlineData("a", 2, 3, false)]
    [InlineData("abcd", 2, 3, false)]
    [InlineData(null, 0, 3, false)]
    [InlineData("a\u2028b", 1, 9, false)]
    [InlineData("a\u2029b", 1, 9, false)]
    [InlineData("a\u200Eb", 1, 9, false)]
    [InlineData("a\u200Fb", 1, 9, false)]
    [InlineData("a\u202Ab", 1, 9, false)]
    [InlineData("a\u202Cb", 1, 9, false)]
    [InlineData("a\u202Eb", 1, 9, false)]
    [InlineData("a\u2066b", 1, 9, false)]
    [InlineData("a\u2067b", 1, 9, false)]
    [InlineData("a\u2069b", 1, 9, false)]
    [InlineData("a\u200Db", 1, 9, true)]
    [InlineData("a\u2027b", 1, 9, true)]
    [InlineData("a\u2029", 1, 9, false)]
    [InlineData("a\u202Fb", 1, 9, true)]
    [InlineData("a\u2065b", 1, 9, true)]
    [InlineData("a\u206Ab", 1, 9, true)]
    [InlineData("a\u2029b\u2028", 1, 9, false)]
    public void TextoDelPerfilSinControlNiBidi(string? texto, int minimo, int maximo, bool valido) =>
        Assert.Equal(valido, TextoPerfil.EsValido(texto, minimo, maximo));

    [Fact]
    public void LosMarcadoresPermitidosSonExactamenteCinco() =>
        Assert.Equal(["{cliente}", "{folio}", "{taller}", "{total}", "{enlace}"], PlantillaMensaje.Marcadores);

    [Theory]
    [InlineData("{enlace}{cliente}", true)]
    [InlineData("{cliente}{folio}{taller}{total}{enlace}", true)]
    [InlineData("Hola {cliente}. {enlace} Gracias", true)]
    [InlineData("{enlace}x}", false)]
    [InlineData("{enlace}{", false)]
    [InlineData("{enlac", false)]
    [InlineData("{enlace}{cliente", false)]
    [InlineData(null, false)]
    [InlineData("{enlace}", true)]
    public void PlantillaRevisaCadaLlave(string? plantilla, bool valida) => Assert.Equal(valida, PlantillaMensaje.EsValida(plantilla));

    [Fact]
    public void VigenciaValidaArgumentos()
    {
        Assert.Throws<ArgumentNullException>(() => Vigencia.VigenteHasta(Ahora, 1, null!));
        Assert.Throws<ArgumentNullException>(() => Vigencia.ExpiraEn(new DateOnly(2026, 12, 28), null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => Vigencia.VigenteHasta(Ahora, 0, Cdmx));
        Assert.Throws<ArgumentOutOfRangeException>(() => Vigencia.VigenteHasta(Ahora, 91, Cdmx));
        Assert.Equal(new DateOnly(2026, 12, 14), Vigencia.VigenteHasta(Ahora, 1, Cdmx));
        Assert.Equal(new DateOnly(2027, 3, 13), Vigencia.VigenteHasta(Ahora, 90, Cdmx));
    }

    [Fact]
    public void FolioValidaArgumentos()
    {
        Assert.Throws<ArgumentNullException>(() => Folio.De(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => Folio.De("1234567"));
        Assert.Equal("CL-ABCDEFGH", Folio.De("abcdefgh"));
        Assert.Throws<ArgumentNullException>(() => TokenCompartido.Hash(null!));
    }

    [Fact]
    public void PendientesValidaLaCotizacionYDetectaUnaCompletaSinImporte()
    {
        Assert.Throws<ArgumentNullException>(() => ValidadorCompartir.Pendientes(null!, Perfil()));

        var pendientes = ValidadorCompartir.Pendientes(Cotizacion("Cliente", Partida("p1", EstadoPartida.Completa, importe: null)), Perfil());

        Assert.Equal([new Pendiente(TipoPendiente.PartidaSinPrecio, "p1")], pendientes);
    }

    [Fact]
    public void ConstructorValidaArgumentosYPendientes()
    {
        var cotizacion = Cotizacion("Cliente", Partida("p1"));
        var fecha = new DateOnly(2026, 12, 28);

        Assert.Throws<ArgumentNullException>(() => ConstructorInstantanea.Construir(null!, Perfil(), Vista(), Ahora, fecha));
        Assert.Throws<ArgumentNullException>(() => ConstructorInstantanea.Construir(cotizacion, null!, Vista(), Ahora, fecha));
        Assert.Throws<ArgumentNullException>(() => ConstructorInstantanea.Construir(cotizacion, Perfil(), null!, Ahora, fecha));
        var error = Assert.Throws<InvalidOperationException>(
            () => ConstructorInstantanea.Construir(Cotizacion(null, Partida("p1")), Perfil(), Vista(), Ahora, fecha));
        Assert.Equal("La cotización tiene pendientes y no se puede compartir.", error.Message);
        Assert.Throws<ArgumentOutOfRangeException>(() => ConstructorInstantanea.PrecioUnitario(10m, 0));
        Assert.Equal(10m, ConstructorInstantanea.PrecioUnitario(10m, 1));
        Assert.Throws<ArgumentNullException>(() => ConstructorInstantanea.Legible(null!));
        Assert.Equal(string.Empty, ConstructorInstantanea.Legible(string.Empty));
        Assert.Equal(string.Empty, ConstructorInstantanea.Legible("__"));
        Assert.Equal("Línea 2", ConstructorInstantanea.Legible("línea__2"));
    }

    [Fact]
    public void LaInstantaneaUsaLosNombresDelCatalogoYLasCantidadesGuardadas()
    {
        var vista = new List<MaterialPersonal>
        {
            new("claro_6mm", "Mano de obra homónima", CategoriaMaterial.ManoObra, Unidad.Pieza, Dinero.Mxn(1m), OrigenMaterial.Propio, true, null, null, null, null),
            new("linea_2_natural", "Perfil", CategoriaMaterial.Perfil, Unidad.Ml, Dinero.Mxn(1m), OrigenMaterial.Propio, true, null, "Eurovent 2", "Natural mate", null)
        };

        var partida = ConstructorInstantanea.Construir(Cotizacion("Cliente", Partida("p1")), Perfil(), vista, Ahora, new DateOnly(2026, 12, 28))
            .Partidas.Single();

        Assert.Equal("Eurovent 2", partida.Linea);
        Assert.Equal("Natural mate", partida.Acabado);
        Assert.Equal("Claro 6mm", partida.Vidrio);
        Assert.Equal(5.4m, partida.AreaVidrioM2);
        Assert.Equal(10.8m, partida.MetrosLinealesPerfil);
    }

    [Fact]
    public void SinCantidadesGuardadasLaInstantaneaMuestraCero()
    {
        var partida = Partida("p1") with { AreaVidrioM2 = null, MetrosLinealesPerfil = null };

        var publica = ConstructorInstantanea.Construir(Cotizacion("Cliente", partida), Perfil(), [], Ahora, new DateOnly(2026, 12, 28))
            .Partidas.Single();

        Assert.Equal(0m, publica.AreaVidrioM2);
        Assert.Equal(0m, publica.MetrosLinealesPerfil);
        Assert.Equal("Linea 2", publica.Linea);
    }

    [Fact]
    public void CambiarClienteValidaRecortaYPasaAUtc()
    {
        var cotizacion = Cotizacion(null, Partida("p1"));

        Assert.Equal(ErroresCotizacion.ClienteInvalido, cotizacion.CambiarCliente("  ", Ahora).Error);
        Assert.Equal(ErroresCotizacion.ClienteInvalido, cotizacion.CambiarCliente(new string('c', 121), Ahora).Error);
        Assert.Null(cotizacion.Cliente);

        Assert.True(cotizacion.CambiarCliente(" " + new string('c', 120) + " ", Ahora.ToOffset(TimeSpan.FromHours(-6))).EsExitoso);
        Assert.Equal(new string('c', 120), cotizacion.Cliente);
        Assert.Equal(Ahora, cotizacion.ActualizadaEn);
        Assert.Equal(TimeSpan.Zero, cotizacion.ActualizadaEn!.Value.Offset);

        cotizacion.Archivar(Ahora);
        Assert.Equal(ErroresCotizacion.NoEditable, cotizacion.CambiarCliente("Otro", Ahora).Error);
        Assert.Equal(ErroresCotizacion.ClienteInvalido, cotizacion.CambiarCliente(null, Ahora).Error);
        Assert.Equal(new string('c', 120), cotizacion.Cliente);
    }
}
