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
| Rama principal | `main` |
| Región AWS | `us-east-2` (US East, Ohio) |
| Fecha de entrega | 2026-12-14 |

## Stack

.NET 10 · ASP.NET Core · AWS Lambda (`dotnet10`) · API Gateway HTTP API · Amazon Bedrock · DynamoDB on-demand · AWS CDK (C#). Frontend: Next.js + Tailwind CSS en modo claro.

## Decisiones

| ID | Decisión | Fuente |
|----|----------|--------|
| D1 | Región única `us-east-2`. | Constitución P4 |
| D2 | Arquitectura serverless pago por uso: API Gateway HTTP API + Lambda + DynamoDB on-demand + Bedrock bajo demanda. Sin VPC, NAT, caché ni bases provisionadas. | ADR-0001 |
| D3 | La API ASP.NET Core corre en una sola Lambda mediante `Amazon.Lambda.AspNetCoreServer.Hosting`, conservando controladores y ejecución local con `dotnet run`. | ADR-0001 |
| D4 | DynamoDB con diseño de tabla única (`PK`/`SK`) para cotizaciones y catálogo de precios. | ADR-0001 |
| D5 | Bedrock vía Converse API con salida estructurada por herramienta (tool use). El ID del modelo o perfil de inferencia llega por variable de entorno `BEDROCK_MODEL_ID`; nunca se fija en código. | ADR-0001 |
| D6 | Infraestructura en AWS CDK C# dentro de `infra/`, desplegada a `us-east-2`. | ADR-0001 |
| D7 | La IA solo interpreta y estructura. Precios, IVA y totales se calculan en código con el catálogo de DynamoDB. | Constitución P7 |
| D8 | Moneda MXN, IVA configurable con valor inicial 16 %. | Spec 001 |
| D9 | El MVP de la spec 001 no tiene autenticación. Se protege con throttling de API Gateway y CORS restringido al dominio del frontend. Autenticación con Amazon Cognito queda como spec futura. | ADR-0001 |
| D10 | Normalización Git: el proyecto vivía en una subcarpeta `aws-hack-corte-limpio-back.git` (sin repositorio real). Se movió a `src/CorteLimpio.Api`, el namespace pasó a `CorteLimpio.Api` y la raíz Git es `aws-hackaton-back`. La carpeta original quedó respaldada fuera del repo en `C:\Users\Rodrigo\Desktop\aws-hackaton\_respaldo-back-original`. | Sesión 2026-12-12 |
| D11 | Clean Architecture con proyectos Domain, Application, Infrastructure y Api, organizados por módulo, con la regla de dependencia verificada por NetArchTest. Casos de uso con handlers propios y `Result<T>`, sin MediatR. Se eliminó el Dockerfile de plantilla porque el despliegue es en Lambda. | ADR-0002, constitución P11 |

## Bloqueos y riesgos abiertos

- Confirmar que la cuenta tenga habilitado el acceso al modelo de Bedrock elegido en `us-east-2`.
- Confirmar el dominio final del frontend para CORS.

## Bitácora

- 2026-12-12: estructura documental SDD, ADR-0001 y spec 001 creadas. Remote `origin` configurado.
- 2026-12-12: reestructura a Clean Architecture (ADR-0002) con proyecto CDK y pruebas de arquitectura.
