using System.Text.Json.Serialization;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Compartir;

namespace CorteLimpio.Api.Errores;

public sealed record RespuestaError(
    string Codigo,
    string Mensaje,
    string? SolicitudId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<PendienteRespuesta>? Pendientes = null)
{
    public static RespuestaError Desde(Error error, string? solicitudId)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new RespuestaError(
            error.Codigo,
            error.Mensaje,
            solicitudId,
            error.Pendientes?.Select(PendienteRespuesta.Desde).ToList());
    }
}

/// <summary>Un pendiente de <c>COTIZACION_INCOMPLETA</c> (FR-007-07), con el tipo en snake_case del contrato.</summary>
public sealed record PendienteRespuesta(
    string Tipo,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? PartidaId)
{
    public static PendienteRespuesta Desde(Pendiente pendiente)
    {
        ArgumentNullException.ThrowIfNull(pendiente);
        return new PendienteRespuesta(Clave(pendiente.Tipo), pendiente.PartidaId);
    }

    public static string Clave(TipoPendiente tipo) => tipo switch
    {
        TipoPendiente.FaltaPerfilTaller => "falta_perfil_taller",
        TipoPendiente.FaltaCliente => "falta_cliente",
        TipoPendiente.SinPartidas => "sin_partidas",
        TipoPendiente.PartidaIncompleta => "partida_incompleta",
        TipoPendiente.PartidaSinPrecio => "partida_sin_precio",
        _ => throw new ArgumentOutOfRangeException(nameof(tipo), tipo, "Tipo de pendiente desconocido.")
    };
}
