using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CorteLimpio.Application.Abstractions.Mensajeria;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Cotizaciones.Comun;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Catalogo.Personal;
using CorteLimpio.Domain.Comun;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CorteLimpio.Application.Catalogo.Personal;

public sealed record AplicarAjusteMasivoCommand(
    string? Categoria,
    decimal? Porcentaje,
    string? ClaveIdempotencia,
    string? SolicitudId) : ICommand<AjusteMasivoDto>;

/// <summary>
/// Ajuste de precios por porcentaje (FR-006-11) con idempotencia y reversión ante escritura
/// parcial (NFR-006-09). Los precios se calculan siempre aquí, nunca en la IA.
/// </summary>
public sealed class AplicarAjusteMasivoHandler(
    ICatalogoEfectivo catalogo,
    ICatalogoPersonalRepository repositorio,
    IAlmacenIdempotencia idempotencia,
    IUsuarioActual usuarioActual,
    IReloj reloj,
    ILogger<AplicarAjusteMasivoHandler>? logger = null) : ICommandHandler<AplicarAjusteMasivoCommand, AjusteMasivoDto>
{
    public const string PrefijoIdempotencia = "ajuste-masivo:";
    private const string PrefijoResultado = "ajuste:";

    public async Task<Result<AjusteMasivoDto>> Handle(AplicarAjusteMasivoCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (!Guid.TryParse(command.ClaveIdempotencia, out var guid))
        {
            return ErroresAplicacion.ClaveIdempotenciaInvalida with { Codigo = "PARAMETROS_INVALIDOS" };
        }

        if (!CategoriasCatalogo.TryParse(command.Categoria, out var categoria)
            || command.Porcentaje is not { } porcentaje
            || !AjusteMasivo.EsPorcentajeValido(porcentaje))
        {
            return ErroresCatalogo.ParametrosInvalidos(
                "Envía una categoría válida y un porcentaje de -50 a 100, con hasta 2 decimales y distinto de 0.");
        }

        var usuario = usuarioActual.Id;
        var clave = PrefijoIdempotencia + guid.ToString();
        var huella = Huella(categoria, porcentaje);

        var previo = await idempotencia.ReservarAsync(usuario, clave, huella, cancellationToken).ConfigureAwait(false);
        if (previo is not null)
        {
            return Repetir(previo, huella, categoria, porcentaje);
        }

        var completado = false;
        try
        {
            var resultado = await Aplicar(usuario, categoria, porcentaje, command.SolicitudId, cancellationToken).ConfigureAwait(false);
            if (resultado.EsExitoso)
            {
                await idempotencia.CompletarAsync(
                    usuario,
                    clave,
                    PrefijoResultado + resultado.Valor.Actualizados.ToString(CultureInfo.InvariantCulture),
                    cancellationToken).ConfigureAwait(false);
                completado = true;
            }

            return resultado;
        }
        finally
        {
            if (!completado)
            {
                await idempotencia.LiberarAsync(usuario, clave, CancellationToken.None).ConfigureAwait(false);
            }
        }
    }

    private async Task<Result<AjusteMasivoDto>> Aplicar(
        string usuario,
        CategoriaMaterial categoria,
        decimal porcentaje,
        string? solicitudId,
        CancellationToken cancellationToken)
    {
        var combinado = await catalogo.ObtenerAsync(cancellationToken).ConfigureAwait(false);
        var ahora = reloj.Ahora;
        var operaciones = new List<OperacionLote>();
        var reversiones = new Dictionary<OperacionLote, OperacionLote>(ReferenceEqualityComparer.Instance);

        foreach (var material in combinado.Vista.Where(m => m.Categoria == categoria && m.Activo))
        {
            var nuevoPrecio = AjusteMasivo.Aplicar(material.PrecioUnitario, porcentaje);
            if (!AjusteMasivo.EsPrecioValido(nuevoPrecio.Monto))
            {
                return ErroresCatalogo.ParametrosInvalidos("El ajuste deja precios por encima de 999999.99. No se cambió nada.");
            }

            var (operacion, reversion) = Operaciones(material, nuevoPrecio, ahora);
            operaciones.Add(operacion);
            reversiones[operacion] = reversion;
        }

        if (operaciones.Count > 0)
        {
            var pendientes = await repositorio.EscribirLoteAsync(usuario, operaciones, cancellationToken).ConfigureAwait(false);
            if (pendientes.Count > 0)
            {
                await Revertir(usuario, categoria, operaciones, pendientes, reversiones, solicitudId).ConfigureAwait(false);
                return ErroresCatalogo.CatalogoNoDisponible;
            }
        }

        AuditoriaCatalogo.Registrar(
            logger ?? NullLogger<AplicarAjusteMasivoHandler>.Instance,
            AuditoriaCatalogo.AccionAjusteMasivo,
            usuario,
            categoria,
            null,
            operaciones.Count,
            solicitudId);

        return new AjusteMasivoDto(CategoriasCatalogo.Clave(categoria), porcentaje, operaciones.Count);
    }

    private static (OperacionLote Operacion, OperacionLote Reversion) Operaciones(
        MaterialPersonal material,
        Dinero nuevoPrecio,
        DateTimeOffset ahora)
    {
        switch (material.Origen)
        {
            case OrigenMaterial.Propio:
                var anterior = RegistroPersonal.Propio(
                    material.Categoria,
                    material.Clave,
                    material.Nombre,
                    material.PrecioUnitario,
                    material.Activo,
                    material.Linea,
                    material.Acabado,
                    material.ActualizadoEn ?? ahora);
                return (OperacionLote.Escribir(anterior.Con(nuevoPrecio, true, null, ahora)), OperacionLote.Escribir(anterior));

            case OrigenMaterial.Ajustado:
                var ajuste = RegistroPersonal.Ajuste(material.Categoria, material.Clave, nuevoPrecio, true, ahora);
                var previo = RegistroPersonal.Ajuste(
                    material.Categoria,
                    material.Clave,
                    material.PrecioUnitario == material.PrecioBase ? null : material.PrecioUnitario,
                    true,
                    material.ActualizadoEn ?? ahora);
                return (OperacionLote.Escribir(ajuste), OperacionLote.Escribir(previo));

            default:
                return (
                    OperacionLote.Escribir(RegistroPersonal.Ajuste(material.Categoria, material.Clave, nuevoPrecio, true, ahora)),
                    OperacionLote.Quitar(material.Categoria, material.Clave));
        }
    }

    private async Task Revertir(
        string usuario,
        CategoriaMaterial categoria,
        List<OperacionLote> operaciones,
        IReadOnlyList<OperacionLote> pendientes,
        Dictionary<OperacionLote, OperacionLote> reversiones,
        string? solicitudId)
    {
        var noEscritas = new HashSet<OperacionLote>(pendientes, ReferenceEqualityComparer.Instance);
        var revertir = operaciones.Where(o => !noEscritas.Contains(o)).Select(o => reversiones[o]).ToList();
        var sinRevertir = revertir.Count == 0
            ? []
            : await repositorio.EscribirLoteAsync(usuario, revertir, CancellationToken.None).ConfigureAwait(false);

        if (sinRevertir.Count > 0)
        {
            AuditoriaCatalogo.Registrar(
                logger ?? NullLogger<AplicarAjusteMasivoHandler>.Instance,
                AuditoriaCatalogo.AccionReversion,
                usuario,
                categoria,
                null,
                sinRevertir.Count,
                solicitudId);
        }
    }

    private static Result<AjusteMasivoDto> Repetir(
        RegistroIdempotencia previo,
        string huella,
        CategoriaMaterial categoria,
        decimal porcentaje)
    {
        if (!string.Equals(previo.Huella, huella, StringComparison.Ordinal)
            || previo.CotizacionId is not { } guardado
            || !guardado.StartsWith(PrefijoResultado, StringComparison.Ordinal)
            || !int.TryParse(guardado.AsSpan(PrefijoResultado.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var actualizados))
        {
            return ErroresAplicacion.IdempotenciaEnConflicto;
        }

        return new AjusteMasivoDto(CategoriasCatalogo.Clave(categoria), porcentaje, actualizados);
    }

    public static string Huella(CategoriaMaterial categoria, decimal porcentaje)
    {
        var texto = $"{CategoriasCatalogo.Clave(categoria)}\n{porcentaje.ToString("0.00", CultureInfo.InvariantCulture)}";
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(texto)));
    }
}
