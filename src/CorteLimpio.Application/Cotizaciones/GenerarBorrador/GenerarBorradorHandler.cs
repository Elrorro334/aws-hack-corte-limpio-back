using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Catalogo.Personal;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Cotizaciones;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CorteLimpio.Application.Cotizaciones.GenerarBorrador;

public sealed class GenerarBorradorHandler(
    ICopilotoCotizacion copiloto,
    ICatalogoEfectivo catalogoEfectivo,
    ICotizacionRepository cotizacionRepository,
    IGeneradorId generadorId,
    IReloj reloj,
    IUsuarioActual usuarioActual,
    IParametrosCotizacion parametros,
    ILogger<GenerarBorradorHandler>? logger = null) : ICommandHandler<GenerarBorradorCommand, CotizacionDto>
{
    public async Task<Result<CotizacionDto>> Handle(GenerarBorradorCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (Validar(command) is { } error)
        {
            return error;
        }

        var descripcion = command.Descripcion!.Trim();

        var catalogo = (await catalogoEfectivo.ObtenerAsync(cancellationToken).ConfigureAwait(false)).Efectivo;
        var interpretacion = await copiloto.InterpretarAsync(descripcion, catalogo, cancellationToken).ConfigureAwait(false);
        if (interpretacion.EsFallido)
        {
            return interpretacion.Error!;
        }

        var partidas = interpretacion.Valor
            .Select(especificacion => CalculadoraCotizacion.CalcularPartida(generadorId.Nuevo(), especificacion, catalogo))
            .ToList();

        var cotizacion = Cotizacion.CrearBorrador(
            generadorId.Nuevo(),
            usuarioActual.Id,
            command.Cliente,
            descripcion,
            partidas,
            CalculadoraCotizacion.CalcularTotales(partidas, parametros.IvaTasa),
            reloj.Ahora);

        await cotizacionRepository.AgregarAsync(cotizacion, cancellationToken).ConfigureAwait(false);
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
        var descripcion = command.Descripcion?.Trim();
        if (string.IsNullOrEmpty(descripcion) || descripcion.Length > Cotizacion.LongitudMaximaDescripcion)
        {
            return ErroresAplicacion.DescripcionInvalida;
        }

        return command.Cliente is { Length: > Cotizacion.LongitudMaximaCliente } ? ErroresAplicacion.ClienteInvalido : null;
    }
}
