using CorteLimpio.Domain.Compartir;

namespace CorteLimpio.Domain.Comun;

public sealed record Error(string Codigo, string Mensaje, TipoError Tipo)
{
    public int? ReintentarEnSegundos { get; init; }

    /// <summary>Lo que falta para compartir una cotización (spec 007, FR-007-07); nulo en los demás errores.</summary>
    public IReadOnlyList<Pendiente>? Pendientes { get; init; }
}
