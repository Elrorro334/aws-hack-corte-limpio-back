# Tareas 008: Cotización conversacional con imágenes y dictado por voz

- **Spec:** [spec.md](spec.md) · **Plan:** [plan.md](plan.md)

Reglas: una tarea es atómica (cabe en un commit), referencia al menos un requisito y define su verificación. TDD en cada tarea: primero la prueba que falla, luego el código mínimo y al final el refactor.

Rama: `feature/008-conversacion-imagenes-voz` desde `main`. Solo `main` despliega. Ningún commit lleva coautoría ni menciones a herramientas de IA. El PR del front de esta spec se integra solo después del despliegue en verde del back.

| ID | Tarea | Requisitos | Verificación | Estado |
|----|-------|------------|--------------|--------|
| T-001 | Aplicar la sección 4 del plan al contrato y subir la versión menor (prevista 0.8.0). | NFR-008-18 | Linter OpenAPI 3.1 en verde; solo cambios aditivos. | ☑ |
| T-002 | Dominio: `InspectorImagen` para JPEG, PNG y WebP (VP8, VP8L y VP8X). | NFR-008-04 | Pruebas con imágenes reales generadas en `tests/Recursos`: cada formato, 2000 y 2001 px, firma cruzada (PNG declarado como JPEG), texto con extensión `.jpg`, archivo truncado, 0 bytes y 1 572 865 bytes. | ☑ |
| T-003 | Dominio: `CambiosCotizacion`, `Opcional<T>`, `AplicadorCambios` y `Conversacion`. | FR-008-06 a 10, 13 | Pruebas: CA-008-03 a 07 en dominio; orden eliminar → actualizar → agregar; id repetido; más de 50; `null` explícito vuelve incompleta; sin cambios no toca `actualizadaEn`. | ☑ |
| T-004 | `S3AlmacenCargas` (firma, lectura acotada, borrado) y `DynamoRegistroCargas`. | FR-008-01, 02, NFR-008-03, 05 | Pruebas de la política firmada (decodificar y verificar condiciones); uso único con DynamoDB Local; lectura que corta en 1 572 865 bytes. | ☑ |
| T-005 | `DynamoConversacionRepository` con `TransactWriteItems` y `turnos`. | NFR-008-07 | DynamoDB Local: guardar turno y cotización; condición fallida → conflicto (CA-008-12); cotización antigua sin `turnos`; `CONV#` fuera del listado. | ☑ |
| T-006 | `PromptConversacion`, `InterpreteCambios` y `BedrockCopilotoConversacion` (mensajes, `ImageBlock`, `guardContent`, herramienta forzada, tiempos y reintento). | NFR-008-08 a 11 | Pruebas con `IAmazonBedrockRuntime` sustituido: forma exacta de la solicitud (roles alternados, 3 imágenes con formato, guardrail); salida inválida → reintento con error; Guardrail → contenido no permitido; tiempos 22/12 s con un `TimeProvider` manual de las pruebas. | ☑ |
| T-007 | Handlers `SolicitarCargas`, `EnviarMensaje` y `ListarMensajes`; `GenerarBorrador` con imágenes y turno 1. | FR-008-01, 03 a 15, NFR-008-05, 06, 12 a 15 | Pruebas: CA-008-02, 06, 09, 10, 11, 13, 14, 15, 18; borrado de imágenes con error forzado; caché del copiloto no usada con imágenes. | ☑ |
| T-008 | Controladores, DTOs y mapeo de errores nuevos. | FR-008-01, 05, 09, 11, NFR-008-16 | Integración con `FabricaApi`, dos usuarios y Bedrock simulado: CA-008-02 a 15; cuerpo < 16 KB; llaves del JSON iguales al contrato. | ☑ |
| T-009 | CDK: constructo `Cargas`, IAM, timeout 28 s, `CARGAS_BUCKET`, rutas y `InputModalities` del Guardrail. | NFR-008-01, 02, 10, 11 | Pruebas de plantilla: CA-008-16; Guardrail con `TEXT` e `IMAGE`; sin comodines; cdk-nag sin errores con la supresión S1 justificada. | ☑ |
| T-010 | `cdk diff` con contextos de producción en el PR, ID de cuenta redactado. | NFR-008-01, 02 | `[+]` del bucket y su política, `[~]` del Guardrail y su versión, de la política y configuración de la Lambda, del `Deployment` y `[+]` de recursos de API Gateway. Un reemplazo de tabla o de la Lambda detiene la tarea. | ☑ |
| T-011 | Smoke: rutas nuevas sin token → 401; con la cuenta de humo, si existe, firma y sube una imagen de 1 KB, comprueba que 1 572 865 bytes falla y borra el objeto. | CA-008-01 | Evidencia de ambos flujos por separado. | Parcial: [smoke del despliegue](https://github.com/Elrorro334/aws-hack-corte-limpio-back/actions/runs/49360732539) en verde; falta la prueba autenticada de firma y carga. |
| T-012 | Calidad, PR, despliegue y medición de p95 (sin imágenes y con 3), más verificación del Guardrail con imágenes en producción. | NFR-008-10, 17, NFR-T-01 a 03 | CI y despliegue en verde; p95 y resultado del Guardrail en `checklist.md`. | ☐ |
| T-013 | Punta a punta con el front 008: dictado en Chrome Android y Safari iOS, fotos desde cámara y galería, conversación de 5 turnos. | CA-008-01 a 20 | Evidencia redactada en `checklist.md` (sin fotos personales). | ☐ |
| T-014 | `specs/requirements.md`, `memory.md`, ADR-0014 y tabla de endpoints del `README.md`. | Todos | Estados según evidencia. | ☑ |

## Notas de implementación

- T-001: sin linter OpenAPI en CI; las 53 `$ref` del contrato resuelven y los 24 `operationId` son únicos (script local). Las llaves del JSON se comparan con el contrato en `ConversacionApiTests`.
- T-004 y T-005: la lógica se prueba con dobles de `IAmazonS3`/`IAmazonDynamoDB` y la política firmada se genera con un `AmazonS3Client` real con credenciales ficticias y se decodifica. Las pruebas contra DynamoDB Local (uso único, CA-008-12, cotización sin `turnos`, `CONV#` fuera del listado) corren en CI con `DYNAMODB_LOCAL_URL`.
- T-011: las 3 rutas nuevas sin token → 401 están en el smoke (`--minimum-expected-tests 26`). La parte con la cuenta de humo queda bloqueada hasta que exista esa cuenta.
- T-010: `cdk diff` con contextos de producción en el PR #31 y de nuevo en el #34, sin reemplazo de tablas ni de la Lambda.
- T-012: desplegada el 2026-12-14 tras tres rollbacks automáticos (`UPDATE_ROLLBACK_COMPLETE`, producción nunca quedó a medias):
  1. Bedrock rechaza `IMAGE` en el filtro `MISCONDUCT` (#32: queda solo con `TEXT`, igual que `PROMPT_ATTACK`).
  2. y 3. La política de recursos de la Lambda pasaba de 20 480 bytes: `LambdaIntegration` crea un permiso por método y CloudFormation crea los nuevos antes de borrar los viejos (#33 y #34: un solo permiso acotado a la REST API y a la etapa `api`).
  Smoke en verde con 26 pruebas y stack en `UPDATE_COMPLETE`. Siguen pendientes el p95 y la verificación del Guardrail con imágenes, que requieren la cuenta de prueba de Cognito.
- T-013: depende de la cuenta de prueba de Cognito y del front 008.

