using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Cotizaciones.GenerarBorrador;
using CorteLimpio.Application.Tests.Dobles;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Cotizaciones;
using Xunit;

namespace CorteLimpio.Application.Tests.Cotizaciones;

public sealed class GenerarBorradorProtegidoTests
{
    private const string Clave = "6f1c2a9e-4b7d-4c1e-9a3f-2d5e8b7c6a10";
    private readonly CopilotoFalso _copiloto = new();
    private readonly CotizacionesEnMemoria _repositorio = new();
    private readonly IdempotenciaFalsa _idempotencia = new();
    private readonly CuotasFalsas _cuotas = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private GenerarBorradorProtegido Crear()
    {
        var interno = new GenerarBorradorHandler(
            _copiloto, new CatalogoFalso(), _repositorio, new GeneradorSecuencial(), new RelojFijo(), new UsuarioFijo(), new ParametrosFijos());
        return new GenerarBorradorProtegido(interno, _idempotencia, _cuotas, _repositorio, new UsuarioFijo());
    }

    private static GenerarBorradorCommand Comando(string? clave = Clave, string descripcion = "ventana", string? cliente = null) =>
        new(descripcion, cliente, clave);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    public async Task ClaveInvalida_NoReservaNiInvoca(string? clave)
    {
        var resultado = await Crear().Handle(Comando(clave), Ct);

        Assert.Equal("DESCRIPCION_INVALIDA", resultado.Error!.Codigo);
        Assert.Contains("Idempotency-Key", resultado.Error.Mensaje, StringComparison.Ordinal);
        Assert.Empty(_idempotencia.Eventos);
        Assert.Equal(0, _cuotas.Consumos);
    }

    [Fact]
    public async Task DescripcionInvalida_NoReservaNiConsumeCuota()
    {
        var resultado = await Crear().Handle(Comando(descripcion: " "), Ct);

        Assert.Equal("DESCRIPCION_INVALIDA", resultado.Error!.Codigo);
        Assert.Empty(_idempotencia.Eventos);
        Assert.Equal(0, _cuotas.Consumos);
    }

    [Fact]
    public async Task Exito_ReservaConsumeYCompleta()
    {
        var resultado = await Crear().Handle(Comando(Clave.ToUpperInvariant()), Ct);

        Assert.True(resultado.EsExitoso);
        Assert.Equal([$"reservar:usuario-a:{Clave}", $"completar:{resultado.Valor.Id}"], _idempotencia.Eventos);
        Assert.Equal(1, _cuotas.Consumos);
        Assert.Equal(GenerarBorradorProtegido.Huella(Comando()), _idempotencia.UltimaHuella);
    }

    [Fact]
    public void Huella_DependeDeDescripcionYCliente()
    {
        Assert.Equal(GenerarBorradorProtegido.Huella(Comando(descripcion: " ventana ")), GenerarBorradorProtegido.Huella(Comando()));
        Assert.NotEqual(GenerarBorradorProtegido.Huella(Comando(cliente: "A")), GenerarBorradorProtegido.Huella(Comando()));
        Assert.NotEqual(GenerarBorradorProtegido.Huella(Comando(descripcion: "puerta")), GenerarBorradorProtegido.Huella(Comando()));
        Assert.Equal(64, GenerarBorradorProtegido.Huella(Comando()).Length);
    }

    [Fact]
    public async Task CuotaAgotada_LiberaYDevuelve429()
    {
        _cuotas.Resultado = new ResultadoCuota(false, TimeSpan.FromSeconds(0.2));

        var resultado = await Crear().Handle(Comando(), Ct);

        Assert.Equal(TipoError.LimiteExcedido, resultado.Error!.Tipo);
        Assert.Equal("LIMITE_EXCEDIDO", resultado.Error.Codigo);
        Assert.Equal(1, resultado.Error.ReintentarEnSegundos);
        Assert.Equal(0, _copiloto.Invocaciones);
        Assert.Equal("liberar", _idempotencia.Eventos[^1]);
    }

    [Fact]
    public async Task FallaDelCopiloto_Libera()
    {
        _copiloto.Respuesta = CorteLimpio.Application.Cotizaciones.Comun.ErroresAplicacion.CopilotoNoDisponible;

        var resultado = await Crear().Handle(Comando(), Ct);

        Assert.Equal("COPILOTO_NO_DISPONIBLE", resultado.Error!.Codigo);
        Assert.Equal("liberar", _idempotencia.Eventos[^1]);
    }

    [Fact]
    public async Task Excepcion_LiberaYPropaga()
    {
        _copiloto.Lanzar = new InvalidOperationException("boom");

        await Assert.ThrowsAsync<InvalidOperationException>(() => Crear().Handle(Comando(), Ct));

        Assert.Equal("liberar", _idempotencia.Eventos[^1]);
    }

    [Fact]
    public async Task Repetida_DevuelveLaMismaSinInvocarNiConsumir()
    {
        var original = await Crear().Handle(Comando(), Ct);
        _idempotencia.Previo = new RegistroIdempotencia(GenerarBorradorProtegido.Huella(Comando()), original.Valor.Id);
        _idempotencia.Eventos.Clear();

        var repetida = await Crear().Handle(Comando(), Ct);

        Assert.Equal(original.Valor.Id, repetida.Valor.Id);
        Assert.Equal(1, _copiloto.Invocaciones);
        Assert.Equal(1, _cuotas.Consumos);
        Assert.DoesNotContain("liberar", _idempotencia.Eventos);
    }

    public static TheoryData<string, string?> PreviosEnConflicto() => new()
    {
        { "otra-huella", "01JF0000000000000000000001" },
        { "__huella__", null },
        { "__huella__", "01JF0000000000000000000099" }
    };

    [Theory]
    [MemberData(nameof(PreviosEnConflicto))]
    public async Task PrevioIncompatible_409(string huella, string? cotizacionId)
    {
        _idempotencia.Previo = new RegistroIdempotencia(
            huella == "__huella__" ? GenerarBorradorProtegido.Huella(Comando()) : huella,
            cotizacionId);

        var resultado = await Crear().Handle(Comando(), Ct);

        Assert.Equal("IDEMPOTENCIA_EN_CONFLICTO", resultado.Error!.Codigo);
        Assert.Equal(TipoError.Conflicto, resultado.Error.Tipo);
        Assert.Equal(0, _copiloto.Invocaciones);
        Assert.Equal(0, _cuotas.Consumos);
        Assert.DoesNotContain("liberar", _idempotencia.Eventos);
    }

    [Fact]
    public async Task ComandoNulo_Lanza() =>
        await Assert.ThrowsAsync<ArgumentNullException>(() => Crear().Handle(null!, Ct));

    [Fact]
    public async Task HuellaDistintaConCotizacionExistente_409SinDevolverla()
    {
        var original = await Crear().Handle(Comando(), Ct);
        _idempotencia.Previo = new RegistroIdempotencia("otra-huella", original.Valor.Id);

        var resultado = await Crear().Handle(Comando(), Ct);

        Assert.Equal("IDEMPOTENCIA_EN_CONFLICTO", resultado.Error!.Codigo);
    }

    [Fact]
    public async Task EnProcesoConMismaHuella_409()
    {
        var original = await Crear().Handle(Comando(), Ct);
        _idempotencia.Previo = new RegistroIdempotencia(GenerarBorradorProtegido.Huella(Comando()), null);
        var consultasPrevias = _repositorio.Consultas;

        var resultado = await Crear().Handle(Comando(), Ct);

        Assert.True(original.EsExitoso);
        Assert.Equal("IDEMPOTENCIA_EN_CONFLICTO", resultado.Error!.Codigo);
        Assert.Equal(consultasPrevias, _repositorio.Consultas);
    }
}
