using System.Globalization;
using CorteLimpio.Domain.Catalogo;

namespace CorteLimpio.Domain.Cotizaciones;

public sealed record ResumenMensual(string Periodo, int Cotizaciones, decimal TotalCotizado, string Moneda);

public sealed record ResumenCotizaciones(
    int Activas,
    int Archivadas,
    int PorCompletar,
    ResumenMensual Mes,
    bool Completo);

public sealed class AcumuladorResumen
{
    private readonly TimeZoneInfo _zona;
    private readonly int _anio;
    private readonly int _mes;
    private int _activas;
    private int _archivadas;
    private int _porCompletar;
    private int _cotizacionesMes;
    private decimal _totalMes;

    public AcumuladorResumen(DateTimeOffset ahora, TimeZoneInfo zona)
    {
        ArgumentNullException.ThrowIfNull(zona);
        _zona = zona;
        var local = TimeZoneInfo.ConvertTime(ahora, zona);
        _anio = local.Year;
        _mes = local.Month;
    }

    public string Periodo => string.Create(CultureInfo.InvariantCulture, $"{_anio:D4}-{_mes:D2}");

    public void Agregar(Cotizacion cotizacion)
    {
        ArgumentNullException.ThrowIfNull(cotizacion);

        if (cotizacion.EstaArchivada)
        {
            _archivadas++;
            return;
        }

        _activas++;
        if (FiltroCotizaciones.TienePendientes(cotizacion))
        {
            _porCompletar++;
        }

        var creada = TimeZoneInfo.ConvertTime(cotizacion.CreadaEn, _zona);
        if (creada.Year == _anio && creada.Month == _mes)
        {
            _cotizacionesMes++;
            _totalMes += cotizacion.Totales.Total.Monto;
        }
    }

    public ResumenCotizaciones Resultado(bool completo) => new(
        _activas,
        _archivadas,
        _porCompletar,
        new ResumenMensual(
            Periodo,
            _cotizacionesMes,
            decimal.Round(_totalMes, 2, MidpointRounding.AwayFromZero),
            Dinero.MonedaMxn),
        completo);
}
