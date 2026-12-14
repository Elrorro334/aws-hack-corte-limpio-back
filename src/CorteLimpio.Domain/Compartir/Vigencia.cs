namespace CorteLimpio.Domain.Compartir;

/// <summary>Fin del día de Ciudad de México en que vence el enlace (FR-007-09).</summary>
public static class Vigencia
{
    private static readonly TimeOnly FinDelDia = new(23, 59, 59, 999);

    public static DateOnly VigenteHasta(DateTimeOffset ahora, int dias, TimeZoneInfo zona)
    {
        ArgumentNullException.ThrowIfNull(zona);
        ArgumentOutOfRangeException.ThrowIfLessThan(dias, PerfilTaller.VigenciaMinima);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(dias, PerfilTaller.VigenciaMaxima);
        return Cotizaciones.ZonaHoraria.FechaLocal(ahora, zona).AddDays(dias);
    }

    public static DateTimeOffset ExpiraEn(DateOnly vigenteHasta, TimeZoneInfo zona)
    {
        ArgumentNullException.ThrowIfNull(zona);
        var local = vigenteHasta.ToDateTime(FinDelDia, DateTimeKind.Unspecified);
        return new DateTimeOffset(local, zona.GetUtcOffset(local));
    }
}
