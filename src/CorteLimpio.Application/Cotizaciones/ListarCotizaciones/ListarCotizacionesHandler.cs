using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Domain.Comun;

namespace CorteLimpio.Application.Cotizaciones.ListarCotizaciones;

public sealed class ListarCotizacionesHandler(
    ICotizacionRepository cotizacionRepository,
    IUsuarioActual usuarioActual) : IQueryHandler<ListarCotizacionesQuery, ListaCotizacionesDto>
{
    public const int LimiteMinimo = 1;
    public const int LimiteMaximo = 50;
    public const int LimitePorDefecto = 20;

    public async Task<Result<ListaCotizacionesDto>> Handle(ListarCotizacionesQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.Limite is < LimiteMinimo or > LimiteMaximo)
        {
            return ErroresAplicacion.ParametrosInvalidos(
                $"El límite debe estar entre {LimiteMinimo} y {LimiteMaximo}.");
        }

        string? idDesde = null;
        if (query.Cursor is not null)
        {
            var decodificado = CursorListado.Decodificar(query.Cursor);
            if (decodificado.EsFallido)
            {
                return decodificado.Error!;
            }

            idDesde = decodificado.Valor;
        }

        var pagina = await cotizacionRepository
            .ListarAsync(usuarioActual.Id, query.Archivadas, query.Limite, idDesde, cancellationToken)
            .ConfigureAwait(false);

        var siguienteCursor = pagina.HayMas && !string.IsNullOrEmpty(pagina.UltimoIdEvaluado)
            ? CursorListado.Codificar(pagina.UltimoIdEvaluado)
            : null;

        return new ListaCotizacionesDto(
            [.. pagina.Elementos.Select(MapeoCotizacion.ADto)],
            siguienteCursor);
    }
}
