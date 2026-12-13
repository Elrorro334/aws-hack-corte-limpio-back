# Corte Limpio — Backend

Copiloto inteligente de cotización para talleres de vidriería y cancelería. Proyecto de la vertical "Copilotos inteligentes" del Hackathon AWS / Código Facilito.

## Rol de este repositorio

API y la infraestructura en AWS: recibe descripciones en lenguaje natural, las interpreta con Amazon Bedrock, calcula la cotización con el catálogo de precios y la guarda en DynamoDB. Es el dueño del contrato HTTP que consume el frontend.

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
| `tests/` | Pruebas de dominio, aplicación y arquitectura |

## Infraestructura en AWS

![Infraestructura de Corte Limpio en AWS](docs/arquitectura/infraestructura-aws.svg)

Todo se define con AWS CDK en C# (`infra/CorteLimpio.Infra`) y vive en `us-east-2`. No hay recursos con costo por hora: todo es serverless y se cobra por uso.

**Stack `CorteLimpioStack`**

| Servicio | Recurso | Para qué |
|----------|---------|----------|
| AWS WAF | Web ACL `corte-limpio` asociada al stage | Reputación de IP, IP anónimas, reglas comunes y entradas maliciosas (grupos administrados de AWS); 1 000 solicitudes por IP cada 5 minutos; cuerpo de hasta 16 KB. |
| Amazon API Gateway | REST API regional, stage `api` | Rutas `/v1/...`, authorizer de Cognito, validación del cuerpo, throttling de 20 solicitudes por segundo con ráfaga de 40 y respuestas de error con el formato del contrato. |
| AWS Lambda | Función .NET 10 en ARM64 | Ejecuta la API de ASP.NET Core (1 024 MB, 20 s de timeout). |
| Amazon Cognito | User Pool, cliente web y dominio | Inicio de sesión con managed login y PKCE, MFA TOTP obligatorio. |
| Amazon Bedrock | Claude Haiku 4.5 por Converse y un guardrail | Interpreta las descripciones; el guardrail filtra ataques de prompt y contenido dañino. La IA nunca calcula precios. |
| Amazon DynamoDB | Tabla principal y tabla de caché con TTL | Cotizaciones, catálogo, idempotencia y caché de respuestas del modelo; on-demand. |
| AWS Systems Manager | Parameter Store bajo `/corte-limpio` | Configuración de la Lambda: modelo, tablas, CORS. |
| AWS KMS | Llave administrada por el cliente | Cifra las tablas, la caché y los logs. |
| Amazon CloudWatch Logs | Logs de acceso del API y de Lambda | Retención de una semana, cifrados con KMS. |
| AWS IAM | Roles de Lambda y de logs de API Gateway | Mínimo privilegio, sin comodines de acción. |

**Stack `CorteLimpioDespliegue`**

| Servicio | Recurso | Para qué |
|----------|---------|----------|
| AWS IAM | Proveedor OIDC de GitHub y rol `corte-limpio-despliegue-github` | GitHub Actions obtiene credenciales temporales solo desde el entorno `produccion` de este repositorio; el rol solo puede asumir los roles de bootstrap de CDK. |

El despliegue corre en GitHub Actions con cada push a `main`: CI completo, `cdk deploy` y smoke obligatorio contra el API desplegado. Detalle en [docs/ci-cd.md](docs/ci-cd.md).

URL base del API: `https://x53zup7yw2.execute-api.us-east-2.amazonaws.com/api/` (por ejemplo, `GET {URL}v1/salud`).

### Endpoints del contrato (v0.3.0)

| Método | Ruta | Autenticación | Propósito |
|--------|------|---------------|-----------|
| `GET` | `/v1/salud` | Pública | Estado y versión del servicio sin dependencias externas. |
| `GET` | `/v1/catalogo` | Cognito Bearer (`access`) | Catálogo de precios de materiales vigente. |
| `GET` | `/v1/cotizaciones` | Cognito Bearer (`access`) | Lista paginada de cotizaciones del usuario (`limite`, `cursor`, `archivadas`). |
| `POST` | `/v1/cotizaciones/busquedas` | Cognito Bearer (`access`) | Busca y filtra cotizaciones del usuario por texto, estado, fechas y archivadas (cuerpo JSON, máx. 2 KB). |
| `GET` | `/v1/cotizaciones/resumen` | Cognito Bearer (`access`) | Contadores de activas, archivadas y por completar, y total cotizado del mes en Ciudad de México. |
| `POST` | `/v1/cotizaciones/borradores` | Cognito Bearer (`access`) + `Idempotency-Key` | Genera un borrador interpretado por Bedrock y calculado con el catálogo. |
| `GET` | `/v1/cotizaciones/{id}` | Cognito Bearer (`access`) | Consulta el detalle completo de una cotización del propietario. |
| `PUT` | `/v1/cotizaciones/{id}/partidas` | Cognito Bearer (`access`) | Actualiza partidas y recalcula totales (409 si está archivada). |
| `PUT` | `/v1/cotizaciones/{id}/archivo` | Cognito Bearer (`access`) | Archiva o restaura una cotización (borrado lógico reversible e idempotente). |

El diagrama usa los [iconos oficiales de arquitectura de AWS](https://aws.amazon.com/architecture/icons/) (paquete del 31 de julio de 2025).

## Stack

- .NET 10 y ASP.NET Core
- AWS Lambda (`dotnet10`, ARM64) detrás de API Gateway REST API con AWS WAF
- Amazon Cognito (MFA) para autenticación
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
| `specs/001-cotizacion-copiloto/` | Spec activa con su contrato `contracts/openapi.yaml` |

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
