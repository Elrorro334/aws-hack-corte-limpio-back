# Corte Limpio — Backend

Copiloto inteligente de cotización para talleres de vidriería y cancelería. Proyecto de la vertical "Copilotos inteligentes" del Hackathon AWS / Código Facilito.

## Rol de este repositorio

API y la infraestructura en AWS: recibe descripciones en lenguaje natural, las interpreta con Amazon Bedrock, calcula la cotización con el catálogo de precios de cada usuario y la guarda en DynamoDB. Es el dueño del contrato HTTP que consume el frontend.

## Funcionalidades

| Spec | Funcionalidad | Estado |
|------|---------------|--------|
| [001](specs/001-cotizacion-copiloto/spec.md) | Copiloto: descripción en lenguaje natural → borrador con partidas, preguntas y totales calculados por el sistema | Verificada |
| [002](specs/002-rag-manuales-tecnicos/spec.md) | Advertencias técnicas con RAG sobre manuales (Knowledge Bases + S3 Vectors) | Especificada |
| [003](specs/003-diseno-login-cognito/spec.md) | Inicio de sesión con managed login de Cognito, PKCE y MFA TOTP opcional | Verificada |
| [004](specs/004-mis-cotizaciones/spec.md) | Mis cotizaciones: listado paginado, detalle y archivo reversible | Verificada |
| [005](specs/005-busqueda-filtros-resumen/spec.md) | Búsqueda, filtros y resumen del mes | Verificada |
| [006](specs/006-catalogo-personal/spec.md) | Catálogo personal: ajustar precios, desactivar materiales, vidrios y líneas propias, ajuste masivo por porcentaje | Verificada |
| [007](specs/007-compartir-cotizacion/spec.md) | Compartir por WhatsApp: perfil del taller, enlace público con instantánea, bloqueo por pendientes y datos para el PDF membretado | Verificada |
| [008](specs/008-conversacion-imagenes-voz/spec.md) | Conversación de hasta 30 turnos, hasta tres imágenes por mensaje y borradores con imágenes. El dictado es del frontend. | Verificada |

El estado de cada requisito está en [specs/requirements.md](specs/requirements.md).

Repositorio hermano (frontend Next.js): https://github.com/Elrorro334/aws-hack-corte-limpio-front

## Arquitectura

Clean Architecture ([ADR-0002](docs/adr/0002-clean-architecture.md)):

| Proyecto | Rol |
|----------|-----|
| `src/CorteLimpio.Domain` | Entidades y reglas de negocio, sin dependencias |
| `src/CorteLimpio.Application` | Casos de uso y puertos |
| `src/CorteLimpio.Infrastructure` | Adaptadores de Bedrock y DynamoDB |
| `src/CorteLimpio.Api` | API HTTP y composición |
| `infra/CorteLimpio.Infra` | Infraestructura con AWS CDK |
| `tests/` | Pruebas de dominio, aplicación, infraestructura (DynamoDB Local en CI), integración del API, plantilla CDK, arquitectura y smoke |

## Infraestructura en AWS

![Infraestructura de Corte Limpio en AWS](docs/arquitectura/infraestructura-aws.svg)

Todo se define con AWS CDK en C# (`infra/CorteLimpio.Infra`) y vive en `us-east-2`. No hay recursos con costo por hora: todo es serverless y se cobra por uso.

**Stack `CorteLimpioStack`**

| Servicio | Recurso | Para qué |
|----------|---------|----------|
| AWS WAF | Web ACL `corte-limpio` asociada al stage | Reputación de IP, IP anónimas, reglas comunes y entradas maliciosas (grupos administrados de AWS); 1 000 solicitudes por IP cada 5 minutos y 300 en la ruta pública; cuerpo de hasta 16 KB. |
| Amazon API Gateway | REST API regional, stage `api` | Rutas `/v1/...`, authorizer de Cognito, validación del cuerpo, throttling de 20 solicitudes por segundo con ráfaga de 40 y respuestas de error con el formato del contrato. |
| AWS Lambda | Función .NET 10 en ARM64 | Ejecuta la API de ASP.NET Core (1 024 MB y límite de 28 s; API Gateway corta a los 29 s). |
| Amazon Cognito | User Pool, cliente web y dominio | Managed login con PKCE y MFA TOTP opcional. El cliente web dispone del scope `aws.cognito.signin.user.admin`. |
| Amazon S3 | Bucket privado de cargas | POST prefirmados de 15 min, cifrado SSE-KMS y expiración de objetos a un día. |
| Amazon Bedrock | Claude Haiku 4.5 por Converse y un guardrail | Interpreta las descripciones; el guardrail filtra ataques de prompt y contenido dañino. La IA nunca calcula precios. |
| Amazon DynamoDB | Tabla principal y tabla de caché con TTL | Cotizaciones, catálogo base y capa personal de cada usuario (`USR#<hash>` / `MAT#...`), idempotencia y caché de respuestas del modelo; on-demand. |
| AWS Systems Manager | Parameter Store bajo `/corte-limpio` | Configuración de la Lambda: modelo, tablas, CORS. |
| AWS KMS | Llave administrada por el cliente | Cifra las tablas, la caché, los logs, las cargas y las alertas. |
| Amazon CloudWatch Logs | Logs de acceso del API y de Lambda | Retención de una semana, cifrados con KMS. |
| Amazon CloudWatch Alarms y Amazon SNS | Cinco alarmas y un tema de alertas cifrado | Errores 5xx, picos de 4xx, errores de la Lambda, bloqueos del WAF y fallas de Bedrock; la suscripción por correo es opcional. |
| AWS IAM | Roles de Lambda y de logs de API Gateway | Mínimo privilegio, sin comodines de acción. La Lambda solo escribe en la tabla principal dentro de particiones de usuario (`dynamodb:LeadingKeys` `USR#*`), así que no puede modificar el catálogo base. |

**Stack `CorteLimpioDespliegue`**

| Servicio | Recurso | Para qué |
|----------|---------|----------|
| AWS IAM | Proveedor OIDC de GitHub y rol `corte-limpio-despliegue-github` | GitHub Actions obtiene credenciales temporales solo desde el entorno `produccion` de este repositorio; el rol solo puede asumir los roles de bootstrap de CDK. |

El despliegue corre en GitHub Actions con cada push a `main`: CI sin repetir la mutación del PR, `cdk deploy` y smoke contra el API desplegado. Detalle en [docs/ci-cd.md](docs/ci-cd.md).

URL base del API: `https://x53zup7yw2.execute-api.us-east-2.amazonaws.com/api/` (por ejemplo, `GET {URL}v1/salud`).

### Endpoints del [contrato 0.8.0](specs/001-cotizacion-copiloto/contracts/openapi.yaml)

| Método | Ruta | Autenticación | Propósito |
|--------|------|---------------|-----------|
| `GET` | `/v1/salud` | Pública | Estado y versión del servicio sin dependencias externas. |
| `GET` | `/v1/catalogo` | Cognito Bearer (`access`) | Catálogo efectivo del usuario: base + ajustes + materiales propios activos (mismo esquema). |
| `GET` | `/v1/catalogo/personal` | Cognito Bearer (`access`) | Vista de administración: origen, estado, precio base y límite de 200 propios. |
| `POST` | `/v1/catalogo/materiales` | Cognito Bearer (`access`) | Crea un vidrio o un perfil (línea + acabado) propio. |
| `PUT` | `/v1/catalogo/materiales/{categoria}/{clave}` | Cognito Bearer (`access`) | Ajusta precio o estado, edita materiales propios y permite renombrar su línea o acabado; 409 si la clave de destino ya existe. |
| `DELETE` | `/v1/catalogo/materiales/{categoria}/{clave}` | Cognito Bearer (`access`) | Borra un propio o quita el ajuste de un base. |
| `POST` | `/v1/catalogo/ajustes-masivos` | Cognito Bearer (`access`) + `Idempotency-Key` | Sube o baja por porcentaje los precios activos de una categoría, con reversión ante fallas. |
| `GET` | `/v1/cotizaciones` | Cognito Bearer (`access`) | Lista paginada de cotizaciones del usuario (`limite`, `cursor`, `archivadas`). |
| `POST` | `/v1/cotizaciones/busquedas` | Cognito Bearer (`access`) | Busca y filtra cotizaciones del usuario por texto, estado, fechas y archivadas (cuerpo JSON, máx. 2 KB). |
| `GET` | `/v1/cotizaciones/resumen` | Cognito Bearer (`access`) | Contadores de activas, archivadas y por completar, y total cotizado del mes en Ciudad de México. |
| `POST` | `/v1/cotizaciones/borradores` | Cognito Bearer (`access`) + `Idempotency-Key` | Genera un borrador interpretado por Bedrock y calculado con el catálogo. |
| `GET` | `/v1/cotizaciones/{id}` | Cognito Bearer (`access`) | Consulta el detalle completo de una cotización del propietario. |
| `PUT` | `/v1/cotizaciones/{id}/partidas` | Cognito Bearer (`access`) | Actualiza partidas y recalcula totales (409 si está archivada). |
| `PUT` | `/v1/cotizaciones/{id}/archivo` | Cognito Bearer (`access`) | Archiva o restaura una cotización (borrado lógico reversible e idempotente). |

Todas las rutas autenticadas del catálogo y de cotizaciones responden con `Cache-Control: private, no-store`; los cuerpos JSON se validan en API Gateway y de nuevo en la aplicación (propiedades desconocidas y números como texto se rechazan).

### Rutas añadidas en los contratos 0.7.0 y 0.8.0

Los cambios son aditivos. El borrador acepta además `imagenes` y una `descripcion` vacía cuando trae al menos una imagen.

| Método | Ruta | Spec | Autenticación | Propósito |
|--------|------|------|---------------|-----------|
| `GET`, `PUT` | `/v1/perfil` | 007 | Cognito Bearer (`access`) | Datos del taller que aparecen en la vista pública y en el PDF, y plantilla del mensaje de WhatsApp. |
| `PUT` | `/v1/cotizaciones/{id}/cliente` | 007 | Cognito Bearer (`access`) | Pone o cambia el nombre del cliente. |
| `GET`, `PUT`, `DELETE` | `/v1/cotizaciones/{id}/compartido` | 007 | Cognito Bearer (`access`) | Crea, actualiza, consulta o revoca el enlace público; 409 con la lista de pendientes si falta algo. |
| `GET` | `/v1/publico/cotizaciones/{token}` | 007 | Pública (token de 256 bits, regla de WAF dedicada) | Instantánea de la cotización para el cliente final; 404 idéntico si no existe, venció o se revocó. |
| `POST` | `/v1/cargas/imagenes` | 008 | Cognito Bearer (`access`) | POST prefirmado a S3 para subir hasta 3 imágenes sin pasar por API Gateway. |
| `GET`, `POST` | `/v1/cotizaciones/{id}/mensajes` | 008 | Cognito Bearer (`access`) + `Idempotency-Key` en `POST` | Conversación de hasta 30 turnos con texto e imágenes; el modelo propone cambios y el sistema recalcula. |

El diagrama usa los [iconos oficiales de arquitectura de AWS](https://aws.amazon.com/architecture/icons/) (paquete del 31 de julio de 2025); Amazon S3 y Amazon SNS aparecen como recuadros con el color de su categoría.

## Seguridad

- **Identidad:** Cognito con MFA TOTP opcional, gestionado por el usuario desde su perfil. API Gateway valida el token de las rutas privadas y la aplicación deriva la partición del usuario del `sub`; nunca del cuerpo ni de la URL.
- **Aislamiento de datos:** cada usuario vive en `USR#<sha256(sub)>`. La Lambda solo puede escribir en particiones `USR#*` (condición `dynamodb:LeadingKeys`), así que el catálogo base es de solo lectura para ella. Pruebas con dos usuarios lo verifican en cada ruta.
- **Entrada:** WAF con grupos administrados, límite por IP y cuerpo de 16 KB; modelos de API Gateway; validación estricta en la aplicación (propiedades desconocidas y números como texto se rechazan; los nombres del catálogo usan una lista blanca de caracteres) y límite de 2 KB en el catálogo.
- **IA:** Bedrock con guardrail; el texto del usuario se trata como datos y la salida del modelo se valida contra esquema. El modelo nunca calcula precios: lo hace el dominio con `decimal`.
- **Respuestas:** encabezados de seguridad en todas, `Cache-Control: private, no-store` en las autenticadas y errores con un formato único sin detalles internos.
- **Auditoría:** cada escritura registra el hash del usuario, la acción y el `solicitudId`, sin nombres, precios, descripciones ni tokens.
- **Cadena de suministro:** CodeQL, gitleaks, auditoría de dependencias y SBOM en cada PR; cobertura y mutación ≥ 90 % como puerta de calidad.

## Stack

- .NET 10 y ASP.NET Core
- AWS Lambda (`dotnet10`, ARM64) detrás de API Gateway REST API con AWS WAF
- Amazon Cognito (MFA TOTP opcional) para autenticación
- Caché de dos niveles: memoria y DynamoDB con TTL
- Amazon Bedrock (Converse API) con Claude Haiku 4.5 y guardrail
- Amazon DynamoDB on-demand
- AWS Systems Manager Parameter Store para la configuración
- AWS CDK en C#
- Región `us-east-2`

## Estructura documental

| Ruta | Contenido |
|------|-----------|
| `constitution.md` | Principios y reglas no negociables |
| `AGENTS.md` | Reglas operativas para agentes y orden de lectura |
| `memory.md` | Estado vivo, entorno y decisiones |
| `docs/adr/` | Registro de decisiones de arquitectura |
| `specs/` | Especificaciones SDD, plantillas y registro de requisitos |
| `docs/adr/0003`–`0005` | Seguridad fintech y OWASP, estrategia de pruebas, caché y escalabilidad |
| `docs/adr/0012`–`0014` | Catálogo personal, enlace público con PDF, conversación multimodal |
| `specs/001-cotizacion-copiloto/contracts/openapi.yaml` | Contrato único del API (todas las specs lo amplían de forma aditiva) |
| `specs/00N-*/` | Spec, plan, tareas y checklist de cada funcionalidad |

## Ejecutar localmente

```powershell
dotnet build CorteLimpio.slnx
```

```powershell
dotnet test --solution CorteLimpio.slnx
```

```powershell
dotnet run --project src/CorteLimpio.Api
```

Puerta de calidad completa (cobertura ≥ 90 % y mutación ≥ 90 %):

```powershell
pwsh scripts/calidad.ps1
```

La configuración (modelo de Bedrock, nombre de tabla, orígenes CORS) se entrega por variables de entorno en local y por Parameter Store en AWS. No hay secretos en este repositorio.
