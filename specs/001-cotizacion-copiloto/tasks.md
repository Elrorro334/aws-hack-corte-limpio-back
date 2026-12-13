# Tareas 001: Copiloto de cotización

- **Spec:** [spec.md](spec.md) · **Plan:** [plan.md](plan.md)

Reglas: cada tarea cabe en un commit, referencia requisitos y define su verificación. `[P]` indica que puede hacerse en paralelo con la anterior. El orden va de adentro hacia afuera (Domain → Application → Infrastructure → Api → IaC), siguiendo ADR-0002.

## Fase 0: Base

| ID | Tarea | Requisitos | Verificación | Estado |
|----|-------|------------|--------------|--------|
| T-000 | Solución en Clean Architecture con proyectos Domain, Application, Infrastructure, Api, Infra y pruebas de arquitectura. | P11 | `dotnet test --solution CorteLimpio.slnx` en verde. | ✅ |
| T-001 | `Comun/Result<T>` y `Error` en Domain; contratos `ICommandHandler` e `IQueryHandler` en Application. | NFR-001-10 | Pruebas unitarias de `Result`. | ☐ |

## Fase 1: Domain

| ID | Tarea | Requisitos | Verificación | Estado |
|----|-------|------------|--------------|--------|
| T-002 | Objetos de valor `Medida` (normaliza m, cm, pulgadas a mm) y `Dinero` (MXN, redondeo a 2 decimales). | FR-001-03, 06 | Pruebas en `Domain.Tests`. | ☐ |
| T-003 | `Material`, `CategoriaMaterial`, `Unidad` del módulo Catalogo. | FR-001-11 | Pruebas de construcción. | ☐ |
| T-004 | `Cotizacion`, `Partida`, `EstadoPartida`, `EstadoCotizacion`, `Totales`, con invariantes (solo un borrador es editable). | FR-001-01, 02, 10 | Pruebas de invariantes. | ☐ |
| T-005 | `CalculadoraCotizacion`: área, metros lineales, importes, `sin_precio`, IVA y total. | FR-001-04, 05, 06 | CA-001-01, CA-001-03, CA-001-04 como pruebas unitarias. | ☐ |

## Fase 2: Application

| ID | Tarea | Requisitos | Verificación | Estado |
|----|-------|------------|--------------|--------|
| T-006 | Puertos `ICopilotoCotizacion`, `ICotizacionRepository`, `ICatalogoRepository`, `IGeneradorId`, `IReloj`. | FR-001-01, 07, 08, 11 | Compila; `Architecture.Tests` en verde. | ☐ |
| T-007 | Caso de uso `ObtenerCatalogo`. | FR-001-11 | Prueba con doble del repositorio. | ☐ |
| T-008 | Caso de uso `GenerarBorrador` con validación de descripción. | FR-001-01, 02, 07, NFR-001-06 | CA-001-02 y CA-001-11 con dobles. | ☐ |
| T-009 | Caso de uso `ObtenerCotizacion`. | FR-001-08, 09 | CA-001-05 y CA-001-06 con dobles. | ☐ |
| T-010 | Caso de uso `ActualizarPartidas`. | FR-001-10 | CA-001-07 con dobles. | ☐ |

## Fase 3: Infrastructure

| ID | Tarea | Requisitos | Verificación | Estado |
|----|-------|------------|--------------|--------|
| T-011 | Opciones tipadas y validadas (`BEDROCK_MODEL_ID`, `TABLE_NAME`, `IVA_TASA`, `CORS_ORIGINS`). | NFR-001-03 | Arranque falla con mensaje claro si falta una. | ☐ |
| T-012 | `UlidGeneradorId` y `RelojSistema`. [P] | FR-001-07 | Pruebas unitarias. | ☐ |
| T-013 | `DynamoCatalogoRepository` con mapeo de ítems. | FR-001-11 | Prueba de integración contra la tabla. | ☐ |
| T-014 | `DynamoCotizacionRepository` con mapeo de ítems. | FR-001-07, 08 | Prueba de integración contra la tabla. | ☐ |
| T-015 | `BedrockCopilotoCotizacion` con herramienta `registrar_partidas`, validación de esquema, reintento y timeout. | FR-001-01, 02, NFR-001-05 | Pruebas con respuestas simuladas válidas e inválidas. | ☐ |
| T-016 | Logs estructurados con latencia de Bedrock. | NFR-001-09 | Revisión en CloudWatch. | ☐ |

## Fase 4: Api

| ID | Tarea | Requisitos | Verificación | Estado |
|----|-------|------------|--------------|--------|
| T-017 | Quitar `WeatherForecast`; `SaludController` en `GET /v1/salud`. | FR-001-12 | CA-001-09. | ☐ |
| T-018 | Middleware de excepciones y mapeo de `Result` a HTTP con esquema `Error`. | NFR-001-10, NFR-001-05 | CA-001-10. | ☐ |
| T-019 | Controladores de Catalogo y Cotizaciones según el contrato. | FR-001-01, 07–11 | Respuestas comparadas con `openapi.yaml`. | ☐ |
| T-020 | CORS por configuración y hosting Lambda (`Amazon.Lambda.AspNetCoreServer.Hosting`) manteniendo `dotnet run`. | NFR-001-02, 07 | `dotnet run` funciona; build Release correcto. | ☐ |

## Fase 5: IaC y despliegue

| ID | Tarea | Requisitos | Verificación | Estado |
|----|-------|------------|--------------|--------|
| T-021 | Construct `Datos`: tabla DynamoDB on-demand `PK`/`SK`. | NFR-001-01, 02 | `cdk synth`. | ☐ |
| T-022 | Construct `ApiHttp`: Lambda `dotnet10` arm64, HTTP API, CORS, throttling, logs de 7 días. | NFR-001-02, 07, 09 | `cdk synth`. | ☐ |
| T-023 | Construct `Copiloto` y rol de mínimo privilegio. | NFR-001-08 | CA-001-12. | ☐ |
| T-024 | Semilla del catálogo de ejemplo. | FR-001-11 | CA-001-08. | ☐ |
| T-025 | `cdk deploy` a `us-east-2` y publicar la URL del API en `memory.md` de ambos repos. | NFR-001-01 | URL responde `/v1/salud`. | ☐ |
| T-026 | Pruebas de punta a punta de CA-001-01 a CA-001-07 contra el entorno desplegado. | FR-001-01–10 | Evidencia en `checklist.md`. | ☐ |
| T-027 | Medir latencia p95 con 20 solicitudes de hasta 5 partidas. | NFR-001-04 | Resultado en `checklist.md`. | ☐ |
| T-028 | Escaneo de secretos del repositorio. | NFR-001-03 | CA-001-13. | ☐ |
