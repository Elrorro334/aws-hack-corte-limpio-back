using CorteLimpio.Api.Errores;
using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Catalogo.ObtenerCatalogo;
using Microsoft.AspNetCore.Mvc;

namespace CorteLimpio.Api.Catalogo;

[ApiController]
[Route("v1/catalogo")]
public sealed class CatalogoController(IQueryHandler<ObtenerCatalogoQuery, CatalogoDto> handler) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Obtener(CancellationToken cancellationToken)
    {
        var resultado = await handler.Handle(new ObtenerCatalogoQuery(), cancellationToken).ConfigureAwait(false);
        return resultado.EsExitoso ? Ok(resultado.Valor) : HttpContext.Problema(resultado.Error!);
    }
}
