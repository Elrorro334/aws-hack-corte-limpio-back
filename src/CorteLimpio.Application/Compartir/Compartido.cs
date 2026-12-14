using System.Text.Json;
using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Catalogo.Personal;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Compartir;
using CorteLimpio.Domain.Cotizaciones;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CorteLimpio.Application.Compartir;

public sealed record CompartidoDto(
    string Token,
    string Ruta,
    DateTimeOffset CreadoEn,
    DateTimeOffset InstantaneaEn,
    DateTimeOffset ExpiraEn,
    long Vistas,
    DateTimeOffset? UltimaVistaEn,
    bool Desactualizado,
    string PlantillaMensaje,
    string Folio,
    decimal Total,
    string Moneda);

public sealed record Revocado;

public sealed record CompartirCommand(string? Id, int? VigenciaDias, bool NuevoEnlace, string? SolicitudId) : ICommand<CompartidoDto>;

public sealed record ObtenerCompartidoQuery(string? Id) : IQuery<CompartidoDto>;

public sealed record RevocarCompartidoCommand(string? Id, string? SolicitudId) : ICommand<Revocado>;

/// <summary>Crea el enlace, actualiza su instantánea conservando el token o emite uno nuevo (FR-007-06 a 09, 13).</summary>
public sealed class CompartirHandler(
    ICotizacionRepository cotizaciones,
    IPerfilTallerRepository perfiles,
    ICompartidoRepository compartidos,
    ICatalogoEfectivo catalogo,
    IGeneradorToken generador,
    IUsuarioActual usuarioActual,
    IReloj reloj,
    ILogger<CompartirHandler>? logger = null) : ICommandHandler<CompartirCommand, CompartidoDto>
{
    public const int TamanoMaximoBytes = 64 * 1024;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<CompartidoDto>> Handle(CompartirCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.VigenciaDias is { } dias && !PerfilTaller.EsVigenciaValida(dias))
        {
            return ErroresCompartir.Perfil($"La vigencia debe ser de {PerfilTaller.VigenciaMinima} a {PerfilTaller.VigenciaMaxima} días.");
        }

        var usuario = usuarioActual.Id;
        var cotizacion = await LecturaDueno.CotizacionAsync(cotizaciones, usuario, command.Id, cancellationToken).ConfigureAwait(false);
        if (cotizacion is null)
        {
            return ErroresCotizacion.NoEncontrada;
        }

        if (cotizacion.EstaArchivada)
        {
            return ErroresCompartir.CotizacionArchivada;
        }

        var perfil = await perfiles.ObtenerAsync(usuario, cancellationToken).ConfigureAwait(false);
        var pendientes = ValidadorCompartir.Pendientes(cotizacion, perfil);
        if (pendientes.Count > 0)
        {
            return ErroresCompartir.CotizacionIncompleta(pendientes);
        }

        if (cotizacion.Partidas.Count > ConstructorInstantanea.MaximoPartidas)
        {
            return ErroresCompartir.CotizacionDemasiadoGrande;
        }

        var ahora = reloj.Ahora.ToUniversalTime();
        var vigenteHasta = Vigencia.VigenteHasta(ahora, command.VigenciaDias ?? perfil!.VigenciaDias, ZonaHoraria.CiudadMexico);
        var expiraEn = Vigencia.ExpiraEn(vigenteHasta, ZonaHoraria.CiudadMexico).ToUniversalTime();
        var vista = (await catalogo.ObtenerAsync(cancellationToken).ConfigureAwait(false)).Vista;
        var instantanea = ConstructorInstantanea.Construir(cotizacion, perfil!, vista, ahora, vigenteHasta);
        if (JsonSerializer.SerializeToUtf8Bytes(instantanea, Json).Length >= TamanoMaximoBytes)
        {
            return ErroresCompartir.CotizacionDemasiadoGrande;
        }

        var actual = cotizacion.Compartido;
        EnlaceCompartido enlace;
        string accion;
        bool escrito;
        long vistas = 0;
        DateTimeOffset? ultimaVista = null;

        if (actual is null)
        {
            enlace = Nuevo(ahora, expiraEn);
            accion = AuditoriaCompartir.AccionCompartir;
            escrito = await compartidos.CrearAsync(usuario, cotizacion.Id, cotizacion.ActualizadaEn, enlace, instantanea, cancellationToken)
                .ConfigureAwait(false);
        }
        else if (!command.NuevoEnlace && actual.EstaVigente(ahora))
        {
            enlace = actual with { InstantaneaEn = ahora, ExpiraEn = expiraEn };
            accion = AuditoriaCompartir.AccionActualizar;
            escrito = await compartidos.ActualizarAsync(usuario, cotizacion.Id, cotizacion.ActualizadaEn, enlace, instantanea, cancellationToken)
                .ConfigureAwait(false);
            if (escrito && await compartidos.ObtenerAsync(enlace.TokenHash, cancellationToken).ConfigureAwait(false) is { } publico)
            {
                vistas = publico.Vistas;
                ultimaVista = publico.UltimaVistaEn;
            }
        }
        else
        {
            enlace = Nuevo(ahora, expiraEn);
            accion = AuditoriaCompartir.AccionNuevoEnlace;
            escrito = await compartidos.ReemplazarAsync(
                    usuario, cotizacion.Id, cotizacion.ActualizadaEn, actual.TokenHash, enlace, instantanea, cancellationToken)
                .ConfigureAwait(false);
        }

        if (!escrito)
        {
            return ErroresCompartir.CotizacionEnConflicto;
        }

        AuditoriaCompartir.Registrar(logger ?? NullLogger<CompartirHandler>.Instance, accion, usuario, enlace.TokenHash, command.SolicitudId);
        return Dto.De(enlace, vistas, ultimaVista, desactualizado: false, perfil!, cotizacion);
    }

    private EnlaceCompartido Nuevo(DateTimeOffset ahora, DateTimeOffset expiraEn)
    {
        var token = generador.Generar();
        if (!TokenCompartido.EsFormatoValido(token))
        {
            throw new InvalidOperationException("El generador devolvió un token con formato inválido.");
        }

        return new EnlaceCompartido(token, TokenCompartido.Hash(token), ahora, ahora, expiraEn);
    }
}

public sealed class ObtenerCompartidoHandler(
    ICotizacionRepository cotizaciones,
    IPerfilTallerRepository perfiles,
    ICompartidoRepository compartidos,
    IUsuarioActual usuarioActual,
    IReloj reloj) : IQueryHandler<ObtenerCompartidoQuery, CompartidoDto>
{
    public async Task<Result<CompartidoDto>> Handle(ObtenerCompartidoQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var usuario = usuarioActual.Id;
        var cotizacion = await LecturaDueno.CotizacionAsync(cotizaciones, usuario, query.Id, cancellationToken).ConfigureAwait(false);
        if (cotizacion is null)
        {
            return ErroresCotizacion.NoEncontrada;
        }

        if (cotizacion.Compartido is not { } enlace || !enlace.EstaVigente(reloj.Ahora))
        {
            return ErroresCompartir.EnlaceNoEncontrado;
        }

        var publico = await compartidos.ObtenerAsync(enlace.TokenHash, cancellationToken).ConfigureAwait(false);
        if (publico is null)
        {
            return ErroresCompartir.EnlaceNoEncontrado;
        }

        var perfil = await perfiles.ObtenerAsync(usuario, cancellationToken).ConfigureAwait(false);
        return Dto.De(
            enlace,
            publico.Vistas,
            publico.UltimaVistaEn,
            enlace.EstaDesactualizado(cotizacion.ActualizadaEn),
            perfil,
            cotizacion);
    }
}

/// <summary>Revoca de inmediato; sin enlace responde igual (FR-007-12).</summary>
public sealed class RevocarCompartidoHandler(
    ICotizacionRepository cotizaciones,
    ICompartidoRepository compartidos,
    IUsuarioActual usuarioActual,
    ILogger<RevocarCompartidoHandler>? logger = null) : ICommandHandler<RevocarCompartidoCommand, Revocado>
{
    public async Task<Result<Revocado>> Handle(RevocarCompartidoCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var usuario = usuarioActual.Id;
        var cotizacion = await LecturaDueno.CotizacionAsync(cotizaciones, usuario, command.Id, cancellationToken).ConfigureAwait(false);
        if (cotizacion is null)
        {
            return ErroresCotizacion.NoEncontrada;
        }

        if (cotizacion.Compartido is not { } enlace)
        {
            return new Revocado();
        }

        if (!await compartidos.RevocarAsync(usuario, cotizacion.Id, enlace.TokenHash, cancellationToken).ConfigureAwait(false))
        {
            return ErroresCompartir.CotizacionEnConflicto;
        }

        AuditoriaCompartir.Registrar(
            logger ?? NullLogger<RevocarCompartidoHandler>.Instance,
            AuditoriaCompartir.AccionRevocar,
            usuario,
            enlace.TokenHash,
            command.SolicitudId);
        return new Revocado();
    }
}

internal static class LecturaDueno
{
    public static async Task<Cotizacion?> CotizacionAsync(
        ICotizacionRepository cotizaciones,
        string usuario,
        string? id,
        CancellationToken cancellationToken)
    {
        if (!IdentificadorCotizacion.EsValido(id))
        {
            return null;
        }

        var cotizacion = await cotizaciones.ObtenerAsync(usuario, id!, cancellationToken).ConfigureAwait(false);
        return cotizacion is not null && cotizacion.PerteneceA(usuario) ? cotizacion : null;
    }
}

internal static class Dto
{
    public static CompartidoDto De(
        EnlaceCompartido enlace,
        long vistas,
        DateTimeOffset? ultimaVista,
        bool desactualizado,
        PerfilTaller? perfil,
        Cotizacion cotizacion) => new(
            enlace.Token,
            enlace.Ruta,
            enlace.CreadoEn,
            enlace.InstantaneaEn,
            enlace.ExpiraEn,
            vistas,
            ultimaVista,
            desactualizado,
            perfil?.PlantillaMensaje ?? PlantillaMensaje.PorDefecto,
            Folio.De(cotizacion.Id),
            cotizacion.Totales.Total.Monto,
            Domain.Catalogo.Dinero.MonedaMxn);
}
