using System.Text.Json.Nodes;
using CorteLimpio.Domain.Cotizaciones;
using CorteLimpio.Infrastructure.Bedrock;
using Xunit;

namespace CorteLimpio.Infrastructure.Tests.Bedrock;

public sealed class InterpreteRespuestaTests
{
    private static IReadOnlyList<EspecificacionPartida>? Interpretar(string json) =>
        InterpreteRespuesta.Interpretar(JsonNode.Parse(json));

    [Fact]
    public void CA_001_01_PartidaCompletaEnMetros()
    {
        var partidas = Interpretar("""
            {"partidas":[{"tipoPieza":"ventana_corrediza","cantidad":2,
              "ancho":{"valor":1.5,"unidad":"m"},"alto":{"valor":"1.20","unidad":"M"},
              "lineaAluminio":"Línea 2","acabado":"natural","vidrio":"claro 6mm","notas":" mosquitero ","preguntas":[]}]}
            """);

        var partida = Assert.Single(partidas!);
        Assert.Equal(TipoPieza.VentanaCorrediza, partida.TipoPieza);
        Assert.Equal(1500, partida.Ancho!.Value.Milimetros);
        Assert.Equal(1200, partida.Alto!.Value.Milimetros);
        Assert.Equal(2, partida.Cantidad);
        Assert.Equal("linea_2", partida.LineaAluminio);
        Assert.Equal("claro_6mm", partida.Vidrio);
        Assert.Equal("mosquitero", partida.Notas);
    }

    [Fact]
    public void CA_001_02_DatosFaltantes_QuedanNulosConPreguntas()
    {
        var partidas = Interpretar("""
            {"partidas":[{"tipoPieza":"cancel_bano","ancho":{"valor":120,"unidad":"cm"},"alto":null,
              "lineaAluminio":"null","acabado":"","vidrio":null,"preguntas":["¿Cuál es el alto?", 5, null]}]}
            """);

        var partida = Assert.Single(partidas!);
        Assert.Equal(1200, partida.Ancho!.Value.Milimetros);
        Assert.Null(partida.Alto);
        Assert.Equal(1, partida.Cantidad);
        Assert.Null(partida.LineaAluminio);
        Assert.Null(partida.Acabado);
        Assert.Null(partida.Vidrio);
        Assert.Null(partida.Notas);
        Assert.Equal(["¿Cuál es el alto?"], partida.Preguntas);
    }

    [Theory]
    [InlineData("in", 25)]
    [InlineData("pulgadas", 25)]
    [InlineData("mm", 1)]
    public void Medidas_EnOtrasUnidades(string unidad, int esperado)
    {
        var partidas = Interpretar($$"""
            {"partidas":[{"tipoPieza":"vitrina","ancho":{"valor":1,"unidad":"{{unidad}}"},"preguntas":[]}]}
            """);

        Assert.Equal(esperado, partidas![0].Ancho!.Value.Milimetros);
        Assert.Null(partidas[0].Alto);
    }

    [Fact]
    public void MedidaFueraDeRango_QuedaNula()
    {
        var partidas = Interpretar("""
            {"partidas":[{"tipoPieza":"vitrina","ancho":{"valor":50,"unidad":"m"},"alto":{},"preguntas":"x"}]}
            """);

        Assert.Null(partidas![0].Ancho);
        Assert.Null(partidas[0].Alto);
        Assert.Empty(partidas[0].Preguntas);
    }

    [Fact]
    public void TextosLargos_SeRecortanODescartan()
    {
        var largo = new string('x', 600);
        var partidas = Interpretar($$"""
            {"partidas":[{"tipoPieza":"vitrina","vidrio":"{{largo}}","notas":"{{largo}}","preguntas":["{{largo}}"]}]}
            """);

        Assert.Null(partidas![0].Vidrio);
        Assert.Equal(500, partidas[0].Notas!.Length);
        Assert.Equal(500, partidas[0].Preguntas[0].Length);
    }

    [Fact]
    public void Preguntas_SeLimitanADiez()
    {
        var preguntas = string.Join(',', Enumerable.Range(0, 15).Select(i => $"\"p{i}\""));
        var partidas = Interpretar($$"""{"partidas":[{"tipoPieza":"vitrina","preguntas":[{{preguntas}}]}]}""");

        Assert.Equal(10, partidas![0].Preguntas.Count);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("""{"partidas":[]}""")]
    [InlineData("""{"partidas":{}}""")]
    [InlineData("""{"partidas":[1]}""")]
    [InlineData("""{"partidas":[{"tipoPieza":"domo"}]}""")]
    [InlineData("""{"partidas":[{"tipoPieza":3}]}""")]
    [InlineData("""{"partidas":[{"tipoPieza":"vitrina","cantidad":0}]}""")]
    [InlineData("""{"partidas":[{"tipoPieza":"vitrina","cantidad":1001}]}""")]
    [InlineData("""{"partidas":[{"tipoPieza":"vitrina","cantidad":1.5}]}""")]
    [InlineData("""{"partidas":[{"tipoPieza":"vitrina","ancho":"1.5 m"}]}""")]
    [InlineData("""{"partidas":[{"tipoPieza":"vitrina","ancho":{"valor":1.5}}]}""")]
    [InlineData("""{"partidas":[{"tipoPieza":"vitrina","alto":{"valor":1.5,"unidad":"pies"}}]}""")]
    [InlineData("""{"partidas":[{"tipoPieza":"vitrina","alto":{"valor":true,"unidad":"m"}}]}""")]
    [InlineData("""{"partidas":[{"tipoPieza":"vitrina","alto":{"valor":"abc","unidad":"m"}}]}""")]
    public void SalidaInvalida_Nulo(string json)
    {
        Assert.Null(Interpretar(json));
    }

    [Fact]
    public void DemasiadasPartidas_Nulo()
    {
        var partidas = string.Join(',', Enumerable.Repeat("""{"tipoPieza":"vitrina"}""", 21));

        Assert.Null(Interpretar($$"""{"partidas":[{{partidas}}]}"""));
        Assert.Equal(20, Interpretar($$"""{"partidas":[{{string.Join(',', Enumerable.Repeat("""{"tipoPieza":"vitrina"}""", 20))}}]}""")!.Count);
    }

    [Fact]
    public void CantidadComoTexto_SeAcepta()
    {
        Assert.Equal(3, Interpretar("""{"partidas":[{"tipoPieza":"vitrina","cantidad":"3"}]}""")![0].Cantidad);
    }
}
