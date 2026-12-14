using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;
using CorteLimpio.Domain.Conversacion;
using Microsoft.Extensions.Logging;

namespace CorteLimpio.Application.Conversacion;

/// <summary>Auditoría del turno solo con conteos (NFR-008-15): nunca texto, respuestas ni imágenes.</summary>
public static partial class AuditoriaConversacion
{
    public static void Registrar(ILogger logger, string cotizacionId, string propietarioId, Turno turno, long latenciaMs, string? solicitudId)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(turno);

        if (logger.IsEnabled(LogLevel.Information))
        {
            var usuarioHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(propietarioId)));
            var solicitud = string.IsNullOrWhiteSpace(solicitudId) ? "sin-solicitud" : solicitudId;
            Escribir(
                logger,
                cotizacionId,
                usuarioHash,
                turno.Numero,
                turno.Imagenes,
                turno.Cambios.Agregadas.Count,
                turno.Cambios.Actualizadas.Count,
                turno.Cambios.Eliminadas.Count,
                turno.TokensEntrada ?? 0,
                turno.TokensSalida ?? 0,
                latenciaMs,
                solicitud);
        }
    }

    [SuppressMessage(
        "Major Code Smell",
        "S107:Methods should not have too many parameters",
        Justification = "LoggerMessage genera el registro estructurado con un parámetro por campo; agruparlos en un objeto perdería los campos consultables de la auditoría.")]
    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Auditoría turno: cotizacionId={CotizacionId} usuarioHash={UsuarioHash} turno={Turno} imagenes={Imagenes} agregadas={Agregadas} actualizadas={Actualizadas} eliminadas={Eliminadas} tokensEntrada={TokensEntrada} tokensSalida={TokensSalida} latenciaMs={LatenciaMs} solicitudId={SolicitudId}")]
    private static partial void Escribir(
        ILogger logger,
        string cotizacionId,
        string usuarioHash,
        int turno,
        int imagenes,
        int agregadas,
        int actualizadas,
        int eliminadas,
        int tokensEntrada,
        int tokensSalida,
        long latenciaMs,
        string solicitudId);
}
