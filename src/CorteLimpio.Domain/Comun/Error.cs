namespace CorteLimpio.Domain.Comun;

public sealed record Error(string Codigo, string Mensaje, TipoError Tipo);
