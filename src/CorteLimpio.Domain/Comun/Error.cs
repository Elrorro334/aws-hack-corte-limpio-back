namespace CorteLimpio.Domain.Comun;

public sealed record Error(string Codigo, string Mensaje, TipoError Tipo)
{
    public int? ReintentarEnSegundos { get; init; }
}
