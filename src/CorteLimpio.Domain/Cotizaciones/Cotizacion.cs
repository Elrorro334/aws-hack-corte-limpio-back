using CorteLimpio.Domain.Comun;

namespace CorteLimpio.Domain.Cotizaciones;

public sealed class Cotizacion
{
    public const int LongitudMaximaDescripcion = 2000;
    public const int LongitudMaximaCliente = 120;

    private Cotizacion(
        string id,
        string propietarioId,
        EstadoCotizacion estado,
        string? cliente,
        string descripcion,
        IReadOnlyList<Partida> partidas,
        Totales totales,
        DateTimeOffset creadaEn,
        DateTimeOffset? actualizadaEn,
        DateTimeOffset? archivadaEn)
    {
        Id = id;
        PropietarioId = propietarioId;
        Estado = estado;
        Cliente = cliente;
        Descripcion = descripcion;
        Partidas = partidas;
        Totales = totales;
        CreadaEn = creadaEn;
        ActualizadaEn = actualizadaEn;
        ArchivadaEn = archivadaEn;
    }

    public string Id { get; }

    public string PropietarioId { get; }

    public EstadoCotizacion Estado { get; }

    public string? Cliente { get; }

    public string Descripcion { get; }

    public IReadOnlyList<Partida> Partidas { get; private set; }

    public Totales Totales { get; private set; }

    public DateTimeOffset CreadaEn { get; }

    public DateTimeOffset? ActualizadaEn { get; private set; }

    public DateTimeOffset? ArchivadaEn { get; private set; }

    public bool EstaArchivada => ArchivadaEn.HasValue;

    public static Cotizacion CrearBorrador(
        string id,
        string propietarioId,
        string? cliente,
        string descripcion,
        IReadOnlyList<Partida> partidas,
        Totales totales,
        DateTimeOffset creadaEn)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(propietarioId);
        ArgumentException.ThrowIfNullOrWhiteSpace(descripcion);
        ArgumentNullException.ThrowIfNull(partidas);
        ArgumentNullException.ThrowIfNull(totales);

        return new Cotizacion(
            id,
            propietarioId,
            EstadoCotizacion.Borrador,
            string.IsNullOrWhiteSpace(cliente) ? null : cliente.Trim(),
            descripcion,
            partidas,
            totales,
            creadaEn,
            null,
            null);
    }

    public static Cotizacion Rehidratar(
        string id,
        string propietarioId,
        EstadoCotizacion estado,
        string? cliente,
        string descripcion,
        IReadOnlyList<Partida> partidas,
        Totales totales,
        DateTimeOffset creadaEn,
        DateTimeOffset? actualizadaEn,
        DateTimeOffset? archivadaEn = null) =>
        new(id, propietarioId, estado, cliente, descripcion, partidas, totales, creadaEn, actualizadaEn, archivadaEn);

    public bool PerteneceA(string propietarioId) =>
        string.Equals(PropietarioId, propietarioId, StringComparison.Ordinal);

    public bool Archivar(DateTimeOffset ahora)
    {
        if (EstaArchivada)
        {
            return false;
        }

        var utc = ahora.ToUniversalTime();
        ArchivadaEn = utc;
        ActualizadaEn = utc;
        return true;
    }

    public bool Restaurar(DateTimeOffset ahora)
    {
        if (!EstaArchivada)
        {
            return false;
        }

        ArchivadaEn = null;
        ActualizadaEn = ahora.ToUniversalTime();
        return true;
    }

    public Result ReemplazarPartidas(IReadOnlyList<Partida> partidas, Totales totales, DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(partidas);
        ArgumentNullException.ThrowIfNull(totales);

        if (Estado != EstadoCotizacion.Borrador || EstaArchivada)
        {
            return Result.Fallo(ErroresCotizacion.NoEditable);
        }

        Partidas = partidas;
        Totales = totales;
        ActualizadaEn = ahora;
        return Result.Exito();
    }
}
