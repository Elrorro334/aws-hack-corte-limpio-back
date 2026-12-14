namespace CorteLimpio.Application.Cotizaciones.Comun;

public sealed record LimitesRecorrido(int MaximoLecturas, int TamanoBusqueda, int TamanoResumen)
{
    public static LimitesRecorrido PorDefecto { get; } = new(10, 100, 500);
}
