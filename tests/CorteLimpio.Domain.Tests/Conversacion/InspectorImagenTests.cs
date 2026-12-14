using CorteLimpio.Domain.Conversacion;
using Xunit;

namespace CorteLimpio.Domain.Tests.Conversacion;

public sealed class InspectorImagenTests
{
    private static byte[] Leer(string nombre) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Recursos", "Imagenes", nombre));

    [Theory]
    [InlineData("croquis.jpg", FormatoImagen.Jpeg, 150, 120)]
    [InlineData("progresiva.jpg", FormatoImagen.Jpeg, 64, 48)]
    [InlineData("ancho-2000.jpg", FormatoImagen.Jpeg, 2000, 8)]
    [InlineData("croquis.png", FormatoImagen.Png, 120, 90)]
    [InlineData("alto-2000.png", FormatoImagen.Png, 10, 2000)]
    [InlineData("croquis.webp", FormatoImagen.Webp, 80, 60)]
    [InlineData("ancho-2000-sin-perdida.webp", FormatoImagen.Webp, 2000, 4)]
    [InlineData("transparente.webp", FormatoImagen.Webp, 30, 20)]
    public void NFR_008_04_ImagenesRealesValidas_DevuelvenSusDimensiones(string archivo, FormatoImagen formato, int ancho, int alto)
    {
        Assert.Equal(new DimensionesImagen(ancho, alto), InspectorImagen.Inspeccionar(Leer(archivo), formato));
    }

    [Theory]
    [InlineData("ancho-2001.jpg", FormatoImagen.Jpeg)]
    [InlineData("alto-2001.png", FormatoImagen.Png)]
    [InlineData("ancho-2001-sin-perdida.webp", FormatoImagen.Webp)]
    [InlineData("croquis.png", FormatoImagen.Jpeg)]
    [InlineData("croquis.jpg", FormatoImagen.Png)]
    [InlineData("croquis.jpg", FormatoImagen.Webp)]
    [InlineData("croquis.webp", FormatoImagen.Png)]
    [InlineData("nota.jpg", FormatoImagen.Jpeg)]
    public void CA_008_10_ImagenesFueraDeRangoOConFirmaCruzada_SonInvalidas(string archivo, FormatoImagen formato)
    {
        Assert.Null(InspectorImagen.Inspeccionar(Leer(archivo), formato));
    }

    [Theory]
    [InlineData("croquis.jpg", FormatoImagen.Jpeg)]
    [InlineData("croquis.png", FormatoImagen.Png)]
    [InlineData("croquis.webp", FormatoImagen.Webp)]
    public void ArchivoTruncado_EsInvalido(string archivo, FormatoImagen formato)
    {
        Assert.Null(InspectorImagen.Inspeccionar(Leer(archivo).AsSpan(0, 20), formato));
    }

    [Fact]
    public void CeroBytes_EsInvalido() => Assert.Null(InspectorImagen.Inspeccionar([], FormatoImagen.Png));

    [Fact]
    public void TamanoMaximo_SeAceptaYUnByteMasNo()
    {
        var png = Leer("croquis.png");
        var maximo = new byte[FormatosImagen.BytesMaximos];
        png.CopyTo(maximo, 0);
        var excedido = new byte[FormatosImagen.BytesMaximos + 1];
        png.CopyTo(excedido, 0);

        Assert.Equal(new DimensionesImagen(120, 90), InspectorImagen.Inspeccionar(maximo, FormatoImagen.Png));
        Assert.Null(InspectorImagen.Inspeccionar(excedido, FormatoImagen.Png));
    }

    [Fact]
    public void Png_SinIhdrOConLadoCero_EsInvalido()
    {
        var sinIhdr = Leer("croquis.png");
        sinIhdr[12] = (byte)'X';
        var anchoCero = Leer("croquis.png");
        Array.Clear(anchoCero, 16, 4);
        var altoCero = Leer("croquis.png");
        Array.Clear(altoCero, 20, 4);
        var firma = Leer("croquis.png");
        firma[7] = 0;

        Assert.Null(InspectorImagen.Inspeccionar(sinIhdr, FormatoImagen.Png));
        Assert.Null(InspectorImagen.Inspeccionar(anchoCero, FormatoImagen.Png));
        Assert.Null(InspectorImagen.Inspeccionar(altoCero, FormatoImagen.Png));
        Assert.Null(InspectorImagen.Inspeccionar(firma, FormatoImagen.Png));
    }

    private static byte[] Jpeg(params byte[] segmentos) => [0xFF, 0xD8, .. segmentos];

    private static byte[] Sof(byte marcador, int alto, int ancho) =>
        [0xFF, marcador, 0x00, 0x11, 0x08, (byte)(alto >> 8), (byte)alto, (byte)(ancho >> 8), (byte)ancho, 0x03];

    [Fact]
    public void Jpeg_SaltaSegmentosYRellenoHastaElSof()
    {
        byte[] app0 = [0xFF, 0xE0, 0x00, 0x04, 0x00, 0x00];
        byte[] relleno = [0xFF];
        var datos = Jpeg([.. app0, .. relleno, .. Sof(0xC0, 300, 400)]);

        Assert.Equal(new DimensionesImagen(400, 300), InspectorImagen.Inspeccionar(datos, FormatoImagen.Jpeg));
        Assert.Equal(new DimensionesImagen(1, 2000), InspectorImagen.Inspeccionar(Jpeg(Sof(0xC2, 2000, 1)), FormatoImagen.Jpeg));
    }

    [Fact]
    public void Jpeg_SofNoSoportadoOSinDimensiones_EsInvalido()
    {
        Assert.Null(InspectorImagen.Inspeccionar(Jpeg(Sof(0xC1, 10, 10)), FormatoImagen.Jpeg));
        Assert.Null(InspectorImagen.Inspeccionar(Jpeg([0xFF, 0xDA, 0x00, 0x04, 0x00, 0x00, .. Sof(0xC0, 10, 10)]), FormatoImagen.Jpeg));
        Assert.Null(InspectorImagen.Inspeccionar(Jpeg([0xFF, 0xD9, 0x00, 0x00]), FormatoImagen.Jpeg));
        Assert.Null(InspectorImagen.Inspeccionar(Jpeg([0xFF, 0xE1, 0x00, 0x01, 0x00, 0x00]), FormatoImagen.Jpeg));
        Assert.Null(InspectorImagen.Inspeccionar(Jpeg([0xFF, 0xE1, 0x00, 0x02, 0x12, 0x00, 0x00, 0x00]), FormatoImagen.Jpeg));
        Assert.Null(InspectorImagen.Inspeccionar(Jpeg([0xFF, 0xC0, 0x00, 0x11, 0x08, 0x00, 0x0A, 0x00]), FormatoImagen.Jpeg));
        Assert.Null(InspectorImagen.Inspeccionar(Jpeg(Sof(0xC0, 0, 10)), FormatoImagen.Jpeg));
        Assert.Null(InspectorImagen.Inspeccionar([0xFF, 0xD8, 0xFE, 0xC0, .. Sof(0xC0, 10, 10)], FormatoImagen.Jpeg));
        Assert.Null(InspectorImagen.Inspeccionar([0xFF, 0xD9, 0xFF, 0xC0], FormatoImagen.Jpeg));
        Assert.Null(InspectorImagen.Inspeccionar([0xFE, 0xD8, 0xFF, 0xC0], FormatoImagen.Jpeg));
        Assert.Null(InspectorImagen.Inspeccionar([0xFF, 0xD8, 0xFF], FormatoImagen.Jpeg));
    }

    private static byte[] Webp(string fragmento, params byte[] carga)
    {
        byte[] datos = [.. "RIFF"u8, 0, 0, 0, 0, .. "WEBP"u8, .. System.Text.Encoding.ASCII.GetBytes(fragmento), 0, 0, 0, 0, .. carga];
        return datos.Length >= 30 ? datos : [.. datos, .. new byte[30 - datos.Length]];
    }

    [Fact]
    public void Webp_Vp8lMinimoUnoPorUno()
    {
        Assert.Equal(new DimensionesImagen(1, 1), InspectorImagen.Inspeccionar(Webp("VP8L", 0x2F, 0, 0, 0, 0), FormatoImagen.Webp));
    }

    [Fact]
    public void Webp_FragmentosOFirmasInvalidas_SonInvalidos()
    {
        Assert.Null(InspectorImagen.Inspeccionar(Webp("VP8L", 0x2E, 0, 0, 0, 0), FormatoImagen.Webp));
        Assert.Null(InspectorImagen.Inspeccionar(Webp("ALPH", 0x2F), FormatoImagen.Webp));
        Assert.Null(InspectorImagen.Inspeccionar(Webp("VP8 ", 0, 0, 0, 0x9D, 0x01, 0x2B, 10, 0, 10, 0), FormatoImagen.Webp));
        Assert.Null(InspectorImagen.Inspeccionar(Webp("VP8 ", 0, 0, 0, 0x9D, 0x02, 0x2A, 10, 0, 10, 0), FormatoImagen.Webp));
        Assert.Null(InspectorImagen.Inspeccionar(Webp("VP8 ", 0, 0, 0, 0x9C, 0x01, 0x2A, 10, 0, 10, 0), FormatoImagen.Webp));

        var noWebp = Leer("croquis.webp");
        noWebp[8] = (byte)'X';
        var noRiff = Leer("croquis.webp");
        noRiff[0] = (byte)'X';
        Assert.Null(InspectorImagen.Inspeccionar(noWebp, FormatoImagen.Webp));
        Assert.Null(InspectorImagen.Inspeccionar(noRiff, FormatoImagen.Webp));
    }

    [Fact]
    public void Webp_Vp8UsaCatorceBitsPorLado()
    {
        var datos = Webp("VP8 ", 0, 0, 0, 0x9D, 0x01, 0x2A, 0x10, 0xC0, 0x20, 0x40);

        Assert.Equal(new DimensionesImagen(16, 32), InspectorImagen.Inspeccionar(datos, FormatoImagen.Webp));
    }

    [Fact]
    public void Webp_Vp8xLeeVeinticuatroBitsMasUno()
    {
        var datos = Webp("VP8X", 0, 0, 0, 0, 0xD0, 0x07, 0x00, 0x00, 0x00, 0x00);

        Assert.Null(InspectorImagen.Inspeccionar(datos, FormatoImagen.Webp));
        var valida = Webp("VP8X", 0, 0, 0, 0, 0x02, 0x01, 0x00, 0x03, 0x00, 0x00);
        Assert.Equal(new DimensionesImagen(259, 4), InspectorImagen.Inspeccionar(valida, FormatoImagen.Webp));
        var tercerByte = Webp("VP8X", 0, 0, 0, 0, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00);
        Assert.Null(InspectorImagen.Inspeccionar(tercerByte, FormatoImagen.Webp));
    }

    [Theory]
    [InlineData("image/jpeg", FormatoImagen.Jpeg)]
    [InlineData("image/png", FormatoImagen.Png)]
    [InlineData("image/webp", FormatoImagen.Webp)]
    public void Formatos_TipoDeContenidoIdaYVuelta(string tipo, FormatoImagen formato)
    {
        Assert.True(FormatosImagen.TryParse(tipo, out var leido));
        Assert.Equal(formato, leido);
        Assert.Equal(tipo, formato.TipoContenido());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("image/gif")]
    [InlineData("IMAGE/PNG")]
    [InlineData("text/plain")]
    public void Formatos_TiposNoPermitidos(string? tipo)
    {
        Assert.False(FormatosImagen.TryParse(tipo, out var formato));
        Assert.Equal(default, formato);
    }

    [Fact]
    public void Limites_DeLaSpec()
    {
        Assert.Equal(1_572_864, FormatosImagen.BytesMaximos);
        Assert.Equal(2000, FormatosImagen.LadoMaximo);
    }
}
