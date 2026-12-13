namespace CorteLimpio.Domain.Cotizaciones;

public sealed record EspecificacionPartida(
    TipoPieza TipoPieza,
    Medida? Ancho,
    Medida? Alto,
    int Cantidad,
    string? LineaAluminio,
    string? Acabado,
    string? Vidrio,
    string? Notas,
    IReadOnlyList<string> Preguntas)
{
    public int Cantidad { get; } = Cantidad >= 1
        ? Cantidad
        : throw new ArgumentOutOfRangeException(nameof(Cantidad), Cantidad, "La cantidad debe ser al menos 1.");
}
