# Tareas 007: Compartir la cotización por WhatsApp, vista pública y PDF membretado

- **Spec:** [spec.md](spec.md) · **Plan:** [plan.md](plan.md)

Reglas: una tarea es atómica (cabe en un commit), referencia al menos un requisito y define su verificación. TDD en cada tarea: primero la prueba que falla, luego el código mínimo y al final el refactor.

Rama: `feature/007-compartir-cotizacion` desde `main`. Solo `main` despliega. Ningún commit lleva coautoría ni menciones a herramientas de IA. El PR del front de esta spec se integra solo después del despliegue en verde del back.

| ID | Tarea | Requisitos | Verificación | Estado |
|----|-------|------------|--------------|--------|
| T-001 | Aplicar la sección 4 del plan al contrato y subir la versión menor (prevista 0.7.0). | NFR-007-11 | Linter OpenAPI 3.1 en verde; `security: []` solo en la ruta pública y en salud. | ☑ Contrato 0.7.0: perfil, cliente, compartido, ruta pública con `security: []` (además de salud), `ErrorCompartir` con pendientes y 409 al archivar. |
| T-002 | Dominio: `PerfilTaller`, `PlantillaMensaje`, validación de teléfono y correo. | FR-007-02 a 04, NFR-007-13 | Pruebas: plantilla por defecto, marcador desconocido, sin `{enlace}`, 600/601 caracteres, teléfono de 9/10/11 dígitos, correo inválido, caracteres de control. | ☑ `PerfilTaller`, `PlantillaMensaje` (revisa cada llave), `TextoPerfil` y bordes en `CompartirBordesTests`. |
| T-003 | Dominio: `ValidadorCompartir.Pendientes` en el orden especificado. | FR-007-07 | Pruebas por cada tipo y combinadas (CA-007-03). | ☑ `ValidadorCompartir` con pruebas por tipo y combinadas. |
| T-004 | Dominio: `ConstructorInstantanea`, `Folio`, `Vigencia` y conceptos legibles. | FR-007-09, 14 a 16, NFR-007-08, 12 | Pruebas: CA-007-10 (bordes de CDMX), CA-007-11 (333.33), campos excluidos (CA-007-05 en dominio), 50 partidas < 64 KB. | ☑ `ConstructorInstantanea`, `Folio`, `Vigencia` (fin de día en CDMX), 333.33 y 50 partidas < 64 KB. |
| T-005 | `GeneradorTokenSeguro` y hash del token. | NFR-007-01 | Pruebas: 43 caracteres base64url, 1000 tokens distintos, hash hex de 64. | ☑ `GeneradorTokenSeguro`: 1000 tokens distintos de 43 caracteres. |
| T-006 | Repositorios de perfil y compartido en DynamoDB con las transacciones del plan. | NFR-007-01, 05 a 07, 09 | DynamoDB Local: crear, actualizar conservando token, enlace nuevo, revocar, archivar con enlace, condición fallida → conflicto (CA-007-15), CA-007-12, vistas con `ADD`. | ☑ `DynamoPerfilTallerRepository` y `DynamoCompartidoRepository`; forma de cada transacción en `CompartirPersistenciaTests` y comportamiento real en `CompartirDynamoLocalTests` (CI). |
| T-007 | Handlers de perfil y cliente. | FR-007-01 a 05 | Pruebas: CA-007-01, CA-007-02. | ☑ Handlers de perfil y `CambiarCliente`. |
| T-008 | Handlers de compartir, consultar, revocar y lectura pública, con auditoría. | FR-007-06 a 18, NFR-007-02 | Pruebas: CA-007-03 a 09, 13, 16 con reloj simulado. | ☑ Handlers con auditoría sin token, hash completo ni PII; archivar revoca el enlace en la misma transacción. |
| T-009 | Controladores y DTOs; `PublicoController` anónimo con encabezados de NFR-007-04. | FR-007-01 a 18, NFR-007-04 | Integración con dos usuarios y sin token: CA-007-01 a 16; llaves del JSON iguales al contrato. | ☑ `PerfilController`, `PublicoController` y rutas en `CotizacionesController`; `CompartirApiTests` con dos usuarios, sin sesión y llaves del JSON. |
| T-010 | CDK: recursos, ruta pública sin autorizador, regla `TasaPublica`, `DeleteItem` con `LeadingKeys COMP#*`, TTL y supresiones de cdk-nag. | NFR-007-03, 09 | Pruebas de plantilla: CA-007-14; solo la ruta pública y salud sin autorizador; cdk-nag sin errores. | ☑ Rutas, modelos, `TasaPublica` (prioridad 4), sentencia `EscribirSoloEnlacesPublicos` con `COMP#*`, TTL en la tabla principal y supresiones de cdk-nag, con pruebas de plantilla. |
| T-011 | `cdk diff` con contextos de producción en el PR, ID de cuenta redactado. | NFR-007-09 | Solo `[+]` de API Gateway, `[~]` del WebACL (regla nueva), de la política de la Lambda, del `Deployment` y del código, y `[~]` de TTL si aplica. Un reemplazo de tabla detiene la tarea. | ☐ |
| T-012 | Smoke: rutas del dueño sin token → 401; ruta pública con token bien formado inexistente → 404 `ENLACE_NO_DISPONIBLE`; subir `--minimum-expected-tests`. | CA-007-07, 14 | Smoke local contra producción en verde antes del PR. | ☐ |
| T-013 | Calidad, PR, despliegue y medición de p95 de la lectura pública. | NFR-007-10, NFR-T-01 a 03 | CI y despliegue en verde; p95 en `checklist.md`; enlaces de prueba revocados al terminar. | ☐ |
| T-014 | Punta a punta con el front 007 (WhatsApp en un teléfono real, vista pública y PDF). | CA-007-01 a 18 | Evidencia redactada en `checklist.md`, sin tokens reales. | ☐ |
| T-015 | `specs/requirements.md`, `memory.md`, ADR-0013 y tabla de endpoints del `README.md`. | Todos | Estados según evidencia. | ☑ Requirements, `memory.md`, ADR-0013 aceptado y README. |
