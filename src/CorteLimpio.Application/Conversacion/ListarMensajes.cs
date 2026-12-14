using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Conversacion;
using CorteLimpio.Domain.Cotizaciones;

namespace CorteLimpio.Application.Conversacion;

public sealed record ListarMensajesQuery(string Id) : IQuery<ConversacionDto>;

/// <summary>Historial en orden ascendente, solo con el número de imágenes (FR-008-11).</summary>
public sealed class ListarMensajesHandler(
    ICotizacionRepository cotizaciones,
    IConversacionRepository conversaciones,
    IUsuarioActual usuarioActual) : IQueryHandler<ListarMensajesQuery, ConversacionDto>
{
    public async Task<Result<ConversacionDto>> Handle(ListarMensajesQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (!IdentificadorCotizacion.EsValido(query.Id))
        {
            return ErroresCotizacion.NoEncontrada;
        }

        var usuario = usuarioActual.Id;
        var cotizacion = await cotizaciones.ObtenerAsync(usuario, query.Id, cancellationToken).ConfigureAwait(false);
        if (cotizacion is null || !cotizacion.PerteneceA(usuario))
        {
            return ErroresCotizacion.NoEncontrada;
        }

        var turnos = await conversaciones.ListarAsync(usuario, query.Id, cancellationToken).ConfigureAwait(false);
        return new ConversacionDto(
            [.. HistorialConversacion.Completar(cotizacion, turnos).OrderBy(t => t.Numero).Select(t => t.ADto())],
            ReglasConversacion.MaximoTurnos);
    }
}
