using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Domain.Conversacion;

namespace CorteLimpio.Application.Conversacion;

public sealed record CambiosDto(IReadOnlyList<string> Agregadas, IReadOnlyList<string> Actualizadas, IReadOnlyList<string> Eliminadas);

public sealed record TurnoDto(int Turno, string Texto, int Imagenes, string Respuesta, CambiosDto Cambios, DateTimeOffset CreadoEn);

public sealed record ConversacionDto(IReadOnlyList<TurnoDto> Turnos, int MaximoTurnos);

public sealed record ResultadoMensajeDto(CotizacionDto Cotizacion, TurnoDto Mensaje);

public sealed record CargaDto(string Id, string Url, IReadOnlyDictionary<string, string> Campos, DateTimeOffset ExpiraEn);

public static class MapeoConversacion
{
    public static TurnoDto ADto(this Turno turno)
    {
        ArgumentNullException.ThrowIfNull(turno);

        return new TurnoDto(
            turno.Numero,
            turno.Texto,
            turno.Imagenes,
            turno.Respuesta,
            new CambiosDto(turno.Cambios.Agregadas, turno.Cambios.Actualizadas, turno.Cambios.Eliminadas),
            turno.CreadoEn);
    }
}
