using CorteLimpio.Application.Abstractions.Puertos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CorteLimpio.Api.Seguridad;

public sealed class RequiereUsuarioFilter(IUsuarioActual usuarioActual) : IAuthorizationFilter
{
    public void OnAuthorization(AuthorizationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any())
        {
            return;
        }

        _ = usuarioActual.Id;
    }
}
