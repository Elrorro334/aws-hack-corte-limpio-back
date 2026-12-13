namespace CorteLimpio.Domain.Cotizaciones;

public static class ZonaHoraria
{
    public const string IdCiudadMexico = "America/Mexico_City";

    private static readonly TimeSpan DesfaseCiudadMexico = TimeSpan.FromHours(-6);

    public static TimeZoneInfo CiudadMexico { get; } = Resolver(TimeZoneInfo.FindSystemTimeZoneById);

    public static TimeZoneInfo Resolver(Func<string, TimeZoneInfo> buscar)
    {
        ArgumentNullException.ThrowIfNull(buscar);

        try
        {
            return buscar(IdCiudadMexico);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return TimeZoneInfo.CreateCustomTimeZone(IdCiudadMexico, DesfaseCiudadMexico, IdCiudadMexico, IdCiudadMexico);
        }
    }

    public static DateOnly FechaLocal(DateTimeOffset instante, TimeZoneInfo zona)
    {
        ArgumentNullException.ThrowIfNull(zona);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instante, zona).DateTime);
    }
}
