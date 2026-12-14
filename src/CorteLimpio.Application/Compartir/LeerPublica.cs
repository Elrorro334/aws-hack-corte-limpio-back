using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Compartir;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CorteLimpio.Application.Compartir;

public sealed record LeerPublicaQuery(string? Token) : IQuery<InstantaneaPublica>;

/// <summary>
/// Lectura sin autenticación: valida el formato antes de cualquier I/O y responde el mismo 404 en todo caso
/// negativo (FR-007-17, FR-007-18, NFR-007-06, NFR-007-07).
/// </summary>
public sealed class LeerPublicaHandler(
    ICompartidoRepository compartidos,
    IReloj reloj,
    ILogger<LeerPublicaHandler>? logger = null) : IQueryHandler<LeerPublicaQuery, InstantaneaPublica>
{
    public async Task<Result<InstantaneaPublica>> Handle(LeerPublicaQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (!TokenCompartido.EsFormatoValido(query.Token))
        {
            return ErroresCompartir.EnlaceNoDisponible;
        }

        var hash = TokenCompartido.Hash(query.Token!);
        var ahora = reloj.Ahora;
        var publico = await compartidos.ObtenerAsync(hash, cancellationToken).ConfigureAwait(false);
        if (publico is null || publico.ExpiraEn <= ahora)
        {
            return ErroresCompartir.EnlaceNoDisponible;
        }

        var log = logger ?? NullLogger<LeerPublicaHandler>.Instance;
        try
        {
            await compartidos.RegistrarVistaAsync(hash, ahora, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            AuditoriaCompartir.VistaNoRegistrada(log, hash[..AuditoriaCompartir.CaracteresHash], error);
        }

        AuditoriaCompartir.Registrar(log, AuditoriaCompartir.AccionVistaPublica, null, hash, null);
        return publico.Instantanea;
    }
}
