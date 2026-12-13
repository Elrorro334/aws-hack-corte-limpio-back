namespace CorteLimpio.Domain.Cotizaciones;

public enum TipoPieza
{
    VentanaCorrediza,
    VentanaFija,
    PuertaAbatible,
    CancelBano,
    Vitrina
}

public static class TiposPieza
{
    private static readonly Dictionary<TipoPieza, string> Claves = new()
    {
        [TipoPieza.VentanaCorrediza] = "ventana_corrediza",
        [TipoPieza.VentanaFija] = "ventana_fija",
        [TipoPieza.PuertaAbatible] = "puerta_abatible",
        [TipoPieza.CancelBano] = "cancel_bano",
        [TipoPieza.Vitrina] = "vitrina"
    };

    private static readonly Dictionary<string, TipoPieza> PorClave =
        Claves.ToDictionary(par => par.Value, par => par.Key, StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyCollection<string> Todas => Claves.Values;

    public static string Clave(this TipoPieza tipo) => Claves[tipo];

    public static bool TryParse(string? clave, out TipoPieza tipo)
    {
        if (clave is not null && PorClave.TryGetValue(clave.Trim(), out tipo))
        {
            return true;
        }

        tipo = default;
        return false;
    }

    public static decimal FactorPerfil(this TipoPieza tipo) => tipo switch
    {
        TipoPieza.VentanaFija => 1m,
        TipoPieza.Vitrina => 1.5m,
        _ => 2m
    };
}
