using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Compartir;

namespace CorteLimpio.Application.Compartir;

public sealed record PerfilTallerDto(
    string NombreTaller,
    string? Telefono,
    string? Correo,
    string? Ciudad,
    int VigenciaDias,
    string? Condiciones,
    string PlantillaMensaje,
    DateTimeOffset ActualizadoEn)
{
    public static PerfilTallerDto Desde(PerfilTaller perfil)
    {
        ArgumentNullException.ThrowIfNull(perfil);
        return new(
            perfil.NombreTaller,
            perfil.Telefono,
            perfil.Correo,
            perfil.Ciudad,
            perfil.VigenciaDias,
            perfil.Condiciones,
            perfil.PlantillaMensaje,
            perfil.ActualizadoEn);
    }
}

public sealed record ObtenerPerfilQuery : IQuery<PerfilTallerDto>;

public sealed class ObtenerPerfilHandler(IPerfilTallerRepository repositorio, IUsuarioActual usuarioActual)
    : IQueryHandler<ObtenerPerfilQuery, PerfilTallerDto>
{
    public async Task<Result<PerfilTallerDto>> Handle(ObtenerPerfilQuery query, CancellationToken cancellationToken)
    {
        var perfil = await repositorio.ObtenerAsync(usuarioActual.Id, cancellationToken).ConfigureAwait(false);
        return perfil is null ? ErroresCompartir.PerfilNoEncontrado : PerfilTallerDto.Desde(perfil);
    }
}

public sealed record GuardarPerfilCommand(
    string? NombreTaller,
    string? Telefono,
    string? Correo,
    string? Ciudad,
    int? VigenciaDias,
    string? Condiciones,
    string? PlantillaMensaje) : ICommand<PerfilTallerDto>;

public sealed class GuardarPerfilHandler(IPerfilTallerRepository repositorio, IUsuarioActual usuarioActual, IReloj reloj)
    : ICommandHandler<GuardarPerfilCommand, PerfilTallerDto>
{
    public async Task<Result<PerfilTallerDto>> Handle(GuardarPerfilCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var perfil = PerfilTaller.Crear(
            command.NombreTaller,
            command.Telefono,
            command.Correo,
            command.Ciudad,
            command.VigenciaDias,
            command.Condiciones,
            command.PlantillaMensaje,
            reloj.Ahora);
        if (perfil.EsFallido)
        {
            return perfil.Error!;
        }

        await repositorio.GuardarAsync(usuarioActual.Id, perfil.Valor, cancellationToken).ConfigureAwait(false);
        return PerfilTallerDto.Desde(perfil.Valor);
    }
}
