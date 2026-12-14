using Amazon.CDK.AWS.APIGateway;

namespace CorteLimpio.Infra.Constructos;

internal static class ModelosSolicitud
{
    private const string Imagenes = "imagenes";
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
            // Spec 008: vacía solo cuando trae imágenes; la regla completa la aplica la aplicación.
            ["descripcion"] = new JsonSchema { Type = JsonSchemaType.STRING, MinLength = 0, MaxLength = 2000 },
            ["cliente"] = new JsonSchema { Type = JsonSchemaType.STRING, MaxLength = 120 },
            [Imagenes] = IdsCarga()
        }
    };

    /// <summary>Hasta 3 ids de carga ULID sin repetir (spec 008).</summary>
    public static JsonSchema IdsCarga() => new()
    {
        Type = JsonSchemaType.ARRAY,
        MaxItems = 3,
        UniqueItems = true,
        Items = new JsonSchema { Type = JsonSchemaType.STRING, Pattern = "^[0-9A-HJKMNP-TV-Z]{26}$" }
    };

    public static JsonSchema EnviarMensaje() => new()
    {
        Schema = JsonSchemaVersion.DRAFT4,
        Type = JsonSchemaType.OBJECT,
        AdditionalProperties = false,
        Properties = new Dictionary<string, IJsonSchema>
        {
            ["texto"] = new JsonSchema { Type = JsonSchemaType.STRING, MaxLength = 2000 },
            [Imagenes] = IdsCarga()
        }
    };

    public static JsonSchema SolicitarCargas() => new()
    {
        Schema = JsonSchemaVersion.DRAFT4,
        Type = JsonSchemaType.OBJECT,
        Required = [Imagenes],
        AdditionalProperties = false,
        Properties = new Dictionary<string, IJsonSchema>
        {
            [Imagenes] = new JsonSchema
            {
                Type = JsonSchemaType.ARRAY,
                MinItems = 1,
                MaxItems = 3,
                Items = new JsonSchema
                {
                    Type = JsonSchemaType.OBJECT,
                    Required = ["tipo", "bytes"],
                    AdditionalProperties = false,
                    Properties = new Dictionary<string, IJsonSchema>
                    {
                        ["tipo"] = new JsonSchema { Type = JsonSchemaType.STRING, Enum = ["image/jpeg", "image/png", "image/webp"] },
                        ["bytes"] = new JsonSchema { Type = JsonSchemaType.INTEGER, Minimum = 1, Maximum = 1572864 }
                    }
                }
            }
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

    private static readonly string[] Categorias = ["vidrio", "perfil", "mano_obra"];

    // Las reglas finas (caracteres permitidos, 2 decimales, porcentaje distinto de 0) las valida
    // la aplicación: draft-04 de API Gateway no tiene not/const y multipleOf con flotantes
    // rechazaría precios válidos (NFR-006-03).
    private static JsonSchema Precio() => new() { Type = JsonSchemaType.NUMBER, Minimum = 0.01, Maximum = 999999.99 };

    private static JsonSchema Texto(double minimo, double maximo) => new()
    {
        Type = JsonSchemaType.STRING,
        MinLength = minimo,
        MaxLength = maximo
    };

    public static JsonSchema CrearMaterial() => new()
    {
        Schema = JsonSchemaVersion.DRAFT4,
        Type = JsonSchemaType.OBJECT,
        Required = ["categoria", "precioUnitario"],
        AdditionalProperties = false,
        Properties = new Dictionary<string, IJsonSchema>
        {
            ["categoria"] = new JsonSchema { Type = JsonSchemaType.STRING, Enum = Categorias },
            ["nombre"] = Texto(2, 60),
            ["linea"] = Texto(1, 40),
            ["acabado"] = Texto(1, 40),
            ["precioUnitario"] = Precio()
        }
    };

    public static JsonSchema ActualizarMaterial() => new()
    {
        Schema = JsonSchemaVersion.DRAFT4,
        Type = JsonSchemaType.OBJECT,
        MinProperties = 1,
        AdditionalProperties = false,
        Properties = new Dictionary<string, IJsonSchema>
        {
            ["precioUnitario"] = Precio(),
            ["activo"] = new JsonSchema { Type = JsonSchemaType.BOOLEAN },
            ["nombre"] = Texto(2, 60),
            ["linea"] = Texto(1, 40),
            ["acabado"] = Texto(1, 40)
        }
    };

    public static JsonSchema AjusteMasivo() => new()
    {
        Schema = JsonSchemaVersion.DRAFT4,
        Type = JsonSchemaType.OBJECT,
        Required = ["categoria", "porcentaje"],
        AdditionalProperties = false,
        Properties = new Dictionary<string, IJsonSchema>
        {
            ["categoria"] = new JsonSchema { Type = JsonSchemaType.STRING, Enum = Categorias },
            ["porcentaje"] = new JsonSchema { Type = JsonSchemaType.NUMBER, Minimum = -50, Maximum = 100 }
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

    // Spec 007: el contenido fino (teléfono, correo, marcadores de la plantilla, caracteres de control)
    // lo valida el dominio; aquí solo tipos, longitudes y que no haya campos extra.
    public static JsonSchema GuardarPerfil() => new()
    {
        Schema = JsonSchemaVersion.DRAFT4,
        Type = JsonSchemaType.OBJECT,
        Required = ["nombreTaller"],
        AdditionalProperties = false,
        Properties = new Dictionary<string, IJsonSchema>
        {
            ["nombreTaller"] = Texto(2, 80),
            ["telefono"] = new JsonSchema { Type = JsonSchemaType.STRING, Pattern = "^[0-9]{10}$" },
            ["correo"] = Texto(3, 120),
            ["ciudad"] = Texto(1, 60),
            ["vigenciaDias"] = new JsonSchema { Type = JsonSchemaType.INTEGER, Minimum = 1, Maximum = 90 },
            ["condiciones"] = Texto(1, 600),
            ["plantillaMensaje"] = Texto(1, 600)
        }
    };

    public static JsonSchema CambiarCliente() => new()
    {
        Schema = JsonSchemaVersion.DRAFT4,
        Type = JsonSchemaType.OBJECT,
        Required = ["cliente"],
        AdditionalProperties = false,
        Properties = new Dictionary<string, IJsonSchema>
        {
            ["cliente"] = Texto(1, 120)
        }
    };
}
