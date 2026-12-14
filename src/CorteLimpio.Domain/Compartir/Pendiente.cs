using CorteLimpio.Domain.Cotizaciones;

namespace CorteLimpio.Domain.Compartir;

public enum TipoPendiente
{
    FaltaPerfilTaller,
    FaltaCliente,
    SinPartidas,
    PartidaIncompleta,
    PartidaSinPrecio
}

public sealed record Pendiente(TipoPendiente Tipo, string? PartidaId = null);

/// <summary>Lo que impide compartir, en el orden de FR-007-07.</summary>
public static class ValidadorCompartir
{
    public static IReadOnlyList<Pendiente> Pendientes(Cotizacion cotizacion, PerfilTaller? perfil)
    {
        ArgumentNullException.ThrowIfNull(cotizacion);

        var pendientes = new List<Pendiente>();
        if (perfil is null)
        {
            pendientes.Add(new Pendiente(TipoPendiente.FaltaPerfilTaller));
        }

        if (string.IsNullOrWhiteSpace(cotizacion.Cliente))
        {
            pendientes.Add(new Pendiente(TipoPendiente.FaltaCliente));
        }

        if (cotizacion.Partidas.Count == 0)
        {
            pendientes.Add(new Pendiente(TipoPendiente.SinPartidas));
        }

        foreach (var partida in cotizacion.Partidas)
        {
            if (partida.Estado == EstadoPartida.Incompleta)
            {
                pendientes.Add(new Pendiente(TipoPendiente.PartidaIncompleta, partida.Id));
            }
            else if (partida.Estado == EstadoPartida.SinPrecio || partida.Importe is null)
            {
                pendientes.Add(new Pendiente(TipoPendiente.PartidaSinPrecio, partida.Id));
            }
        }

        return pendientes;
    }
}
