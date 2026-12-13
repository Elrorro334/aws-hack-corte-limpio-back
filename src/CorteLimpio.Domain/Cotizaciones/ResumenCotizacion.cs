using System.Globalization;
using CorteLimpio.Domain.Catalogo;

namespace CorteLimpio.Domain.Cotizaciones;

public sealed record ResumenCotizacion(
    string Id,
    string? Cliente,
    string DescripcionCorta,
    EstadoCotizacion Estado,
    bool Archivada,
    int NumeroPartidas,
    int PartidasPendientes,
    decimal Total,
    string Moneda,
    DateTimeOffset CreadaEn,
    DateTimeOffset? ActualizadaEn)
{
    public const int LongitudMaximaDescripcionCorta = 140;

    public static ResumenCotizacion Desde(Cotizacion cotizacion)
    {
        ArgumentNullException.ThrowIfNull(cotizacion);

        return new ResumenCotizacion(
            cotizacion.Id,
            cotizacion.Cliente,
            RecortarDescripcion(cotizacion.Descripcion),
            cotizacion.Estado,
            cotizacion.EstaArchivada,
            cotizacion.Partidas.Count,
            cotizacion.Partidas.Count(p => p.Estado != EstadoPartida.Completa),
            cotizacion.Totales.Total.Monto,
            Dinero.MonedaMxn,
            cotizacion.CreadaEn,
            cotizacion.ActualizadaEn);
    }

    public static string RecortarDescripcion(string descripcion)
    {
        ArgumentNullException.ThrowIfNull(descripcion);
        var limpia = descripcion.Trim();
        var info = new StringInfo(limpia);
        return info.LengthInTextElements <= LongitudMaximaDescripcionCorta
            ? limpia
            : info.SubstringByTextElements(0, LongitudMaximaDescripcionCorta);
    }
}
