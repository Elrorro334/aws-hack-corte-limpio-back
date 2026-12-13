# Tareas 005: Búsqueda, filtros y resumen de cotizaciones

- **Spec:** [spec.md](spec.md) · **Plan:** [plan.md](plan.md)

Reglas: una tarea es atómica (cabe en un commit), referencia al menos un requisito y define su verificación. TDD en cada tarea: primero la prueba que falla, luego el código mínimo y al final el refactor.

Rama: `feature/005-busqueda-filtros-resumen` desde `main` **con la spec 004 ya integrada y desplegada**. Solo `main` despliega. Ningún commit lleva coautoría ni menciones a herramientas de IA. El PR del front de esta spec se integra solo después del despliegue en verde del back.

| ID | Tarea | Requisitos | Verificación | Estado |
|----|-------|------------|--------------|--------|
| T-001 | Aplicar la sección 4 del plan al contrato y subirlo a 0.4.0; en `specs/README.md`, cambiar la versión reservada de la spec 002 a 0.5.0. | NFR-005-13 | Linter OpenAPI 3.1 en verde; los esquemas nuevos tienen `additionalProperties: false`. | ☐ |
| T-002 | `TextoBusqueda.Normalizar`. | FR-005-02 | Pruebas: acentos, ñ, mayúsculas, espacios múltiples y tabuladores, emoji, texto vacío, cadena de 80 caracteres. | ☐ |
| T-003 | `RangoUlid.Desde` y `Hasta` con `TimeZoneInfo` de `America/Mexico_City`. | FR-005-04, NFR-005-04, 11 | Pruebas con `FakeTimeProvider`: 30-nov 23:59:59.999 y 01-dic 00:00:00.000 de CDMX; fin de año; el ULID mínimo y el máximo ordenan correctamente frente a ULIDs reales del día. | ☐ |
| T-004 | `FiltroCotizaciones.Cumple` y `EstadoCotizacionResumen`. | FR-005-01 a 05 | Pruebas por filtro y combinadas (CA-005-01, CA-005-02, CA-005-04 en dominio). | ☐ |
| T-005 | `ResumenCotizaciones` con acumulación `decimal` y redondeo `AwayFromZero`; el mes en curso desde `IReloj`. | FR-005-08, 09, 11, NFR-005-11 | Pruebas: CA-005-09 (45000.00), archivadas excluidas del mes (CA-005-10), ceros (CA-005-12), cambio de mes a las 00:00 de CDMX. | ☐ |
| T-006 | `CursorBusqueda` con huella de filtros y validador estricto de la solicitud. | NFR-005-02, 03 | Pruebas: ida y vuelta, huella distinta → error, versión, base64url inválido, 160 + 1 caracteres; cada caso de CA-005-08. | ☐ |
| T-007 | `ICotizacionRepository.RecorrerAsync` y su implementación en DynamoDB con conteo de lecturas. | NFR-005-04, 06, 07 | Integración con DynamoDB Local: rango por fechas con `BETWEEN`, tope de 10 lecturas, `ExclusiveStartKey` con la `PK` del token, `QuedanMas`. | ☐ |
| T-008 | Handlers `BuscarCotizacionesQuery` y `ObtenerResumenQuery` con auditoría por banderas. | FR-005-01, 06 a 11, NFR-005-01, 05, 09 | Pruebas de handler: CA-005-06, CA-005-11; captura del logger sin `q`, clientes, descripciones ni totales (CA-005-13). | ☐ |
| T-009 | Controlador: `POST /v1/cotizaciones/busquedas` y `GET /v1/cotizaciones/resumen` con DTOs `sealed record`, `[RequestSizeLimit(2048)]`, `private, no-store`. | FR-005-01, 08, NFR-005-02, 08, 10, 14 | Integración con `FabricaApi` y dos usuarios: CA-005-01 a CA-005-12; `/resumen` no se resuelve como `{id}`; ninguna llamada a DynamoDB si la validación falla; llaves del JSON iguales al contrato. | ☐ |
| T-010 | CDK: recursos `busquedas` (POST con validador y modelo) y `resumen` (GET), ambos con autorizador de Cognito. | NFR-005-07, 10 | Pruebas de plantilla; la política de la Lambda no cambia. | ☐ |
| T-011 | `cdk diff CorteLimpioStack` con contextos de producción en el PR, con el ID de cuenta redactado. | NFR-005-07 | Solo `[+]` de métodos, recursos y modelo de API Gateway, `[~]`/`[+]` del `Deployment` y `[~]` del código de la Lambda. Un reemplazo o un cambio de IAM o de tabla detiene la tarea. | ☐ |
| T-012 | Smoke: ambas rutas sin token → 401 con `User-Agent`; subir `--minimum-expected-tests`. | CA-005-14 | Smoke local contra producción en verde antes del PR. | ☐ |
| T-013 | Calidad (`scripts/calidad.ps1`, mutación local solo de lo cambiado), PR, despliegue y medición en producción con 200 cotizaciones de una cuenta de prueba creadas por el API (no escribiendo directo en la tabla). | NFR-005-12, NFR-T-01 a 03 | CI y despliegue en verde; p95 en `checklist.md`; las cotizaciones de prueba se archivan al terminar. | ☐ |
| T-014 | Punta a punta con el front 005 y dos cuentas reales. | CA-005-01 a 16 | Evidencia redactada en `checklist.md`. | ☐ |
| T-015 | `specs/requirements.md`, `memory.md` y tabla de endpoints del `README.md`. | Todos | Estados según evidencia. | ☐ |
