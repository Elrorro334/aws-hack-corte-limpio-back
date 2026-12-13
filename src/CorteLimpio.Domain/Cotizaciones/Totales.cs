using CorteLimpio.Domain.Catalogo;

namespace CorteLimpio.Domain.Cotizaciones;

public sealed record Totales(Dinero Subtotal, decimal IvaTasa, Dinero Iva, Dinero Total)
{
    public static Totales Calcular(Dinero subtotal, decimal ivaTasa)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ivaTasa);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(ivaTasa, 1m);

        var iva = subtotal * ivaTasa;
        return new Totales(subtotal, ivaTasa, iva, subtotal + iva);
    }
}
