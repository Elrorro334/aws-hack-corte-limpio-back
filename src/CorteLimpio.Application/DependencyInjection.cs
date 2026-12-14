using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Catalogo.ObtenerCatalogo;
using CorteLimpio.Application.Cotizaciones.ActualizarPartidas;
using CorteLimpio.Application.Cotizaciones.BuscarCotizaciones;
using CorteLimpio.Application.Cotizaciones.CambiarArchivo;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Application.Cotizaciones.GenerarBorrador;
using CorteLimpio.Application.Cotizaciones.ListarCotizaciones;
using CorteLimpio.Application.Cotizaciones.ObtenerCotizacion;
using CorteLimpio.Application.Cotizaciones.ObtenerResumen;
using CorteLimpio.Domain.Cotizaciones;
using Microsoft.Extensions.DependencyInjection;

namespace CorteLimpio.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IQueryHandler<ObtenerCatalogoQuery, CatalogoDto>, ObtenerCatalogoHandler>();
        services.AddScoped<IQueryHandler<ObtenerCotizacionQuery, CotizacionDto>, ObtenerCotizacionHandler>();
        services.AddScoped<IQueryHandler<ListarCotizacionesQuery, ListaCotizacionesDto>, ListarCotizacionesHandler>();
        services.AddSingleton(LimitesRecorrido.PorDefecto);
        services.AddScoped<IQueryHandler<BuscarCotizacionesQuery, ResultadoBusquedaDto>, BuscarCotizacionesHandler>();
        services.AddScoped<IQueryHandler<ObtenerResumenQuery, ResumenCotizaciones>, ObtenerResumenHandler>();
        services.AddScoped<GenerarBorradorHandler>();
        services.AddScoped<ICommandHandler<GenerarBorradorCommand, CotizacionDto>, GenerarBorradorProtegido>();
        services.AddScoped<ICommandHandler<ActualizarPartidasCommand, CotizacionDto>, ActualizarPartidasHandler>();
        services.AddScoped<ICommandHandler<CambiarArchivoCommand, CotizacionDto>, CambiarArchivoHandler>();
        return services;
    }
}
