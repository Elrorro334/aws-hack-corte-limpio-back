using Amazon.CDK.AWS.APIGateway;

namespace CorteLimpio.Infra.Constructos;

internal static class ModelosSolicitud
{
    private const string PatronFecha = "^[0-9]{4}-[0-9]{2}-[0-9]{2}$";

    private static readonly string[] TiposPieza = ["ventana_corrediza", "ventana_fija", "puerta_abatible", "cancel_bano", "vitrina"];

    public static JsonSchema GenerarBorrador() => new()
    {
        Schema = JsonSchemaVersion.DRAFT4,
        Type = JsonSchemaType.OBJECT,
        Required = ["descripcion"],
        AdditionalProperties = false,
        Properties = new Dictionary<string, IJsonSchema>
        {
            ["descripcion"] = new JsonSchema { Type = JsonSchemaType.STRING, MinLength = 1, MaxLength = 2000 },
            ["cliente"] = new JsonSchema { Type = JsonSchemaType.STRING, MaxLength = 120 }
        }
    };

    public static JsonSchema ActualizarPartidas()
    {
        static JsonSchema Nulo(JsonSchemaType tipo, double? maximo = null, double? minimo = null) => new()
        {
            Type = new[] { tipo, JsonSchemaType.NULL },
            MaxLength = tipo == JsonSchemaType.STRING ? maximo : null,
            Minimum = minimo
        };

        return new JsonSchema
        {
            Schema = JsonSchemaVersion.DRAFT4,
            Type = JsonSchemaType.OBJECT,
            Required = ["partidas"],
            AdditionalProperties = false,
            Properties = new Dictionary<string, IJsonSchema>
            {
                ["partidas"] = new JsonSchema
                {
                    Type = JsonSchemaType.ARRAY,
                    MinItems = 1,
                    MaxItems = 50,
                    Items = new JsonSchema
                    {
                        Type = JsonSchemaType.OBJECT,
                        Required = ["tipoPieza", "cantidad"],
                        AdditionalProperties = false,
                        Properties = new Dictionary<string, IJsonSchema>
                        {
                            ["id"] = Nulo(JsonSchemaType.STRING, 80),
                            ["tipoPieza"] = new JsonSchema { Type = JsonSchemaType.STRING, Enum = TiposPieza },
                            ["anchoMm"] = Nulo(JsonSchemaType.INTEGER, minimo: 1),
                            ["altoMm"] = Nulo(JsonSchemaType.INTEGER, minimo: 1),
                            ["cantidad"] = new JsonSchema { Type = JsonSchemaType.INTEGER, Minimum = 1 },
                            ["lineaAluminio"] = Nulo(JsonSchemaType.STRING, 80),
                            ["acabado"] = Nulo(JsonSchemaType.STRING, 80),
                            ["vidrio"] = Nulo(JsonSchemaType.STRING, 80),
                            ["notas"] = Nulo(JsonSchemaType.STRING, 500)
                        }
                    }
                }
            }
        };
    }

    public static JsonSchema BuscarCotizaciones() => new()
    {
        Schema = JsonSchemaVersion.DRAFT4,
        Type = JsonSchemaType.OBJECT,
        AdditionalProperties = false,
        Properties = new Dictionary<string, IJsonSchema>
        {
            ["q"] = new JsonSchema { Type = JsonSchemaType.STRING, MinLength = 2, MaxLength = 80 },
            ["estado"] = new JsonSchema { Type = JsonSchemaType.STRING, Enum = ["todas", "completas", "por_completar"] },
            ["desde"] = new JsonSchema { Type = JsonSchemaType.STRING, Pattern = PatronFecha },
            ["hasta"] = new JsonSchema { Type = JsonSchemaType.STRING, Pattern = PatronFecha },
            ["archivadas"] = new JsonSchema { Type = JsonSchemaType.BOOLEAN },
            ["limite"] = new JsonSchema { Type = JsonSchemaType.INTEGER, Minimum = 1, Maximum = 50 },
            ["cursor"] = new JsonSchema { Type = JsonSchemaType.STRING, MaxLength = 160, Pattern = "^[A-Za-z0-9_-]+$" }
        }
    };

    public static JsonSchema CambiarArchivo() => new()
    {
        Schema = JsonSchemaVersion.DRAFT4,
        Type = JsonSchemaType.OBJECT,
        Required = ["archivada"],
        AdditionalProperties = false,
        Properties = new Dictionary<string, IJsonSchema>
        {
            ["archivada"] = new JsonSchema { Type = JsonSchemaType.BOOLEAN }
        }
    };
}
