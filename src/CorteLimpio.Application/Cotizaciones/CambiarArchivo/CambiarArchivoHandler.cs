using System.Security.Cryptography;
using System.Text;
using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Cotizaciones;
using Microsoft.Extensions.Logging;

namespace CorteLimpio.Application.Cotizaciones.CambiarArchivo;

public sealed partial class CambiarArchivoHandler(
    ICotizacionRepository cotizacionRepository,
    IUsuarioActual usuarioActual,
    IReloj reloj,
    ILogger<CambiarArchivoHandler> logger) : ICommandHandler<CambiarArchivoCommand, CotizacionDto>
{
    public async Task<Result<CotizacionDto>> Handle(CambiarArchivoCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (!IdentificadorCotizacion.EsValido(command.Id))
        {
            return ErroresCotizacion.NoEncontrada;
        }

        var cotizacion = await cotizacionRepository
            .ObtenerAsync(usuarioActual.Id, command.Id, cancellationToken)
            .ConfigureAwait(false);

        if (cotizacion is null || !cotizacion.PerteneceA(usuarioActual.Id))
        {
            return ErroresCotizacion.NoEncontrada;
        }

        var cambio = command.Archivada
            ? cotizacion.Archivar(reloj.Ahora)
            : cotizacion.Restaurar(reloj.Ahora);

        if (cambio)
        {
            var guardada = await cotizacionRepository
                .GuardarArchivoAsync(
                    usuarioActual.Id,
                    cotizacion.Id,
                    cotizacion.ArchivadaEn,
                    cotizacion.ActualizadaEn!.Value,
                    cancellationToken)
                .ConfigureAwait(false);

            if (!guardada)
            {
                return ErroresCotizacion.NoEncontrada;
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                var accion = command.Archivada ? "archivar" : "restaurar";
                var usuarioHash = HashUsuario(usuarioActual.Id);
                var solicitudId = string.IsNullOrWhiteSpace(command.SolicitudId) ? "sin-solicitud" : command.SolicitudId;
                RegistrarAuditoria(logger, accion, cotizacion.Id, usuarioHash, solicitudId);
            }
        }

        return cotizacion.ADto();
    }

    private static string HashUsuario(string propietarioId) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(propietarioId)));

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Auditoría cotización: accion={Accion} cotizacionId={CotizacionId} usuarioHash={UsuarioHash} solicitudId={SolicitudId}")]
    private static partial void RegistrarAuditoria(
        ILogger logger,
        string accion,
        string cotizacionId,
        string usuarioHash,
        string solicitudId);
}
