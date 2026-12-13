namespace CorteLimpio.Domain.Cotizaciones;

public sealed record RangoUlid(string Minimo, string Maximo)
{
    private const string Alfabeto = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    private const int CaracteresTiempo = 10;
    private const string AleatorioMinimo = "0000000000000000";
    private const string AleatorioMaximo = "ZZZZZZZZZZZZZZZZ";
    private const string UlidMinimo = "00000000000000000000000000";
    private const string UlidMaximo = "7ZZZZZZZZZZZZZZZZZZZZZZZZZ";

    public static RangoUlid? Para(DateOnly? desde, DateOnly? hasta, TimeZoneInfo zona)
    {
        ArgumentNullException.ThrowIfNull(zona);

        if (desde is null && hasta is null)
        {
            return null;
        }

        var minimo = desde is { } inicio ? MinimoDelDia(inicio, zona) : UlidMinimo;
        var maximo = hasta is { } fin ? MaximoDelDia(fin, zona) : UlidMaximo;
        return new RangoUlid(minimo, maximo);
    }

    public static string MinimoDelDia(DateOnly dia, TimeZoneInfo zona) =>
        CodificarTiempo(InicioDelDiaUtc(dia, zona).ToUnixTimeMilliseconds()) + AleatorioMinimo;

    public static string MaximoDelDia(DateOnly dia, TimeZoneInfo zona) =>
        CodificarTiempo(InicioDelDiaUtc(dia.AddDays(1), zona).ToUnixTimeMilliseconds() - 1) + AleatorioMaximo;

    public bool Contiene(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return string.CompareOrdinal(id, Minimo) >= 0 && string.CompareOrdinal(id, Maximo) <= 0;
    }

    private static DateTimeOffset InicioDelDiaUtc(DateOnly dia, TimeZoneInfo zona)
    {
        ArgumentNullException.ThrowIfNull(zona);
        var local = dia.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, zona), TimeSpan.Zero);
    }

    private static string CodificarTiempo(long milisegundos)
    {
        Span<char> resultado = stackalloc char[CaracteresTiempo];
        var tiempo = (ulong)milisegundos;
        for (var i = CaracteresTiempo - 1; i >= 0; i--)
        {
            resultado[i] = Alfabeto[(int)(tiempo & 31)];
            tiempo >>= 5;
        }

        return new string(resultado);
    }
}
