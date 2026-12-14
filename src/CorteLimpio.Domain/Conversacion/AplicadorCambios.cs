using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Cotizaciones;

namespace CorteLimpio.Domain.Conversacion;

public sealed record CambiosAplicados(IReadOnlyList<Partida> Partidas, Totales Totales, ResumenCambios Resumen);

/// <summary>
/// Aplica los cambios del copiloto en el orden eliminar, actualizar, agregar (FR-008-06). La calculadora recalcula las
/// partidas tocadas y los totales; la IA nunca pone precios.
/// </summary>
public static class AplicadorCambios
{
    public const int MaximoPartidas = 50;

    /// <summary>Describe por qué los cambios no se pueden aplicar al estado real (FR-008-08), o nulo si se pueden.</summary>
    public static string? Validar(IReadOnlyList<Partida> actuales, CambiosCotizacion cambios)
    {
        ArgumentNullException.ThrowIfNull(actuales);
        ArgumentNullException.ThrowIfNull(cambios);

        var existentes = actuales.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        var usados = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in cambios.Eliminar.Concat(cambios.Actualizar.Select(a => a.PartidaId)))
        {
            if (!existentes.Contains(id))
            {
                return $"La partida {id} no existe en el estado actual.";
            }

            if (!usados.Add(id))
            {
                return $"La partida {id} aparece en más de una operación.";
            }
        }

        var total = actuales.Count - cambios.Eliminar.Count + cambios.Agregar.Count;
        return total > MaximoPartidas
            ? $"La cotización quedaría con {total} partidas y el máximo es {MaximoPartidas}."
            : null;
    }

    public static Result<CambiosAplicados> Aplicar(
        IReadOnlyList<Partida> actuales,
        CambiosCotizacion cambios,
        CatalogoPrecios catalogo,
        decimal ivaTasa,
        Func<string> nuevoId)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        ArgumentNullException.ThrowIfNull(nuevoId);

        if (Validar(actuales, cambios) is { } motivo)
        {
            return ErroresConversacion.CambiosInvalidos(motivo);
        }

        var eliminar = cambios.Eliminar.ToHashSet(StringComparer.Ordinal);
        var actualizaciones = cambios.Actualizar.ToDictionary(a => a.PartidaId, StringComparer.Ordinal);
        var partidas = new List<Partida>(actuales.Count + cambios.Agregar.Count);
        foreach (var partida in actuales.Where(p => !eliminar.Contains(p.Id)))
        {
            partidas.Add(actualizaciones.TryGetValue(partida.Id, out var actualizacion)
                ? CalculadoraCotizacion.CalcularPartida(partida.Id, actualizacion.AplicarA(partida.Especificacion), catalogo)
                : partida);
        }

        var agregadas = new List<string>(cambios.Agregar.Count);
        foreach (var especificacion in cambios.Agregar)
        {
            var partida = CalculadoraCotizacion.CalcularPartida(nuevoId(), especificacion, catalogo);
            agregadas.Add(partida.Id);
            partidas.Add(partida);
        }

        return new CambiosAplicados(
            partidas,
            CalculadoraCotizacion.CalcularTotales(partidas, ivaTasa),
            new ResumenCambios(agregadas, [.. cambios.Actualizar.Select(a => a.PartidaId)], [.. cambios.Eliminar]));
    }
}
