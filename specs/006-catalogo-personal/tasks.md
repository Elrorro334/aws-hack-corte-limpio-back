# Tareas 006: Catálogo personal de precios, materiales y líneas

- **Spec:** [spec.md](spec.md) · **Plan:** [plan.md](plan.md)

Reglas: una tarea es atómica (cabe en un commit), referencia al menos un requisito y define su verificación. TDD en cada tarea: primero la prueba que falla, luego el código mínimo y al final el refactor.

Rama: `feature/006-catalogo-personal` desde `main`. Solo `main` despliega. Ningún commit lleva coautoría ni menciones a herramientas de IA. El PR del front de esta spec se integra solo después del despliegue en verde del back.

| ID | Tarea | Requisitos | Verificación | Estado |
|----|-------|------------|--------------|--------|
| T-001 | Aplicar la sección 4 del plan al contrato y subir la versión menor (prevista 0.6.0); registrar la versión en `specs/README.md`. | NFR-006-12 | Linter OpenAPI 3.1 en verde; `Catalogo` sin cambios; esquemas nuevos con `additionalProperties: false`. | ☑ |
| T-002 | Dominio: `OrigenMaterial`, `MaterialPersonal`, `NombreMaterial.EsValido`, `AjusteMasivo.Aplicar`. | FR-006-11, NFR-006-03, 06 | Pruebas: regex con acentos, ñ, `×`, comillas, `<`, emoji, 1/2/60/61 caracteres; +8 % de 333.33 = 360.00; −50 %; redondeo 0.005. | ☑ |
| T-003 | Dominio: `CombinadorCatalogo.Combinar` con las tres reglas del plan. | FR-006-01 a 03, 14 | Pruebas: sin capa = base; ajuste de precio; desactivar; propio; conflicto con base (gana base); efectivo solo activos; orden de la vista. | ☑ |
| T-004 | Puerto `ICatalogoPersonalRepository` e implementación en DynamoDB. | NFR-006-01, 05, 09 | DynamoDB Local: `Query` por prefijo `MAT#`; `attribute_not_exists` en crear; `DeleteItem` con `attribute_exists`; `BatchWriteItem` con `UnprocessedItems` simulado por un cliente que devuelve parciales; los ítems `MAT#` no aparecen en el listado `COT#`. | ☑ |
| T-005 | `ICatalogoEfectivo` y cambio de `GenerarBorrador` y `ActualizarPartidas` para usarlo; tope de 300 claves y `PromptCopiloto.Version` nueva. | FR-006-12 a 14, NFR-006-07 | Pruebas de handler: CA-006-03 y CA-006-04 con copiloto simulado; el prompt no contiene precios (aserción sobre el texto generado). | ☑ |
| T-006 | Handlers de crear, actualizar, borrar y consulta personal, con auditoría. | FR-006-03 a 10, 15, NFR-006-08 | Pruebas: CA-006-05 a 07, 12, 16. | ☑ |
| T-007 | Handler de ajuste masivo con idempotencia y reversión ante escritura parcial. | FR-006-11, NFR-006-09 | Pruebas: CA-006-08; clave repetida no reaplica; fallo parcial revierte y responde 503. | ☑ |
| T-008 | Controlador y DTOs; validación estricta; `private, no-store`. | FR-006-01 a 11, NFR-006-02, 03, 04, 10, 11 | Integración con `FabricaApi` y dos usuarios: CA-006-01 a 13; `/personal` y `/ajustes-masivos` no caen en `{categoria}/{clave}`; llaves del JSON iguales al contrato. | ☑ |
| T-009 | CDK: recursos, modelos y permisos `DeleteItem`/`BatchWriteItem` con `LeadingKeys USR#*`. | NFR-006-10, 14 | Pruebas de plantilla: condición presente, sin comodines; cdk-nag sin errores. | ☑ |
| T-010 | `cdk diff` con contextos de producción en el PR, ID de cuenta redactado. | NFR-006-14 | Solo `[+]` de métodos/recursos/modelos, `[~]` del `Deployment`, de la política de la Lambda (las dos acciones) y del código. Un reemplazo o cambio de tabla detiene la tarea. | ☑ Sin reemplazos ni cambios de tabla; comentario en el PR #27. |
| T-011 | Smoke: rutas nuevas sin token → 401 con `User-Agent`; subir `--minimum-expected-tests`. | CA-006-13 | Smoke local contra producción en verde antes del PR. | ☑ Despliegue de `main` (626bb2b): 16 de 16 pruebas de smoke en verde. |
| T-012 | Calidad (`scripts/calidad.ps1`, mutación de lo cambiado), PR, despliegue y medición de p95 con una cuenta de prueba (200 propios y 30 ajustes creados por el API). | NFR-006-13, NFR-T-01 a 03 | CI y despliegue en verde; p95 en `checklist.md`; datos de prueba borrados al terminar. | ✅ |
| T-013 | Punta a punta con el front 006. | CA-006-01 a 16 | Evidencia redactada en `checklist.md`. | ✅ |
| T-014 | `specs/requirements.md`, `memory.md`, ADR-0012 y tabla de endpoints del `README.md`. | Todos | Estados según evidencia. | ☑ |
