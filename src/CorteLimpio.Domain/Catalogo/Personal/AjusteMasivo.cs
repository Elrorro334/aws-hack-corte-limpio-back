namespace CorteLimpio.Domain.Catalogo.Personal;

/// <summary>Ajuste de precios por porcentaje, calculado con <c>decimal</c> (FR-006-11).</summary>
public static class AjusteMasivo
{
    public const decimal PorcentajeMinimo = -50m;
    public const decimal PorcentajeMaximo = 100m;
    public const decimal PrecioMinimo = 0.01m;
    public const decimal PrecioMaximo = 999_999.99m;

    public static bool EsPorcentajeValido(decimal porcentaje) =>
        porcentaje is >= PorcentajeMinimo and <= PorcentajeMaximo
        && porcentaje != 0m
        && decimal.Round(porcentaje, 2) == porcentaje;

    public static bool EsPrecioValido(decimal precio) =>
        precio is >= PrecioMinimo and <= PrecioMaximo && decimal.Round(precio, 2) == precio;

    public static Dinero Aplicar(Dinero precio, decimal porcentaje)
    {
        if (!EsPorcentajeValido(porcentaje))
        {
            throw new ArgumentOutOfRangeException(nameof(porcentaje), porcentaje, "Porcentaje fuera de rango.");
        }

        var nuevo = Math.Round(precio.Monto * (1m + (porcentaje / 100m)), 2, MidpointRounding.AwayFromZero);
        return Dinero.Mxn(Math.Max(PrecioMinimo, nuevo));
    }
}
