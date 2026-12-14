using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Domain.Comun;

namespace CorteLimpio.Application.Catalogo.Personal;

public sealed record ObtenerCatalogoPersonalQuery : IQuery<CatalogoPersonalDto>;

public sealed class ObtenerCatalogoPersonalHandler(ICatalogoEfectivo catalogo)
    : IQueryHandler<ObtenerCatalogoPersonalQuery, CatalogoPersonalDto>
{
    public const int MaximoPropios = 200;

    public async Task<Result<CatalogoPersonalDto>> Handle(ObtenerCatalogoPersonalQuery query, CancellationToken cancellationToken)
    {
        var combinado = await catalogo.ObtenerAsync(cancellationToken).ConfigureAwait(false);
        return new CatalogoPersonalDto([.. combinado.Vista.Select(MaterialPersonalDto.Desde)], combinado.Propios, MaximoPropios);
    }
}
