using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Domain.Catalogo.Personal;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CorteLimpio.Application.Catalogo.Personal;

public sealed class CatalogoEfectivo(
    ICatalogoRepository catalogoBase,
    ICatalogoPersonalRepository personal,
    IUsuarioActual usuarioActual,
    ILogger<CatalogoEfectivo>? logger = null) : ICatalogoEfectivo
{
    public async Task<CatalogoCombinado> ObtenerAsync(CancellationToken cancellationToken)
    {
        var usuario = usuarioActual.Id;
        var baseTask = catalogoBase.ObtenerAsync(cancellationToken);
        var capaTask = personal.ObtenerAsync(usuario, cancellationToken);
        await Task.WhenAll(baseTask, capaTask).ConfigureAwait(false);

        var combinado = CombinadorCatalogo.Combinar(await baseTask.ConfigureAwait(false), await capaTask.ConfigureAwait(false));
        foreach (var conflicto in combinado.Conflictos)
        {
            AuditoriaCatalogo.Registrar(
                logger ?? NullLogger<CatalogoEfectivo>.Instance,
                AuditoriaCatalogo.AccionConflictoClave,
                usuario,
                conflicto.Categoria,
                conflicto.Clave,
                0,
                null);
        }

        return combinado;
    }
}
