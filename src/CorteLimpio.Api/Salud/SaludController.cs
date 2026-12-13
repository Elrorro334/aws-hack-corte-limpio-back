using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CorteLimpio.Api.Salud;

[ApiController]
[AllowAnonymous]
[Route("v1/salud")]
public sealed class SaludController : ControllerBase
{
    private static readonly string Version =
        typeof(SaludController).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            .Split('+')[0]
        ?? "desconocida";

    [HttpGet]
    public ActionResult<SaludDto> Obtener() => new SaludDto("ok", Version);
}

public sealed record SaludDto(string Estado, string Version);
