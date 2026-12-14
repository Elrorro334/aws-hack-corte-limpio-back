using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Catalogo.Personal;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Comun;

namespace CorteLimpio.Application.Catalogo.ObtenerCatalogo;

public sealed class ObtenerCatalogoHandler(ICatalogoEfectivo catalogoEfectivo)
    : IQueryHandler<ObtenerCatalogoQuery, CatalogoDto>
{
    public async Task<Result<CatalogoDto>> Handle(ObtenerCatalogoQuery query, CancellationToken cancellationToken)
    {
        var catalogo = (await catalogoEfectivo.ObtenerAsync(cancellationToken).ConfigureAwait(false)).Efectivo;

        var materiales = catalogo.Materiales
            .OrderBy(m => m.Categoria)
            .ThenBy(m => m.Nombre, StringComparer.OrdinalIgnoreCase)
            .ThenBy(m => m.Clave, StringComparer.Ordinal)
            .Select(m => new MaterialDto(
                m.Clave,
                m.Nombre,
                ClaveCategoria(m.Categoria),
                ClaveUnidad(m.Unidad),
                m.PrecioUnitario.Monto,
                Dinero.MonedaMxn))
            .ToList();

        return Result.Exito(new CatalogoDto(materiales));
    }

    public static string ClaveCategoria(CategoriaMaterial categoria) => categoria switch
    {
        CategoriaMaterial.Vidrio => "vidrio",
        CategoriaMaterial.Perfil => "perfil",
        CategoriaMaterial.ManoObra => "mano_obra",
        _ => throw new ArgumentOutOfRangeException(nameof(categoria), categoria, null)
    };

    public static string ClaveUnidad(Unidad unidad) => unidad switch
    {
        Unidad.M2 => "m2",
        Unidad.Ml => "ml",
        Unidad.Pieza => "pieza",
        _ => throw new ArgumentOutOfRangeException(nameof(unidad), unidad, null)
    };
}
