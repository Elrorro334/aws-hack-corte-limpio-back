using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Cotizaciones;

namespace CorteLimpio.Application.Cotizaciones.CambiarCliente;

public sealed record CambiarClienteCommand(string? Id, string? Cliente) : ICommand<CotizacionDto>;

/// <summary>Cambia el nombre del cliente de una cotización del dueño (FR-007-05).</summary>
public sealed class CambiarClienteHandler(
    ICotizacionRepository cotizacionRepository,
    IUsuarioActual usuarioActual,
    IReloj reloj) : ICommandHandler<CambiarClienteCommand, CotizacionDto>
{
    public async Task<Result<CotizacionDto>> Handle(CambiarClienteCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (!IdentificadorCotizacion.EsValido(command.Id))
        {
            return ErroresCotizacion.NoEncontrada;
        }

        var cotizacion = await cotizacionRepository
            .ObtenerAsync(usuarioActual.Id, command.Id!, cancellationToken)
            .ConfigureAwait(false);

        if (cotizacion is null || !cotizacion.PerteneceA(usuarioActual.Id))
        {
            return ErroresCotizacion.NoEncontrada;
        }

        var cambio = cotizacion.CambiarCliente(command.Cliente, reloj.Ahora);
        if (cambio.EsFallido)
        {
            return cambio.Error!;
        }

        await cotizacionRepository.ActualizarAsync(cotizacion, cancellationToken).ConfigureAwait(false);
        return cotizacion.ADto();
    }
}
