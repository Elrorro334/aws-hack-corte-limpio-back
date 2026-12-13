using CorteLimpio.Domain.Comun;

namespace CorteLimpio.Domain.Cotizaciones;

public readonly record struct Medida
{
    public const int MaximoMm = 20_000;

    private Medida(int milimetros)
    {
        Milimetros = milimetros;
    }

    public int Milimetros { get; }

    public decimal Metros => Milimetros / 1000m;

    public static Result<Medida> Desde(decimal valor, UnidadMedida unidad)
    {
        var factor = unidad switch
        {
            UnidadMedida.Milimetros => 1m,
            UnidadMedida.Centimetros => 10m,
            UnidadMedida.Metros => 1000m,
            UnidadMedida.Pulgadas => 25.4m,
            _ => 0m
        };

        if (factor == 0m)
        {
            return ErroresCotizacion.MedidaInvalida;
        }

        return EnMilimetros(Math.Round(valor * factor, 0, MidpointRounding.AwayFromZero));
    }

    public static Result<Medida> EnMilimetros(decimal milimetros)
    {
        if (milimetros < 1m || milimetros > MaximoMm || milimetros != decimal.Truncate(milimetros))
        {
            return ErroresCotizacion.MedidaInvalida;
        }

        return new Medida((int)milimetros);
    }
}
