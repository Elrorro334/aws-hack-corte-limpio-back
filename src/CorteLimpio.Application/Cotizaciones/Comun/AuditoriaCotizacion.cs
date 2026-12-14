using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;

namespace CorteLimpio.Application.Cotizaciones.Comun;

public static partial class AuditoriaCotizacion
{
    public const string AccionCrear = "crear";
    public const string AccionEditar = "editar";

    public static void Registrar(
        ILogger logger,
        string accion,
        string cotizacionId,
        string propietarioId,
        int partidas,
        string? solicitudId)
    {
        ArgumentNullException.ThrowIfNull(logger);

        if (logger.IsEnabled(LogLevel.Information))
        {
            var usuarioHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(propietarioId)));
            var solicitud = string.IsNullOrWhiteSpace(solicitudId) ? "sin-solicitud" : solicitudId;
            Escribir(logger, accion, cotizacionId, usuarioHash, partidas, solicitud);
        }
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Auditoría cotización: accion={Accion} cotizacionId={CotizacionId} usuarioHash={UsuarioHash} partidas={Partidas} solicitudId={SolicitudId}")]
    private static partial void Escribir(
        ILogger logger,
        string accion,
        string cotizacionId,
        string usuarioHash,
        int partidas,
        string solicitudId);
}
