using System.Security.Cryptography;
using System.Text;
using CorteLimpio.Domain.Catalogo;
using Microsoft.Extensions.Logging;

namespace CorteLimpio.Application.Catalogo.Personal;

/// <summary>Auditoría de escrituras del catálogo personal, sin nombres ni precios (NFR-006-08).</summary>
public static partial class AuditoriaCatalogo
{
    public const string AccionCrear = "crear";
    public const string AccionAjustar = "ajustar";
    public const string AccionDesactivar = "desactivar";
    public const string AccionActivar = "activar";
    public const string AccionBorrar = "borrar";
    public const string AccionRenombrar = "renombrar";
    public const string AccionAjusteMasivo = "ajuste_masivo";
    public const string AccionConflictoClave = "conflicto_clave";
    public const string AccionReversion = "reversion_fallida";

    public static void Registrar(
        ILogger logger,
        string accion,
        string propietarioId,
        CategoriaMaterial categoria,
        string? clave,
        int afectados,
        string? solicitudId)
    {
        ArgumentNullException.ThrowIfNull(logger);

        var nivel = accion == AccionReversion ? LogLevel.Error : LogLevel.Information;
        if (logger.IsEnabled(nivel))
        {
            var usuarioHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(propietarioId)));
            var solicitud = string.IsNullOrWhiteSpace(solicitudId) ? "sin-solicitud" : solicitudId;
            var nombreCategoria = CategoriasCatalogo.Clave(categoria);
            Escribir(logger, nivel, accion, usuarioHash, nombreCategoria, clave ?? "*", afectados, solicitud);
        }
    }

    [LoggerMessage(
        Message = "Auditoría catálogo: accion={Accion} usuarioHash={UsuarioHash} categoria={Categoria} clave={Clave} afectados={Afectados} solicitudId={SolicitudId}")]
    private static partial void Escribir(
        ILogger logger,
        LogLevel nivel,
        string accion,
        string usuarioHash,
        string categoria,
        string clave,
        int afectados,
        string solicitudId);
}
