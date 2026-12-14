using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Catalogo.Personal;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Cotizaciones;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CorteLimpio.Application.Cotizaciones.ActualizarPartidas;

public sealed class ActualizarPartidasHandler(
    ICatalogoEfectivo catalogoEfectivo,
    ICotizacionRepository cotizacionRepository,
    IGeneradorId generadorId,
    IReloj reloj,
    IUsuarioActual usuarioActual,
    IParametrosCotizacion parametros,
    ILogger<ActualizarPartidasHandler>? logger = null) : ICommandHandler<ActualizarPartidasCommand, CotizacionDto>
{
    public const int MaximoPartidas = 50;
    public const int LongitudMaximaNotas = 500;
    public const int LongitudMaximaTexto = 80;

    public async Task<Result<CotizacionDto>> Handle(ActualizarPartidasCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (!IdentificadorCotizacion.EsValido(command.Id))
        {
            return ErroresCotizacion.NoEncontrada;
        }

        var especificaciones = Validar(command.Partidas);
        if (especificaciones.EsFallido)
        {
            return especificaciones.Error!;
        }

        var cotizacion = await cotizacionRepository
            .ObtenerAsync(usuarioActual.Id, command.Id, cancellationToken)
            .ConfigureAwait(false);

        if (cotizacion is null || !cotizacion.PerteneceA(usuarioActual.Id))
        {
            return ErroresCotizacion.NoEncontrada;
        }

        var catalogo = (await catalogoEfectivo.ObtenerAsync(cancellationToken).ConfigureAwait(false)).Efectivo;
        var partidas = especificaciones.Valor
            .Select(par => CalculadoraCotizacion.CalcularPartida(par.Id ?? generadorId.Nuevo(), par.Especificacion, catalogo))
            .ToList();

        var reemplazo = cotizacion.ReemplazarPartidas(
            partidas,
            CalculadoraCotizacion.CalcularTotales(partidas, parametros.IvaTasa),
            reloj.Ahora);

        if (reemplazo.EsFallido)
        {
            return reemplazo.Error!;
        }

        await cotizacionRepository.ActualizarAsync(cotizacion, cancellationToken).ConfigureAwait(false);
        AuditoriaCotizacion.Registrar(
            logger ?? NullLogger<ActualizarPartidasHandler>.Instance,
            AuditoriaCotizacion.AccionEditar,
            cotizacion.Id,
            usuarioActual.Id,
            cotizacion.Partidas.Count,
            command.SolicitudId);

        return cotizacion.ADto();
    }

    private static Result<List<(string? Id, EspecificacionPartida Especificacion)>> Validar(
        IReadOnlyList<PartidaEntradaDto>? partidas)
    {
        if (partidas is null || partidas.Count is 0 or > MaximoPartidas)
        {
            return ErroresAplicacion.PartidasInvalidas($"Envía entre 1 y {MaximoPartidas} partidas.");
        }

        var resultado = new List<(string?, EspecificacionPartida)>(partidas.Count);
        var ids = new HashSet<string>(StringComparer.Ordinal);

        for (var indice = 0; indice < partidas.Count; indice++)
        {
            var entrada = partidas[indice];
            var posicion = indice + 1;

            if (entrada is null)
            {
                return ErroresAplicacion.PartidasInvalidas($"La partida {posicion} está vacía.");
            }

            if (!TiposPieza.TryParse(entrada.TipoPieza, out var tipo))
            {
                return ErroresAplicacion.PartidasInvalidas($"La partida {posicion} tiene un tipo de pieza no válido.");
            }

            if (entrada.Cantidad < 1)
            {
                return ErroresAplicacion.PartidasInvalidas($"La partida {posicion} debe tener cantidad de al menos 1.");
            }

            var ancho = MedidaOpcional(entrada.AnchoMm);
            var alto = MedidaOpcional(entrada.AltoMm);
            if (ancho.EsFallido || alto.EsFallido)
            {
                return ErroresAplicacion.PartidasInvalidas(
                    $"La partida {posicion} tiene medidas fuera de rango (1 a {Medida.MaximoMm} mm).");
            }

            if (entrada.Notas is { Length: > LongitudMaximaNotas })
            {
                return ErroresAplicacion.PartidasInvalidas(
                    $"Las notas de la partida {posicion} superan {LongitudMaximaNotas} caracteres.");
            }

            if (TextoExcedido(entrada.LineaAluminio) || TextoExcedido(entrada.Acabado) || TextoExcedido(entrada.Vidrio)
                || TextoExcedido(entrada.Id))
            {
                return ErroresAplicacion.PartidasInvalidas(
                    $"La partida {posicion} tiene textos de más de {LongitudMaximaTexto} caracteres.");
            }

            var id = string.IsNullOrWhiteSpace(entrada.Id) ? null : entrada.Id.Trim();
            if (id is not null && !ids.Add(id))
            {
                return ErroresAplicacion.PartidasInvalidas($"La partida {posicion} repite un identificador.");
            }

            resultado.Add((id, new EspecificacionPartida(
                tipo,
                ancho.Valor,
                alto.Valor,
                entrada.Cantidad,
                Normalizar(entrada.LineaAluminio),
                Normalizar(entrada.Acabado),
                Normalizar(entrada.Vidrio),
                string.IsNullOrWhiteSpace(entrada.Notas) ? null : entrada.Notas.Trim(),
                [])));
        }

        return resultado;
    }

    private static Result<Medida?> MedidaOpcional(int? milimetros)
    {
        if (milimetros is null)
        {
            return Result.Exito<Medida?>(null);
        }

        var medida = Medida.EnMilimetros(milimetros.Value);
        return medida.EsExitoso ? Result.Exito<Medida?>(medida.Valor) : Result.Fallo<Medida?>(medida.Error!);
    }

    private static bool TextoExcedido(string? texto) => texto is { Length: > LongitudMaximaTexto };

    private static string? Normalizar(string? texto) =>
        string.IsNullOrWhiteSpace(texto) ? null : Material.ClaveNormalizada(texto);
}
