namespace CorteLimpio.Application.Abstractions.Puertos;

/// <summary>Cuota por hora y por usuario. Los borradores y mensajes comparten una; las cargas de imágenes tienen la suya (NFR-008-13).</summary>
public enum AmbitoCuota
{
    Copiloto,
    Cargas
}

public interface IControlCuotas
{
    Task<ResultadoCuota> ConsumirAsync(string propietarioId, CancellationToken cancellationToken) =>
        ConsumirAsync(propietarioId, 1, AmbitoCuota.Copiloto, cancellationToken);

    Task<ResultadoCuota> ConsumirAsync(string propietarioId, int unidades, AmbitoCuota ambito, CancellationToken cancellationToken);
}

public sealed record ResultadoCuota(bool Permitido, TimeSpan ReintentarEn);
