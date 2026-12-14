using System.Buffers.Binary;

namespace CorteLimpio.Domain.Conversacion;

public readonly record struct DimensionesImagen(int Ancho, int Alto);

/// <summary>
/// Verifica una imagen por sus bytes, sin decodificarla (NFR-008-04): la firma debe coincidir con el formato declarado
/// y las dimensiones del encabezado deben estar entre 1 y <see cref="FormatosImagen.LadoMaximo"/> píxeles.
/// </summary>
public static class InspectorImagen
{
    private static ReadOnlySpan<byte> FirmaPng => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public static DimensionesImagen? Inspeccionar(ReadOnlySpan<byte> datos, FormatoImagen declarado)
    {
        if (datos.Length is 0 or > FormatosImagen.BytesMaximos)
        {
            return null;
        }

        var dimensiones = declarado switch
        {
            FormatoImagen.Png => Png(datos),
            FormatoImagen.Webp => Webp(datos),
            _ => Jpeg(datos)
        };

        return dimensiones is { Ancho: >= 1 and <= FormatosImagen.LadoMaximo, Alto: >= 1 and <= FormatosImagen.LadoMaximo }
            ? dimensiones
            : null;
    }

    private static DimensionesImagen? Png(ReadOnlySpan<byte> datos)
    {
        if (datos.Length < 24 || !datos[..8].SequenceEqual(FirmaPng) || !datos.Slice(12, 4).SequenceEqual("IHDR"u8))
        {
            return null;
        }

        return new DimensionesImagen(
            BinaryPrimitives.ReadInt32BigEndian(datos.Slice(16, 4)),
            BinaryPrimitives.ReadInt32BigEndian(datos.Slice(20, 4)));
    }

    private static DimensionesImagen? Jpeg(ReadOnlySpan<byte> datos)
    {
        if (datos.Length < 4 || datos[0] != 0xFF || datos[1] != 0xD8 || datos[2] != 0xFF)
        {
            return null;
        }

        var indice = 2;
        while (indice + 4 <= datos.Length)
        {
            var (dimensiones, siguiente) = SegmentoJpeg(datos, indice);
            if (siguiente < 0)
            {
                return dimensiones;
            }

            indice = siguiente;
        }

        return null;
    }

    /// <summary>
    /// Lee el segmento JPEG que empieza en <paramref name="indice"/>: devuelve las dimensiones si es SOF0 o SOF2
    /// y el índice del siguiente segmento, o -1 cuando la lectura termina ahí.
    /// </summary>
    private static (DimensionesImagen? Dimensiones, int Siguiente) SegmentoJpeg(ReadOnlySpan<byte> datos, int indice)
    {
        if (datos[indice] != 0xFF)
        {
            return (null, -1);
        }

        var marcador = datos[indice + 1];
        if (marcador == 0xFF)
        {
            return (null, indice + 1);
        }

        if (marcador is 0xD9 or 0xDA)
        {
            return (null, -1);
        }

        if (marcador is 0xC0 or 0xC2)
        {
            return indice + 9 <= datos.Length
                ? (new DimensionesImagen(
                    BinaryPrimitives.ReadUInt16BigEndian(datos.Slice(indice + 7, 2)),
                    BinaryPrimitives.ReadUInt16BigEndian(datos.Slice(indice + 5, 2))), -1)
                : (null, -1);
        }

        var longitud = BinaryPrimitives.ReadUInt16BigEndian(datos.Slice(indice + 2, 2));
        return longitud < 2 ? (null, -1) : (null, indice + 2 + longitud);
    }

    private static DimensionesImagen? Webp(ReadOnlySpan<byte> datos)
    {
        if (datos.Length < 30 || !datos[..4].SequenceEqual("RIFF"u8) || !datos.Slice(8, 4).SequenceEqual("WEBP"u8))
        {
            return null;
        }

        var fragmento = datos.Slice(12, 4);
        if (fragmento.SequenceEqual("VP8 "u8))
        {
            return datos[23] == 0x9D && datos[24] == 0x01 && datos[25] == 0x2A
                ? new DimensionesImagen(
                    BinaryPrimitives.ReadUInt16LittleEndian(datos.Slice(26, 2)) & 0x3FFF,
                    BinaryPrimitives.ReadUInt16LittleEndian(datos.Slice(28, 2)) & 0x3FFF)
                : null;
        }

        if (fragmento.SequenceEqual("VP8L"u8))
        {
            if (datos[20] != 0x2F)
            {
                return null;
            }

            var bits = BinaryPrimitives.ReadUInt32LittleEndian(datos.Slice(21, 4));
            return new DimensionesImagen((int)(bits & 0x3FFF) + 1, (int)((bits >> 14) & 0x3FFF) + 1);
        }

        return fragmento.SequenceEqual("VP8X"u8)
            ? new DimensionesImagen(Entero24(datos.Slice(24, 3)) + 1, Entero24(datos.Slice(27, 3)) + 1)
            : null;
    }

    private static int Entero24(ReadOnlySpan<byte> bytes) => bytes[0] | (bytes[1] << 8) | (bytes[2] << 16);
}
