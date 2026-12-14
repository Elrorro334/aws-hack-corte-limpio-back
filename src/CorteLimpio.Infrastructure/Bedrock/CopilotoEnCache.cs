using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Cotizaciones;
using CorteLimpio.Infrastructure.Configuracion;
using CorteLimpio.Infrastructure.Persistencia;
using Microsoft.Extensions.Options;

namespace CorteLimpio.Infrastructure.Bedrock;

/// <summary>
/// Reutiliza la interpretación del modelo cuando el mismo usuario repite una descripción con la
/// misma versión de prompt, el mismo modelo y las mismas claves de catálogo (NFR-001-15). Solo se
/// guarda la interpretación; los importes se recalculan siempre con el catálogo vigente.
/// </summary>
internal sealed partial class CopilotoEnCache(
    ICopilotoCotizacion origen,
    ICache cache,
    IUsuarioActual usuario,
    IOptions<OpcionesCorteLimpio> opciones) : ICopilotoCotizacion
{
    public static readonly PoliticaCache Politica = new(TimeSpan.FromMinutes(10), TimeSpan.FromHours(24));

    public async Task<Result<IReadOnlyList<EspecificacionPartida>>> InterpretarAsync(
        string descripcion,
        CatalogoPrecios catalogo,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(descripcion);
        ArgumentNullException.ThrowIfNull(catalogo);

        Result<IReadOnlyList<EspecificacionPartida>>? fallo = null;

        var copia = await cache.ObtenerOCrearAsync(
            Clave(usuario.Id, opciones.Value.BedrockModelId, descripcion, catalogo),
            async ct =>
            {
                var resultado = await origen.InterpretarAsync(descripcion, catalogo, ct).ConfigureAwait(false);
                if (resultado.EsFallido)
                {
                    fallo = resultado;
                    return null;
                }

                return CopiaInterpretacion.Desde(resultado.Valor);
            },
            Politica,
            cancellationToken).ConfigureAwait(false);

        if (copia is not null)
        {
            return Result.Exito(copia.AEspecificaciones());
        }

        return fallo ?? await origen.InterpretarAsync(descripcion, catalogo, cancellationToken).ConfigureAwait(false);
    }

    public static string Clave(string propietarioId, string? modeloId, string descripcion, CatalogoPrecios catalogo)
    {
        var claves = string.Join(',', catalogo.Materiales
            .Select(m => $"{m.Categoria}:{m.Clave}")
            .Order(StringComparer.Ordinal));

        var material = string.Join('\n', PromptCopiloto.Version, modeloId ?? string.Empty, claves, Normalizar(descripcion));
        var huella = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(material)));

        return $"copiloto:{ClavesTabla.HashUsuario(propietarioId)}:{huella}";
    }

    public static string Normalizar(string descripcion) => Espacios().Replace(descripcion.Trim(), " ");

    [GeneratedRegex(@"\s+")]
    private static partial Regex Espacios();
}

internal sealed record CopiaInterpretacion(IReadOnlyList<CopiaPartida> Partidas)
{
    public static CopiaInterpretacion Desde(IReadOnlyList<EspecificacionPartida> partidas) =>
        new([.. partidas.Select(p => new CopiaPartida(
            p.TipoPieza,
            p.Ancho?.Milimetros,
            p.Alto?.Milimetros,
            p.Cantidad,
            p.LineaAluminio,
            p.Acabado,
            p.Vidrio,
            p.Notas,
            p.Preguntas))]);

    public IReadOnlyList<EspecificacionPartida> AEspecificaciones() =>
        [.. Partidas.Select(p => new EspecificacionPartida(
            p.TipoPieza,
            Medida(p.AnchoMm),
            Medida(p.AltoMm),
            p.Cantidad,
            p.LineaAluminio,
            p.Acabado,
            p.Vidrio,
            p.Notas,
            p.Preguntas))];

    private static Medida? Medida(int? milimetros) =>
        milimetros is { } mm ? Domain.Cotizaciones.Medida.EnMilimetros(mm).Valor : null;
}

internal sealed record CopiaPartida(
    TipoPieza TipoPieza,
    int? AnchoMm,
    int? AltoMm,
    int Cantidad,
    string? LineaAluminio,
    string? Acabado,
    string? Vidrio,
    string? Notas,
    IReadOnlyList<string> Preguntas);
