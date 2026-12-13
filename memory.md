# memory.md — Estado vivo del proyecto (backend)

Última actualización: 2026-12-12

## Estado actual

- Fase: arranque. Estructura documental SDD creada y spec `001-cotizacion-copiloto` activa en estado Borrador.
- Código: solución en Clean Architecture con `Domain`, `Application`, `Infrastructure`, `Api`, el proyecto CDK `infra/CorteLimpio.Infra` (stack vacío en `us-east-2`) y pruebas de arquitectura en verde. La Api aún expone el `WeatherForecast` de plantilla.
- Siguiente paso: ejecutar `specs/001-cotizacion-copiloto/tasks.md` desde T-001.

## Entorno

| Elemento | Valor |
|----------|-------|
| Carpeta local base | `C:\Users\Rodrigo\Desktop\aws-hackaton` |
| Backend local | `aws-hackaton-back` |
| Frontend local | `aws-hackaton-front` |
| Repo backend | https://github.com/Elrorro334/aws-hack-corte-limpio-back.git |
| Repo frontend | https://github.com/Elrorro334/aws-hack-corte-limpio-front.git |
| Rama principal | `main` (única que despliega) |
| Rama de trabajo actual | `chore/estructura-base` |
| Región AWS | `us-east-2` (US East, Ohio) |
| Fecha de entrega | 2026-12-14 |

## Stack

.NET 10 · ASP.NET Core · AWS Lambda (`dotnet10`) · API Gateway REST API + AWS WAF · Amazon Cognito · Amazon Bedrock · DynamoDB on-demand · AWS CDK (C#). Frontend: Next.js + Tailwind CSS en modo claro.

## Decisiones

| ID | Decisión | Fuente |
|----|----------|--------|
| D1 | Región única `us-east-2`. | Constitución P4 |
| D2 | Arquitectura serverless pago por uso: API Gateway (REST API regional desde ADR-0003) + Lambda + DynamoDB on-demand + Bedrock bajo demanda. Sin VPC, NAT, caché ni bases provisionadas. | ADR-0001 |
| D3 | La API ASP.NET Core corre en una sola Lambda mediante `Amazon.Lambda.AspNetCoreServer.Hosting`, conservando controladores y ejecución local con `dotnet run`. | ADR-0001 |
| D4 | DynamoDB con diseño de tabla única (`PK`/`SK`) para cotizaciones y catálogo de precios. | ADR-0001 |
| D5 | Bedrock vía Converse API con salida estructurada por herramienta (tool use). El ID del modelo o perfil de inferencia llega por variable de entorno `BEDROCK_MODEL_ID`; nunca se fija en código. | ADR-0001 |
| D6 | Infraestructura en AWS CDK C# dentro de `infra/`, desplegada a `us-east-2`. | ADR-0001 |
| D7 | La IA solo interpreta y estructura. Precios, IVA y totales se calculan en código con el catálogo de DynamoDB. | Constitución P7 |
| D8 | Moneda MXN, IVA configurable con valor inicial 16 %. | Spec 001 |
| D9 | ~~Sin autenticación en el MVP~~. Reemplazada por D12. | ADR-0001 |
| D10 | Normalización Git: el proyecto vivía en una subcarpeta `aws-hack-corte-limpio-back.git` (sin repositorio real). Se movió a `src/CorteLimpio.Api`, el namespace pasó a `CorteLimpio.Api` y la raíz Git es `aws-hackaton-back`. La carpeta original quedó respaldada fuera del repo en `C:\Users\Rodrigo\Desktop\aws-hackaton\_respaldo-back-original`. | Sesión 2026-12-12 |
| D11 | Clean Architecture con proyectos Domain, Application, Infrastructure y Api, organizados por módulo, con la regla de dependencia verificada por NetArchTest. Casos de uso con handlers propios y `Result<T>`, sin MediatR. Se eliminó el Dockerfile de plantilla porque el despliegue es en Lambda. | ADR-0002, constitución P11 |

| D12 | Seguridad nivel fintech: REST API regional con WAF (HTTP API no admite WAF), Cognito con MFA y PKCE, autorización por propietario, KMS administrado por el cliente, Bedrock Guardrails, cdk-nag, auditoría y alarmas. Matriz OWASP Top 10:2025 obligatoria por spec. | ADR-0003, constitución P13 |
| D13 | Umbrales: cobertura ≥ 90 % de líneas y ramas, mutación ≥ 90 % con Stryker.NET, pruebas de integración con WebApplicationFactory y smoke tras despliegue. Puerta en `scripts/calidad.ps1`. | ADR-0004, constitución P12 |
| D14 | Caché en servidor con `HybridCache`: L1 memoria de Lambda y L2 DynamoDB con TTL. Sin ElastiCache, DAX ni caché de API Gateway por su costo por hora. Claves aisladas por usuario. | ADR-0005, constitución P14 |
| D15 | Se aceptan cargos fijos mensuales mínimos de AWS WAF y KMS como excepción justificada a P3. | ADR-0003 |
| D16 | Todo cambio va en ramas `tipo/NNN-descripcion` con PR a `main`; `main` protegida e historia lineal; solo la integración a `main` ejecuta `cdk deploy` (OIDC) seguido de smoke. La estructura inicial vive en `chore/estructura-base`; `main` local quedó en el commit base `dab8c59`. | ADR-0006, constitución P15 |

| D17 | ~~Modelo `us.anthropic.claude-haiku-5-5`~~. Reemplazada por D19. Siguen vigentes: solo perfiles `us.`, nunca `global.`, y el modelo va en el contexto de CDK `bedrockModelId`. | ADR-0007 |
| D18 | RAG sobre manuales técnicos de aluminio, vidrio y herrajes como spec 002: Bedrock Knowledge Bases + Cohere Embed v4 (`us.cohere.embed-v4:0`) + Amazon S3 Vectors en `us-east-2`. Sin OpenSearch Serverless por su cargo por hora. Se implementa después de la spec 001. | ADR-0008 (propuesto), spec 002 |
| D19 | Modelo por defecto `us.amazon.nova-2-lite-v1:0` (probado con Converse en `us-east-2`, 563 ms). Haiku 5.5 dio `AccessDeniedException` en la cuenta y queda como opción futura. Cohere Embed v4 probado: 1536 dimensiones. | ADR-0009 |

## Bloqueos y riesgos abiertos

- Acceso a Anthropic Haiku 5.5 denegado en la cuenta (`AccessDeniedException`); se usa Nova 2 Lite. Validar con Nova la extracción en español (CA-001-01, CA-001-02).
- Spec 002: verificar que Knowledge Bases acepte Cohere Embed v4 con S3 Vectors en `us-east-2` y definir qué manuales tienen derechos de uso.
- Confirmar el dominio final del frontend para CORS.
- El alcance de seguridad y la mutación al 90 % aumentan el trabajo antes del 14 de diciembre; priorizar el flujo de borrador de punta a punta.
- Pendiente: pipeline de CI que ejecute `scripts/calidad.ps1`, gitleaks y CodeQL.

## Bitácora

- 2026-12-12: estructura documental SDD, ADR-0001 y spec 001 creadas. Remote `origin` configurado.
- 2026-12-12: reestructura a Clean Architecture (ADR-0002) con proyecto CDK y pruebas de arquitectura.
- 2026-12-12: modelo `us.anthropic.claude-haiku-5-5` fijado (ADR-0007); spec 002 de RAG en borrador (ADR-0008).
- 2026-12-12: Haiku sin acceso en la cuenta; cambio a `us.amazon.nova-2-lite-v1:0` (ADR-0009).
- 2026-12-12: ADR-0003 (seguridad), ADR-0004 (pruebas) y ADR-0005 (caché); principios P12 a P14; proyectos de pruebas de infraestructura, integración, CDK y smoke.
