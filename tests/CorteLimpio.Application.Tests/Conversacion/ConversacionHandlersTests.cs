using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Conversacion;
using CorteLimpio.Application.Cotizaciones.GenerarBorrador;
using CorteLimpio.Application.Tests.Catalogo.Personal;
using CorteLimpio.Application.Tests.Dobles;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Conversacion;
using CorteLimpio.Domain.Cotizaciones;
using Xunit;

namespace CorteLimpio.Application.Tests.Conversacion;

public sealed class ConversacionHandlersTests
{
    private const string Ajeno = "01JF9999999999999999999999";

    private readonly CopilotoFalso _copiloto = new();
    private readonly CopilotoConversacionFalso _conversacion = new();
    private readonly CotizacionesEnMemoria _cotizaciones = new();
    private readonly ConversacionesEnMemoria _turnos;
    private readonly AlmacenCargasFalso _almacen = new();
    private readonly RegistroCargasFalso _registro = new();
    private readonly GeneradorSecuencial _generador = new();
    private readonly RelojFijo _reloj = new();
    private readonly UsuarioFijo _usuario = new();
    private readonly CuotasFalsas _cuotas = new();
    private readonly IdempotenciaFalsa _idempotencia = new();
    private readonly LoggerCapturado<EnviarMensajeHandler> _logger = new();

    public ConversacionHandlersTests() => _turnos = new ConversacionesEnMemoria(_cotizaciones);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private ImagenesTurno Imagenes() => new(_almacen, _registro);

    private GenerarBorradorHandler Borrador() => new(
        _copiloto, _conversacion, new CatalogoFalso(), _turnos, Imagenes(), _generador, _reloj, _usuario, new ParametrosFijos());

    private EnviarMensajeHandler Mensajes() => new(
        _conversacion, new RecalculoTurno(new CatalogoFalso(), new ParametrosFijos(), _generador, _reloj), _cotizaciones, _turnos, Imagenes(), _usuario, _logger);

    private EnviarMensajeProtegido Protegido() => new(Mensajes(), _idempotencia, _cuotas, _cotizaciones, _turnos, _usuario);

    private string Subir(byte[]? datos = null, string tipo = "image/png")
    {
        var id = _generador.Nuevo();
        _almacen.Objetos[(_usuario.Id, id)] = new ImagenCargada(tipo, datos ?? ImagenesPrueba.Png());
        return id;
    }

    private async Task<string> CrearCotizacion()
    {
        _copiloto.Respuesta = Result.Exito<IReadOnlyList<EspecificacionPartida>>([Especificaciones.Corrediza()]);
        var resultado = await Borrador().Handle(new GenerarBorradorCommand("2 ventanas corredizas", null), Ct);
        return resultado.Valor.Id;
    }

    private static CambiosCotizacion Agregar(params EspecificacionPartida[] partidas) => new(partidas, [], []);

    private static CambiosCotizacion SinCambios => new([], [], []);

    [Fact]
    public async Task CA_008_01_SolicitarCargas_FirmaUnaPorImagenYConsumeCuotaDeCargas()
    {
        var handler = new SolicitarCargasHandler(_almacen, _cuotas, _generador, _usuario);

        var resultado = await handler.Handle(
            new SolicitarCargasCommand([new CargaSolicitada("image/jpeg", 1000), new CargaSolicitada("image/webp", FormatosImagen.BytesMaximos)]),
            Ct);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(2, resultado.Valor.Count);
        Assert.Equal(1, _cuotas.Consumos);
        Assert.Equal(2, _cuotas.Unidades);
        Assert.Equal(AmbitoCuota.Cargas, _cuotas.Ambito);
        Assert.Equal(
            [("usuario-a", resultado.Valor[0].Id, FormatoImagen.Jpeg, 1000L), ("usuario-a", resultado.Valor[1].Id, FormatoImagen.Webp, (long)FormatosImagen.BytesMaximos)],
            _almacen.Firmas);
        Assert.NotEqual(resultado.Valor[0].Id, resultado.Valor[1].Id);
        Assert.Equal("https://cargas.example/", resultado.Valor[0].Url);
        Assert.Equal($"cargas/usuario-a/{resultado.Valor[0].Id}", resultado.Valor[0].Campos["key"]);
        Assert.Equal(new DateTimeOffset(2026, 12, 14, 10, 15, 0, TimeSpan.Zero), resultado.Valor[0].ExpiraEn);
    }

    public static TheoryData<CargaSolicitada?[]?> CargasInvalidas => new()
    {
        (CargaSolicitada?[]?)null,
        Array.Empty<CargaSolicitada?>(),
        new CargaSolicitada?[] { new("image/png", 1), new("image/png", 1), new("image/png", 1), new("image/png", 1) },
        new CargaSolicitada?[] { new("image/gif", 10) },
        new CargaSolicitada?[] { new(null, 10) },
        new CargaSolicitada?[] { new("image/png", 0) },
        new CargaSolicitada?[] { new("image/png", FormatosImagen.BytesMaximos + 1) },
        new CargaSolicitada?[] { null },
    };

    [Theory]
    [MemberData(nameof(CargasInvalidas), DisableDiscoveryEnumeration = true)]
    public async Task CA_008_02_SolicitarCargas_RechazaSinConsumirCuota(CargaSolicitada?[]? cargas)
    {
        var handler = new SolicitarCargasHandler(_almacen, _cuotas, _generador, _usuario);

        var resultado = await handler.Handle(new SolicitarCargasCommand(cargas!), Ct);

        Assert.Equal("PARAMETROS_INVALIDOS", resultado.Error!.Codigo);
        Assert.Equal(0, _cuotas.Consumos);
        Assert.Empty(_almacen.Firmas);
    }

    [Fact]
    public async Task CA_008_02_SolicitarCargas_MensajesDeValidacion()
    {
        var handler = new SolicitarCargasHandler(_almacen, _cuotas, _generador, _usuario);

        var vacia = await handler.Handle(new SolicitarCargasCommand([]), Ct);
        var tipo = await handler.Handle(new SolicitarCargasCommand([new CargaSolicitada("image/gif", 1)]), Ct);

        Assert.Equal("Pide entre 1 y 3 cargas.", vacia.Error!.Mensaje);
        Assert.Equal("Cada imagen debe ser image/jpeg, image/png o image/webp de 1 a 1572864 bytes.", tipo.Error!.Mensaje);
        Assert.Equal(3, (await handler.Handle(new SolicitarCargasCommand([new("image/png", 1), new("image/png", 1), new("image/png", 1)]), Ct)).Valor.Count);
    }

    [Fact]
    public async Task NFR_008_13_SolicitarCargas_SinCuotaDevuelve429SinFirmar()
    {
        _cuotas.Resultado = new ResultadoCuota(false, TimeSpan.FromMinutes(12));
        var handler = new SolicitarCargasHandler(_almacen, _cuotas, _generador, _usuario);

        var resultado = await handler.Handle(new SolicitarCargasCommand([new CargaSolicitada("image/png", 10)]), Ct);

        Assert.Equal("LIMITE_EXCEDIDO", resultado.Error!.Codigo);
        Assert.Empty(_almacen.Firmas);
        await Assert.ThrowsAsync<ArgumentNullException>(() => handler.Handle(null!, Ct));
    }

    [Fact]
    public async Task CA_008_03_TurnoConCambios_RecalculaGuardaYAudita()
    {
        var id = await CrearCotizacion();
        var imagen = Subir();
        _conversacion.Responder("Agregué el cancel.", Agregar(new EspecificacionPartida(
            TipoPieza.CancelBano, Medida.EnMilimetros(1200).Valor, Medida.EnMilimetros(1900).Valor, 1, "linea_2", "natural", "claro_6mm", null, [])));
        _reloj.Ahora = _reloj.Ahora.AddMinutes(5);

        var resultado = await Mensajes().Handle(new EnviarMensajeCommand(id, "  agrega un cancel  ", [imagen], SolicitudId: "sol-1"), Ct);

        Assert.True(resultado.EsExitoso);
        var mensaje = resultado.Valor.Mensaje;
        Assert.Equal(2, mensaje.Turno);
        Assert.Equal("agrega un cancel", mensaje.Texto);
        Assert.Equal(1, mensaje.Imagenes);
        Assert.Equal("Agregué el cancel.", mensaje.Respuesta);
        Assert.Equal(_reloj.Ahora, mensaje.CreadoEn);
        Assert.Equal(2, resultado.Valor.Cotizacion.Partidas.Count);
        Assert.Equal([resultado.Valor.Cotizacion.Partidas[1].Id], mensaje.Cambios.Agregadas);
        Assert.Empty(mensaje.Cambios.Actualizadas);
        Assert.Empty(mensaje.Cambios.Eliminadas);
        Assert.Equal(_reloj.Ahora, resultado.Valor.Cotizacion.ActualizadaEn);
        Assert.Equal((1, true), _turnos.Guardados.Single());
        Assert.Equal(2, _cotizaciones.Datos.Values.Single().Turnos);
        Assert.Equal(2, _cotizaciones.Datos.Values.Single().Partidas.Count);

        var contexto = _conversacion.Contextos.Last();
        Assert.Equal("agrega un cancel", contexto.Texto);
        Assert.Equal(FormatoImagen.Png, Assert.Single(contexto.Imagenes).Formato);
        Assert.Single(contexto.Partidas);
        Assert.Equal([1], contexto.Historial.Select(t => t.Numero));
        Assert.Equal("La partida zz no existe en el estado actual.", contexto.Validar(new CambiosCotizacion([], [], ["zz"])));
        Assert.Null(contexto.Validar(SinCambios));

        Assert.Contains((_usuario.Id, imagen), _almacen.Borrados);
        var log = Assert.Single(_logger.Mensajes, m => m.Contains("turno", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(id, log, StringComparison.Ordinal);
        Assert.Contains("sol-1", log, StringComparison.Ordinal);
        Assert.DoesNotContain("agrega un cancel", log, StringComparison.Ordinal);
        Assert.DoesNotContain("usuario-a", log, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FR_008_09_TurnoSinCambios_SoloGuardaElTurno()
    {
        var id = await CrearCotizacion();
        _conversacion.Responder("¿De qué color?", SinCambios);

        var resultado = await Mensajes().Handle(new EnviarMensajeCommand(id, "una más", null), Ct);

        Assert.True(resultado.EsExitoso);
        Assert.Equal((1, false), _turnos.Guardados.Single());
        Assert.Equal(0, _cotizaciones.Actualizaciones);
        Assert.Null(resultado.Valor.Cotizacion.ActualizadaEn);
        Assert.Equal(0, resultado.Valor.Mensaje.Imagenes);
        Assert.Empty(_almacen.Borrados);
    }

    [Fact]
    public async Task FR_008_10_ContextoUsaLosUltimosDiezTurnosEnOrden()
    {
        var id = await CrearCotizacion();
        for (var i = 0; i < 12; i++)
        {
            _conversacion.Responder($"r{i}", SinCambios);
            Assert.True((await Mensajes().Handle(new EnviarMensajeCommand(id, $"t{i}", null), Ct)).EsExitoso);
        }

        var historial = _conversacion.Contextos.Last().Historial;
        Assert.Equal(Enumerable.Range(3, 10), historial.Select(t => t.Numero));
        Assert.Equal(13, _cotizaciones.Datos.Values.Single().Turnos);
    }

    [Fact]
    public async Task CA_008_13_ConversacionLlena_NoLlamaAlCopiloto()
    {
        var id = await CrearCotizacion();
        var cotizacion = _cotizaciones.Datos.Values.Single();
        for (var n = 2; n <= ReglasConversacion.MaximoTurnos; n++)
        {
            cotizacion.RegistrarTurno(n);
        }

        var imagen = Subir();
        var resultado = await Mensajes().Handle(new EnviarMensajeCommand(id, "otra", [imagen]), Ct);

        Assert.Equal("CONVERSACION_LLENA", resultado.Error!.Codigo);
        Assert.Empty(_conversacion.Contextos);
        Assert.Contains((_usuario.Id, imagen), _almacen.Borrados);
    }

    [Fact]
    public async Task CA_008_14_Archivada_Devuelve409()
    {
        var id = await CrearCotizacion();
        _cotizaciones.Datos.Values.Single().Archivar(_reloj.Ahora);

        var resultado = await Mensajes().Handle(new EnviarMensajeCommand(id, "hola", null), Ct);

        Assert.Equal("COTIZACION_ARCHIVADA", resultado.Error!.Codigo);
        Assert.Empty(_conversacion.Contextos);
    }

    [Theory]
    [InlineData("no-es-ulid")]
    [InlineData(Ajeno)]
    public async Task CA_008_15_IdInvalidoOAjeno_Devuelve404(string id)
    {
        await CrearCotizacion();

        var resultado = await Mensajes().Handle(new EnviarMensajeCommand(id, "hola", null), Ct);

        Assert.Equal("COTIZACION_NO_ENCONTRADA", resultado.Error!.Codigo);
    }

    [Fact]
    public async Task CA_008_15_CotizacionDeOtroUsuario_Devuelve404()
    {
        var id = await CrearCotizacion();
        _usuario.Id = "usuario-b";

        Assert.Equal("COTIZACION_NO_ENCONTRADA", (await Mensajes().Handle(new EnviarMensajeCommand(id, "hola", null), Ct)).Error!.Codigo);
        Assert.Equal("COTIZACION_NO_ENCONTRADA", (await new ListarMensajesHandler(_cotizaciones, _turnos, _usuario).Handle(new ListarMensajesQuery(id), Ct)).Error!.Codigo);
    }

    public static TheoryData<string?, string[]?, string> MensajesInvalidos => new()
    {
        { null, null, "Envía un texto o al menos una imagen." },
        { "   ", [], "Envía un texto o al menos una imagen." },
        { new string('a', 2001), null, "El texto admite hasta 2000 caracteres." },
        { "hola", ["no-ulid"], "Envía hasta 3 imágenes con ids de carga válidos y sin repetir." },
        { "hola", [Ajeno, Ajeno], "Envía hasta 3 imágenes con ids de carga válidos y sin repetir." },
        { "hola", [Ajeno, "01JF9999999999999999999998", "01JF9999999999999999999997", "01JF9999999999999999999996"], "Envía hasta 3 imágenes con ids de carga válidos y sin repetir." },
    };

    [Theory]
    [MemberData(nameof(MensajesInvalidos))]
    public async Task CA_008_09_ValidacionAntesDeTocarDatos(string? texto, string[]? imagenes, string mensaje)
    {
        var id = await CrearCotizacion();
        var lecturas = _cotizaciones.Consultas;

        var resultado = await Mensajes().Handle(new EnviarMensajeCommand(id, texto, imagenes), Ct);

        Assert.Equal("PARAMETROS_INVALIDOS", resultado.Error!.Codigo);
        Assert.Equal(mensaje, resultado.Error.Mensaje);
        Assert.Equal(lecturas, _cotizaciones.Consultas);
        Assert.Empty(_almacen.Borrados);
    }

    [Fact]
    public async Task TextoDeDosMilCaracteresEsValido()
    {
        var id = await CrearCotizacion();
        _conversacion.Responder("ok", SinCambios);

        Assert.True((await Mensajes().Handle(new EnviarMensajeCommand(id, new string('a', 2000), null), Ct)).EsExitoso);
    }

    [Fact]
    public async Task SoloImagenSinTexto_EsValido()
    {
        var id = await CrearCotizacion();
        _conversacion.Responder("Vi el croquis.", SinCambios);

        var resultado = await Mensajes().Handle(new EnviarMensajeCommand(id, null, [Subir()]), Ct);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(string.Empty, resultado.Valor.Mensaje.Texto);
    }

    public static TheoryData<string> CasosImagen => ["usada", "faltante", "tipo", "contenido", "dimensiones"];

    [Theory]
    [MemberData(nameof(CasosImagen))]
    public async Task CA_008_10_ImagenInvalida_NoLlamaAlCopilotoYSeBorra(string caso)
    {
        var id = await CrearCotizacion();
        var buena = Subir();
        var mala = caso switch
        {
            "tipo" => Subir(tipo: "image/gif"),
            "contenido" => Subir("no soy imagen"u8.ToArray()),
            "dimensiones" => Subir(ImagenesPrueba.Png(2001, 10)),
            "faltante" => _generador.Nuevo(),
            _ => Subir()
        };
        if (caso == "usada")
        {
            _registro.Usadas.Add((_usuario.Id, mala));
        }

        var resultado = await Mensajes().Handle(new EnviarMensajeCommand(id, "mira", [buena, mala]), Ct);

        Assert.Equal("IMAGEN_INVALIDA", resultado.Error!.Codigo);
        Assert.Contains(mala, resultado.Error.Mensaje, StringComparison.Ordinal);
        Assert.Empty(_conversacion.Contextos);
        Assert.Equal([(_usuario.Id, buena), (_usuario.Id, mala)], _almacen.Borrados);
    }

    [Fact]
    public async Task NFR_008_05_ImagenDeOtroUsuario_EsInvalida()
    {
        var id = await CrearCotizacion();
        var imagen = Subir();
        _usuario.Id = "usuario-b";
        _cotizaciones.Datos[("usuario-b", id)] = _cotizaciones.Datos[("usuario-a", id)];

        var resultado = await Mensajes().Handle(new EnviarMensajeCommand(id, "mira", [imagen]), Ct);

        Assert.True(resultado.EsFallido);
    }

    [Fact]
    public async Task CA_008_11_FallaDelCopiloto_NoGuardaNada()
    {
        var id = await CrearCotizacion();
        var imagen = Subir();
        _conversacion.Fallar(new Error("COPILOTO_NO_DISPONIBLE", "x", TipoError.NoDisponible));

        var resultado = await Mensajes().Handle(new EnviarMensajeCommand(id, "hola", [imagen]), Ct);

        Assert.Equal("COPILOTO_NO_DISPONIBLE", resultado.Error!.Codigo);
        Assert.Empty(_turnos.Guardados);
        Assert.Contains((_usuario.Id, imagen), _almacen.Borrados);
    }

    [Fact]
    public async Task CambiosQueNoSePuedenAplicar_DevuelvenCopilotoNoDisponible()
    {
        var id = await CrearCotizacion();
        _conversacion.Responder("borré", new CambiosCotizacion([], [], ["zz"]));

        var resultado = await Mensajes().Handle(new EnviarMensajeCommand(id, "hola", null), Ct);

        Assert.Equal("COPILOTO_NO_DISPONIBLE", resultado.Error!.Codigo);
        Assert.Empty(_turnos.Guardados);
    }

    [Fact]
    public async Task CA_008_12_ConflictoDeEscritura_Devuelve409()
    {
        var id = await CrearCotizacion();
        _turnos.Conflicto = true;
        _conversacion.Responder("ok", SinCambios);

        var resultado = await Mensajes().Handle(new EnviarMensajeCommand(id, "hola", null), Ct);

        Assert.Equal("COTIZACION_EN_CONFLICTO", resultado.Error!.Codigo);
        Assert.DoesNotContain(_logger.Mensajes, m => m.Contains("turno", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task CotizacionAnterior_ReconstruyeElTurnoUnoYGuardaElDos()
    {
        var id = await CrearCotizacion();
        _turnos.Turnos.Clear();
        var guardada = _cotizaciones.Datos.Values.Single();
        _cotizaciones.Datos[("usuario-a", id)] = Cotizacion.Rehidratar(
            guardada.Id, guardada.PropietarioId, guardada.Estado, guardada.Cliente, guardada.Descripcion,
            guardada.Partidas, guardada.Totales, guardada.CreadaEn, null);
        _conversacion.Responder("ok", SinCambios);

        var resultado = await Mensajes().Handle(new EnviarMensajeCommand(id, "hola", null), Ct);

        Assert.Equal(2, resultado.Valor.Mensaje.Turno);
        Assert.Equal((0, false), _turnos.Guardados.Single());
        var primero = Assert.Single(_conversacion.Contextos.Last().Historial);
        Assert.Equal("2 ventanas corredizas", primero.Texto);
        Assert.Equal(string.Empty, primero.Respuesta);

        var listado = await new ListarMensajesHandler(_cotizaciones, _turnos, _usuario).Handle(new ListarMensajesQuery(id), Ct);
        Assert.Equal([1, 2], listado.Valor.Turnos.Select(t => t.Turno));
        Assert.Equal(30, listado.Valor.MaximoTurnos);
        Assert.Equal(guardada.CreadaEn, listado.Valor.Turnos[0].CreadoEn);
    }

    [Fact]
    public async Task FR_008_11_ListarMensajes_OrdenAscendente()
    {
        var id = await CrearCotizacion();
        _conversacion.Responder("ok", SinCambios);
        await Mensajes().Handle(new EnviarMensajeCommand(id, "hola", [Subir()]), Ct);
        _turnos.Turnos[("usuario-a", id)].Reverse();

        var listado = await new ListarMensajesHandler(_cotizaciones, _turnos, _usuario).Handle(new ListarMensajesQuery(id), Ct);

        Assert.Equal([1, 2], listado.Valor.Turnos.Select(t => t.Turno));
        Assert.Equal("Generé el borrador con 1 partidas.", listado.Valor.Turnos[0].Respuesta);
        Assert.Equal(1, listado.Valor.Turnos[1].Imagenes);
        Assert.Equal("COTIZACION_NO_ENCONTRADA", (await new ListarMensajesHandler(_cotizaciones, _turnos, _usuario).Handle(new ListarMensajesQuery("x"), Ct)).Error!.Codigo);
        await Assert.ThrowsAsync<ArgumentNullException>(() => new ListarMensajesHandler(_cotizaciones, _turnos, _usuario).Handle(null!, Ct));
    }

    [Fact]
    public async Task NFR_008_12_Protegido_ConsumeCuotaPonderadaYCompletaConReferencia()
    {
        var id = await CrearCotizacion();
        _conversacion.Responder("ok", SinCambios);
        var clave = Guid.NewGuid().ToString();

        var resultado = await Protegido().Handle(new EnviarMensajeCommand(id, "hola", [Subir(), Subir()], clave), Ct);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(3, _cuotas.Unidades);
        Assert.Equal(AmbitoCuota.Copiloto, _cuotas.Ambito);
        Assert.Equal([$"reservar:usuario-a:{clave}", $"completar:{id}#2"], _idempotencia.Eventos);
        Assert.Equal(64, EnviarMensajeProtegido.Huella(new EnviarMensajeCommand(id, " hola ", null)).Length);
    }

    [Fact]
    public async Task NFR_008_12_Protegido_RepiteElTurnoGuardado()
    {
        var id = await CrearCotizacion();
        _conversacion.Responder("ok", SinCambios);
        var clave = Guid.NewGuid().ToString();
        var comando = new EnviarMensajeCommand(id, "hola", null, clave);
        var primero = await Protegido().Handle(comando, Ct);
        _idempotencia.Previo = new RegistroIdempotencia(EnviarMensajeProtegido.Huella(comando), $"{id}#2");

        var repetido = await Protegido().Handle(comando, Ct);

        Assert.True(repetido.EsExitoso);
        Assert.Equal(primero.Valor.Mensaje, repetido.Valor.Mensaje);
        Assert.Equal(1, _cuotas.Consumos);
        Assert.Single(_conversacion.Contextos);
    }

    public static TheoryData<string, string?> RegistrosEnConflicto => new()
    {
        { "huella", "{id}#2" },
        { "ok", null },
        { "ok", "{id}" },
        { "ok", "{id}#9" },
        { "ok", "01JF9999999999999999999999#2" },
    };

    [Theory]
    [MemberData(nameof(RegistrosEnConflicto))]
    public async Task NFR_008_12_Protegido_RegistroPrevioQueNoCoincide_Devuelve409(string huella, string? referencia)
    {
        var id = await CrearCotizacion();
        var comando = new EnviarMensajeCommand(id, "hola", null, Guid.NewGuid().ToString());
        _idempotencia.Previo = new RegistroIdempotencia(
            huella == "ok" ? EnviarMensajeProtegido.Huella(comando) : "otra",
            referencia?.Replace("{id}", id, StringComparison.Ordinal));

        var resultado = await Protegido().Handle(comando, Ct);

        Assert.Equal("IDEMPOTENCIA_EN_CONFLICTO", resultado.Error!.Codigo);
        Assert.Equal(0, _cuotas.Consumos);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("no-uuid")]
    public async Task Protegido_SinClaveValida_NoReserva(string? clave)
    {
        var resultado = await Protegido().Handle(new EnviarMensajeCommand(Ajeno, "hola", null, clave), Ct);

        Assert.Equal("El encabezado Idempotency-Key es obligatorio y debe ser un UUID.", resultado.Error!.Mensaje);
        Assert.Empty(_idempotencia.Eventos);
    }

    [Fact]
    public async Task Protegido_ValidaAntesDeReservar()
    {
        var resultado = await Protegido().Handle(new EnviarMensajeCommand(Ajeno, null, null, Guid.NewGuid().ToString()), Ct);

        Assert.Equal("PARAMETROS_INVALIDOS", resultado.Error!.Codigo);
        Assert.Empty(_idempotencia.Eventos);
    }

    [Fact]
    public async Task Protegido_SinCuotaOConError_Libera()
    {
        var id = await CrearCotizacion();
        _cuotas.Resultado = new ResultadoCuota(false, TimeSpan.FromMinutes(3));

        var sinCuota = await Protegido().Handle(new EnviarMensajeCommand(id, "hola", null, Guid.NewGuid().ToString()), Ct);

        Assert.Equal("LIMITE_EXCEDIDO", sinCuota.Error!.Codigo);
        Assert.Equal("liberar", _idempotencia.Eventos.Last());
        Assert.Empty(_conversacion.Contextos);

        _cuotas.Resultado = new ResultadoCuota(true, TimeSpan.Zero);
        _conversacion.Fallar(new Error("COPILOTO_NO_DISPONIBLE", "x", TipoError.NoDisponible));
        var fallo = await Protegido().Handle(new EnviarMensajeCommand(id, "hola", null, Guid.NewGuid().ToString()), Ct);
        Assert.True(fallo.EsFallido);
        Assert.Equal("liberar", _idempotencia.Eventos.Last());
        Assert.DoesNotContain(_idempotencia.Eventos, e => e.StartsWith("completar", StringComparison.Ordinal));
    }

    [Fact]
    public void Huella_DependeDeIdTextoEImagenes()
    {
        var baseComando = new EnviarMensajeCommand(Ajeno, "hola", ["a"]);

        Assert.Equal(EnviarMensajeProtegido.Huella(baseComando), EnviarMensajeProtegido.Huella(baseComando with { Texto = " hola ", ClaveIdempotencia = "x" }));
        Assert.NotEqual(EnviarMensajeProtegido.Huella(baseComando), EnviarMensajeProtegido.Huella(baseComando with { Texto = "hola2" }));
        Assert.NotEqual(EnviarMensajeProtegido.Huella(baseComando), EnviarMensajeProtegido.Huella(baseComando with { Imagenes = ["b"] }));
        Assert.NotEqual(EnviarMensajeProtegido.Huella(baseComando), EnviarMensajeProtegido.Huella(baseComando with { Id = "01JF9999999999999999999998" }));
        Assert.Throws<ArgumentNullException>(() => EnviarMensajeProtegido.Huella(null!));
    }

    [Fact]
    public async Task Handlers_ArgumentosNulos()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => Mensajes().Handle(null!, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => Protegido().Handle(null!, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => Imagenes().CargarAsync("u", null!, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => Imagenes().BorrarAsync("u", null!));
        Assert.Throws<ArgumentNullException>(() => MapeoConversacion.ADto(null!));
    }

    [Fact]
    public async Task CA_008_01_BorradorConImagenes_UsaLaConversacionYGuardaElTurnoUno()
    {
        var imagen = Subir();
        _conversacion.Responder("Leí el croquis: una ventana.", Agregar(Especificaciones.Corrediza()));

        var resultado = await Borrador().Handle(new GenerarBorradorCommand("", "Cliente", Imagenes: [imagen]), Ct);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(Cotizacion.DescripcionSoloImagenes, resultado.Valor.Descripcion);
        Assert.Equal(0, _copiloto.Invocaciones);
        var turno = Assert.Single(_turnos.Turnos.Values.Single());
        Assert.Equal(1, turno.Numero);
        Assert.Equal(1, turno.Imagenes);
        Assert.Equal("Leí el croquis: una ventana.", turno.Respuesta);
        Assert.Equal(1, _cotizaciones.Datos.Values.Single().Turnos);
        Assert.Contains((_usuario.Id, imagen), _almacen.Borrados);
        var contexto = Assert.Single(_conversacion.Contextos);
        Assert.Empty(contexto.Partidas);
        Assert.Empty(contexto.Historial);
        Assert.NotNull(contexto.Validar(SinCambios));
        Assert.Null(contexto.Validar(Agregar(Especificaciones.Corrediza())));
    }

    [Fact]
    public async Task BorradorConImagenes_SinPartidasOConFalla_NoGuarda()
    {
        var imagen = Subir();
        _conversacion.Fallar(new Error("COPILOTO_NO_DISPONIBLE", "x", TipoError.NoDisponible));

        var resultado = await Borrador().Handle(new GenerarBorradorCommand("ventana", null, Imagenes: [imagen]), Ct);

        Assert.True(resultado.EsFallido);
        Assert.Empty(_cotizaciones.Datos);
        Assert.Contains((_usuario.Id, imagen), _almacen.Borrados);
    }

    [Fact]
    public async Task BorradorSinImagenes_GuardaElTurnoUnoConResumen()
    {
        var id = await CrearCotizacion();

        var turno = Assert.Single(_turnos.Turnos[("usuario-a", id)]);
        Assert.Equal("2 ventanas corredizas", turno.Texto);
        Assert.Equal(0, turno.Imagenes);
        Assert.Equal("Generé el borrador con 1 partidas.", turno.Respuesta);
        Assert.Single(turno.Cambios.Agregadas);
        Assert.Empty(_conversacion.Contextos);
    }

    [Theory]
    [InlineData("", null, "DESCRIPCION_INVALIDA")]
    [InlineData("ventana", "no-ulid", "PARAMETROS_INVALIDOS")]
    public async Task BorradorConImagenes_Validacion(string descripcion, string? imagen, string codigo)
    {
        var resultado = await Borrador().Handle(
            new GenerarBorradorCommand(descripcion, null, Imagenes: imagen is null ? [] : [imagen]),
            Ct);

        Assert.Equal(codigo, resultado.Error!.Codigo);
    }

    [Fact]
    public async Task BorradorConImagenInvalida_DevuelveImagenInvalida()
    {
        var imagen = Subir("nada"u8.ToArray());

        var resultado = await Borrador().Handle(new GenerarBorradorCommand("", null, Imagenes: [imagen]), Ct);

        Assert.Equal("IMAGEN_INVALIDA", resultado.Error!.Codigo);
        Assert.Empty(_conversacion.Contextos);
    }

    [Fact]
    public async Task NFR_008_13_BorradorProtegido_PonderaPorImagen()
    {
        var protegido = new GenerarBorradorProtegido(Borrador(), _idempotencia, _cuotas, _cotizaciones, _usuario);
        _conversacion.Responder("ok", Agregar(Especificaciones.Corrediza()));
        var imagenes = new[] { Subir(), Subir() };
        var comando = new GenerarBorradorCommand("ventana", null, Guid.NewGuid().ToString(), Imagenes: imagenes);

        var resultado = await protegido.Handle(comando, Ct);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(3, _cuotas.Unidades);
        Assert.NotEqual(GenerarBorradorProtegido.Huella(comando), GenerarBorradorProtegido.Huella(comando with { Imagenes = null }));
        Assert.Equal(GenerarBorradorProtegido.Huella(comando with { Imagenes = null }), GenerarBorradorProtegido.Huella(comando with { Imagenes = [] }));
    }
}
