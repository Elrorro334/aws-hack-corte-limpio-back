using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;

namespace CorteLimpio.Application.Compartir;

/// <summary>Auditoría del enlace sin token, hash completo, instantánea ni datos personales (NFR-007-02).</summary>
public static partial class AuditoriaCompartir
{
    public const string AccionCompartir = "compartir";
    public const string AccionActualizar = "actualizar";
    public const string AccionRevocar = "revocar";
    public const string AccionNuevoEnlace = "nuevo_enlace";
    public const string AccionVistaPublica = "vista_publica";
    public const string UsuarioPublico = "publico";
    public const int CaracteresHash = 8;

    public static void Registrar(ILogger logger, string accion, string? propietarioId, string tokenHash, string? solicitudId)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(tokenHash);

        if (logger.IsEnabled(LogLevel.Information))
        {
            var usuarioHash = propietarioId is null
                ? UsuarioPublico
                : Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(propietarioId)));
            var solicitud = string.IsNullOrWhiteSpace(solicitudId) ? "sin-solicitud" : solicitudId;
            Escribir(logger, accion, usuarioHash, tokenHash[..CaracteresHash], solicitud);
        }
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Auditoría compartir: accion={Accion} usuarioHash={UsuarioHash} enlace={Enlace} solicitudId={SolicitudId}")]
    private static partial void Escribir(ILogger logger, string accion, string usuarioHash, string enlace, string solicitudId);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "No se pudo registrar la vista del enlace {Enlace}.")]
    public static partial void VistaNoRegistrada(ILogger logger, string enlace, Exception error);
}
