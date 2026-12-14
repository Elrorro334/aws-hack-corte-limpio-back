namespace CorteLimpio.Infrastructure.Tests;

/// <summary>Reloj que solo avanza cuando la prueba lo pide.</summary>
internal sealed class RelojManual(DateTimeOffset inicio) : TimeProvider
{
    private long _ticks;

    public DateTimeOffset Ahora { get; private set; } = inicio;

    public override DateTimeOffset GetUtcNow() => Ahora;

    public override long GetTimestamp() => _ticks;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public void Avanzar(TimeSpan lapso)
    {
        Ahora += lapso;
        _ticks += lapso.Ticks;
    }
}
