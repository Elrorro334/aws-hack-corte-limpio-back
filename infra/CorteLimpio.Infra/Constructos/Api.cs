using Amazon.CDK;
using Amazon.CDK.AWS.APIGateway;
using Amazon.CDK.AWS.IAM;
using Amazon.CDK.AWS.KMS;
using Amazon.CDK.AWS.Lambda;
using Amazon.CDK.AWS.Logs;
using Constructs;

namespace CorteLimpio.Infra.Constructos;

public sealed class Api : Construct
{
    public const double LimiteTasa = 20;
    public const double LimiteRafaga = 40;

    public Api(Construct scope, string id, ConfiguracionStack configuracion, Datos datos, Copiloto copiloto, IKey llave)
        : base(scope, id)
    {
        ArgumentNullException.ThrowIfNull(configuracion);
        ArgumentNullException.ThrowIfNull(datos);
        ArgumentNullException.ThrowIfNull(copiloto);

        if (configuracion.CorsOrigins.Count == 0)
        {
            throw new ArgumentException("Se requiere al menos un origen CORS.", nameof(configuracion));
        }

        var logsFuncion = new LogGroup(this, "LogsFuncion", new LogGroupProps
        {
            Retention = RetentionDays.ONE_WEEK,
            EncryptionKey = llave,
            RemovalPolicy = RemovalPolicy.DESTROY
        });

        Funcion = new Function(this, "Funcion", new FunctionProps
        {
            Runtime = Runtime.DOTNET_10,
            Architecture = Architecture.ARM_64,
            Handler = "CorteLimpio.Api",
            Code = Code.FromAsset(configuracion.RutaCodigoLambda),
            MemorySize = 1024,
            Timeout = Duration.Seconds(20),
            ReservedConcurrentExecutions = configuracion.ConcurrenciaReservada,
            LogGroup = logsFuncion,
            LoggingFormat = LoggingFormat.JSON,
            Description = "Corte Limpio: API de cotización",
            Environment = new Dictionary<string, string>
            {
                ["ASPNETCORE_ENVIRONMENT"] = "Production",
                ["BEDROCK_MODEL_ID"] = copiloto.ModeloId,
                ["TABLE_NAME"] = datos.Principal.TableName,
                ["CACHE_TABLE_NAME"] = datos.Cache.TableName,
                ["IVA_TASA"] = configuracion.IvaTasa,
                ["CORS_ORIGINS"] = string.Join(',', configuracion.CorsOrigins)
            }
        });

        Funcion.AddToRolePolicy(new PolicyStatement(new PolicyStatementProps
        {
            Sid = "LeerYEscribirTablas",
            Actions =
            [
                "dynamodb:GetItem",
                "dynamodb:PutItem",
                "dynamodb:UpdateItem",
                "dynamodb:DeleteItem",
                "dynamodb:Query",
                "dynamodb:ConditionCheckItem"
            ],
            Resources = [datos.Principal.TableArn, datos.Cache.TableArn]
        }));
        Funcion.AddToRolePolicy(new PolicyStatement(new PolicyStatementProps
        {
            Sid = "CifrarConLlaveDelProyecto",
            Actions = ["kms:Decrypt", "kms:Encrypt", "kms:GenerateDataKey", "kms:DescribeKey"],
            Resources = [llave.KeyArn]
        }));
        Funcion.AddToRolePolicy(copiloto.Permiso);

        var logsAcceso = new LogGroup(this, "LogsAcceso", new LogGroupProps
        {
            Retention = RetentionDays.ONE_WEEK,
            EncryptionKey = llave,
            RemovalPolicy = RemovalPolicy.DESTROY
        });

        RestApi = new RestApi(this, "RestApi", new RestApiProps
        {
            RestApiName = "corte-limpio",
            Description = "Corte Limpio: copiloto de cotización",
            EndpointTypes = [EndpointType.REGIONAL],
            DisableExecuteApiEndpoint = false,
            CloudWatchRole = false,
            DeployOptions = new StageOptions
            {
                StageName = "v1",
                ThrottlingRateLimit = LimiteTasa,
                ThrottlingBurstLimit = LimiteRafaga,
                AccessLogDestination = new LogGroupLogDestination(logsAcceso),
                AccessLogFormat = AccessLogFormat.JsonWithStandardFields(new JsonWithStandardFieldProps
                {
                    Caller = false,
                    HttpMethod = true,
                    Ip = true,
                    Protocol = true,
                    RequestTime = true,
                    ResourcePath = true,
                    ResponseLength = true,
                    Status = true,
                    User = false
                })
            },
            DefaultCorsPreflightOptions = new CorsOptions
            {
                AllowOrigins = [.. configuracion.CorsOrigins],
                AllowMethods = ["GET", "POST", "PUT"],
                AllowHeaders = ["Authorization", "Content-Type", "Idempotency-Key"],
                MaxAge = Duration.Hours(1)
            }
        });

        var validadorCuerpo = new RequestValidator(this, "ValidadorCuerpo", new RequestValidatorProps
        {
            RestApi = RestApi,
            ValidateRequestBody = true,
            ValidateRequestParameters = true
        });

        var integracion = new LambdaIntegration(Funcion, new LambdaIntegrationOptions { Proxy = true });
        var raiz = RestApi.Root.AddResource("v1");

        raiz.AddResource("salud").AddMethod("GET", integracion);
        raiz.AddResource("catalogo").AddMethod("GET", integracion);

        var cotizaciones = raiz.AddResource("cotizaciones");
        cotizaciones.AddResource("borradores").AddMethod("POST", integracion, new MethodOptions
        {
            RequestValidator = validadorCuerpo,
            RequestModels = new Dictionary<string, IModel>
            {
                ["application/json"] = RestApi.AddModel("GenerarBorradorSolicitud", new ModelOptions
                {
                    ContentType = "application/json",
                    ModelName = "GenerarBorradorSolicitud",
                    Schema = ModelosSolicitud.GenerarBorrador()
                })
            }
        });

        var cotizacion = cotizaciones.AddResource("{id}");
        cotizacion.AddMethod("GET", integracion);
        cotizacion.AddResource("partidas").AddMethod("PUT", integracion, new MethodOptions
        {
            RequestValidator = validadorCuerpo,
            RequestModels = new Dictionary<string, IModel>
            {
                ["application/json"] = RestApi.AddModel("ActualizarPartidasSolicitud", new ModelOptions
                {
                    ContentType = "application/json",
                    ModelName = "ActualizarPartidasSolicitud",
                    Schema = ModelosSolicitud.ActualizarPartidas()
                })
            }
        });

        var encabezadosCors = new Dictionary<string, string>
        {
            ["Access-Control-Allow-Origin"] = $"'{configuracion.CorsOrigins[0]}'",
            ["Vary"] = "'Origin'"
        };

        RestApi.AddGatewayResponse("CuerpoInvalido", new GatewayResponseOptions
        {
            Type = ResponseType_.BAD_REQUEST_BODY,
            StatusCode = "400",
            ResponseHeaders = encabezadosCors,
            Templates = new Dictionary<string, string>
            {
                ["application/json"] = PlantillaCuerpoInvalido
            }
        });

        RestApi.AddGatewayResponse("LimiteExcedido", new GatewayResponseOptions
        {
            Type = ResponseType_.THROTTLED,
            StatusCode = "429",
            ResponseHeaders = encabezadosCors,
            Templates = new Dictionary<string, string>
            {
                ["application/json"] = Plantilla("LIMITE_EXCEDIDO", "Demasiadas solicitudes. Intenta más tarde.")
            }
        });

        RestApi.AddGatewayResponse("ErrorInterno", new GatewayResponseOptions
        {
            Type = ResponseType_.DEFAULT_5XX,
            ResponseHeaders = encabezadosCors,
            Templates = new Dictionary<string, string>
            {
                ["application/json"] = Plantilla("ERROR_INTERNO", "Ocurrió un error inesperado. Intenta de nuevo.")
            }
        });
    }

    public const string PlantillaCuerpoInvalido =
        """#if($context.resourcePath.endsWith("/partidas")){"codigo":"PARTIDAS_INVALIDAS","mensaje":"Las partidas enviadas no tienen el formato esperado.","solicitudId":"$context.requestId"}#else{"codigo":"DESCRIPCION_INVALIDA","mensaje":"La descripción debe tener entre 1 y 2000 caracteres.","solicitudId":"$context.requestId"}#end""";

    private static string Plantilla(string codigo, string mensaje) =>
        $$"""{"codigo":"{{codigo}}","mensaje":"{{mensaje}}","solicitudId":"$context.requestId"}""";

    public Function Funcion { get; }

    public RestApi RestApi { get; }
}
