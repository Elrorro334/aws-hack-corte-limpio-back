using CorteLimpio.Domain.Compartir;

namespace CorteLimpio.Application.Abstractions.Puertos;

public interface IPerfilTallerRepository
{
    Task<PerfilTaller?> ObtenerAsync(string propietarioId, CancellationToken cancellationToken);

    Task GuardarAsync(string propietarioId, PerfilTaller perfil, CancellationToken cancellationToken);
}

/// <summary>Ítem público <c>COMP#&lt;hash&gt;</c>: instantánea, vencimiento y contador de vistas.</summary>
public sealed record EnlacePublico(
    string TokenHash,
    string CotizacionId,
    InstantaneaPublica Instantanea,
    DateTimeOffset ExpiraEn,
    long Vistas,
    DateTimeOffset? UltimaVistaEn);

/// <summary>
/// Escrituras atómicas del enlace (NFR-007-05). Cada operación devuelve <c>false</c> si la cotización cambió
/// desde que se leyó (condición fallida), sin escribir nada.
/// </summary>
public interface ICompartidoRepository
{
    Task<EnlacePublico?> ObtenerAsync(string tokenHash, CancellationToken cancellationToken);

    Task<bool> CrearAsync(
        string propietarioId,
        string cotizacionId,
        DateTimeOffset? actualizadaLeida,
        EnlaceCompartido enlace,
        InstantaneaPublica instantanea,
        CancellationToken cancellationToken);

    Task<bool> ActualizarAsync(
        string propietarioId,
        string cotizacionId,
        DateTimeOffset? actualizadaLeida,
        EnlaceCompartido enlace,
        InstantaneaPublica instantanea,
        CancellationToken cancellationToken);

    Task<bool> ReemplazarAsync(
        string propietarioId,
        string cotizacionId,
        DateTimeOffset? actualizadaLeida,
        string tokenHashAnterior,
        EnlaceCompartido enlace,
        InstantaneaPublica instantanea,
        CancellationToken cancellationToken);

    Task<bool> RevocarAsync(string propietarioId, string cotizacionId, string tokenHash, CancellationToken cancellationToken);

    /// <summary>Archiva la cotización y revoca su enlace en la misma transacción (FR-007-08).</summary>
    Task<bool> ArchivarConEnlaceAsync(
        string propietarioId,
        string cotizacionId,
        DateTimeOffset archivadaEn,
        string tokenHash,
        CancellationToken cancellationToken);

    Task RegistrarVistaAsync(string tokenHash, DateTimeOffset ahora, CancellationToken cancellationToken);
}

public interface IGeneradorToken
{
    /// <summary>32 bytes de <c>RandomNumberGenerator</c> en base64url sin relleno (43 caracteres).</summary>
    string Generar();
}
