using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Domain.Compartir;
using CorteLimpio.Domain.Cotizaciones;

namespace CorteLimpio.Application.Tests.Dobles;

public sealed class PerfilesEnMemoria : IPerfilTallerRepository
{
    public Dictionary<string, PerfilTaller> Datos { get; } = new(StringComparer.Ordinal);

    public int Guardados { get; private set; }

    public Task<PerfilTaller?> ObtenerAsync(string propietarioId, CancellationToken cancellationToken) =>
        Task.FromResult(Datos.GetValueOrDefault(propietarioId));

    public Task GuardarAsync(string propietarioId, PerfilTaller perfil, CancellationToken cancellationToken)
    {
        Guardados++;
        Datos[propietarioId] = perfil;
        return Task.CompletedTask;
    }
}

public sealed class GeneradorTokenSecuencial : IGeneradorToken
{
    private int _siguiente;

    public string Generar() => (++_siguiente).ToString("D43", System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>
/// Doble de las transacciones del enlace: aplica las mismas condiciones que DynamoDB (cotización sin cambios
/// desde la lectura, hash del enlace vigente) sobre el doble de cotizaciones.
/// </summary>
public sealed class CompartidosEnMemoria(IDictionary<(string, string), Cotizacion> cotizaciones) : ICompartidoRepository
{
    public Dictionary<string, EnlacePublico> Publicos { get; } = new(StringComparer.Ordinal);

    public int Escrituras { get; private set; }

    public bool FallarVista { get; set; }

    public bool ForzarConflicto { get; set; }

    /// <summary>Simula que el ítem público expiró por TTL justo después de actualizarse.</summary>
    public bool QuitarAlActualizar { get; set; }

    public bool CancelarVista { get; set; }

    public int Lecturas { get; private set; }

    public Task<EnlacePublico?> ObtenerAsync(string tokenHash, CancellationToken cancellationToken)
    {
        Lecturas++;
        return Task.FromResult(Publicos.GetValueOrDefault(tokenHash));
    }

    public Task<bool> CrearAsync(
        string propietarioId,
        string cotizacionId,
        DateTimeOffset? actualizadaLeida,
        EnlaceCompartido enlace,
        InstantaneaPublica instantanea,
        CancellationToken cancellationToken)
    {
        if (!Vigente(propietarioId, cotizacionId, actualizadaLeida, out var actual) || actual.Compartido is not null)
        {
            return Task.FromResult(false);
        }

        Poner(cotizacionId, enlace, instantanea, 0, null);
        Reescribir(actual, enlace);
        return Task.FromResult(true);
    }

    public Task<bool> ActualizarAsync(
        string propietarioId,
        string cotizacionId,
        DateTimeOffset? actualizadaLeida,
        EnlaceCompartido enlace,
        InstantaneaPublica instantanea,
        CancellationToken cancellationToken)
    {
        if (!Vigente(propietarioId, cotizacionId, actualizadaLeida, out var actual)
            || actual.Compartido?.TokenHash != enlace.TokenHash
            || !Publicos.TryGetValue(enlace.TokenHash, out var previo))
        {
            return Task.FromResult(false);
        }

        Poner(cotizacionId, enlace, instantanea, previo.Vistas, previo.UltimaVistaEn);
        Reescribir(actual, enlace);
        if (QuitarAlActualizar)
        {
            Publicos.Remove(enlace.TokenHash);
        }

        return Task.FromResult(true);
    }

    public Task<bool> ReemplazarAsync(
        string propietarioId,
        string cotizacionId,
        DateTimeOffset? actualizadaLeida,
        string tokenHashAnterior,
        EnlaceCompartido enlace,
        InstantaneaPublica instantanea,
        CancellationToken cancellationToken)
    {
        if (!Vigente(propietarioId, cotizacionId, actualizadaLeida, out var actual)
            || actual.Compartido?.TokenHash != tokenHashAnterior)
        {
            return Task.FromResult(false);
        }

        Publicos.Remove(tokenHashAnterior);
        Poner(cotizacionId, enlace, instantanea, 0, null);
        Reescribir(actual, enlace);
        return Task.FromResult(true);
    }

    public Task<bool> RevocarAsync(string propietarioId, string cotizacionId, string tokenHash, CancellationToken cancellationToken)
    {
        if (ForzarConflicto
            || !cotizaciones.TryGetValue((propietarioId, cotizacionId), out var actual)
            || actual.Compartido?.TokenHash != tokenHash)
        {
            return Task.FromResult(false);
        }

        Escrituras++;
        Publicos.Remove(tokenHash);
        Reescribir(actual, null);
        return Task.FromResult(true);
    }

    public Task<bool> ArchivarConEnlaceAsync(
        string propietarioId,
        string cotizacionId,
        DateTimeOffset archivadaEn,
        string tokenHash,
        CancellationToken cancellationToken)
    {
        if (ForzarConflicto
            || !cotizaciones.TryGetValue((propietarioId, cotizacionId), out var actual)
            || actual.Compartido?.TokenHash != tokenHash)
        {
            return Task.FromResult(false);
        }

        Escrituras++;
        Publicos.Remove(tokenHash);
        cotizaciones[(propietarioId, cotizacionId)] = Cotizacion.Rehidratar(
            actual.Id, actual.PropietarioId, actual.Estado, actual.Cliente, actual.Descripcion, actual.Partidas,
            actual.Totales, actual.CreadaEn, archivadaEn, archivadaEn);
        return Task.FromResult(true);
    }

    public Task RegistrarVistaAsync(string tokenHash, DateTimeOffset ahora, CancellationToken cancellationToken)
    {
        if (CancelarVista)
        {
            throw new OperationCanceledException();
        }

        if (FallarVista)
        {
            throw new InvalidOperationException("Falla simulada del contador de vistas.");
        }

        if (Publicos.TryGetValue(tokenHash, out var publico))
        {
            Publicos[tokenHash] = publico with { Vistas = publico.Vistas + 1, UltimaVistaEn = ahora };
        }

        return Task.CompletedTask;
    }

    private bool Vigente(string propietarioId, string cotizacionId, DateTimeOffset? actualizadaLeida, out Cotizacion actual)
    {
        if (!ForzarConflicto
            && cotizaciones.TryGetValue((propietarioId, cotizacionId), out actual!)
            && actual.ActualizadaEn == actualizadaLeida)
        {
            Escrituras++;
            return true;
        }

        actual = null!;
        return false;
    }

    private void Poner(string cotizacionId, EnlaceCompartido enlace, InstantaneaPublica instantanea, long vistas, DateTimeOffset? ultima) =>
        Publicos[enlace.TokenHash] = new EnlacePublico(enlace.TokenHash, cotizacionId, instantanea, enlace.ExpiraEn, vistas, ultima);

    private void Reescribir(Cotizacion actual, EnlaceCompartido? enlace) =>
        cotizaciones[(actual.PropietarioId, actual.Id)] = Cotizacion.Rehidratar(
            actual.Id, actual.PropietarioId, actual.Estado, actual.Cliente, actual.Descripcion, actual.Partidas,
            actual.Totales, actual.CreadaEn, actual.ActualizadaEn, actual.ArchivadaEn, enlace);
}
