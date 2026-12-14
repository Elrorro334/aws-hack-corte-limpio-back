using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Domain.Conversacion;
using CorteLimpio.Infrastructure.Configuracion;
using CorteLimpio.Infrastructure.Persistencia;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CorteLimpio.Infrastructure.Cargas;

/// <summary>
/// Cargas temporales en S3 (spec 008). Firma un POST con llave, tipo, tamaño y cifrado exactos (FR-008-02), lee con
/// tope de bytes (NFR-008-04) y borra al terminar el turno (NFR-008-05).
/// </summary>
internal sealed partial class S3AlmacenCargas(
    IAmazonS3 s3,
    IOptions<OpcionesCorteLimpio> opciones,
    TimeProvider reloj,
    ILogger<S3AlmacenCargas> logger) : IAlmacenCargas
{
    public static TimeSpan Vigencia => TimeSpan.FromMinutes(15);

    public const string Cifrado = "aws:kms";

    public async Task<CargaFirmada> FirmarAsync(
        string propietarioId,
        string idCarga,
        FormatoImagen formato,
        long bytes,
        CancellationToken cancellationToken)
    {
        var (bucket, llaveKms) = Destino();
        var tipo = formato.TipoContenido();
        var expira = reloj.GetUtcNow().Add(Vigencia);
        var firma = await s3.CreatePresignedPostAsync(new CreatePresignedPostRequest
        {
            BucketName = bucket,
            Key = ClavesTabla.LlaveCarga(propietarioId, idCarga),
            Expires = expira.UtcDateTime,
            Fields = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["Content-Type"] = tipo,
                ["x-amz-server-side-encryption"] = Cifrado,
                ["x-amz-server-side-encryption-aws-kms-key-id"] = llaveKms
            },
            Conditions =
            [
                new ExactMatchCondition("Content-Type", tipo),
                new ExactMatchCondition("x-amz-server-side-encryption", Cifrado),
                new ExactMatchCondition("x-amz-server-side-encryption-aws-kms-key-id", llaveKms),
                new ContentLengthRangeCondition(1, bytes)
            ]
        }).ConfigureAwait(false);

        return new CargaFirmada(firma.Url, firma.Fields, expira);
    }

    public async Task<ImagenCargada?> LeerAsync(string propietarioId, string idCarga, CancellationToken cancellationToken)
    {
        var (bucket, _) = Destino();
        try
        {
            using var objeto = await s3.GetObjectAsync(
                new GetObjectRequest { BucketName = bucket, Key = ClavesTabla.LlaveCarga(propietarioId, idCarga) },
                cancellationToken).ConfigureAwait(false);

            if (objeto.ContentLength is < 1 or > FormatosImagen.BytesMaximos)
            {
                return null;
            }

            var datos = await LeerAcotado(objeto.ResponseStream, cancellationToken).ConfigureAwait(false);
            return datos is null ? null : new ImagenCargada(objeto.Headers.ContentType, datos);
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden)
        {
            return null;
        }
    }

    public async Task BorrarAsync(string propietarioId, string idCarga, CancellationToken cancellationToken)
    {
        var (bucket, _) = Destino();
        try
        {
            await s3.DeleteObjectAsync(
                new DeleteObjectRequest { BucketName = bucket, Key = ClavesTabla.LlaveCarga(propietarioId, idCarga) },
                cancellationToken).ConfigureAwait(false);
        }
        catch (AmazonS3Exception ex)
        {
            // El ciclo de vida del bucket borra lo que quede en un día (NFR-008-01); el turno no falla por esto.
            LogBorradoFallido(ex.ErrorCode ?? ex.StatusCode.ToString());
        }
    }

    /// <summary>Lee a lo más <see cref="FormatosImagen.BytesMaximos"/> bytes; nulo si el objeto es más grande.</summary>
    internal static async Task<byte[]?> LeerAcotado(Stream origen, CancellationToken cancellationToken)
    {
        var bufer = new byte[FormatosImagen.BytesMaximos + 1];
        var leidos = 0;
        int leido;
        while (leidos < bufer.Length
            && (leido = await origen.ReadAsync(bufer.AsMemory(leidos), cancellationToken).ConfigureAwait(false)) > 0)
        {
            leidos += leido;
        }

        return leidos is 0 or > FormatosImagen.BytesMaximos ? null : bufer[..leidos];
    }

    private (string Bucket, string LlaveKms) Destino()
    {
        var valor = opciones.Value;
        if (string.IsNullOrWhiteSpace(valor.CargasBucket) || string.IsNullOrWhiteSpace(valor.CargasKmsKeyId))
        {
            throw new InvalidOperationException(
                $"Faltan {OpcionesCorteLimpio.ClaveCargasBucket} y {OpcionesCorteLimpio.ClaveCargasKms} para las cargas de imágenes.");
        }

        return (valor.CargasBucket, valor.CargasKmsKeyId);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "No se pudo borrar una carga temporal: {CodigoError}")]
    private partial void LogBorradoFallido(string codigoError);
}
