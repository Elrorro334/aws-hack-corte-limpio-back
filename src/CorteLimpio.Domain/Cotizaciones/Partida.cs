using CorteLimpio.Domain.Catalogo;

namespace CorteLimpio.Domain.Cotizaciones;

public sealed record Partida
{
    public required string Id { get; init; }

    public required EspecificacionPartida Especificacion { get; init; }

    public required EstadoPartida Estado { get; init; }

    public required IReadOnlyList<string> Preguntas { get; init; }

    public required IReadOnlyList<string> MaterialesFaltantes { get; init; }

    public decimal? AreaVidrioM2 { get; init; }

    public decimal? MetrosLinealesPerfil { get; init; }

    public Dinero? Importe { get; init; }
}
