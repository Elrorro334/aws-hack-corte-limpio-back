using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace CorteLimpio.Domain.Cotizaciones;

public enum EstadoBusqueda
{
    Todas,
    Completas,
    PorCompletar
}

public sealed record FiltroCotizaciones
{
    private const int LongitudHuella = 16;

    private FiltroCotizaciones(string? texto, EstadoBusqueda estado, DateOnly? desde, DateOnly? hasta, bool archivadas)
    {
        Texto = texto;
        Estado = estado;
        Desde = desde;
        Hasta = hasta;
        Archivadas = archivadas;
    }

    public string? Texto { get; }

    public EstadoBusqueda Estado { get; }

    public DateOnly? Desde { get; }

    public DateOnly? Hasta { get; }

    public bool Archivadas { get; }

    public static FiltroCotizaciones Crear(
        string? texto,
        EstadoBusqueda estado,
        DateOnly? desde,
        DateOnly? hasta,
        bool archivadas)
    {
        var normalizado = texto is null ? null : TextoBusqueda.Normalizar(texto);
        return new FiltroCotizaciones(
            string.IsNullOrEmpty(normalizado) ? null : normalizado,
            estado,
            desde,
            hasta,
            archivadas);
    }

    public bool Cumple(Cotizacion cotizacion)
    {
        ArgumentNullException.ThrowIfNull(cotizacion);

        if (cotizacion.EstaArchivada != Archivadas || !CumpleEstado(cotizacion))
        {
            return false;
        }

        return Texto is null || Contiene(cotizacion.Cliente) || Contiene(cotizacion.Descripcion);
    }

    public string Huella()
    {
        var canonica = string.Join(
            '\u001f',
            Texto ?? string.Empty,
            Estado.ToString(),
            Desde?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            Hasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            Archivadas ? "1" : "0");

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonica)))[..LongitudHuella];
    }

    public static bool TienePendientes(Cotizacion cotizacion)
    {
        ArgumentNullException.ThrowIfNull(cotizacion);
        return cotizacion.Partidas.Any(p => p.Estado != EstadoPartida.Completa);
    }

    private bool CumpleEstado(Cotizacion cotizacion) => Estado switch
    {
        EstadoBusqueda.Completas => !TienePendientes(cotizacion),
        EstadoBusqueda.PorCompletar => TienePendientes(cotizacion),
        _ => true
    };

    private bool Contiene(string? valor) =>
        valor is not null && TextoBusqueda.Normalizar(valor).Contains(Texto!, StringComparison.Ordinal);
}
