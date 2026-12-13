using CorteLimpio.Application.Abstractions.Puertos;
using Microsoft.Extensions.Options;

namespace CorteLimpio.Infrastructure.Configuracion;

internal sealed class ParametrosCotizacion(IOptions<OpcionesCorteLimpio> opciones) : IParametrosCotizacion
{
    public decimal IvaTasa => opciones.Value.IvaTasa
        ?? throw new InvalidOperationException($"{OpcionesCorteLimpio.ClaveIva} no está configurada.");
}
