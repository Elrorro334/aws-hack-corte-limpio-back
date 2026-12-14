using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Conversacion;
using CorteLimpio.Domain.Cotizaciones;
using Xunit;

namespace CorteLimpio.Domain.Tests.Conversacion;

public sealed class ConversacionDominioTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);

    private static Medida Mm(int valor) => Medida.EnMilimetros(valor).Valor;

    private static EspecificacionPartida Ventana(int ancho = 1500) =>
        new(TipoPieza.VentanaCorrediza, Mm(ancho), Mm(1200), 1, "linea_2", "natural", "claro_6mm", null, []);

    private static EspecificacionPartida Cancel() =>
        new(TipoPieza.CancelBano, Mm(1200), Mm(1900), 1, "linea_2", "natural", "claro_6mm", "puerta", []);

    private static Partida Calcular(string id, EspecificacionPartida especificacion) =>
        CalculadoraCotizacion.CalcularPartida(id, especificacion, CatalogoPrueba.Crear());

    private static List<Partida> Tres() => [Calcular("p1", Ventana()), Calcular("p2", Cancel()), Calcular("p3", Ventana(900))];

    private static CambiosCotizacion Cambios(
        IReadOnlyList<EspecificacionPartida>? agregar = null,
        IReadOnlyList<ActualizacionPartida>? actualizar = null,
        IReadOnlyList<string>? eliminar = null) => new(agregar ?? [], actualizar ?? [], eliminar ?? []);

    [Fact]
    public void CA_008_03_A_05_AplicaEnOrdenEliminarActualizarAgregarYRecalcula()
    {
        var actuales = Tres();
        var ids = new Queue<string>(["n1", "n2"]);
        var cambios = Cambios(
            agregar: [Cancel()],
            actualizar: [new ActualizacionPartida("p1") { Ancho = Opcional.Con<Medida?>(Mm(1800)) }],
            eliminar: ["p2"]);

        var resultado = AplicadorCambios.Aplicar(actuales, cambios, CatalogoPrueba.Crear(), 0.16m, ids.Dequeue);

        Assert.True(resultado.EsExitoso);
        var aplicados = resultado.Valor;
        Assert.Equal(["p1", "p3", "n1"], aplicados.Partidas.Select(p => p.Id));
        Assert.Equal(1800, aplicados.Partidas[0].Especificacion.Ancho!.Value.Milimetros);
        Assert.Equal(1200, aplicados.Partidas[0].Especificacion.Alto!.Value.Milimetros);
        Assert.NotEqual(actuales[0].Importe, aplicados.Partidas[0].Importe);
        Assert.Same(actuales[2], aplicados.Partidas[1]);
        Assert.Equal(CalculadoraCotizacion.CalcularTotales(aplicados.Partidas, 0.16m), aplicados.Totales);
        Assert.Equal(["n1"], aplicados.Resumen.Agregadas);
        Assert.Equal(["p1"], aplicados.Resumen.Actualizadas);
        Assert.Equal(["p2"], aplicados.Resumen.Eliminadas);
        Assert.Single(ids);
    }

    [Fact]
    public void FR_008_07_NullExplicitoVaciaElCampoYLaPartidaQuedaIncompleta()
    {
        var cambios = Cambios(actualizar: [new ActualizacionPartida("p1") { Vidrio = Opcional.Con<string?>(null) }]);

        var resultado = AplicadorCambios.Aplicar(Tres(), cambios, CatalogoPrueba.Crear(), 0.16m, () => "x");

        var partida = resultado.Valor.Partidas[0];
        Assert.Null(partida.Especificacion.Vidrio);
        Assert.Equal(EstadoPartida.Incompleta, partida.Estado);
        Assert.Null(partida.Importe);
    }

    [Fact]
    public void FR_008_07_AplicarA_SoloReemplazaLoEnviado()
    {
        var actual = Cancel();
        var todo = new ActualizacionPartida("p1")
        {
            TipoPieza = Opcional.Con(TipoPieza.VentanaCorrediza),
            Ancho = Opcional.Con<Medida?>(null),
            Alto = Opcional.Con<Medida?>(Mm(1000)),
            Cantidad = Opcional.Con(3),
            LineaAluminio = Opcional.Con<string?>("linea_3"),
            Acabado = Opcional.Con<string?>("negro"),
            Vidrio = Opcional.Con<string?>("templado_10mm"),
            Notas = Opcional.Con<string?>(null),
            Preguntas = Opcional.Con<IReadOnlyList<string>>(["¿Color?"])
        };

        Assert.Equal(actual, new ActualizacionPartida("p1").AplicarA(actual));
        var nueva = todo.AplicarA(actual);
        Assert.Equal(TipoPieza.VentanaCorrediza, nueva.TipoPieza);
        Assert.Null(nueva.Ancho);
        Assert.Equal(1000, nueva.Alto!.Value.Milimetros);
        Assert.Equal(3, nueva.Cantidad);
        Assert.Equal("linea_3", nueva.LineaAluminio);
        Assert.Equal("negro", nueva.Acabado);
        Assert.Equal("templado_10mm", nueva.Vidrio);
        Assert.Null(nueva.Notas);
        Assert.Equal(["¿Color?"], nueva.Preguntas);
        Assert.Throws<ArgumentNullException>(() => todo.AplicarA(null!));
    }

    [Theory]
    [InlineData("eliminar", "La partida zz no existe en el estado actual.")]
    [InlineData("actualizar", "La partida zz no existe en el estado actual.")]
    [InlineData("repetida", "La partida p1 aparece en más de una operación.")]
    [InlineData("doble", "La partida p2 aparece en más de una operación.")]
    public void CA_008_06_IdsInexistentesORepetidos_SeDescriben(string caso, string esperado)
    {
        var cambios = caso switch
        {
            "eliminar" => Cambios(eliminar: ["zz"]),
            "actualizar" => Cambios(actualizar: [new ActualizacionPartida("zz")]),
            "repetida" => Cambios(actualizar: [new ActualizacionPartida("p1")], eliminar: ["p1"]),
            _ => Cambios(eliminar: ["p2", "p2"])
        };

        Assert.Equal(esperado, AplicadorCambios.Validar(Tres(), cambios));
        var resultado = AplicadorCambios.Aplicar(Tres(), cambios, CatalogoPrueba.Crear(), 0.16m, () => "x");
        Assert.True(resultado.EsFallido);
        Assert.Equal("CAMBIOS_INVALIDOS", resultado.Error!.Codigo);
        Assert.Equal(esperado, resultado.Error.Mensaje);
        Assert.Equal(TipoError.Validacion, resultado.Error.Tipo);
    }

    [Fact]
    public void FR_008_08_MasDeCincuentaPartidas_SeRechazaYCincuentaSeAcepta()
    {
        var tres = Tres();
        var cuarentaYSiete = Enumerable.Range(0, 47).Select(_ => Ventana()).ToList();

        Assert.Null(AplicadorCambios.Validar(tres, Cambios(agregar: cuarentaYSiete)));
        Assert.Equal(
            "La cotización quedaría con 51 partidas y el máximo es 50.",
            AplicadorCambios.Validar(tres, Cambios(agregar: [.. cuarentaYSiete, Ventana()])));
        Assert.Null(AplicadorCambios.Validar(tres, Cambios(agregar: [.. cuarentaYSiete, Ventana()], eliminar: ["p1"])));
        Assert.Equal(50, AplicadorCambios.MaximoPartidas);
    }

    [Fact]
    public void Aplicador_ArgumentosNulos_Lanzan()
    {
        Assert.Throws<ArgumentNullException>(() => AplicadorCambios.Validar(null!, Cambios()));
        Assert.Throws<ArgumentNullException>(() => AplicadorCambios.Validar([], null!));
        Assert.Throws<ArgumentNullException>(() => AplicadorCambios.Aplicar([], Cambios(), null!, 0.16m, () => "x"));
        Assert.Throws<ArgumentNullException>(() => AplicadorCambios.Aplicar([], Cambios(), CatalogoPrueba.Crear(), 0.16m, null!));
    }

    [Fact]
    public void Cambios_EstaVacioSoloSinOperaciones()
    {
        Assert.True(Cambios().EstaVacio);
        Assert.False(Cambios(agregar: [Ventana()]).EstaVacio);
        Assert.False(Cambios(actualizar: [new ActualizacionPartida("p1")]).EstaVacio);
        Assert.False(Cambios(eliminar: ["p1"]).EstaVacio);
        Assert.Empty(ResumenCambios.Vacio.Agregadas);
        Assert.Empty(ResumenCambios.Vacio.Actualizadas);
        Assert.Empty(ResumenCambios.Vacio.Eliminadas);
    }

    [Fact]
    public void Opcional_DistingueNoEnviadoDeNulo()
    {
        Assert.Equal("actual", default(Opcional<string?>).O("actual"));
        Assert.Null(Opcional.Con<string?>(null).O("actual"));
        Assert.Equal("nuevo", Opcional.Con<string?>("nuevo").O("actual"));
        Assert.True(Opcional.Con(1).Enviado);
        Assert.False(default(Opcional<int>).Enviado);
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 2)]
    [InlineData(2, 3)]
    [InlineData(29, 30)]
    public void Reglas_SiguienteTurno(int guardados, int siguiente) =>
        Assert.Equal(siguiente, ReglasConversacion.SiguienteTurno(guardados));

    [Fact]
    public void FR_008_13_LaConversacionSeLlenaATreintaTurnos()
    {
        Assert.False(ReglasConversacion.EstaLlena(29));
        Assert.True(ReglasConversacion.EstaLlena(30));
        Assert.True(ReglasConversacion.EstaLlena(31));
        Assert.Equal(30, ReglasConversacion.MaximoTurnos);
        Assert.Equal(10, ReglasConversacion.TurnosEnContexto);
        Assert.Equal(3, ReglasConversacion.MaximoImagenes);
        Assert.Equal(2000, ReglasConversacion.LongitudMaximaTexto);
        Assert.Equal(600, ReglasConversacion.LongitudMaximaRespuesta);
    }

    [Fact]
    public void Errores_CodigosTiposYMensajes()
    {
        var imagen = ErroresConversacion.ImagenInvalida("01JF0000000000000000000ABC");
        Assert.Equal("IMAGEN_INVALIDA", imagen.Codigo);
        Assert.Equal(TipoError.Validacion, imagen.Tipo);
        Assert.Equal(
            "La imagen 01JF0000000000000000000ABC no existe, ya se usó, expiró o no es una imagen JPEG, PNG o WebP válida de hasta 2000 px por lado.",
            imagen.Mensaje);

        var llena = ErroresConversacion.ConversacionLlena;
        Assert.Equal("CONVERSACION_LLENA", llena.Codigo);
        Assert.Equal(TipoError.Conflicto, llena.Tipo);
        Assert.Equal("La cotización ya tiene 30 turnos de conversación. Edita las partidas directamente.", llena.Mensaje);
    }

    [Fact]
    public void Turno_GuardaConteosYTokens()
    {
        var turno = new Turno(2, "agrega", 1, "Listo.", ResumenCambios.Vacio, Ahora) { TokensEntrada = 10, TokensSalida = 5 };

        Assert.Equal(10, turno.TokensEntrada);
        Assert.Equal(5, turno.TokensSalida);
        Assert.Null(new Turno(1, "", 0, "", ResumenCambios.Vacio, Ahora).TokensEntrada);
    }

    [Fact]
    public void Cotizacion_CuentaTurnos()
    {
        var partidas = Tres();
        var totales = CalculadoraCotizacion.CalcularTotales(partidas, 0.16m);
        var nueva = Cotizacion.CrearBorrador("c1", "u1", null, "ventana", partidas, totales, Ahora);
        var antigua = Cotizacion.Rehidratar("c2", "u1", EstadoCotizacion.Borrador, null, "ventana", partidas, totales, Ahora, null);
        var con = Cotizacion.Rehidratar("c3", "u1", EstadoCotizacion.Borrador, null, "ventana", partidas, totales, Ahora, null, null, null, 7);

        Assert.Equal(1, nueva.Turnos);
        Assert.Equal(0, antigua.Turnos);
        Assert.Equal(7, con.Turnos);
        nueva.RegistrarTurno(2);
        Assert.Equal(2, nueva.Turnos);
        Assert.Throws<ArgumentOutOfRangeException>(() => nueva.RegistrarTurno(2));
        antigua.RegistrarTurno(2);
        Assert.Equal(2, antigua.Turnos);
        Assert.Equal("Cotización creada a partir de imágenes.", Cotizacion.DescripcionSoloImagenes);
    }
}
