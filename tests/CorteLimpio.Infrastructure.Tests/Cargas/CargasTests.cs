using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Amazon;
using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using CorteLimpio.Domain.Conversacion;
using CorteLimpio.Infrastructure.Cargas;
using CorteLimpio.Infrastructure.Configuracion;
using CorteLimpio.Infrastructure.Persistencia;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace CorteLimpio.Infrastructure.Tests.Cargas;

public sealed class CargasTests
{
    private const string Usuario = "sub-123";
    private const string Id = "01JF0000000000000000000009";
    private const string Kms = "arn:aws:kms:us-east-2:111111111111:key/clave-de-prueba";

    private static readonly DateTimeOffset Ahora = new(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static IOptions<OpcionesCorteLimpio> Opciones(string? bucket = "cargas-bucket", string? kms = Kms)
    {
        var opciones = Datos.Opciones().Value;
        opciones.CargasBucket = bucket;
        opciones.CargasKmsKeyId = kms;
        return Options.Create(opciones);
    }

    private static string Llave => $"cargas/{ClavesTabla.HashUsuario(Usuario)}/{Id}";

    private static S3AlmacenCargas Almacen(IAmazonS3 s3, IOptions<OpcionesCorteLimpio>? opciones = null, ILogger<S3AlmacenCargas>? logger = null) =>
        new(s3, opciones ?? Opciones(), new RelojManual(Ahora), logger ?? NullLogger<S3AlmacenCargas>.Instance);

    [Fact]
    public async Task FR_008_02_FirmaRealConLlaveTipoTamanoYCifradoExactos()
    {
        using var s3 = new AmazonS3Client(
            new BasicAWSCredentials("AKIAPRUEBAPRUEBA0000", "secreto-de-prueba"),
            new AmazonS3Config { RegionEndpoint = RegionEndpoint.USEast2 });

        var firma = await Almacen(s3).FirmarAsync(Usuario, Id, FormatoImagen.Webp, 2048, Ct);

        Assert.Equal(Ahora.AddMinutes(15), firma.ExpiraEn);
        Assert.Contains("cargas-bucket", firma.Url, StringComparison.Ordinal);
        Assert.StartsWith("https://", firma.Url, StringComparison.Ordinal);
        Assert.Equal(Llave, firma.Campos["key"]);
        Assert.Equal("image/webp", firma.Campos["Content-Type"]);
        Assert.Equal("aws:kms", firma.Campos["x-amz-server-side-encryption"]);
        Assert.Equal(Kms, firma.Campos["x-amz-server-side-encryption-aws-kms-key-id"]);

        var politica = JsonNode.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(firma.Campos["Policy"])))!;
        Assert.Equal("2026-12-14T10:15:00.000Z", politica["expiration"]!.GetValue<string>());
        var condiciones = politica["conditions"]!.AsArray().Select(c => c!.ToJsonString()).ToList();
        Assert.Contains("{\"bucket\":\"cargas-bucket\"}", condiciones);
        Assert.Contains($"{{\"key\":\"{Llave}\"}}", condiciones);
        Assert.Contains("{\"Content-Type\":\"image/webp\"}", condiciones);
        Assert.Contains("{\"x-amz-server-side-encryption\":\"aws:kms\"}", condiciones);
        Assert.Contains($"{{\"x-amz-server-side-encryption-aws-kms-key-id\":\"{Kms}\"}}", condiciones);
        Assert.Contains("[\"content-length-range\",1,2048]", condiciones);
        Assert.DoesNotContain(condiciones, c => c.Contains("starts-with", StringComparison.Ordinal));
        Assert.Equal(9, condiciones.Count);
    }

    [Theory]
    [InlineData(null, Kms)]
    [InlineData("cargas-bucket", null)]
    [InlineData(" ", Kms)]
    [InlineData("cargas-bucket", " ")]
    public async Task SinBucketOSinLlave_Lanza(string? bucket, string? kms)
    {
        var almacen = Almacen(Substitute.For<IAmazonS3>(), Opciones(bucket, kms));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => almacen.FirmarAsync(Usuario, Id, FormatoImagen.Png, 1, Ct));
        Assert.Equal("Faltan CARGAS_BUCKET y CARGAS_KMS_KEY_ID para las cargas de imágenes.", error.Message);
        await Assert.ThrowsAsync<InvalidOperationException>(() => almacen.LeerAsync(Usuario, Id, Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(() => almacen.BorrarAsync(Usuario, Id, Ct));
    }

    private static GetObjectResponse Objeto(byte[] datos, long? longitud = null, string tipo = "image/png")
    {
        var respuesta = new GetObjectResponse { ContentLength = longitud ?? datos.Length, ResponseStream = new MemoryStream(datos) };
        respuesta.Headers.ContentType = tipo;
        return respuesta;
    }

    [Fact]
    public async Task NFR_008_04_LeeLaLlaveDelUsuarioConSuTipo()
    {
        var s3 = Substitute.For<IAmazonS3>();
        s3.GetObjectAsync(Arg.Any<GetObjectRequest>(), Arg.Any<CancellationToken>()).Returns(Objeto([1, 2, 3], tipo: "image/jpeg"));

        var imagen = await Almacen(s3).LeerAsync(Usuario, Id, Ct);

        Assert.Equal("image/jpeg", imagen!.TipoContenido);
        Assert.Equal([1, 2, 3], imagen.Datos);
        await s3.Received(1).GetObjectAsync(Arg.Is<GetObjectRequest>(r => r.BucketName == "cargas-bucket" && r.Key == Llave), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1_572_864)]
    public async Task NFR_008_04_LongitudEnLosLimites_SeLee(int longitud)
    {
        var s3 = Substitute.For<IAmazonS3>();
        s3.GetObjectAsync(Arg.Any<GetObjectRequest>(), Arg.Any<CancellationToken>()).Returns(Objeto(new byte[longitud]));

        Assert.Equal(longitud, (await Almacen(s3).LeerAsync(Usuario, Id, Ct))!.Datos.Length);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(1_572_865L)]
    public async Task NFR_008_04_LongitudFueraDeRango_EsNula(long longitud)
    {
        var s3 = Substitute.For<IAmazonS3>();
        s3.GetObjectAsync(Arg.Any<GetObjectRequest>(), Arg.Any<CancellationToken>()).Returns(Objeto([1], longitud));

        Assert.Null(await Almacen(s3).LeerAsync(Usuario, Id, Ct));
    }

    [Fact]
    public async Task NFR_008_04_LongitudDeclaradaMenorQueLoReal_SeCortaAlTope()
    {
        var s3 = Substitute.For<IAmazonS3>();
        s3.GetObjectAsync(Arg.Any<GetObjectRequest>(), Arg.Any<CancellationToken>())
            .Returns(Objeto(new byte[FormatosImagen.BytesMaximos + 10], 10));

        Assert.Null(await Almacen(s3).LeerAsync(Usuario, Id, Ct));
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task NoExisteONoSePermite_EsNula(HttpStatusCode estado)
    {
        var s3 = Substitute.For<IAmazonS3>();
        s3.GetObjectAsync(Arg.Any<GetObjectRequest>(), Arg.Any<CancellationToken>()).ThrowsAsync(new AmazonS3Exception("x") { StatusCode = estado });

        Assert.Null(await Almacen(s3).LeerAsync(Usuario, Id, Ct));
    }

    [Fact]
    public async Task OtroErrorDeS3_SePropaga()
    {
        var s3 = Substitute.For<IAmazonS3>();
        s3.GetObjectAsync(Arg.Any<GetObjectRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new AmazonS3Exception("x") { StatusCode = HttpStatusCode.InternalServerError });

        await Assert.ThrowsAsync<AmazonS3Exception>(() => Almacen(s3).LeerAsync(Usuario, Id, Ct));
    }

    [Fact]
    public async Task NFR_008_05_BorraLaLlaveYSiFallaSoloAvisa()
    {
        var s3 = Substitute.For<IAmazonS3>();
        var logger = new LoggerMemoria();
        await Almacen(s3, logger: logger).BorrarAsync(Usuario, Id, Ct);
        await s3.Received(1).DeleteObjectAsync(Arg.Is<DeleteObjectRequest>(r => r.BucketName == "cargas-bucket" && r.Key == Llave), Arg.Any<CancellationToken>());
        Assert.Empty(logger.Mensajes);

        s3.DeleteObjectAsync(Arg.Any<DeleteObjectRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new AmazonS3Exception("x") { ErrorCode = "AccessDenied" });
        await Almacen(s3, logger: logger).BorrarAsync(Usuario, Id, Ct);
        Assert.Equal("No se pudo borrar una carga temporal: AccessDenied", Assert.Single(logger.Mensajes));

        s3.DeleteObjectAsync(Arg.Any<DeleteObjectRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new AmazonS3Exception("x") { StatusCode = HttpStatusCode.ServiceUnavailable });
        await Almacen(s3, logger: logger).BorrarAsync(Usuario, Id, Ct);
        Assert.Equal("No se pudo borrar una carga temporal: ServiceUnavailable", logger.Mensajes[1]);
    }

    private sealed class Goteo(byte[] datos) : MemoryStream(datos)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            base.ReadAsync(buffer[..Math.Min(buffer.Length, 7)], cancellationToken);
    }

    [Fact]
    public async Task LeerAcotado_JuntaLecturasParcialesHastaElTope()
    {
        var exacto = new byte[FormatosImagen.BytesMaximos];
        exacto[^1] = 9;
        using var parcial = new Goteo([1, 2, 3, 4, 5, 6, 7, 8, 9, 10]);
        using var maximo = new Goteo(exacto);
        using var excedido = new Goteo(new byte[FormatosImagen.BytesMaximos + 1]);
        using var vacio = new MemoryStream();

        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8, 9, 10], await S3AlmacenCargas.LeerAcotado(parcial, Ct));
        Assert.Equal(9, (await S3AlmacenCargas.LeerAcotado(maximo, Ct))![^1]);
        Assert.Null(await S3AlmacenCargas.LeerAcotado(excedido, Ct));
        Assert.Null(await S3AlmacenCargas.LeerAcotado(vacio, Ct));
        Assert.Equal(TimeSpan.FromMinutes(15), S3AlmacenCargas.Vigencia);
    }

    [Fact]
    public async Task NFR_008_05_RegistroMarcaUnaVezConTtlDeUnDia()
    {
        var dynamo = Substitute.For<IAmazonDynamoDB>();
        var registro = new DynamoRegistroCargas(dynamo, Opciones(), new RelojManual(Ahora));

        Assert.True(await registro.MarcarUsadaAsync(Usuario, Id, Ct));
        await dynamo.Received(1).PutItemAsync(
            Arg.Is<PutItemRequest>(r => r.TableName == "cache"
                && r.Item["PK"].S == $"CARGA#{ClavesTabla.HashUsuario(Usuario)}#{Id}"
                && r.Item["usadaEn"].S == "2026-12-14T10:00:00.0000000+00:00"
                && r.Item["expiraEn"].N == Ahora.AddHours(24).ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture)
                && r.ConditionExpression == "attribute_not_exists(#pk)"
                && r.ExpressionAttributeNames["#pk"] == "PK"),
            Arg.Any<CancellationToken>());

        dynamo.PutItemAsync(Arg.Any<PutItemRequest>(), Arg.Any<CancellationToken>()).ThrowsAsync(new ConditionalCheckFailedException("usada"));
        Assert.False(await registro.MarcarUsadaAsync(Usuario, Id, Ct));
        Assert.Equal(TimeSpan.FromHours(24), DynamoRegistroCargas.Retencion);
    }

    private sealed class LoggerMemoria : ILogger<S3AlmacenCargas>
    {
        public List<string> Mensajes { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Mensajes.Add(formatter(state, exception));
    }
}
