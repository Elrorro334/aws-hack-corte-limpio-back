using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Compartir;

namespace CorteLimpio.Domain.Cotizaciones;

public sealed class Cotizacion
{
    public const int LongitudMaximaDescripcion = 2000;
    public const int LongitudMaximaCliente = 120;

    /// <summary>Descripción de un borrador creado solo con imágenes (FR-008-03).</summary>
    public const string DescripcionSoloImagenes = "Cotización creada a partir de imágenes.";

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
        DateTimeOffset? archivadaEn,
        EnlaceCompartido? compartido,
        int turnos)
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
        Compartido = compartido;
        Turnos = turnos;
    }

    public string Id { get; }

    public string PropietarioId { get; }

    public EstadoCotizacion Estado { get; }

    public string? Cliente { get; private set; }

    public string Descripcion { get; }

    public IReadOnlyList<Partida> Partidas { get; private set; }

    public Totales Totales { get; private set; }

    public DateTimeOffset CreadaEn { get; }

    public DateTimeOffset? ActualizadaEn { get; private set; }

    public DateTimeOffset? ArchivadaEn { get; private set; }

    /// <summary>Enlace público activo (spec 007), o nulo si nunca se compartió o se revocó.</summary>
    public EnlaceCompartido? Compartido { get; }

    /// <summary>Turnos de conversación guardados (spec 008); 0 en cotizaciones anteriores a esa spec.</summary>
    public int Turnos { get; private set; }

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
            null,
            null,
            1);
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
        DateTimeOffset? archivadaEn = null,
        EnlaceCompartido? compartido = null,
        int turnos = 0) =>
        new(id, propietarioId, estado, cliente, descripcion, partidas, totales, creadaEn, actualizadaEn, archivadaEn, compartido, turnos);

    /// <summary>Registra el número del último turno guardado (spec 008).</summary>
    public void RegistrarTurno(int numero)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(numero, Turnos);
        Turnos = numero;
    }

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

    /// <summary>Cambia el nombre del cliente (FR-007-05): 1 a 120 caracteres sin espacios sobrantes ni caracteres de control.</summary>
    public Result CambiarCliente(string? cliente, DateTimeOffset ahora)
    {
        var limpio = cliente?.Trim();
        if (!TextoPerfil.EsValido(limpio, 1, LongitudMaximaCliente))
        {
            return Result.Fallo(ErroresCotizacion.ClienteInvalido);
        }

        if (EstaArchivada)
        {
            return Result.Fallo(ErroresCotizacion.NoEditable);
        }

        Cliente = limpio;
        ActualizadaEn = ahora.ToUniversalTime();
        return Result.Exito();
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
