using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Conversacion;

namespace CorteLimpio.Application.Conversacion;

public sealed record CargaSolicitada(string? Tipo, long Bytes);

public sealed record SolicitarCargasCommand(IReadOnlyList<CargaSolicitada>? Imagenes) : ICommand<IReadOnlyList<CargaDto>>;

/// <summary>Firma un POST de S3 por imagen (FR-008-01 y 02), con su propia cuota de imágenes por hora (NFR-008-13).</summary>
public sealed class SolicitarCargasHandler(
    IAlmacenCargas almacen,
    IControlCuotas cuotas,
    IGeneradorId generadorId,
    IUsuarioActual usuarioActual) : ICommandHandler<SolicitarCargasCommand, IReadOnlyList<CargaDto>>
{
    public async Task<Result<IReadOnlyList<CargaDto>>> Handle(SolicitarCargasCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var imagenes = command.Imagenes;
        if (imagenes is null || imagenes.Count is 0 or > ReglasConversacion.MaximoImagenes)
        {
            return ErroresAplicacion.ParametrosInvalidos($"Pide entre 1 y {ReglasConversacion.MaximoImagenes} cargas.");
        }

        var formatos = new List<FormatoImagen>(imagenes.Count);
        foreach (var imagen in imagenes)
        {
            if (imagen is null || !FormatosImagen.TryParse(imagen.Tipo, out var formato) || imagen.Bytes is < 1 or > FormatosImagen.BytesMaximos)
            {
                return ErroresAplicacion.ParametrosInvalidos(
                    $"Cada imagen debe ser image/jpeg, image/png o image/webp de 1 a {FormatosImagen.BytesMaximos} bytes.");
            }

            formatos.Add(formato);
        }

        var usuario = usuarioActual.Id;
        var cuota = await cuotas.ConsumirAsync(usuario, imagenes.Count, AmbitoCuota.Cargas, cancellationToken).ConfigureAwait(false);
        if (!cuota.Permitido)
        {
            return ErroresAplicacion.LimiteExcedido(cuota.ReintentarEn);
        }

        var cargas = new List<CargaDto>(imagenes.Count);
        for (var indice = 0; indice < imagenes.Count; indice++)
        {
            var id = generadorId.Nuevo();
            var firma = await almacen
                .FirmarAsync(usuario, id, formatos[indice], imagenes[indice].Bytes, cancellationToken)
                .ConfigureAwait(false);
            cargas.Add(new CargaDto(id, firma.Url, firma.Campos, firma.ExpiraEn));
        }

        return cargas;
    }
}
