namespace CorteLimpio.Application.Abstractions.Puertos;

public interface IReloj
{
    DateTimeOffset Ahora { get; }
}
