# Tareas 004: Mis cotizaciones (gestor e historial por usuario)

- **Spec:** [spec.md](spec.md) · **Plan:** [plan.md](plan.md)

Reglas: una tarea es atómica (cabe en un commit), referencia al menos un requisito y define su verificación. Se ejecutan en orden salvo las marcadas `[P]` (paralelizables).

Rama: `feature/004-mis-cotizaciones` desde `main` actualizado. Solo `main` despliega. Ningún commit lleva coautoría ni menciones a herramientas de IA. El PR del front de esta spec se integra solo después de que el despliegue del back esté en verde (T-012).

## Contrato

| ID | Tarea | Requisitos | Verificación | Estado |
|----|-------|------------|--------------|--------|
| T-001 | Aplicar los cambios de la sección 4 del plan a `specs/001-cotizacion-copiloto/contracts/openapi.yaml` y subirlo a 0.3.0. En `specs/README.md`, cambiar la versión reservada de la spec 002 a 0.4.0. | NFR-004-13, FR-004-01 a FR-004-12 | El YAML valida con un linter de OpenAPI 3.1; `archivada` es opcional en `Cotizacion`; `ResumenCotizacion` y `ListaCotizaciones` tienen `additionalProperties: false`. | ☑ |

## Dominio y aplicación

| ID | Tarea | Requisitos | Verificación | Estado |
|----|-------|------------|--------------|--------|
| T-002 | (TDD: prueba primero) `Cotizacion.Archivar(DateTimeOffset)` (fecha desde `IReloj` en el handler), `Restaurar`, `ArchivadaEn`, `EstaArchivada`; `ActualizarPartidas` rechaza si está archivada. | FR-004-08 a FR-004-10, FR-004-12 | Pruebas: archivar fija la fecha; archivar dos veces no cambia la fecha ni `actualizadaEn`; restaurar limpia; editar archivada lanza la regla de no editable. | ☑ |
| T-003 | `ResumenCotizacion` con `NumeroPartidas`, `PartidasPendientes` y `DescripcionCorta` de 140 caracteres con `StringInfo`. | FR-004-04, FR-004-05 | Pruebas: 0, 1 y varias partidas pendientes; descripción de 139, 140 y 141 caracteres; emoji en el límite no se parte; `total` sale de `Totales` sin recalcular. | ☑ |
| T-004 | `CursorListado.Codificar(id)` y `Decodificar(texto)` con base64url, JSON estricto `{ v: 1, id }`, tope de 128 caracteres y ULID válido. | NFR-004-03 | Pruebas: ida y vuelta; texto no base64url; JSON inválido; versión 2; ULID inválido; campos extra; más de 128 caracteres. Todos los inválidos dan `PARAMETROS_INVALIDOS`. | ☑ |
| T-005 | Puerto `ICotizacionRepository.ListarAsync(propietarioId, archivadas, limite, idDesde, cancellationToken)` y `GuardarArchivoAsync(..., cancellationToken)`, todo asíncrono; `ListarCotizacionesQuery` y `CambiarArchivoCommand` con sus handlers; evento de auditoría en el comando. | FR-004-01 a FR-004-10, NFR-004-10 | Pruebas de handler con repositorio falso: pasa el `propietarioId` del contexto, no de la solicitud; arma el cursor con el último elemento; no hay cursor si no hay más; log de auditoría sin correo, cliente ni descripción (se verifica el mensaje registrado). | ☑ |

## Infraestructura y API

| ID | Tarea | Requisitos | Verificación | Estado |
|----|-------|------------|--------------|--------|
| T-006 | `MapeoCotizacion` lee y escribe `archivadaEn`; ítems sin el atributo se leen como activos. | NFR-004-08, FR-004-11 | Pruebas de mapeo con y sin el atributo y con `NULL`. | ☑ |
| T-007 | `DynamoCotizacionRepository.ListarAsync` (Query descendente, `ProjectionExpression`, filtro de archivadas, `Limit = limite + 1`, bucle de hasta 5 lecturas, `ExclusiveStartKey` con la `PK` del propietario) y `GuardarArchivoAsync` (`UpdateItem` condicionado). | FR-004-01 a FR-004-03, FR-004-06, NFR-004-01, NFR-004-06 | Pruebas con DynamoDB Local: CA-004-01, CA-004-02 (45 ítems), CA-004-10, CA-004-11 (ítem sin atributo), CA-004-12 (30 + 30 intercaladas, contador de llamadas ≤ 5). `ConditionalCheckFailed` se traduce a "no encontrada". | ☑ |
| T-008 | Controlador: `GET /v1/cotizaciones` y `PUT /v1/cotizaciones/{id}/archivo`; filtro que rechaza parámetros de consulta desconocidos; validación de `limite`, `archivadas` y cuerpo estricto de 1 KB; código `PARAMETROS_INVALIDOS`. | FR-004-01 a FR-004-12, NFR-004-02 a NFR-004-05, NFR-004-09 | Pruebas de integración con la Api en memoria y dos usuarios: CA-004-01 a CA-004-11; `Cache-Control: no-store`; ninguna llamada a DynamoDB cuando la validación falla (se verifica con el contador del doble); las llaves del JSON de la lista y del resumen coinciden exactamente con el esquema del contrato (sin `PK`, `SK` ni `expiraEn`). Pruebas con `FabricaApi` (`WebApplicationFactory`) existente. | ☑ |
| T-009 | CDK: método `GET` en `v1/cotizaciones` con parámetros opcionales declarados y método `PUT` en `v1/cotizaciones/{id}/archivo` con validador de cuerpo y modelo; ambos con el autorizador de Cognito. | NFR-004-11 | Pruebas de plantilla: los dos métodos tienen `AuthorizationType = COGNITO_USER_POOLS`; el `PUT` tiene `RequestValidatorId` y modelo; la política de la Lambda no cambia (mismas acciones, sin comodines). | ☑ |
| T-010 | `cdk diff CorteLimpioStack` con los contextos de producción (`docs/ci-cd.md`) pegado en el PR, con el ID de cuenta redactado. | NFR-004-07, NFR-004-11 | Solo `[+]` de `AWS::ApiGateway::Method`, `Resource` y `Model`, `[~]`/`[+]` del `Deployment` y `[~]` del código de la Lambda. Si aparece un reemplazo, un cambio de tabla o de IAM, se detiene y se reporta. | ☑ |

## Smoke, calidad e integración

| ID | Tarea | Requisitos | Verificación | Estado |
|----|-------|------------|--------------|--------|
| T-011 | Smoke: `GET /v1/cotizaciones` y `PUT /v1/cotizaciones/{id}/archivo` sin token responden 401 usando el cliente con `User-Agent` existente; subir `--minimum-expected-tests` en `despliegue.yml` al nuevo total. | CA-004-13 | Smoke local contra producción con `SMOKE_BASE_URL` en verde antes del PR. | ☑ |
| T-012 | `scripts/calidad.ps1` en verde (mutación local solo de los archivos cambiados con `--mutate`; la completa en CI) y PR a `main`. Tras el merge, verificar el workflow de despliegue completo (cdk deploy y smoke). | NFR-T-01, NFR-T-02, NFR-T-03 | CI en verde; despliegue en verde. Si un paso de seguridad falla por una causa externa comprobada, se relanza el job sin cambiar scripts ni umbrales. | ☑ |
| T-013 | Prueba de punta a punta en producción con una cuenta real, junto con el front de la spec 004: crear 3 cotizaciones, listarlas, paginar con `limite=2`, archivar, ver archivadas, restaurar, intentar editar una archivada. Con una segunda cuenta, confirmar que no ve ni puede archivar las de la primera. | CA-004-01 a CA-004-07, CA-004-15 | Evidencia en `checklist.md` (capturas y respuestas con datos personales y ID de cuenta redactados). | ☐ |
| T-014 | Medir p95 de la lista con 20 cotizaciones y 20 solicitudes en caliente. | NFR-004-12 | Resultado en `checklist.md`. | ☐ |
| T-016 | Actualizar el `Settings` versionado del managed login (spec 003) con la paleta de NFR-004-16 y su prueba de plantilla; anotar en la spec 003 que FR-003-03 queda reemplazado por NFR-004-16. | NFR-004-16 | Prueba de plantilla con los colores nuevos; `cdk diff` solo con `[~]` del `ManagedLoginBranding`; captura del login en producción. | ☑ |
| T-015 | Actualizar `specs/requirements.md`, `memory.md`, la tabla de endpoints del `README.md` y `docs/ci-cd.md` si cambia el número de pruebas de smoke. | Todos | Estados en `Implementado` o `Verificado` según la evidencia. | ☑ |
