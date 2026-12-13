namespace CorteLimpio.Domain.Catalogo;

public readonly record struct Dinero
{
    public const string MonedaMxn = "MXN";

    private Dinero(decimal monto)
    {
        Monto = Math.Round(monto, 2, MidpointRounding.AwayFromZero);
    }

    public decimal Monto { get; }

    public static Dinero Cero => new(0m);

    public static Dinero Mxn(decimal monto)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(monto);
        return new Dinero(monto);
    }

    public Dinero Sumar(Dinero otro) => new(Monto + otro.Monto);

    public Dinero Multiplicar(decimal factor)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(factor);
        return new Dinero(Monto * factor);
    }

    public static Dinero operator +(Dinero izquierda, Dinero derecha) => izquierda.Sumar(derecha);

    public static Dinero operator *(Dinero dinero, decimal factor) => dinero.Multiplicar(factor);

    public static Dinero Add(Dinero izquierda, Dinero derecha) => izquierda.Sumar(derecha);

    public static Dinero Multiply(Dinero dinero, decimal factor) => dinero.Multiplicar(factor);
}
