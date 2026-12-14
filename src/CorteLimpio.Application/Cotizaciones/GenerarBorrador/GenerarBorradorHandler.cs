using System.Globalization;
using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Catalogo.Personal;
using CorteLimpio.Application.Conversacion;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Conversacion;
using CorteLimpio.Domain.Cotizaciones;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CorteLimpio.Application.Cotizaciones.GenerarBorrador;

public sealed class GenerarBorradorHandler(
    ICopilotoCotizacion copiloto,
    ICopilotoConversacion copilotoConversacion,
    ICatalogoEfectivo catalogoEfectivo,
    IConversacionRepository conversaciones,
    ImagenesTurno imagenes,
    IGeneradorId generadorId,
    IReloj reloj,
    IUsuarioActual usuarioActual,
    IParametrosCotizacion parametros,
    ILogger<GenerarBorradorHandler>? logger = null) : ICommandHandler<GenerarBorradorCommand, CotizacionDto>
{
    public const string SinAgregadas = "Registra en agregar al menos una partida de lo que se ve en las imágenes.";

    public async Task<Result<CotizacionDto>> Handle(GenerarBorradorCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (Validar(command) is { } error)
        {
            return error;
        }

        var descripcion = command.Descripcion?.Trim() ?? string.Empty;
        var ids = command.Imagenes ?? [];
        var catalogo = (await catalogoEfectivo.ObtenerAsync(cancellationToken).ConfigureAwait(false)).Efectivo;

        Result<(IReadOnlyList<Partida> Partidas, string Respuesta, int? TokensEntrada, int? TokensSalida)> interpretado;
        if (ids.Count == 0)
        {
            interpretado = await DesdeTexto(descripcion, catalogo, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            try
            {
                interpretado = await DesdeImagenes(descripcion, ids, catalogo, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                await imagenes.BorrarAsync(usuarioActual.Id, ids).ConfigureAwait(false);
            }
        }

        if (interpretado.EsFallido)
        {
            return interpretado.Error!;
        }

        var (partidas, respuesta, tokensEntrada, tokensSalida) = interpretado.Valor;
        var ahora = reloj.Ahora;
        var cotizacion = Cotizacion.CrearBorrador(
            generadorId.Nuevo(),
            usuarioActual.Id,
            command.Cliente,
            descripcion.Length == 0 ? Cotizacion.DescripcionSoloImagenes : descripcion,
            partidas,
            CalculadoraCotizacion.CalcularTotales(partidas, parametros.IvaTasa),
            ahora);

        var primero = new Turno(1, descripcion, ids.Count, respuesta, new ResumenCambios([.. partidas.Select(p => p.Id)], [], []), ahora)
        {
            TokensEntrada = tokensEntrada,
            TokensSalida = tokensSalida
        };

        await conversaciones.CrearAsync(cotizacion, primero, cancellationToken).ConfigureAwait(false);
        AuditoriaCotizacion.Registrar(
            logger ?? NullLogger<GenerarBorradorHandler>.Instance,
            AuditoriaCotizacion.AccionCrear,
            cotizacion.Id,
            usuarioActual.Id,
            cotizacion.Partidas.Count,
            command.SolicitudId);

        return cotizacion.ADto();
    }

    internal static Error? Validar(GenerarBorradorCommand command)
    {
        if (ImagenesTurno.ValidarIds(command.Imagenes) is { } imagenesInvalidas)
        {
            return imagenesInvalidas;
        }

        var descripcion = command.Descripcion?.Trim() ?? string.Empty;
        var sinImagenes = command.Imagenes is null or { Count: 0 };
        if ((sinImagenes && descripcion.Length == 0) || descripcion.Length > Cotizacion.LongitudMaximaDescripcion)
        {
            return ErroresAplicacion.DescripcionInvalida;
        }

        return command.Cliente is { Length: > Cotizacion.LongitudMaximaCliente } ? ErroresAplicacion.ClienteInvalido : null;
    }

    private async Task<Result<(IReadOnlyList<Partida>, string, int?, int?)>> DesdeTexto(
        string descripcion,
        CatalogoPrecios catalogo,
        CancellationToken cancellationToken)
    {
        var interpretacion = await copiloto.InterpretarAsync(descripcion, catalogo, cancellationToken).ConfigureAwait(false);
        if (interpretacion.EsFallido)
        {
            return interpretacion.Error!;
        }

        IReadOnlyList<Partida> partidas = [.. interpretacion.Valor
            .Select(especificacion => CalculadoraCotizacion.CalcularPartida(generadorId.Nuevo(), especificacion, catalogo))];
        var respuesta = string.Create(CultureInfo.InvariantCulture, $"Generé el borrador con {partidas.Count} partidas.");
        (IReadOnlyList<Partida>, string, int?, int?) resultado = (partidas, respuesta, null, null);
        return resultado;
    }

    private async Task<Result<(IReadOnlyList<Partida>, string, int?, int?)>> DesdeImagenes(
        string descripcion,
        IReadOnlyList<string> ids,
        CatalogoPrecios catalogo,
        CancellationToken cancellationToken)
    {
        var cargadas = await imagenes.CargarAsync(usuarioActual.Id, ids, cancellationToken).ConfigureAwait(false);
        if (cargadas.EsFallido)
        {
            return cargadas.Error!;
        }

        var salida = await copilotoConversacion.ContinuarAsync(
            new ContextoTurno(catalogo, [], [], descripcion, cargadas.Valor, ValidarBorrador),
            cancellationToken).ConfigureAwait(false);
        if (salida.EsFallido)
        {
            return salida.Error!;
        }

        var aplicados = AplicadorCambios.Aplicar([], salida.Valor.Cambios, catalogo, parametros.IvaTasa, generadorId.Nuevo);
        if (aplicados.EsFallido || aplicados.Valor.Partidas.Count == 0)
        {
            return ErroresAplicacion.CopilotoNoDisponible;
        }

        return (aplicados.Valor.Partidas, salida.Valor.Respuesta, salida.Valor.TokensEntrada, salida.Valor.TokensSalida);
    }

    internal static string? ValidarBorrador(CambiosCotizacion cambios) =>
        cambios.Agregar.Count == 0 ? SinAgregadas : AplicadorCambios.Validar([], cambios);
}
