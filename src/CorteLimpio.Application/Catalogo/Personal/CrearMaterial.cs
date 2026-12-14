using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Catalogo.Personal;
using CorteLimpio.Domain.Comun;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CorteLimpio.Application.Catalogo.Personal;

public sealed record CrearMaterialCommand(
    string? Categoria,
    string? Nombre,
    string? Linea,
    string? Acabado,
    decimal? PrecioUnitario,
    string? SolicitudId) : ICommand<MaterialPersonalDto>;

public sealed class CrearMaterialHandler(
    ICatalogoEfectivo catalogo,
    ICatalogoPersonalRepository repositorio,
    IUsuarioActual usuarioActual,
    IReloj reloj,
    ILogger<CrearMaterialHandler>? logger = null) : ICommandHandler<CrearMaterialCommand, MaterialPersonalDto>
{
    public async Task<Result<MaterialPersonalDto>> Handle(CrearMaterialCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var nuevo = Validar(command, reloj.Ahora);
        if (nuevo.EsFallido)
        {
            return nuevo.Error!;
        }

        var registro = nuevo.Valor;
        var combinado = await catalogo.ObtenerAsync(cancellationToken).ConfigureAwait(false);
        if (combinado.Vista.Any(m => m.Categoria == registro.Categoria && m.Clave == registro.Clave))
        {
            return ErroresCatalogo.MaterialDuplicado;
        }

        if (combinado.Propios >= ObtenerCatalogoPersonalHandler.MaximoPropios)
        {
            return ErroresCatalogo.LimiteMateriales(ObtenerCatalogoPersonalHandler.MaximoPropios);
        }

        var usuario = usuarioActual.Id;
        if (!await repositorio.CrearAsync(usuario, registro, cancellationToken).ConfigureAwait(false))
        {
            return ErroresCatalogo.MaterialDuplicado;
        }

        AuditoriaCatalogo.Registrar(
            logger ?? NullLogger<CrearMaterialHandler>.Instance,
            AuditoriaCatalogo.AccionCrear,
            usuario,
            registro.Categoria,
            registro.Clave,
            1,
            command.SolicitudId);

        return MaterialPersonalDto.Desde(new MaterialPersonal(
            registro.Clave,
            registro.Nombre!,
            registro.Categoria,
            Material.UnidadDe(registro.Categoria),
            registro.Precio!.Value,
            OrigenMaterial.Propio,
            true,
            null,
            registro.Linea,
            registro.Acabado,
            registro.ActualizadoEn));
    }

    internal static Result<RegistroPersonal> Validar(CrearMaterialCommand command, DateTimeOffset ahora)
    {
        if (!CategoriasCatalogo.TryParse(command.Categoria, out var categoria))
        {
            return ErroresCatalogo.ParametrosInvalidos("La categoría debe ser vidrio o perfil.");
        }

        if (categoria == CategoriaMaterial.ManoObra)
        {
            return ErroresCatalogo.CategoriaNoPermitida;
        }

        if (command.PrecioUnitario is not { } precio || !AjusteMasivo.EsPrecioValido(precio))
        {
            return ErroresCatalogo.ParametrosInvalidos("El precio debe estar entre 0.01 y 999999.99, con hasta 2 decimales.");
        }

        if (command.Nombre is not null && !NombreMaterial.EsNombreValido(command.Nombre))
        {
            return ErroresCatalogo.ParametrosInvalidos(
                $"El nombre debe tener entre {NombreMaterial.LongitudMinimaNombre} y {NombreMaterial.LongitudMaximaNombre} caracteres válidos.");
        }

        return categoria == CategoriaMaterial.Vidrio
            ? Vidrio(command, Dinero.Mxn(precio), ahora)
            : Perfil(command, Dinero.Mxn(precio), ahora);
    }

    private static Result<RegistroPersonal> Vidrio(CrearMaterialCommand command, Dinero precio, DateTimeOffset ahora)
    {
        if (command.Nombre is null)
        {
            return ErroresCatalogo.ParametrosInvalidos("El vidrio necesita un nombre.");
        }

        if (command.Linea is not null || command.Acabado is not null)
        {
            return ErroresCatalogo.ParametrosInvalidos("La línea y el acabado solo aplican a perfiles.");
        }

        var nombre = command.Nombre.Trim();
        var clave = NombreMaterial.Clave(nombre);
        return clave is null
            ? ErroresCatalogo.ParametrosInvalidos("El nombre no genera una clave válida.")
            : RegistroPersonal.Propio(CategoriaMaterial.Vidrio, clave, nombre, precio, true, null, null, ahora);
    }

    private static Result<RegistroPersonal> Perfil(CrearMaterialCommand command, Dinero precio, DateTimeOffset ahora)
    {
        if (!NombreMaterial.EsParteValida(command.Linea) || !NombreMaterial.EsParteValida(command.Acabado))
        {
            return ErroresCatalogo.ParametrosInvalidos(
                $"El perfil necesita línea y acabado de 1 a {NombreMaterial.LongitudMaximaParte} caracteres válidos.");
        }

        var linea = command.Linea!.Trim();
        var acabado = command.Acabado!.Trim();
        var clave = NombreMaterial.ClavePerfil(linea, acabado);
        if (clave is null)
        {
            return ErroresCatalogo.ParametrosInvalidos("La línea y el acabado no generan una clave válida.");
        }

        var nombre = command.Nombre?.Trim() ?? NombrePorDefecto(linea, acabado);
        return RegistroPersonal.Propio(CategoriaMaterial.Perfil, clave, nombre, precio, true, linea, acabado, ahora);
    }

    public static string NombrePorDefecto(string linea, string acabado)
    {
        ArgumentNullException.ThrowIfNull(linea);
        var claveLinea = NombreMaterial.Clave(linea);
        var yaDiceLinea = claveLinea is not null && claveLinea.StartsWith("linea_", StringComparison.Ordinal);
        var nombre = yaDiceLinea ? $"{linea} {acabado}" : $"Línea {linea} {acabado}";
        return nombre[..Math.Min(nombre.Length, NombreMaterial.LongitudMaximaNombre)].TrimEnd();
    }
}
