# ADR-0001: Arquitectura serverless en AWS con CDK en C#

- **Estado:** Aceptado, parcialmente reemplazado por [ADR-0003](0003-seguridad-nivel-fintech.md) (entrada REST API con WAF y autenticación con Cognito)
- **Fecha:** 2026-12-12

## Contexto

Corte Limpio debe entregarse el 14 de diciembre de 2026 como MVP de un copiloto de cotización para vidriería y cancelería. Restricciones de la constitución: todo en AWS, región `us-east-2`, costo mínimo sin recursos de cargo fijo por hora, infraestructura como código y cero secretos en el repositorio. El equipo ya tiene una API ASP.NET Core en .NET 10.

## Decisión

| Componente | Elección | Motivo |
|------------|----------|--------|
| Entrada HTTP | API Gateway **HTTP API** | Más barato y simple que REST API; soporta CORS y throttling. |
| Cómputo | **Una Lambda** `dotnet10` con la API ASP.NET Core vía `Amazon.Lambda.AspNetCoreServer.Hosting` | Pago por invocación, reutiliza controladores y permite `dotnet run` local. Lambda soporta .NET 10 como runtime administrado desde enero de 2026. |
| IA | **Amazon Bedrock** Converse API con tool use para salida JSON estructurada | Servicio administrado, pago por token, sin infraestructura. El modelo se elige por `BEDROCK_MODEL_ID` (ID de modelo o perfil de inferencia disponible en `us-east-2`). |
| Datos | **DynamoDB on-demand**, tabla única con `PK`/`SK` | Sin costo fijo; patrones de acceso simples por ID. |
| IaC | **AWS CDK en C#** en `infra/` | Mismo lenguaje que la API; un solo `cdk deploy`. |
| Configuración | Variables de entorno de Lambda definidas en CDK; valores sensibles futuros en SSM Parameter Store (nivel estándar) | Cumple cero secretos en código. |
| Observabilidad | CloudWatch Logs con retención corta (7 días) | Costo controlado. |
| Permisos | Rol de Lambda de mínimo privilegio: `bedrock:InvokeModel` sobre el modelo configurado y lectura/escritura solo en la tabla | Seguridad básica sin costo. |
| Seguridad MVP | Sin autenticación en la spec 001; throttling por etapa y CORS restringido al dominio del frontend | Suficiente para demo; Cognito queda para una spec futura. |

Flujo: Frontend Next.js → API Gateway HTTP API → Lambda (.NET 10) → Bedrock (interpretación) + DynamoDB (catálogo y cotizaciones).

## Alternativas consideradas

- **API Gateway REST API:** más funciones (API keys, planes de uso) pero mayor costo por millón de solicitudes. No se necesita para el MVP.
- **Lambda por endpoint:** más granular pero multiplica configuración y arranques en frío. Se puede dividir después.
- **ECS Fargate / App Runner:** costo por hora mientras está activo. Viola P3.
- **Aurora Serverless / RDS:** cargo mínimo y VPC. Viola P3.
- **ElastiCache para respuestas del modelo:** costo fijo. Si se necesita caché, se usa DynamoDB con TTL.
- **Terraform o SAM:** válidos, pero CDK en C# alinea lenguaje con el backend.

## Consecuencias

- Positivas: costo cercano a cero sin tráfico, despliegue reproducible, un solo lenguaje.
- Negativas: arranque en frío de .NET en Lambda (mitigable con ReadyToRun y memoria adecuada); sin autenticación en el MVP.
- Acciones: crear `infra/` con el stack (T-00x de la spec 001), habilitar acceso al modelo de Bedrock en la consola de la cuenta, documentar `BEDROCK_MODEL_ID` y orígenes CORS en `memory.md`.
