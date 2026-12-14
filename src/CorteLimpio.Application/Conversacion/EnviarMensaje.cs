using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Catalogo.Personal;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Domain.Compartir;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Conversacion;
using CorteLimpio.Domain.Cotizaciones;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CorteLimpio.Application.Conversacion;

public sealed record EnviarMensajeCommand(
    string Id,
    string? Texto,
    IReadOnlyList<string>? Imagenes,
    string? ClaveIdempotencia = null,
    string? SolicitudId = null) : ICommand<ResultadoMensajeDto>;

/// <summary>Lo que el turno necesita para recalcular la cotización: catálogo, IVA, ids y hora.</summary>
public sealed record RecalculoTurno(
    ICatalogoEfectivo CatalogoEfectivo,
    IParametrosCotizacion Parametros,
    IGeneradorId GeneradorId,
    IReloj Reloj);

/// <summary>Un turno de conversación sobre una cotización (FR-008-05 a 15).</summary>
public sealed class EnviarMensajeHandler(
    ICopilotoConversacion copiloto,
    RecalculoTurno recalculo,
    ICotizacionRepository cotizaciones,
    IConversacionRepository conversaciones,
    ImagenesTurno imagenes,
    IUsuarioActual usuarioActual,
    ILogger<EnviarMensajeHandler>? logger = null) : ICommandHandler<EnviarMensajeCommand, ResultadoMensajeDto>
{
    public async Task<Result<ResultadoMensajeDto>> Handle(EnviarMensajeCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (Validar(command) is { } invalido)
        {
            return invalido;
        }

        var usuario = usuarioActual.Id;
        var ids = command.Imagenes ?? [];
        try
        {
            return await Turno(command, usuario, ids, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            await imagenes.BorrarAsync(usuario, ids).ConfigureAwait(false);
        }
    }

    internal static Error? Validar(EnviarMensajeCommand command)
    {
        if (!IdentificadorCotizacion.EsValido(command.Id))
        {
            return ErroresCotizacion.NoEncontrada;
        }

        if (command.Texto is { Length: > ReglasConversacion.LongitudMaximaTexto })
        {
            return ErroresAplicacion.ParametrosInvalidos($"El texto admite hasta {ReglasConversacion.LongitudMaximaTexto} caracteres.");
        }

        if (ImagenesTurno.ValidarIds(command.Imagenes) is { } imagenesInvalidas)
        {
            return imagenesInvalidas;
        }

        return string.IsNullOrWhiteSpace(command.Texto) && command.Imagenes is null or { Count: 0 }
            ? ErroresAplicacion.ParametrosInvalidos("Envía un texto o al menos una imagen.")
            : null;
    }

    private async Task<Result<ResultadoMensajeDto>> Turno(
        EnviarMensajeCommand command,
        string usuario,
        IReadOnlyList<string> ids,
        CancellationToken cancellationToken)
    {
        var inicio = Stopwatch.GetTimestamp();
        var cotizacion = await cotizaciones.ObtenerAsync(usuario, command.Id, cancellationToken).ConfigureAwait(false);
        if (cotizacion is null || !cotizacion.PerteneceA(usuario))
        {
            return ErroresCotizacion.NoEncontrada;
        }

        if (cotizacion.EstaArchivada)
        {
            return ErroresCompartir.CotizacionArchivada;
        }

        if (ReglasConversacion.EstaLlena(cotizacion.Turnos))
        {
            return ErroresConversacion.ConversacionLlena;
        }

        var cargadas = await imagenes.CargarAsync(usuario, ids, cancellationToken).ConfigureAwait(false);
        if (cargadas.EsFallido)
        {
            return cargadas.Error!;
        }

        var historial = HistorialConversacion.Completar(
            cotizacion,
            await conversaciones.ListarAsync(usuario, cotizacion.Id, cancellationToken).ConfigureAwait(false));
        var catalogo = (await recalculo.CatalogoEfectivo.ObtenerAsync(cancellationToken).ConfigureAwait(false)).Efectivo;
        var actuales = cotizacion.Partidas;
        var texto = command.Texto?.Trim() ?? string.Empty;

        var salida = await copiloto.ContinuarAsync(
            new ContextoTurno(
                catalogo,
                [.. historial.OrderBy(t => t.Numero).TakeLast(ReglasConversacion.TurnosEnContexto)],
                actuales,
                texto,
                cargadas.Valor,
                cambios => AplicadorCambios.Validar(actuales, cambios)),
            cancellationToken).ConfigureAwait(false);
        if (salida.EsFallido)
        {
            return salida.Error!;
        }

        var resumen = ResumenCambios.Vacio;
        var cambiadas = !salida.Valor.Cambios.EstaVacio;
        if (cambiadas)
        {
            var aplicados = AplicadorCambios.Aplicar(actuales, salida.Valor.Cambios, catalogo, recalculo.Parametros.IvaTasa, recalculo.GeneradorId.Nuevo);
            if (aplicados.EsFallido)
            {
                return ErroresAplicacion.CopilotoNoDisponible;
            }

            var reemplazo = cotizacion.ReemplazarPartidas(aplicados.Valor.Partidas, aplicados.Valor.Totales, recalculo.Reloj.Ahora);
            if (reemplazo.EsFallido)
            {
                return reemplazo.Error!;
            }

            resumen = aplicados.Valor.Resumen;
        }

        var leidos = cotizacion.Turnos;
        var turno = new Turno(ReglasConversacion.SiguienteTurno(leidos), texto, ids.Count, salida.Valor.Respuesta, resumen, recalculo.Reloj.Ahora)
        {
            TokensEntrada = salida.Valor.TokensEntrada,
            TokensSalida = salida.Valor.TokensSalida
        };
        cotizacion.RegistrarTurno(turno.Numero);

        if (!await conversaciones.GuardarTurnoAsync(cotizacion, turno, leidos, cambiadas, cancellationToken).ConfigureAwait(false))
        {
            return ErroresCompartir.CotizacionEnConflicto;
        }

        AuditoriaConversacion.Registrar(
            logger ?? NullLogger<EnviarMensajeHandler>.Instance,
            cotizacion.Id,
            usuario,
            turno,
            (long)Stopwatch.GetElapsedTime(inicio).TotalMilliseconds,
            command.SolicitudId);

        return new ResultadoMensajeDto(cotizacion.ADto(), turno.ADto());
    }
}

/// <summary>Idempotencia (NFR-008-12) y cuota ponderada por imagen (NFR-008-13) antes del turno.</summary>
public sealed class EnviarMensajeProtegido(
    EnviarMensajeHandler interno,
    IAlmacenIdempotencia idempotencia,
    IControlCuotas cuotas,
    ICotizacionRepository cotizaciones,
    IConversacionRepository conversaciones,
    IUsuarioActual usuarioActual) : ICommandHandler<EnviarMensajeCommand, ResultadoMensajeDto>
{
    public async Task<Result<ResultadoMensajeDto>> Handle(EnviarMensajeCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (!Guid.TryParse(command.ClaveIdempotencia, out var guid))
        {
            return ErroresAplicacion.ClaveIdempotenciaInvalida;
        }

        if (EnviarMensajeHandler.Validar(command) is { } invalido)
        {
            return invalido;
        }

        var usuario = usuarioActual.Id;
        var clave = guid.ToString();
        var huella = Huella(command);
        var previo = await idempotencia.ReservarAsync(usuario, clave, huella, cancellationToken).ConfigureAwait(false);
        if (previo is not null)
        {
            return await Repetir(previo, usuario, huella, cancellationToken).ConfigureAwait(false);
        }

        var completado = false;
        try
        {
            var unidades = 1 + (command.Imagenes?.Count ?? 0);
            var cuota = await cuotas.ConsumirAsync(usuario, unidades, AmbitoCuota.Copiloto, cancellationToken).ConfigureAwait(false);
            if (!cuota.Permitido)
            {
                return ErroresAplicacion.LimiteExcedido(cuota.ReintentarEn);
            }

            var resultado = await interno.Handle(command, cancellationToken).ConfigureAwait(false);
            if (resultado.EsExitoso)
            {
                var referencia = string.Create(CultureInfo.InvariantCulture, $"{command.Id}#{resultado.Valor.Mensaje.Turno}");
                await idempotencia.CompletarAsync(usuario, clave, referencia, cancellationToken).ConfigureAwait(false);
                completado = true;
            }

            return resultado;
        }
        finally
        {
            if (!completado)
            {
                await idempotencia.LiberarAsync(usuario, clave, CancellationToken.None).ConfigureAwait(false);
            }
        }
    }

    public static string Huella(EnviarMensajeCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        var texto = $"mensaje\n{command.Id}\n{command.Texto?.Trim()}\n{string.Join(',', command.Imagenes ?? [])}";
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(texto)));
    }

    private async Task<Result<ResultadoMensajeDto>> Repetir(
        RegistroIdempotencia previo,
        string usuario,
        string huella,
        CancellationToken cancellationToken)
    {
        var partes = previo.CotizacionId?.Split('#');
        if (partes is not [var id, var numero] || !string.Equals(previo.Huella, huella, StringComparison.Ordinal))
        {
            return ErroresAplicacion.IdempotenciaEnConflicto;
        }

        var cotizacion = await cotizaciones.ObtenerAsync(usuario, id, cancellationToken).ConfigureAwait(false);
        var turnos = await conversaciones.ListarAsync(usuario, id, cancellationToken).ConfigureAwait(false);
        var turno = turnos.FirstOrDefault(t => t.Numero.ToString(CultureInfo.InvariantCulture) == numero);

        return cotizacion is null || turno is null
            ? ErroresAplicacion.IdempotenciaEnConflicto
            : new ResultadoMensajeDto(cotizacion.ADto(), turno.ADto());
    }
}
