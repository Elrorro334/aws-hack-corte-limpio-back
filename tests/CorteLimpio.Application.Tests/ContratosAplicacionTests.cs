using CorteLimpio.Application.Cotizaciones.BuscarCotizaciones;
using CorteLimpio.Application.Cotizaciones.ObtenerResumen;
using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Catalogo.ObtenerCatalogo;
using CorteLimpio.Application.Cotizaciones.ActualizarPartidas;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Application.Cotizaciones.GenerarBorrador;
using CorteLimpio.Application.Cotizaciones.ObtenerCotizacion;
using CorteLimpio.Application.Tests.Dobles;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Cotizaciones;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CorteLimpio.Application.Tests;

public sealed class ContratosAplicacionTests
{
    private const string IdValido = "01JF0000000000000000000001";
    private readonly CotizacionesEnMemoria _repositorio = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public void ErroresAplicacion_CodigosYMensajesDelContrato()
    {
        Assert.Equal(new Error("DESCRIPCION_INVALIDA", "La descripción debe tener entre 1 y 2000 caracteres.", TipoError.Validacion), ErroresAplicacion.DescripcionInvalida);
        Assert.Equal(new Error("DESCRIPCION_INVALIDA", "El cliente debe tener como máximo 120 caracteres.", TipoError.Validacion), ErroresAplicacion.ClienteInvalido);
        Assert.Equal(new Error("DESCRIPCION_INVALIDA", "El encabezado Idempotency-Key es obligatorio y debe ser un UUID.", TipoError.Validacion), ErroresAplicacion.ClaveIdempotenciaInvalida);
        Assert.Equal(new Error("IDEMPOTENCIA_EN_CONFLICTO", "Esta clave de idempotencia ya se usó con otra solicitud o sigue en proceso.", TipoError.Conflicto), ErroresAplicacion.IdempotenciaEnConflicto);
        Assert.Equal(new Error("CONTENIDO_NO_PERMITIDO", "La descripción contiene contenido no permitido.", TipoError.ContenidoNoPermitido), ErroresAplicacion.ContenidoNoPermitido);
        Assert.Equal(new Error("COPILOTO_NO_DISPONIBLE", "El copiloto no está disponible en este momento. Intenta de nuevo.", TipoError.NoDisponible), ErroresAplicacion.CopilotoNoDisponible);

        var limite = ErroresAplicacion.LimiteExcedido(TimeSpan.FromSeconds(120.4));
        Assert.Equal(("LIMITE_EXCEDIDO", "Demasiadas solicitudes. Intenta más tarde.", TipoError.LimiteExcedido), (limite.Codigo, limite.Mensaje, limite.Tipo));
        Assert.Equal(121, limite.ReintentarEnSegundos);
        Assert.Equal(1, ErroresAplicacion.LimiteExcedido(TimeSpan.Zero).ReintentarEnSegundos);
    }

    [Fact]
    public void DependencyInjection_RegistraLosCasosDeUsoProtegidos()
    {
        var servicios = new ServiceCollection().AddApplication();

        Type Implementacion(Type servicio) => Assert.Single(servicios, d => d.ServiceType == servicio).ImplementationType!;

        Assert.Equal(typeof(ObtenerCatalogoHandler), Implementacion(typeof(IQueryHandler<ObtenerCatalogoQuery, CatalogoDto>)));
        Assert.Equal(typeof(ObtenerCotizacionHandler), Implementacion(typeof(IQueryHandler<ObtenerCotizacionQuery, CotizacionDto>)));
        Assert.Equal(typeof(GenerarBorradorProtegido), Implementacion(typeof(ICommandHandler<GenerarBorradorCommand, CotizacionDto>)));
        Assert.Equal(typeof(GenerarBorradorHandler), Implementacion(typeof(GenerarBorradorHandler)));
        Assert.Equal(typeof(ActualizarPartidasHandler), Implementacion(typeof(ICommandHandler<ActualizarPartidasCommand, CotizacionDto>)));
        Assert.Equal(typeof(BuscarCotizacionesHandler), Implementacion(typeof(IQueryHandler<BuscarCotizacionesQuery, ResultadoBusquedaDto>)));
        Assert.Equal(typeof(ObtenerResumenHandler), Implementacion(typeof(IQueryHandler<ObtenerResumenQuery, ResumenCotizaciones>)));
        var limites = Assert.Single(servicios, d => d.ServiceType == typeof(LimitesRecorrido));
        Assert.Equal(ServiceLifetime.Singleton, limites.Lifetime);
        Assert.Same(LimitesRecorrido.PorDefecto, limites.ImplementationInstance);
        Assert.All(servicios.Where(d => d.ServiceType != typeof(LimitesRecorrido)), d => Assert.Equal(ServiceLifetime.Scoped, d.Lifetime));
    }

    [Fact]
    public async Task IdInvalido_NoConsultaElRepositorio()
    {
        var obtener = new ObtenerCotizacionHandler(_repositorio, new UsuarioFijo());
        var actualizar = new ActualizarPartidasHandler(
            new CatalogoFalso(), _repositorio, new GeneradorSecuencial(), new RelojFijo(), new UsuarioFijo(), new ParametrosFijos());

        var leida = await obtener.Handle(new ObtenerCotizacionQuery("no-es-ulid"), Ct);
        var editada = await actualizar.Handle(new ActualizarPartidasCommand("no-es-ulid", [Entrada()]), Ct);

        Assert.Equal("COTIZACION_NO_ENCONTRADA", leida.Error!.Codigo);
        Assert.Equal("COTIZACION_NO_ENCONTRADA", editada.Error!.Codigo);
        Assert.Equal(0, _repositorio.Consultas);
    }

    private static PartidaEntradaDto Entrada(
        string? id = null,
        string? tipo = "ventana_corrediza",
        int? ancho = 1500,
        int? alto = 1200,
        int cantidad = 1,
        string? texto = "linea_2",
        string? notas = null) =>
        new(id, tipo, ancho, alto, cantidad, texto, "natural", "claro_6mm", notas);

    public static TheoryData<PartidaEntradaDto?, string> SegundaPartidaInvalida() => new()
    {
        { null, "La partida 2 está vacía." },
        { Entrada(tipo: "puerta_corrediza"), "La partida 2 tiene un tipo de pieza no válido." },
        { Entrada(cantidad: 0), "La partida 2 debe tener cantidad de al menos 1." },
        { Entrada(ancho: 0), "La partida 2 tiene medidas fuera de rango (1 a 20000 mm)." },
        { Entrada(notas: new string('n', 501)), "Las notas de la partida 2 superan 500 caracteres." },
        { Entrada(texto: new string('t', 81)), "La partida 2 tiene textos de más de 80 caracteres." },
        { Entrada(id: "P1"), "La partida 2 repite un identificador." }
    };

    [Theory]
    [MemberData(nameof(SegundaPartidaInvalida), DisableDiscoveryEnumeration = true)]
    public async Task PartidaInvalida_MensajeConSuPosicion(PartidaEntradaDto? segunda, string mensaje)
    {
        var actualizar = new ActualizarPartidasHandler(
            new CatalogoFalso(), _repositorio, new GeneradorSecuencial(), new RelojFijo(), new UsuarioFijo(), new ParametrosFijos());

        var resultado = await actualizar.Handle(new ActualizarPartidasCommand(IdValido, [Entrada(id: "P1"), segunda!]), Ct);

        Assert.Equal(new Error("PARTIDAS_INVALIDAS", mensaje, TipoError.Validacion), resultado.Error);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(51)]
    public async Task CantidadDePartidasFueraDeRango_Mensaje(int cantidad)
    {
        var actualizar = new ActualizarPartidasHandler(
            new CatalogoFalso(), _repositorio, new GeneradorSecuencial(), new RelojFijo(), new UsuarioFijo(), new ParametrosFijos());

        var resultado = await actualizar.Handle(
            new ActualizarPartidasCommand(IdValido, [.. Enumerable.Range(0, cantidad).Select(_ => Entrada())]), Ct);

        Assert.Equal("Envía entre 1 y 50 partidas.", resultado.Error!.Mensaje);
    }

    [Fact]
    public async Task PartidaEditadaIncompleta_PreguntasGeneradasSinNulos()
    {
        var copiloto = new CopilotoFalso
        {
            Respuesta = Result.Exito<IReadOnlyList<EspecificacionPartida>>([Especificaciones.Corrediza()])
        };
        var creada = await new GenerarBorradorHandler(
            copiloto, new CatalogoFalso(), _repositorio, new GeneradorSecuencial(), new RelojFijo(), new UsuarioFijo(), new ParametrosFijos())
            .Handle(new GenerarBorradorCommand("ventana", null), Ct);
        var actualizar = new ActualizarPartidasHandler(
            new CatalogoFalso(), _repositorio, new GeneradorSecuencial(), new RelojFijo(), new UsuarioFijo(), new ParametrosFijos());

        var resultado = await actualizar.Handle(new ActualizarPartidasCommand(creada.Valor.Id, [Entrada(alto: null)]), Ct);

        var partida = Assert.Single(resultado.Valor.Partidas);
        Assert.Equal("incompleta", partida.Estado);
        Assert.NotEmpty(partida.Preguntas);
        Assert.All(partida.Preguntas, p => Assert.False(string.IsNullOrWhiteSpace(p)));
    }
}
