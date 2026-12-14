using System.Text.Json.Nodes;
using CorteLimpio.Domain.Cotizaciones;
using CorteLimpio.Infrastructure.Bedrock;
using Xunit;

namespace CorteLimpio.Infrastructure.Tests.Bedrock;

public sealed class InterpreteCambiosTests
{
    private static (InterpretacionCambios? Resultado, string? Error) Interpretar(string json)
    {
        var resultado = InterpreteCambios.Interpretar(JsonNode.Parse(json), out var error);
        return (resultado, error);
    }

    private const string Partida = """
        {"tipoPieza":"cancel_bano","cantidad":1,"ancho":{"valor":120,"unidad":"cm"},"alto":{"valor":1.9,"unidad":"m"},
         "lineaAluminio":"linea_2","acabado":"natural","vidrio":"claro_6mm","preguntas":[]}
        """;

    [Fact]
    public void SalidaCompleta_SeInterpreta()
    {
        var (resultado, error) = Interpretar($$$"""
            {"respuesta":"Listo.","agregar":[{{{Partida}}}],
             "actualizar":[{"partidaId":"P1","campos":{"tipoPieza":"ventana_fija","cantidad":3,"alto":{"valor":900,"unidad":"mm"},
               "lineaAluminio":"LINEA_3","acabado":null,"vidrio":"templado_10mm","notas":"con jaladera","preguntas":["¿Color?", 5]}}],
             "eliminar":["P2"]}
            """);

        Assert.Null(error);
        Assert.Equal("Listo.", resultado!.Respuesta);
        Assert.Equal(TipoPieza.CancelBano, Assert.Single(resultado.Cambios.Agregar).TipoPieza);
        Assert.Equal(["P2"], resultado.Cambios.Eliminar);
        var a = Assert.Single(resultado.Cambios.Actualizar);
        Assert.Equal("P1", a.PartidaId);
        Assert.Equal(TipoPieza.VentanaFija, a.TipoPieza.Valor);
        Assert.Equal(3, a.Cantidad.Valor);
        Assert.Equal(900, a.Alto.Valor!.Value.Milimetros);
        Assert.False(a.Ancho.Enviado);
        Assert.Equal("linea_3", a.LineaAluminio.Valor);
        Assert.True(a.Acabado.Enviado);
        Assert.Null(a.Acabado.Valor);
        Assert.Equal("templado_10mm", a.Vidrio.Valor);
        Assert.Equal("con jaladera", a.Notas.Valor);
        Assert.Equal(["¿Color?"], a.Preguntas.Valor);
    }

    [Fact]
    public void CamposAusentes_NoSeEnvianYListasNulasCuentanComoVacias()
    {
        var (resultado, _) = Interpretar("""
            {"respuesta":"ok","agregar":null,"actualizar":[{"partidaId":"P1","campos":{"ancho":null,"preguntas":"x"}}]}
            """);

        var a = Assert.Single(resultado!.Cambios.Actualizar);
        Assert.Empty(resultado.Cambios.Agregar);
        Assert.Empty(resultado.Cambios.Eliminar);
        Assert.True(a.Ancho.Enviado);
        Assert.Null(a.Ancho.Valor);
        Assert.Empty(a.Preguntas.Valor);
        Assert.False(a.TipoPieza.Enviado);
        Assert.False(a.Cantidad.Enviado);
        Assert.False(a.Alto.Enviado);
        Assert.False(a.LineaAluminio.Enviado);
        Assert.False(a.Acabado.Enviado);
        Assert.False(a.Vidrio.Enviado);
        Assert.False(a.Notas.Enviado);
    }

    [Fact]
    public void CamposVacios_NoEnvianPreguntas()
    {
        var a = Assert.Single(Interpretar("""{"respuesta":"ok","actualizar":[{"partidaId":"P1","campos":{}}]}""").Resultado!.Cambios.Actualizar);

        Assert.False(a.Preguntas.Enviado);
        Assert.False(a.Ancho.Enviado);
    }

    [Theory]
    [InlineData("[]", "La entrada de aplicar_cambios debe ser un objeto.")]
    [InlineData("""{"agregar":[]}""", "respuesta debe tener de 1 a 600 caracteres.")]
    [InlineData("""{"respuesta":""}""", "respuesta debe tener de 1 a 600 caracteres.")]
    [InlineData("""{"respuesta":"ok","agregar":{}}""", "agregar, actualizar y eliminar deben ser listas de a lo más 20, 50 y 50 elementos.")]
    [InlineData("""{"respuesta":"ok","eliminar":"P1"}""", "agregar, actualizar y eliminar deben ser listas de a lo más 20, 50 y 50 elementos.")]
    [InlineData("""{"respuesta":"ok","agregar":[{"tipoPieza":"nave_espacial"}]}""", "Una partida de agregar no cumple el esquema.")]
    [InlineData("""{"respuesta":"ok","actualizar":[{"campos":{}}]}""", "Una operación de actualizar no cumple el esquema.")]
    [InlineData("""{"respuesta":"ok","actualizar":[{"partidaId":"P1"}]}""", "Una operación de actualizar no cumple el esquema.")]
    [InlineData("""{"respuesta":"ok","actualizar":["P1"]}""", "Una operación de actualizar no cumple el esquema.")]
    [InlineData("""{"respuesta":"ok","actualizar":[{"partidaId":"P1","campos":{"tipoPieza":"x"}}]}""", "Una operación de actualizar no cumple el esquema.")]
    [InlineData("""{"respuesta":"ok","actualizar":[{"partidaId":"P1","campos":{"cantidad":0}}]}""", "Una operación de actualizar no cumple el esquema.")]
    [InlineData("""{"respuesta":"ok","actualizar":[{"partidaId":"P1","campos":{"cantidad":1001}}]}""", "Una operación de actualizar no cumple el esquema.")]
    [InlineData("""{"respuesta":"ok","actualizar":[{"partidaId":"P1","campos":{"cantidad":"dos"}}]}""", "Una operación de actualizar no cumple el esquema.")]
    [InlineData("""{"respuesta":"ok","actualizar":[{"partidaId":"P1","campos":{"ancho":{"valor":1}}}]}""", "Una operación de actualizar no cumple el esquema.")]
    [InlineData("""{"respuesta":"ok","actualizar":[{"partidaId":"P1","campos":{"alto":"alto"}}]}""", "Una operación de actualizar no cumple el esquema.")]
    [InlineData("""{"respuesta":"ok","eliminar":[5]}""", "eliminar debe contener solo ids de partida.")]
    public void SalidasInvalidas_DescribenElError(string json, string esperado)
    {
        var (resultado, error) = Interpretar(json);

        Assert.Null(resultado);
        Assert.Equal(esperado, error);
    }

    [Fact]
    public void Limites_DeRespuestaListasEIds()
    {
        string Lista(int n, string elemento) => "[" + string.Join(",", Enumerable.Repeat(elemento, n)) + "]";

        Assert.NotNull(Interpretar($$"""{"respuesta":"{{new string('a', 600)}}"}""").Resultado);
        Assert.Null(Interpretar($$"""{"respuesta":"{{new string('a', 601)}}"}""").Resultado);
        Assert.NotNull(Interpretar($$"""{"respuesta":"ok","agregar":{{Lista(20, Partida)}}}""").Resultado);
        Assert.Null(Interpretar($$"""{"respuesta":"ok","agregar":{{Lista(21, Partida)}}}""").Resultado);
        Assert.NotNull(Interpretar($$"""{"respuesta":"ok","eliminar":{{Lista(50, "\"P1\"")}}}""").Resultado);
        Assert.Null(Interpretar($$"""{"respuesta":"ok","eliminar":{{Lista(51, "\"P1\"")}}}""").Resultado);
        var operacion = """{"partidaId":"P1","campos":{}}""";
        Assert.NotNull(Interpretar($$"""{"respuesta":"ok","actualizar":{{Lista(50, operacion)}}}""").Resultado);
        Assert.Null(Interpretar($$"""{"respuesta":"ok","actualizar":{{Lista(51, operacion)}}}""").Resultado);
        Assert.NotNull(Interpretar($$"""{"respuesta":"ok","eliminar":["{{new string('p', 80)}}"]}""").Resultado);
        Assert.Null(Interpretar($$"""{"respuesta":"ok","eliminar":["{{new string('p', 81)}}"]}""").Resultado);
        Assert.NotNull(Interpretar("""{"respuesta":"ok","actualizar":[{"partidaId":"P1","campos":{"cantidad":1000}}]}""").Resultado);
        Assert.NotNull(Interpretar("""{"respuesta":"ok","actualizar":[{"partidaId":"P1","campos":{"cantidad":1}}]}""").Resultado);
    }

    [Fact]
    public void NotasYPreguntas_SeRecortan()
    {
        var notas = new string('n', 600);
        var preguntas = string.Join(",", Enumerable.Range(0, 12).Select(i => $"\"p{i}\""));
        var (resultado, _) = Interpretar($$$"""
            {"respuesta":"ok","actualizar":[{"partidaId":"P1","campos":{"notas":"{{{notas}}}","preguntas":[{{{preguntas}}}]}}]}
            """);

        var a = Assert.Single(resultado!.Cambios.Actualizar);
        Assert.True(a.Notas.Valor!.Length < 600);
        Assert.Equal(10, a.Preguntas.Valor.Count);
        var negativa = Assert.Single(Interpretar("""{"respuesta":"ok","actualizar":[{"partidaId":"P1","campos":{"ancho":{"valor":-1,"unidad":"m"}}}]}""").Resultado!.Cambios.Actualizar);
        Assert.True(negativa.Ancho.Enviado);
        Assert.Null(negativa.Ancho.Valor);
        Assert.Null(Assert.Single(Interpretar("""{"respuesta":"ok","actualizar":[{"partidaId":"P1","campos":{"notas":5}}]}""").Resultado!.Cambios.Actualizar).Notas.Valor);
    }
}
