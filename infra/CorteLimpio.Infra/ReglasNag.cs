using Amazon.CDK;
using Cdklabs.CdkNag;

namespace CorteLimpio.Infra;

public static class ReglasNag
{
    public static void Aplicar(Stack stack)
    {
        ArgumentNullException.ThrowIfNull(stack);

        Aspects.Of(stack).Add(new AwsSolutionsChecks(new NagPackProps { Verbose = true }));

        var raiz = "/" + stack.Node.Id;

        Suprimir(stack, raiz + "/Api/RestApi/Default/v1/salud/GET/Resource",
            ("AwsSolutions-APIG4", "GET /v1/salud es público por diseño: solo responde el estado del servicio, sin datos ni efectos."),
            ("AwsSolutions-COG4", "GET /v1/salud es público por diseño: solo responde el estado del servicio, sin datos ni efectos."));
        Suprimir(stack, raiz + "/Api/RestApi/Default/v1/publico/cotizaciones/{token}/GET/Resource",
            ("AwsSolutions-APIG4", "GET /v1/publico/cotizaciones/{token} es público por diseño (spec 007): solo lectura de una instantánea con un token de 256 bits, 404 uniforme y regla de WAF TasaPublica."),
            ("AwsSolutions-COG4", "GET /v1/publico/cotizaciones/{token} es público por diseño (spec 007): el cliente final no tiene cuenta; prueba la posesión del token."));

        Suprimir(stack, raiz + "/Api/RestApi/DeploymentStage.api/Resource",
            ("AwsSolutions-APIG6", "Se usan logs de acceso en JSON cifrados con KMS y retención de 7 días. Los logs de ejecución no se activan porque guardan encabezados y cuerpos, que pueden traer tokens y datos de clientes, en un grupo sin cifrar."));

        Suprimir(stack, raiz + "/Api/RolLogsApiGateway/Resource",
            ("AwsSolutions-IAM4", "AmazonAPIGatewayPushToCloudWatchLogs es la política de servicio que AWS indica para el rol de logs de la cuenta de API Gateway; solo la asume apigateway.amazonaws.com."));

        Suprimir(stack, raiz + "/Api/Funcion/ServiceRole/Resource",
            ("AwsSolutions-IAM4", "AWSLambdaBasicExecutionRole solo concede escritura de logs de CloudWatch; el grupo de la función está cifrado con KMS y tiene retención de 7 días."));

        NagSuppressions.AddResourceSuppressionsByPath(stack, raiz + "/Api/Funcion/ServiceRole/DefaultPolicy/Resource",
        [
            new NagPackSuppression
            {
                Id = "AwsSolutions-IAM5",
                Reason = "El perfil de inferencia entre regiones de Bedrock enruta a cualquier región del perfil, así que el modelo base se autoriza con región comodín; el modelo y la cuenta quedan fijos.",
                AppliesTo = [new RegexAppliesTo { Regex = "/^Resource::arn:<AWS::Partition>:bedrock:\\*::foundation-model\\/.+$/g" }]
            },
            new NagPackSuppression
            {
                Id = "AwsSolutions-IAM5",
                Reason = "Spec 008: la Lambda firma, lee y borra solo objetos bajo cargas/ del bucket temporal; la llave exacta cargas/<hashUsuario>/<ULID> se arma en el código con el usuario del token (NFR-008-03).",
                AppliesTo = [new RegexAppliesTo { Regex = "/^Resource::<CargasBucket[A-Za-z0-9]+\\.Arn>\\/cargas\\/\\*$/g" }]
            }
        ]);

        Suprimir(stack, raiz + "/Cargas/Bucket/Resource",
            ("AwsSolutions-S1", "Bucket temporal de imágenes que se borran al terminar el turno o a 1 día; los registros de acceso duplicarían metadatos de cargas de usuarios sin valor de auditoría adicional al de CloudTrail y la auditoría por turno (NFR-008-15)."));

        Suprimir(stack, raiz + "/Identidad/Usuarios/Resource",
            ("AwsSolutions-COG2", "MFA opcional por decisión del producto: cada usuario activa TOTP desde su perfil y, una vez activo, se exige en cada inicio de sesión. Se compensa con contraseña fuerte de 12 caracteres, revocación de tokens y límite de tasa del WAF."),
            ("AwsSolutions-COG8", "El plan Plus de Cognito cobra por usuario activo; el registro exige contraseña fuerte, el MFA TOTP está disponible para cada usuario y el WAF limita la tasa. Se reevalúa al pasar a producción con clientes."));
    }

    private static void Suprimir(Stack stack, string ruta, params (string Id, string Motivo)[] reglas) =>
        NagSuppressions.AddResourceSuppressionsByPath(
            stack,
            ruta,
            [.. reglas.Select(r => (INagPackSuppression)new NagPackSuppression { Id = r.Id, Reason = r.Motivo })]);
}
