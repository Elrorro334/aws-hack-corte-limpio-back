using System.Security.Claims;
using CorteLimpio.Application.Abstractions.Puertos;

namespace CorteLimpio.Api.Seguridad;

public sealed class UsuarioActualHttp(IHttpContextAccessor accesor, IConfiguration configuracion, IHostEnvironment entorno)
    : IUsuarioActual
{
    public const string ClaveUsuarioDesarrollo = "USUARIO_DESARROLLO";

    public string Id
    {
        get
        {
            var usuario = accesor.HttpContext?.User;
            var sub = usuario?.Identity?.IsAuthenticated == true
                ? usuario.FindFirstValue("sub") ?? usuario.FindFirstValue(ClaimTypes.NameIdentifier)
                : null;

            if (!string.IsNullOrWhiteSpace(sub))
            {
                return sub;
            }

            var desarrollo = configuracion[ClaveUsuarioDesarrollo];
            if (entorno.IsDevelopment() && !string.IsNullOrWhiteSpace(desarrollo))
            {
                return desarrollo;
            }

            throw new UsuarioNoAutenticadoException();
        }
    }
}
