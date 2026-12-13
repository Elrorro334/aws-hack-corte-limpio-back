namespace CorteLimpio.Api.Errores;

public sealed record RespuestaError(string Codigo, string Mensaje, string? SolicitudId);
