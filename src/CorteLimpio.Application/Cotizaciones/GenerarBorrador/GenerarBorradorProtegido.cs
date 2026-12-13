using System.Security.Cryptography;
using System.Text;
using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Domain.Comun;

namespace CorteLimpio.Application.Cotizaciones.GenerarBorrador;

public sealed class GenerarBorradorProtegido(
    GenerarBorradorHandler interno,
    IAlmacenIdempotencia idempotencia,
    IControlCuotas cuotas,
    ICotizacionRepository cotizacionRepository,
    IUsuarioActual usuarioActual) : ICommandHandler<GenerarBorradorCommand, CotizacionDto>
{
    public async Task<Result<CotizacionDto>> Handle(GenerarBorradorCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (!Guid.TryParse(command.ClaveIdempotencia, out var guid))
        {
            return ErroresAplicacion.ClaveIdempotenciaInvalida;
        }

        if (GenerarBorradorHandler.Validar(command) is { } invalida)
        {
            return invalida;
        }

        var usuario = usuarioActual.Id;
        var clave = guid.ToString("D");
        var huella = Huella(command);

        var previo = await idempotencia.ReservarAsync(usuario, clave, huella, cancellationToken).ConfigureAwait(false);
        if (previo is not null)
        {
            return await Repetir(previo, usuario, huella, cancellationToken).ConfigureAwait(false);
        }

        var completado = false;
        try
        {
            var cuota = await cuotas.ConsumirAsync(usuario, cancellationToken).ConfigureAwait(false);
            if (!cuota.Permitido)
            {
                return ErroresAplicacion.LimiteExcedido(cuota.ReintentarEn);
            }

            var resultado = await interno.Handle(command, cancellationToken).ConfigureAwait(false);
            if (resultado.EsExitoso)
            {
                await idempotencia.CompletarAsync(usuario, clave, resultado.Valor.Id, cancellationToken).ConfigureAwait(false);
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

    private async Task<Result<CotizacionDto>> Repetir(
        RegistroIdempotencia previo,
        string usuario,
        string huella,
        CancellationToken cancellationToken)
    {
        if (previo.CotizacionId is null || !string.Equals(previo.Huella, huella, StringComparison.Ordinal))
        {
            return ErroresAplicacion.IdempotenciaEnConflicto;
        }

        var cotizacion = await cotizacionRepository
            .ObtenerAsync(usuario, previo.CotizacionId, cancellationToken)
            .ConfigureAwait(false);

        return cotizacion is null ? ErroresAplicacion.IdempotenciaEnConflicto : cotizacion.ADto();
    }

    public static string Huella(GenerarBorradorCommand command)
    {
        var texto = $"{command.Descripcion?.Trim()}\n{command.Cliente?.Trim()}";
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(texto)));
    }
}
