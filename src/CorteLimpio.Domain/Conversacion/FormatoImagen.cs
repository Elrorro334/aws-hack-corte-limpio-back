namespace CorteLimpio.Domain.Conversacion;

/// <summary>Formatos de imagen aceptados por el copiloto (spec 008, FR-008-01).</summary>
public enum FormatoImagen
{
    Jpeg,
    Png,
    Webp
}

public static class FormatosImagen
{
    /// <summary>Tamaño máximo de una imagen: 1.5 MiB (FR-008-01, NFR-008-04).</summary>
    public const int BytesMaximos = 1_572_864;

    /// <summary>Lado máximo en píxeles (NFR-008-04).</summary>
    public const int LadoMaximo = 2000;

    public static bool TryParse(string? tipoContenido, out FormatoImagen formato)
    {
        switch (tipoContenido)
        {
            case "image/jpeg":
                formato = FormatoImagen.Jpeg;
                return true;
            case "image/png":
                formato = FormatoImagen.Png;
                return true;
            case "image/webp":
                formato = FormatoImagen.Webp;
                return true;
            default:
                formato = default;
                return false;
        }
    }

    public static string TipoContenido(this FormatoImagen formato) => formato switch
    {
        FormatoImagen.Png => "image/png",
        FormatoImagen.Webp => "image/webp",
        _ => "image/jpeg"
    };
}
