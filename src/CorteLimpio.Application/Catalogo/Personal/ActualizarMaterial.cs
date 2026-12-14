using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Catalogo.Personal;
using CorteLimpio.Domain.Comun;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CorteLimpio.Application.Catalogo.Personal;

public sealed record ActualizarMaterialCommand(
    string? Categoria,
    string? Clave,
    decimal? PrecioUnitario,
    bool? Activo,
    string? Nombre,
    string? SolicitudId) : ICommand<MaterialPersonalDto>;

public sealed class ActualizarMaterialHandler(
    ICatalogoRepository catalogoBase,
    ICatalogoPersonalRepository repositorio,
    IUsuarioActual usuarioActual,
    IReloj reloj,
    ILogger<ActualizarMaterialHandler>? logger = null) : ICommandHandler<ActualizarMaterialCommand, MaterialPersonalDto>
{
    public async Task<Result<MaterialPersonalDto>> Handle(ActualizarMaterialCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (!RutaMaterial.EsValida(command.Categoria, command.Clave, out var categoria))
        {
            return RutaMaterial.Invalida;
        }

        if (Validar(command) is { } invalido)
        {
            return invalido;
        }

        var clave = command.Clave!;
        var usuario = usuarioActual.Id;
        var baseTask = catalogoBase.ObtenerAsync(cancellationToken);
        var capaTask = repositorio.ObtenerAsync(usuario, cancellationToken);
        await Task.WhenAll(baseTask, capaTask).ConfigureAwait(false);
        var catalogo = await baseTask.ConfigureAwait(false);
        var capa = await capaTask.ConfigureAwait(false);

        var esBase = catalogo.Materiales.Any(m => m.Categoria == categoria && m.Clave == clave);
        var previo = capa.FirstOrDefault(r => r.Categoria == categoria && r.Clave == clave && r.EsPropio != esBase);
        if (!esBase && previo is null)
        {
            return ErroresCatalogo.MaterialNoEncontrado;
        }

        if (esBase && command.Nombre is not null)
        {
            return ErroresCatalogo.ParametrosInvalidos("El nombre de un material base no se puede cambiar.");
        }

        var ahora = reloj.Ahora;
        var precio = command.PrecioUnitario is { } monto ? Dinero.Mxn(monto) : previo?.Precio;
        var activo = command.Activo ?? previo?.Activo ?? true;
        var nuevo = esBase
            ? RegistroPersonal.Ajuste(categoria, clave, precio, activo, ahora)
            : previo!.Con(precio, activo, command.Nombre?.Trim(), ahora);

        var quitarAjuste = esBase && nuevo.Precio is null && nuevo.Activo;
        if (quitarAjuste)
        {
            await repositorio.BorrarAsync(usuario, categoria, clave, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await repositorio.GuardarAsync(usuario, nuevo, cancellationToken).ConfigureAwait(false);
        }

        AuditoriaCatalogo.Registrar(
            logger ?? NullLogger<ActualizarMaterialHandler>.Instance,
            Accion(command.Activo, previo?.Activo ?? true),
            usuario,
            categoria,
            clave,
            1,
            command.SolicitudId);

        var material = CombinadorCatalogo.Combinar(catalogo, quitarAjuste ? [] : [nuevo]).Vista
            .Single(m => m.Categoria == categoria && m.Clave == clave);
        return MaterialPersonalDto.Desde(material);
    }

    internal static string Accion(bool? activoSolicitado, bool activoPrevio)
    {
        if (activoSolicitado == false)
        {
            return AuditoriaCatalogo.AccionDesactivar;
        }

        return activoSolicitado == true && !activoPrevio ? AuditoriaCatalogo.AccionActivar : AuditoriaCatalogo.AccionAjustar;
    }

    private static Error? Validar(ActualizarMaterialCommand command)
    {
        if (command.PrecioUnitario is null && command.Activo is null && command.Nombre is null)
        {
            return ErroresCatalogo.ParametrosInvalidos("Envía al menos precioUnitario, activo o nombre.");
        }

        if (command.PrecioUnitario is { } precio && !AjusteMasivo.EsPrecioValido(precio))
        {
            return ErroresCatalogo.ParametrosInvalidos("El precio debe estar entre 0.01 y 999999.99, con hasta 2 decimales.");
        }

        return command.Nombre is not null && !NombreMaterial.EsNombreValido(command.Nombre)
            ? ErroresCatalogo.ParametrosInvalidos(
                $"El nombre debe tener entre {NombreMaterial.LongitudMinimaNombre} y {NombreMaterial.LongitudMaximaNombre} caracteres válidos.")
            : null;
    }
}
