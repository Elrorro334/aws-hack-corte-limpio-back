using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Catalogo.ObtenerCatalogo;
using CorteLimpio.Application.Catalogo.Personal;
using CorteLimpio.Application.Compartir;
using CorteLimpio.Application.Conversacion;
using CorteLimpio.Application.Cotizaciones.ActualizarPartidas;
using CorteLimpio.Application.Cotizaciones.BuscarCotizaciones;
using CorteLimpio.Application.Cotizaciones.CambiarArchivo;
using CorteLimpio.Application.Cotizaciones.CambiarCliente;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Application.Cotizaciones.GenerarBorrador;
using CorteLimpio.Application.Cotizaciones.ListarCotizaciones;
using CorteLimpio.Application.Cotizaciones.ObtenerCotizacion;
using CorteLimpio.Application.Cotizaciones.ObtenerResumen;
using CorteLimpio.Domain.Compartir;
using CorteLimpio.Domain.Cotizaciones;
using Microsoft.Extensions.DependencyInjection;

namespace CorteLimpio.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ICatalogoEfectivo, CatalogoEfectivo>();
        services.AddScoped<IQueryHandler<ObtenerCatalogoQuery, CatalogoDto>, ObtenerCatalogoHandler>();
        services.AddScoped<IQueryHandler<ObtenerCatalogoPersonalQuery, CatalogoPersonalDto>, ObtenerCatalogoPersonalHandler>();
        services.AddScoped<ICommandHandler<CrearMaterialCommand, MaterialPersonalDto>, CrearMaterialHandler>();
        services.AddScoped<ICommandHandler<ActualizarMaterialCommand, MaterialPersonalDto>, ActualizarMaterialHandler>();
        services.AddScoped<ICommandHandler<BorrarMaterialCommand, Borrado>, BorrarMaterialHandler>();
        services.AddScoped<ICommandHandler<AplicarAjusteMasivoCommand, AjusteMasivoDto>, AplicarAjusteMasivoHandler>();
        services.AddScoped<IQueryHandler<ObtenerCotizacionQuery, CotizacionDto>, ObtenerCotizacionHandler>();
        services.AddScoped<IQueryHandler<ListarCotizacionesQuery, ListaCotizacionesDto>, ListarCotizacionesHandler>();
        services.AddSingleton(LimitesRecorrido.PorDefecto);
        services.AddScoped<IQueryHandler<BuscarCotizacionesQuery, ResultadoBusquedaDto>, BuscarCotizacionesHandler>();
        services.AddScoped<IQueryHandler<ObtenerResumenQuery, ResumenCotizaciones>, ObtenerResumenHandler>();
        services.AddScoped<GenerarBorradorHandler>();
        services.AddScoped<ImagenesTurno>();
        services.AddScoped<ICommandHandler<SolicitarCargasCommand, IReadOnlyList<CargaDto>>, SolicitarCargasHandler>();
        services.AddScoped<RecalculoTurno>();
        services.AddScoped<EnviarMensajeHandler>();
        services.AddScoped<ICommandHandler<EnviarMensajeCommand, ResultadoMensajeDto>, EnviarMensajeProtegido>();
        services.AddScoped<IQueryHandler<ListarMensajesQuery, ConversacionDto>, ListarMensajesHandler>();
        services.AddScoped<ICommandHandler<GenerarBorradorCommand, CotizacionDto>, GenerarBorradorProtegido>();
        services.AddScoped<ICommandHandler<ActualizarPartidasCommand, CotizacionDto>, ActualizarPartidasHandler>();
        services.AddScoped<ICommandHandler<CambiarArchivoCommand, CotizacionDto>, CambiarArchivoHandler>();
        services.AddScoped<ICommandHandler<CambiarClienteCommand, CotizacionDto>, CambiarClienteHandler>();
        services.AddScoped<IQueryHandler<ObtenerPerfilQuery, PerfilTallerDto>, ObtenerPerfilHandler>();
        services.AddScoped<ICommandHandler<GuardarPerfilCommand, PerfilTallerDto>, GuardarPerfilHandler>();
        services.AddScoped<ICommandHandler<CompartirCommand, CompartidoDto>, CompartirHandler>();
        services.AddScoped<IQueryHandler<ObtenerCompartidoQuery, CompartidoDto>, ObtenerCompartidoHandler>();
        services.AddScoped<ICommandHandler<RevocarCompartidoCommand, Revocado>, RevocarCompartidoHandler>();
        services.AddScoped<IQueryHandler<LeerPublicaQuery, InstantaneaPublica>, LeerPublicaHandler>();
        return services;
    }
}
