using Amazon.CDK;
using Amazon.CDK.AWS.APIGateway;
using Amazon.CDK.AWS.IAM;
using Amazon.CDK.AWS.KMS;
using Amazon.CDK.AWS.Lambda;
using Amazon.CDK.AWS.SSM;
using Amazon.CDK.AWS.Logs;
using Constructs;

namespace CorteLimpio.Infra.Constructos;

public sealed class Api : Construct
{
    private const string Json = "application/json";
    public const string Etapa = "api";

    public const double LimiteTasa = 20;
    public const double LimiteRafaga = 40;

    private static readonly string[] ParticionesDeUsuario = ["USR#*"];
    private static readonly string[] ParticionesPublicas = ["COMP#*"];

    public Api(Construct scope, string id, ConfiguracionStack configuracion, Datos datos, Copiloto copiloto, IKey llave, Identidad identidad, Cargas cargas)
        : base(scope, id)
    {
        ArgumentNullException.ThrowIfNull(configuracion);
        ArgumentNullException.ThrowIfNull(datos);
        ArgumentNullException.ThrowIfNull(copiloto);
        ArgumentNullException.ThrowIfNull(identidad);

        if (configuracion.CorsOrigins.Count == 0)
        {
            throw new ArgumentException("Se requiere al menos un origen CORS.", nameof(configuracion));
        }

        LogsFuncion = new LogGroup(this, "LogsFuncion", new LogGroupProps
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
            // NFR-008-11: 22 s de Bedrock con imágenes más lectura de S3; menor que los 29 s de API Gateway.
            Timeout = Duration.Seconds(28),
            ReservedConcurrentExecutions = configuracion.ConcurrenciaReservada,
            LogGroup = LogsFuncion,
            LoggingFormat = LoggingFormat.JSON,
            Description = "Corte Limpio: API de cotización",
            Environment = new Dictionary<string, string>
            {
                ["ASPNETCORE_ENVIRONMENT"] = "Production",
                ["CONFIG_SSM_PATH"] = configuracion.RutaParametros
            }
        });

        Funcion.AddToRolePolicy(new PolicyStatement(new PolicyStatementProps
        {
            Sid = "LeerTablaPrincipal",
            Actions = ["dynamodb:GetItem", "dynamodb:Query"],
            Resources = [datos.Principal.TableArn]
        }));
        // NFR-006-14: toda escritura en la tabla principal queda acotada a particiones USR#,
        // así la Lambda nunca puede modificar el catálogo base (PK=CATALOGO).
        Funcion.AddToRolePolicy(new PolicyStatement(new PolicyStatementProps
        {
            Sid = "EscribirSoloParticionesDeUsuario",
            Actions =
            [
                "dynamodb:PutItem",
                "dynamodb:UpdateItem",
                "dynamodb:DeleteItem",
                "dynamodb:BatchWriteItem",
                "dynamodb:ConditionCheckItem"
            ],
            Resources = [datos.Principal.TableArn],
            Conditions = new Dictionary<string, object>
            {
                ["ForAllValues:StringLike"] = new Dictionary<string, object>
                {
                    ["dynamodb:LeadingKeys"] = ParticionesDeUsuario
                }
            }
        }));
        // NFR-007-09: el enlace público vive en COMP#<sha256(token)>; la Lambda solo escribe esas
        // particiones con acciones de un ítem (sin BatchWriteItem), dentro de las transacciones de compartir.
        Funcion.AddToRolePolicy(new PolicyStatement(new PolicyStatementProps
        {
            Sid = "EscribirSoloEnlacesPublicos",
            Actions =
            [
                "dynamodb:PutItem",
                "dynamodb:UpdateItem",
                "dynamodb:DeleteItem",
                "dynamodb:ConditionCheckItem"
            ],
            Resources = [datos.Principal.TableArn],
            Conditions = new Dictionary<string, object>
            {
                ["ForAllValues:StringLike"] = new Dictionary<string, object>
                {
                    ["dynamodb:LeadingKeys"] = ParticionesPublicas
                }
            }
        }));
        Funcion.AddToRolePolicy(new PolicyStatement(new PolicyStatementProps
        {
            Sid = "LeerYEscribirCache",
            Actions =
            [
                "dynamodb:GetItem",
                "dynamodb:PutItem",
                "dynamodb:UpdateItem",
                "dynamodb:DeleteItem",
                "dynamodb:Query",
                "dynamodb:ConditionCheckItem"
            ],
            Resources = [datos.Cache.TableArn]
        }));
        Funcion.AddToRolePolicy(new PolicyStatement(new PolicyStatementProps
        {
            Sid = "CifrarConLlaveDelProyecto",
            Actions = ["kms:Decrypt", "kms:Encrypt", "kms:GenerateDataKey", "kms:DescribeKey"],
            Resources = [llave.KeyArn]
        }));
        Funcion.AddToRolePolicy(new PolicyStatement(new PolicyStatementProps
        {
            Sid = "CargasTemporalesDeImagenes",
            Actions = ["s3:PutObject", "s3:GetObject", "s3:DeleteObject"],
            Resources = [cargas.Bucket.ArnForObjects(Cargas.Prefijo + "*")]
        }));
        Funcion.AddToRolePolicy(new PolicyStatement(new PolicyStatementProps
        {
            Sid = "CifrarCargasViaS3",
            Actions = ["kms:GenerateDataKey", "kms:Decrypt"],
            Resources = [llave.KeyArn],
            Conditions = new Dictionary<string, object>
            {
                ["StringEquals"] = new Dictionary<string, object> { ["kms:ViaService"] = $"s3.{Stack.Of(this).Region}.amazonaws.com" }
            }
        }));
        var valores = new Dictionary<string, string>
        {
            ["CARGAS_BUCKET"] = cargas.Bucket.BucketName,
            ["CARGAS_KMS_KEY_ID"] = llave.KeyArn,
            ["BEDROCK_MODEL_ID"] = copiloto.ModeloId,
            ["TABLE_NAME"] = datos.Principal.TableName,
            ["CACHE_TABLE_NAME"] = datos.Cache.TableName,
            ["IVA_TASA"] = configuracion.IvaTasa,
            ["CORS_ORIGINS"] = string.Join(',', configuracion.CorsOrigins),
            ["CUOTA_BORRADORES_POR_HORA"] = configuracion.CuotaBorradoresPorHora.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["BEDROCK_GUARDRAIL_ID"] = copiloto.GuardrailId,
            ["BEDROCK_GUARDRAIL_VERSION"] = copiloto.GuardrailVersion,
            ["COGNITO_AUTHORITY"] = identidad.Emisor,
            ["COGNITO_CLIENT_ID"] = identidad.Cliente.UserPoolClientId
        };

        foreach (var (clave, valor) in valores)
        {
            var parametro = new StringParameter(this, $"Parametro{clave}", new StringParameterProps
            {
                ParameterName = $"{configuracion.RutaParametros}/{clave}",
                StringValue = valor,
                Tier = ParameterTier.STANDARD,
                Description = "Configuración de la API de Corte Limpio."
            });
            Funcion.Node.AddDependency(parametro);
        }

        var stack = Stack.Of(this);
        Funcion.AddToRolePolicy(new PolicyStatement(new PolicyStatementProps
        {
            Sid = "LeerConfiguracionSsm",
            Actions = ["ssm:GetParametersByPath"],
            Resources = [$"arn:{stack.Partition}:ssm:{stack.Region}:{stack.Account}:parameter{configuracion.RutaParametros}"]
        }));

        Funcion.AddToRolePolicy(copiloto.Permiso);
        Funcion.AddToRolePolicy(copiloto.PermisoGuardrail);

        var logsAcceso = new LogGroup(this, "LogsAcceso", new LogGroupProps
        {
            Retention = RetentionDays.ONE_WEEK,
            EncryptionKey = llave,
            RemovalPolicy = RemovalPolicy.DESTROY
        });

        var rolLogsApi = new Role(this, "RolLogsApiGateway", new RoleProps
        {
            AssumedBy = new ServicePrincipal("apigateway.amazonaws.com"),
            Description = "Rol de CloudWatch de API Gateway para la cuenta; solo lo asume el servicio API Gateway.",
            ManagedPolicies = [ManagedPolicy.FromAwsManagedPolicyName("service-role/AmazonAPIGatewayPushToCloudWatchLogs")]
        });

        CuentaApiGateway = new CfnAccount(this, "CuentaApiGateway", new CfnAccountProps
        {
            CloudWatchRoleArn = rolLogsApi.RoleArn
        });
        CuentaApiGateway.Node.AddDependency(rolLogsApi);

        RestApi = new RestApi(this, "RestApi", new RestApiProps
        {
            RestApiName = "corte-limpio",
            Description = "Corte Limpio: copiloto de cotización",
            EndpointTypes = [EndpointType.REGIONAL],
            DisableExecuteApiEndpoint = false,
            CloudWatchRole = false,
            DeployOptions = new StageOptions
            {
                StageName = Etapa,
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
        RestApi.DeploymentStage.Node.AddDependency(CuentaApiGateway);

        var validadorCuerpo = new RequestValidator(this, "ValidadorCuerpo", new RequestValidatorProps
        {
            RestApi = RestApi,
            ValidateRequestBody = true,
            ValidateRequestParameters = true
        });

        var autorizador = new CognitoUserPoolsAuthorizer(this, "Autorizador", new CognitoUserPoolsAuthorizerProps
        {
            CognitoUserPools = [identidad.UserPool],
            IdentitySource = "method.request.header.Authorization",
            ResultsCacheTtl = Duration.Minutes(5)
        });

        var protegido = new MethodOptions
        {
            AuthorizationType = AuthorizationType.COGNITO,
            Authorizer = autorizador,
            AuthorizationScopes = ["openid"]
        };

        MethodOptions ProtegidoCon(MethodOptions extra) => new()
        {
            AuthorizationType = protegido.AuthorizationType,
            Authorizer = protegido.Authorizer,
            AuthorizationScopes = protegido.AuthorizationScopes,
            RequestValidator = extra.RequestValidator,
            RequestModels = extra.RequestModels,
            RequestParameters = extra.RequestParameters
        };

        // Integración proxy con un solo permiso de invocación para toda la API, acotado a esta REST API y a su
        // etapa. LambdaIntegration agrega un permiso por método y la política de recursos de la Lambda (límite
        // de 20 480 bytes) ya no admitía las rutas de la spec 008; CloudFormation además crea los permisos
        // nuevos antes de borrar los viejos, así que reducirlos por método no cabía en un solo despliegue.
        var integracion = new Integration(new IntegrationProps
        {
            Type = IntegrationType.AWS_PROXY,
            IntegrationHttpMethod = "POST",
            Uri = $"arn:{Aws.PARTITION}:apigateway:{Stack.Of(this).Region}:lambda:path/2015-03-31/functions/{Funcion.FunctionArn}/invocations"
        });
        Funcion.AddPermission("InvocacionApi", new Permission
        {
            Principal = new ServicePrincipal("apigateway.amazonaws.com"),
            Action = "lambda:InvokeFunction",
            SourceArn = RestApi.ArnForExecuteApi("*", "/*", Etapa)
        });
        var raiz = RestApi.Root.AddResource("v1");

        raiz.AddResource("salud").AddMethod("GET", integracion);
        var catalogo = raiz.AddResource("catalogo");
        catalogo.AddMethod("GET", integracion, protegido);
        catalogo.AddResource("personal").AddMethod("GET", integracion, protegido);

        IModel Modelo(string nombre, JsonSchema esquema) => RestApi.AddModel(nombre, new ModelOptions
        {
            ContentType = Json,
            ModelName = nombre,
            Schema = esquema
        });

        var materiales = catalogo.AddResource("materiales");
        materiales.AddMethod("POST", integracion, ProtegidoCon(new MethodOptions
        {
            RequestValidator = validadorCuerpo,
            RequestModels = new Dictionary<string, IModel> { [Json] = Modelo("CrearMaterialSolicitud", ModelosSolicitud.CrearMaterial()) }
        }));
        var material = materiales.AddResource("{categoria}").AddResource("{clave}");
        var parametrosMaterial = new Dictionary<string, bool>
        {
            ["method.request.path.categoria"] = true,
            ["method.request.path.clave"] = true
        };
        material.AddMethod("PUT", integracion, ProtegidoCon(new MethodOptions
        {
            RequestValidator = validadorCuerpo,
            RequestParameters = parametrosMaterial,
            RequestModels = new Dictionary<string, IModel> { [Json] = Modelo("ActualizarMaterialSolicitud", ModelosSolicitud.ActualizarMaterial()) }
        }));
        material.AddMethod("DELETE", integracion, ProtegidoCon(new MethodOptions { RequestParameters = parametrosMaterial }));
        catalogo.AddResource("ajustes-masivos").AddMethod("POST", integracion, ProtegidoCon(new MethodOptions
        {
            RequestValidator = validadorCuerpo,
            RequestModels = new Dictionary<string, IModel> { [Json] = Modelo("AjusteMasivoSolicitud", ModelosSolicitud.AjusteMasivo()) }
        }));

        var cotizaciones = raiz.AddResource("cotizaciones");
        cotizaciones.AddMethod("GET", integracion, ProtegidoCon(new MethodOptions
        {
            RequestParameters = new Dictionary<string, bool>
            {
                ["method.request.querystring.limite"] = false,
                ["method.request.querystring.cursor"] = false,
                ["method.request.querystring.archivadas"] = false
            }
        }));
        cotizaciones.AddResource("borradores").AddMethod("POST", integracion, ProtegidoCon(new MethodOptions
        {
            RequestValidator = validadorCuerpo,
            RequestModels = new Dictionary<string, IModel>
            {
                [Json] = RestApi.AddModel("GenerarBorradorSolicitud", new ModelOptions
                {
                    ContentType = Json,
                    ModelName = "GenerarBorradorSolicitud",
                    Schema = ModelosSolicitud.GenerarBorrador()
                })
            }
        }));

        cotizaciones.AddResource("busquedas").AddMethod("POST", integracion, ProtegidoCon(new MethodOptions
        {
            RequestValidator = validadorCuerpo,
            RequestModels = new Dictionary<string, IModel>
            {
                [Json] = RestApi.AddModel("BuscarCotizacionesSolicitud", new ModelOptions
                {
                    ContentType = Json,
                    ModelName = "BuscarCotizacionesSolicitud",
                    Schema = ModelosSolicitud.BuscarCotizaciones()
                })
            }
        }));
        cotizaciones.AddResource("resumen").AddMethod("GET", integracion, protegido);

        var cotizacion = cotizaciones.AddResource("{id}");
        cotizacion.AddMethod("GET", integracion, protegido);
        cotizacion.AddResource("partidas").AddMethod("PUT", integracion, ProtegidoCon(new MethodOptions
        {
            RequestValidator = validadorCuerpo,
            RequestModels = new Dictionary<string, IModel>
            {
                [Json] = RestApi.AddModel("ActualizarPartidasSolicitud", new ModelOptions
                {
                    ContentType = Json,
                    ModelName = "ActualizarPartidasSolicitud",
                    Schema = ModelosSolicitud.ActualizarPartidas()
                })
            }
        }));
        cotizacion.AddResource("archivo").AddMethod("PUT", integracion, ProtegidoCon(new MethodOptions
        {
            RequestValidator = validadorCuerpo,
            RequestModels = new Dictionary<string, IModel>
            {
                [Json] = RestApi.AddModel("CambiarArchivoSolicitud", new ModelOptions
                {
                    ContentType = Json,
                    ModelName = "CambiarArchivoSolicitud",
                    Schema = ModelosSolicitud.CambiarArchivo()
                })
            }
        }));

        cotizacion.AddResource("cliente").AddMethod("PUT", integracion, ProtegidoCon(new MethodOptions
        {
            RequestValidator = validadorCuerpo,
            RequestModels = new Dictionary<string, IModel> { [Json] = Modelo("CambiarClienteSolicitud", ModelosSolicitud.CambiarCliente()) }
        }));
        // El cuerpo de PUT compartido es opcional; lo valida la API con límite de 1 KB (FR-007-06, 13).
        var mensajes = cotizacion.AddResource("mensajes");
        mensajes.AddMethod("GET", integracion, protegido);
        mensajes.AddMethod("POST", integracion, ProtegidoCon(new MethodOptions
        {
            RequestValidator = validadorCuerpo,
            RequestParameters = new Dictionary<string, bool> { ["method.request.header.Idempotency-Key"] = true },
            RequestModels = new Dictionary<string, IModel> { [Json] = Modelo("EnviarMensajeSolicitud", ModelosSolicitud.EnviarMensaje()) }
        }));

        var compartido = cotizacion.AddResource("compartido");
        compartido.AddMethod("GET", integracion, protegido);
        compartido.AddMethod("PUT", integracion, protegido);
        compartido.AddMethod("DELETE", integracion, protegido);

        raiz.AddResource("cargas").AddResource("imagenes").AddMethod("POST", integracion, ProtegidoCon(new MethodOptions
        {
            RequestValidator = validadorCuerpo,
            RequestModels = new Dictionary<string, IModel> { [Json] = Modelo("SolicitarCargasSolicitud", ModelosSolicitud.SolicitarCargas()) }
        }));

        var perfil = raiz.AddResource("perfil");
        perfil.AddMethod("GET", integracion, protegido);
        perfil.AddMethod("PUT", integracion, ProtegidoCon(new MethodOptions
        {
            RequestValidator = validadorCuerpo,
            RequestModels = new Dictionary<string, IModel> { [Json] = Modelo("GuardarPerfilSolicitud", ModelosSolicitud.GuardarPerfil()) }
        }));

        // NFR-007-03: única ruta anónima además de la salud. Recurso raíz aparte para que ningún
        // parámetro de /cotizaciones la tape; el WAF le aplica además la regla TasaPublica.
        raiz.AddResource("publico").AddResource("cotizaciones").AddResource("{token}").AddMethod("GET", integracion, new MethodOptions
        {
            RequestParameters = new Dictionary<string, bool> { ["method.request.path.token"] = true }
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
                [Json] = PlantillaCuerpoInvalido
            }
        });

        RestApi.AddGatewayResponse("NoAutenticado", new GatewayResponseOptions
        {
            Type = ResponseType_.UNAUTHORIZED,
            StatusCode = "401",
            ResponseHeaders = encabezadosCors,
            Templates = new Dictionary<string, string>
            {
                [Json] = Plantilla("NO_AUTENTICADO", "Inicia sesión para continuar.")
            }
        });

        RestApi.AddGatewayResponse("LimiteExcedido", new GatewayResponseOptions
        {
            Type = ResponseType_.THROTTLED,
            StatusCode = "429",
            ResponseHeaders = encabezadosCors,
            Templates = new Dictionary<string, string>
            {
                [Json] = Plantilla("LIMITE_EXCEDIDO", "Demasiadas solicitudes. Intenta más tarde.")
            }
        });

        RestApi.AddGatewayResponse("CuerpoDemasiadoGrande", new GatewayResponseOptions
        {
            Type = ResponseType_.REQUEST_TOO_LARGE,
            StatusCode = "400",
            ResponseHeaders = encabezadosCors,
            Templates = new Dictionary<string, string>
            {
                [Json] = PlantillaCuerpoInvalido
            }
        });

        RestApi.AddGatewayResponse("ErrorInterno", new GatewayResponseOptions
        {
            Type = ResponseType_.DEFAULT_5XX,
            ResponseHeaders = encabezadosCors,
            Templates = new Dictionary<string, string>
            {
                [Json] = Plantilla("ERROR_INTERNO", "Ocurrió un error inesperado. Intenta de nuevo.")
            }
        });
    }

    public const string PlantillaCuerpoInvalido =
        """#if($context.resourcePath.endsWith("/archivo")){"codigo":"PARAMETROS_INVALIDOS","mensaje":"Los parámetros enviados no tienen el formato esperado.","solicitudId":"$context.requestId"}#elseif($context.resourcePath.endsWith("/partidas")){"codigo":"PARTIDAS_INVALIDAS","mensaje":"Las partidas enviadas no tienen el formato esperado.","solicitudId":"$context.requestId"}#else{"codigo":"DESCRIPCION_INVALIDA","mensaje":"La descripción debe tener entre 1 y 2000 caracteres.","solicitudId":"$context.requestId"}#end""";

    private static string Plantilla(string codigo, string mensaje) =>
        $$"""{"codigo":"{{codigo}}","mensaje":"{{mensaje}}","solicitudId":"$context.requestId"}""";

    public LogGroup LogsFuncion { get; }

    public Function Funcion { get; }

    public RestApi RestApi { get; }

    public CfnAccount CuentaApiGateway { get; }
}
