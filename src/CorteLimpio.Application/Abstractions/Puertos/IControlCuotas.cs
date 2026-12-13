namespace CorteLimpio.Application.Abstractions.Puertos;

public interface IControlCuotas
{
    Task<ResultadoCuota> ConsumirAsync(string propietarioId, CancellationToken cancellationToken);
}

public sealed record ResultadoCuota(bool Permitido, TimeSpan ReintentarEn);
