using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Domain.Comun;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CorteLimpio.Application.Catalogo.Personal;

public sealed record Borrado;

public sealed record BorrarMaterialCommand(string? Categoria, string? Clave, string? SolicitudId) : ICommand<Borrado>;

public sealed class BorrarMaterialHandler(
    ICatalogoPersonalRepository repositorio,
    IUsuarioActual usuarioActual,
    ILogger<BorrarMaterialHandler>? logger = null) : ICommandHandler<BorrarMaterialCommand, Borrado>
{
    public async Task<Result<Borrado>> Handle(BorrarMaterialCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (!RutaMaterial.EsValida(command.Categoria, command.Clave, out var categoria))
        {
            return RutaMaterial.Invalida;
        }

        var usuario = usuarioActual.Id;
        if (!await repositorio.BorrarAsync(usuario, categoria, command.Clave!, cancellationToken).ConfigureAwait(false))
        {
            return ErroresCatalogo.MaterialNoEncontrado;
        }

        AuditoriaCatalogo.Registrar(
            logger ?? NullLogger<BorrarMaterialHandler>.Instance,
            AuditoriaCatalogo.AccionBorrar,
            usuario,
            categoria,
            command.Clave,
            1,
            command.SolicitudId);

        return new Borrado();
    }
}
