using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Cotizaciones;

namespace CorteLimpio.Application.Cotizaciones.Comun;

public static class MapeoCotizacion
{
    public static CotizacionDto ADto(this Cotizacion cotizacion)
    {
        ArgumentNullException.ThrowIfNull(cotizacion);

        return new CotizacionDto(
            cotizacion.Id,
            ClaveEstado(cotizacion.Estado),
            cotizacion.Cliente,
            cotizacion.Descripcion,
            [.. cotizacion.Partidas.Select(ADto)],
            new TotalesDto(
                cotizacion.Totales.Subtotal.Monto,
                cotizacion.Totales.IvaTasa,
                cotizacion.Totales.Iva.Monto,
                cotizacion.Totales.Total.Monto,
                Dinero.MonedaMxn),
            cotizacion.CreadaEn,
            cotizacion.ActualizadaEn,
            cotizacion.EstaArchivada,
            cotizacion.ArchivadaEn);
    }

    public static ResumenCotizacionDto ADto(this ResumenCotizacion resumen)
    {
        ArgumentNullException.ThrowIfNull(resumen);

        return new ResumenCotizacionDto(
            resumen.Id,
            resumen.Cliente,
            resumen.DescripcionCorta,
            ClaveEstado(resumen.Estado),
            resumen.Archivada,
            resumen.NumeroPartidas,
            resumen.PartidasPendientes,
            resumen.Total,
            resumen.Moneda,
            resumen.CreadaEn,
            resumen.ActualizadaEn);
    }

    public static PartidaDto ADto(this Partida partida)
    {
        ArgumentNullException.ThrowIfNull(partida);
        var especificacion = partida.Especificacion;

        return new PartidaDto(
            partida.Id,
            especificacion.TipoPieza.Clave(),
            especificacion.Ancho?.Milimetros,
            especificacion.Alto?.Milimetros,
            especificacion.Cantidad,
            especificacion.LineaAluminio,
            especificacion.Acabado,
            especificacion.Vidrio,
            especificacion.Notas,
            ClaveEstado(partida.Estado),
            partida.Preguntas,
            partida.MaterialesFaltantes,
            partida.AreaVidrioM2,
            partida.MetrosLinealesPerfil,
            partida.Importe?.Monto);
    }

    public static string ClaveEstado(EstadoCotizacion estado) => estado switch
    {
        EstadoCotizacion.Borrador => "borrador",
        _ => throw new ArgumentOutOfRangeException(nameof(estado), estado, null)
    };

    public static string ClaveEstado(EstadoPartida estado) => estado switch
    {
        EstadoPartida.Completa => "completa",
        EstadoPartida.Incompleta => "incompleta",
        EstadoPartida.SinPrecio => "sin_precio",
        _ => throw new ArgumentOutOfRangeException(nameof(estado), estado, null)
    };
}
