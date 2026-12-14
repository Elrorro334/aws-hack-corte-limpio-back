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
    string? SolicitudId) : ICommand<MaterialPersonalDto>
{
    /// <summary>Nueva línea de un perfil propio; cambia su clave si hace falta.</summary>
    public string? Linea { get; init; }

    /// <summary>Nuevo acabado de un perfil propio; cambia su clave si hace falta.</summary>
    public string? Acabado { get; init; }

    public bool Renombra => Linea is not null || Acabado is not null;
}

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

        if (esBase && (command.Nombre is not null || command.Renombra))
        {
            return ErroresCatalogo.ParametrosInvalidos("El nombre de un material base no se puede cambiar.");
        }

        var ahora = reloj.Ahora;
        if (command.Renombra)
        {
            return await RenombrarAsync(command, catalogo, capa, previo!, usuario, ahora, cancellationToken).ConfigureAwait(false);
        }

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

    private async Task<Result<MaterialPersonalDto>> RenombrarAsync(
        ActualizarMaterialCommand command,
        CatalogoPrecios catalogo,
        IReadOnlyList<RegistroPersonal> capa,
        RegistroPersonal previo,
        string usuario,
        DateTimeOffset ahora,
        CancellationToken cancellationToken)
    {
        if (previo.Categoria != CategoriaMaterial.Perfil)
        {
            return ErroresCatalogo.ParametrosInvalidos("La línea y el acabado solo aplican a perfiles.");
        }

        var linea = (command.Linea ?? previo.Linea ?? string.Empty).Trim();
        var acabado = (command.Acabado ?? previo.Acabado ?? string.Empty).Trim();
        if (!NombreMaterial.EsParteValida(linea) || !NombreMaterial.EsParteValida(acabado))
        {
            return ErroresCatalogo.ParametrosInvalidos(
                $"El perfil necesita línea y acabado de 1 a {NombreMaterial.LongitudMaximaParte} caracteres válidos.");
        }

        var clave = NombreMaterial.ClavePerfil(linea, acabado);
        if (clave is null)
        {
            return ErroresCatalogo.ParametrosInvalidos("La línea y el acabado no generan una clave válida.");
        }

        var nombre = command.Nombre?.Trim() ?? CrearMaterialHandler.NombrePorDefecto(linea, acabado);
        var precio = command.PrecioUnitario is { } monto ? Dinero.Mxn(monto) : previo.Precio!.Value;
        var nuevo = RegistroPersonal.Propio(
            CategoriaMaterial.Perfil, clave, nombre, precio, command.Activo ?? previo.Activo, linea, acabado, ahora);

        if (clave == previo.Clave)
        {
            await repositorio.GuardarAsync(usuario, nuevo, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            var ocupada = catalogo.Materiales.Any(m => m.Categoria == CategoriaMaterial.Perfil && m.Clave == clave)
                || capa.Any(r => r.Categoria == CategoriaMaterial.Perfil && r.Clave == clave);
            if (ocupada || !await repositorio.RenombrarAsync(usuario, previo.Clave, nuevo, cancellationToken).ConfigureAwait(false))
            {
                return ErroresCatalogo.MaterialDuplicado;
            }
        }

        AuditoriaCatalogo.Registrar(
            logger ?? NullLogger<ActualizarMaterialHandler>.Instance,
            AuditoriaCatalogo.AccionRenombrar,
            usuario,
            CategoriaMaterial.Perfil,
            clave,
            1,
            command.SolicitudId);

        var material = CombinadorCatalogo.Combinar(catalogo, [nuevo]).Vista
            .Single(m => m.Categoria == CategoriaMaterial.Perfil && m.Clave == clave);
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
        if (command.PrecioUnitario is null && command.Activo is null && command.Nombre is null && !command.Renombra)
        {
            return ErroresCatalogo.ParametrosInvalidos("Envía al menos precioUnitario, activo, nombre, linea o acabado.");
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
