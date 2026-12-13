using CorteLimpio.Api.Errores;
using CorteLimpio.Application.Cotizaciones.Comun;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CorteLimpio.Api.Seguridad;

[AttributeUsage(AttributeTargets.Method)]
public sealed class ParametrosConsultaPermitidosAttribute(params string[] permitidos) : ActionFilterAttribute
{
    private readonly HashSet<string> _permitidos = new(permitidos, StringComparer.Ordinal);

    public override void OnActionExecuting(ActionExecutingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var consulta = context.HttpContext.Request.Query;
        foreach (var par in consulta)
        {
            if (!_permitidos.Contains(par.Key) || par.Value.Count != 1)
            {
                context.Result = context.HttpContext.Problema(
                    ErroresAplicacion.ParametrosInvalidos("Los parámetros de consulta no son válidos."));
                return;
            }
        }
    }
}
