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

## Stack

- .NET 10 y ASP.NET Core
- AWS Lambda (`dotnet10`) detrás de API Gateway REST API con AWS WAF
- Amazon Cognito (MFA) para autenticación
- Caché de dos niveles: memoria y DynamoDB con TTL
- Amazon Bedrock (Converse API)
- Amazon DynamoDB on-demand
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

La configuración (modelo de Bedrock, nombre de tabla, orígenes CORS) se entrega por variables de entorno. No hay secretos en este repositorio.
