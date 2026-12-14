using CorteLimpio.Domain.Conversacion;
using CorteLimpio.Domain.Cotizaciones;

namespace CorteLimpio.Application.Conversacion;

internal static class HistorialConversacion
{
    /// <summary>
    /// Las cotizaciones anteriores a la spec 008 no guardaron el turno 1: se reconstruye desde la descripción
    /// original para el historial y para el contexto del copiloto.
    /// </summary>
    public static IReadOnlyList<Turno> Completar(Cotizacion cotizacion, IReadOnlyList<Turno> turnos)
    {
        if (turnos.Any(t => t.Numero == 1))
        {
            return turnos;
        }

        var primero = new Turno(1, cotizacion.Descripcion, 0, string.Empty, ResumenCambios.Vacio, cotizacion.CreadaEn);
        return [primero, .. turnos];
    }
}
