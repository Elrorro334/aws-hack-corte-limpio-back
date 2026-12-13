using CorteLimpio.Application.Abstractions.Puertos;

namespace CorteLimpio.Infrastructure.Comun;

internal sealed class RelojSistema(TimeProvider timeProvider) : IReloj
{
    public DateTimeOffset Ahora => timeProvider.GetUtcNow();
}
