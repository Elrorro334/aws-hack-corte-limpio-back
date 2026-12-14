using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Conversacion;
using CorteLimpio.Domain.Cotizaciones;

namespace CorteLimpio.Application.Abstractions.Puertos;

/// <summary>Cargas temporales de imágenes en S3 (spec 008). La llave se deriva del usuario y del id, nunca del cuerpo (NFR-008-03).</summary>
public interface IAlmacenCargas
{
    Task<CargaFirmada> FirmarAsync(string propietarioId, string idCarga, FormatoImagen formato, long bytes, CancellationToken cancellationToken);

    Task<ImagenCargada?> LeerAsync(string propietarioId, string idCarga, CancellationToken cancellationToken);

    Task BorrarAsync(string propietarioId, string idCarga, CancellationToken cancellationToken);
}

public sealed record CargaFirmada(string Url, IReadOnlyDictionary<string, string> Campos, DateTimeOffset ExpiraEn);

public sealed record ImagenCargada(string? TipoContenido, byte[] Datos);

/// <summary>Uso único de cada carga (NFR-008-05).</summary>
public interface IRegistroCargas
{
    Task<bool> MarcarUsadaAsync(string propietarioId, string idCarga, CancellationToken cancellationToken);
}

public interface IConversacionRepository
{
    Task<IReadOnlyList<Turno>> ListarAsync(string propietarioId, string cotizacionId, CancellationToken cancellationToken);

    /// <summary>Guarda el borrador nuevo y su turno 1 en una sola transacción (FR-008-04).</summary>
    Task CrearAsync(Cotizacion cotizacion, Turno primero, CancellationToken cancellationToken);

    /// <summary>Guarda el turno y la cotización con control optimista sobre <c>turnos</c> (NFR-008-07); falso si hubo conflicto.</summary>
    Task<bool> GuardarTurnoAsync(
        Cotizacion cotizacion,
        Turno turno,
        int turnosLeidos,
        bool partidasCambiadas,
        CancellationToken cancellationToken);
}

public sealed record ImagenTurno(FormatoImagen Formato, byte[] Datos);

/// <summary>Lo que el copiloto recibe en un turno (FR-008-05). <see cref="Validar"/> revisa los cambios contra el estado real (FR-008-08).</summary>
public sealed record ContextoTurno(
    CatalogoPrecios Catalogo,
    IReadOnlyList<Turno> Historial,
    IReadOnlyList<Partida> Partidas,
    string Texto,
    IReadOnlyList<ImagenTurno> Imagenes,
    Func<CambiosCotizacion, string?> Validar);

public sealed record SalidaTurno(string Respuesta, CambiosCotizacion Cambios, int? TokensEntrada, int? TokensSalida);

public interface ICopilotoConversacion
{
    Task<Result<SalidaTurno>> ContinuarAsync(ContextoTurno contexto, CancellationToken cancellationToken);
}
