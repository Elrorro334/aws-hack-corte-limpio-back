# ADR-0011: Configuración de la API en SSM Parameter Store

- **Estado:** Aceptado
- **Fecha:** 2026-12-13

## Contexto

CDK emitía toda la configuración de la Lambda como variables de entorno: modelo, tablas, IVA, CORS, cuota, guardrail y Cognito. Se pidió que esos valores vivan en AWS Systems Manager Parameter Store y no en el entorno de la función.

Ninguno de esos valores es secreto: son nombres de recursos, identificadores públicos de Cognito y parámetros de negocio. La API no usa contraseñas ni llaves propias (los permisos vienen del rol IAM).

## Decisión

- CDK crea un parámetro `String` de nivel `Standard` por cada valor, bajo la ruta `/corte-limpio` (contexto `ssmPath`):
  `BEDROCK_MODEL_ID`, `TABLE_NAME`, `CACHE_TABLE_NAME`, `IVA_TASA`, `CORS_ORIGINS`, `CUOTA_BORRADORES_POR_HORA`, `BEDROCK_GUARDRAIL_ID`, `BEDROCK_GUARDRAIL_VERSION`, `COGNITO_AUTHORITY` y `COGNITO_CLIENT_ID`.
- La Lambda solo recibe `ASPNETCORE_ENVIRONMENT` y `CONFIG_SSM_PATH`. Al arrancar, `Amazon.Extensions.Configuration.SystemsManager` lee la ruta completa con `GetParametersByPath`; el nombre del parámetro sin la ruta es la clave de configuración, así que el código no cambia.
- La fuente es obligatoria: si SSM no responde o falta un valor, la función no arranca (las opciones se validan al inicio y la autenticación exige Cognito fuera de `Development`).
- IAM: `ssm:GetParametersByPath` solo sobre `arn:aws:ssm:<región>:<cuenta>:parameter/corte-limpio`, sin comodines.
- La Lambda depende de los parámetros en la plantilla, para que existan antes de crear o actualizar la función.
- En local no se define `CONFIG_SSM_PATH` y se sigue usando `appsettings.Development.json`.

## Consecuencias

- Los valores se ven y auditan en un solo lugar (consola de SSM y CloudTrail) y no aparecen en la configuración de la función.
- Un cambio en SSM aplica en el siguiente arranque en frío de la Lambda, no en caliente. CDK es dueño de los parámetros: un cambio hecho a mano se sobrescribe en el siguiente `cdk deploy`, así que los cambios permanentes van por contexto de CDK.
- El arranque en frío suma una llamada a SSM (decenas de milisegundos).
- Costo: los parámetros `Standard` y su lectura no tienen cargo fijo ni por hora.
- Si en el futuro hay un secreto real, irá como `SecureString` cifrado con la llave KMS del proyecto o en Secrets Manager, con su propio permiso de `kms:Decrypt`.

## Alternativas consideradas

| Opción | Motivo para descartarla |
|--------|-------------------------|
| Seguir con variables de entorno | Es lo que se pidió cambiar. |
| AWS Secrets Manager | Cobra 0.40 USD al mes por secreto y estos valores no son secretos. |
| `SecureString` en SSM | CloudFormation no puede crearlos y no hay secretos que proteger. |
| Leer cada parámetro con `valueFromLookup` en CDK | Los valores acabarían de nuevo en variables de entorno. |
