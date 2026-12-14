using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Conversacion;

namespace CorteLimpio.Application.Conversacion;

/// <summary>Lee, valida y borra las imágenes de un turno (FR-008-14, NFR-008-04 y 05).</summary>
public sealed class ImagenesTurno(IAlmacenCargas almacen, IRegistroCargas registro)
{
    public static Error? ValidarIds(IReadOnlyList<string>? ids)
    {
        if (ids is null)
        {
            return null;
        }

        var validos = ids.Count <= ReglasConversacion.MaximoImagenes
            && ids.All(IdentificadorCotizacion.EsValido)
            && ids.Distinct(StringComparer.Ordinal).Count() == ids.Count;

        return validos
            ? null
            : ErroresAplicacion.ParametrosInvalidos(
                $"Envía hasta {ReglasConversacion.MaximoImagenes} imágenes con ids de carga válidos y sin repetir.");
    }

    public async Task<Result<IReadOnlyList<ImagenTurno>>> CargarAsync(
        string propietarioId,
        IReadOnlyList<string> ids,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ids);

        var imagenes = new List<ImagenTurno>(ids.Count);
        foreach (var id in ids)
        {
            if (!await registro.MarcarUsadaAsync(propietarioId, id, cancellationToken).ConfigureAwait(false))
            {
                return ErroresConversacion.ImagenInvalida(id);
            }

            var leida = await almacen.LeerAsync(propietarioId, id, cancellationToken).ConfigureAwait(false);
            if (leida is null
                || !FormatosImagen.TryParse(leida.TipoContenido, out var formato)
                || InspectorImagen.Inspeccionar(leida.Datos, formato) is null)
            {
                return ErroresConversacion.ImagenInvalida(id);
            }

            imagenes.Add(new ImagenTurno(formato, leida.Datos));
        }

        return imagenes;
    }

    /// <summary>Se llama siempre al terminar el turno, con éxito o con error (NFR-008-05).</summary>
    public async Task BorrarAsync(string propietarioId, IReadOnlyList<string> ids)
    {
        ArgumentNullException.ThrowIfNull(ids);

        foreach (var id in ids)
        {
            await almacen.BorrarAsync(propietarioId, id, CancellationToken.None).ConfigureAwait(false);
        }
    }
}
