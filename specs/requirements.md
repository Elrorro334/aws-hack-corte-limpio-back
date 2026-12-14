# Registro consolidado de requisitos (backend)

Fuente única de IDs de requisitos. El texto normativo está en cada `spec.md`; aquí se registra el resumen, el estado y la trazabilidad.

Estados: Propuesto · Aprobado · Implementado · Verificado · Retirado.

## Funcionales

| ID | Resumen | Spec | Estado | Tareas |
|----|---------|------|--------|--------|
| FR-001-01 | Interpretar descripción en partidas estructuradas con Bedrock | 001 | Propuesto | T-004, T-008, T-015, T-019 |
| FR-001-02 | Marcar partidas incompletas con preguntas, sin inventar datos | 001 | Propuesto | T-004, T-008, T-015 |
| FR-001-03 | Normalizar medidas a milímetros | 001 | Propuesto | T-002 |
| FR-001-04 | Calcular área, metros lineales e importe con el catálogo | 001 | Propuesto | T-005 |
| FR-001-05 | Marcar partidas `sin_precio` cuando falta el material | 001 | Propuesto | T-005 |
| FR-001-06 | Subtotal, IVA configurable y total en MXN | 001 | Propuesto | T-002, T-005 |
| FR-001-07 | Guardar borrador en DynamoDB | 001 | Propuesto | T-008, T-014 |
| FR-001-08 | Obtener cotización por ID | 001 | Propuesto | T-009, T-014 |
| FR-001-09 | 404 `COTIZACION_NO_ENCONTRADA` | 001 | Propuesto | T-009 |
| FR-001-10 | Editar partidas de un borrador y recalcular | 001 | Propuesto | T-004, T-010 |
| FR-001-11 | Consultar catálogo de precios | 001 | Propuesto | T-003, T-007, T-013, T-024 |
| FR-001-12 | Endpoint de salud sin dependencias | 001 | Propuesto | T-017 |

## No funcionales

| ID | Resumen | Spec | Estado | Tareas |
|----|---------|------|--------|--------|
| NFR-001-01 | Despliegue en `us-east-2` con CDK C# | 001 | Propuesto | T-021, T-025 |
| NFR-001-02 | Solo recursos de pago por uso | 001 | Propuesto | T-020, T-022 |
| NFR-001-03 | Configuración por variables de entorno, sin secretos | 001 | Propuesto | T-011, T-028 |
| NFR-001-04 | p95 menor a 15 s para hasta 5 partidas | 001 | Propuesto | T-027 |
| NFR-001-05 | 503 `COPILOTO_NO_DISPONIBLE` ante fallas de Bedrock | 001 | Propuesto | T-015, T-018 |
| NFR-001-06 | 400 `DESCRIPCION_INVALIDA` sin invocar Bedrock | 001 | Propuesto | T-008 |
| NFR-001-07 | Throttling y CORS restringido | 001 | Propuesto | T-020, T-022 |
| NFR-001-08 | Rol de Lambda de mínimo privilegio | 001 | Propuesto | T-023 |
| NFR-001-09 | Logs estructurados, retención 7 días | 001 | Propuesto | T-016, T-022 |
| NFR-001-10 | Errores con esquema `Error` en español | 001 | Propuesto | T-001, T-018 |
| NFR-001-11 | 401 `NO_AUTENTICADO` sin JWT válido | 001 | Propuesto | T-030, T-034 |
| NFR-001-12 | 404 en cotizaciones ajenas | 001 | Propuesto | T-033 |
| NFR-001-13 | Idempotencia de borradores | 001 | Propuesto | T-037 |
| NFR-001-14 | Caché del catálogo de precios | 001 | Implementado | T-035 |
| NFR-001-15 | Caché de interpretación del modelo | 001 | Implementado | T-036 |
| NFR-001-16 | 422 `CONTENIDO_NO_PERMITIDO` por Guardrails | 001 | Propuesto | T-038 |
| NFR-001-17 | 429 `LIMITE_EXCEDIDO` | 001 | Propuesto | T-039 |
| NFR-001-18 | Cumplir los NFR transversales | 001 | Propuesto | T-043 |

## Spec 002 (borrador)

| ID | Resumen | Spec | Estado | Tareas |
|----|---------|------|--------|--------|
| FR-002-01 | Carga de manuales por administrador y sincronización | 002 | Propuesto | T-005 |
| FR-002-02 | 403 `ACCESO_DENEGADO` para no administradores | 002 | Propuesto | T-005 |
| FR-002-03 | Recuperar fragmentos por partida | 002 | Propuesto | T-006, T-007 |
| FR-002-04 | Advertencias técnicas con cita | 002 | Propuesto | T-007 |
| FR-002-05 | Sin advertencia si no hay fragmento relevante | 002 | Propuesto | T-006, T-007 |
| FR-002-06 | Consulta técnica con citas | 002 | Propuesto | T-008, T-009 |
| FR-002-07 | Respuesta explícita sin respaldo | 002 | Propuesto | T-008 |
| FR-002-08 | Reemplazo de versiones de manual | 002 | Propuesto | T-010 |
| NFR-002-01 | Knowledge Bases + Cohere Embed v4 + S3 Vectors en `us-east-2` | 002 | Propuesto | T-001, T-002 |
| NFR-002-02 | Cifrado KMS y bloqueo público | 002 | Propuesto | T-002 |
| NFR-002-03 | Fragmentos no confiables y Guardrails con grounding | 002 | Propuesto | T-008 |
| NFR-002-04 | p95 del borrador menor a 15 s con recuperación | 002 | Propuesto | T-012 |
| NFR-002-05 | Caché de recuperación | 002 | Propuesto | T-006 |
| NFR-002-06 | 85 % de acierto y 0 respuestas sin cita | 002 | Propuesto | T-011 |
| NFR-002-07 | Auditoría de manuales usados sin texto del usuario | 002 | Propuesto | T-007, T-008 |
| NFR-002-08 | Cumplir los NFR transversales | 002 | Propuesto | Todas |

## Spec 003

| ID | Resumen | Spec | Estado | Tareas |
|----|---------|------|--------|--------|
| FR-003-01 | Dominio de Cognito con managed login (versión 2) | 003 | Verificado | T-001 |
| FR-003-02 | Un estilo de marca para el cliente web con `Settings` versionado | 003 | Implementado | T-002, T-005, T-009 |
| FR-003-03 | Paleta del front en modo claro | 003 | Implementado | T-008 |
| FR-003-04 | Logo de Corte Limpio en el formulario | 003 | Implementado | T-006, T-009 |
| FR-003-05 | `lang=es` en la URL de autorización | 003 | Implementado | T-012 |
| FR-003-06 | Registro, MFA, inicio de sesión y recuperación funcionan con el estilo nuevo | 003 | Propuesto | T-013 |
| NFR-003-01 | Solo CDK, sin cambios en consola | 003 | Implementado | T-004, T-011 |
| NFR-003-02 | Sin reemplazo de dominio, User Pool ni cliente | 003 | Implementado | T-003, T-011 |
| NFR-003-03 | Sin cambios al User Pool ni al cliente | 003 | Implementado | T-003, T-011 |
| NFR-003-04 | Plantilla menor a 1 MB | 003 | Implementado | T-010 |
| NFR-003-05 | Logo y `Settings` como recursos incrustados | 003 | Implementado | T-006, T-007 |
| NFR-003-06 | Sin costo por hora ni costo adicional | 003 | Implementado | T-003 |

## Spec 004 (validación manual acotada en producción el 2026-12-14; E2E completo y p95 pendientes)

| ID | Resumen | Spec | Estado | Tareas |
|----|---------|------|--------|--------|
| FR-004-01 | Listar solo las cotizaciones del usuario, de la más reciente a la más antigua | 004 | Implementado | T-005, T-007, T-008 |
| FR-004-02 | Paginación con `limite` (1 a 50, 20 por defecto) y `siguienteCursor` | 004 | Implementado | T-005, T-007 |
| FR-004-03 | Página siguiente sin repetir ni omitir | 004 | Implementado | T-007 |
| FR-004-04 | Resumen con partidas, pendientes, total y descripción corta | 004 | Implementado | T-003, T-008 |
| FR-004-05 | `total` tomado de lo guardado, sin recalcular | 004 | Implementado | T-003 |
| FR-004-06 | Filtro de activas o archivadas | 004 | Implementado | T-007, T-008 |
| FR-004-07 | Lista vacía con 200 y sin cursor | 004 | Implementado | T-007, T-008 |
| FR-004-08 | Archivar con `archivadaEn` en UTC | 004 | Implementado | T-002, T-005, T-008 |
| FR-004-09 | Restaurar una cotización archivada | 004 | Implementado | T-002, T-005, T-008 |
| FR-004-10 | Archivar y restaurar idempotentes | 004 | Implementado | T-002 |
| FR-004-11 | `archivada` y `archivadaEn` en la cotización | 004 | Implementado | T-001, T-006 |
| FR-004-12 | 409 `COTIZACION_NO_EDITABLE` al editar una archivada | 004 | Implementado | T-002, T-008 |
| NFR-004-01 | Partición derivada solo del `sub` del token | 004 | Implementado | T-005, T-007 |
| NFR-004-02 | 404 indistinto para cotizaciones ajenas | 004 | Implementado | T-008 |
| NFR-004-03 | Cursor opaco validado (base64url, v1, ULID, 128 caracteres) | 004 | Implementado | T-004 |
| NFR-004-04 | 400 `PARAMETROS_INVALIDOS` para parámetros inválidos o desconocidos | 004 | Implementado | T-008 |
| NFR-004-05 | Cuerpo de archivo estricto de 1 KB | 004 | Implementado | T-008 |
| NFR-004-06 | Query por partición con bucle de máximo 5 lecturas, sin Scan | 004 | Implementado | T-007 |
| NFR-004-07 | Sin índices ni cambios de tabla ni costo por hora | 004 | Implementado | T-010 |
| NFR-004-08 | Ítems anteriores sin atributo se leen como activos | 004 | Implementado | T-006 |
| NFR-004-09 | `no-store` y sin caché compartida de la lista | 004 | Implementado | T-008 |
| NFR-004-10 | Auditoría de archivar y restaurar sin datos personales | 004 | Implementado | T-005 |
| NFR-004-11 | Autorizador, validador y WAF; IAM sin cambios | 004 | Implementado | T-009, T-010 |
| NFR-004-12 | p95 menor a 1 s para 20 cotizaciones | 004 | Propuesto | T-014 |
| NFR-004-13 | Contrato 0.3.0 solo aditivo | 004 | Implementado | T-001, T-013 |
| NFR-004-14 | DTOs explícitos, sin entidad ni atributos internos | 004 | Implementado | T-008 |
| NFR-004-15 | Fechas con `IReloj` / `TimeProvider` | 004 | Implementado | T-002, T-005 |
| NFR-004-16 | Managed login con la paleta del logo | 004 | Implementado | T-016 |

## Spec 005 (búsqueda y resumen validados manualmente en producción el 2026-12-14; medición p95 y E2E pendientes)

| ID | Resumen | Spec | Estado | Tareas |
|----|---------|------|--------|--------|
| FR-005-01 | Búsqueda con todos los filtros combinados | 005 | Implementado | T-004, T-008, T-009 |
| FR-005-02 | Texto en cliente o descripción, normalizado | 005 | Implementado | T-002, T-004 |
| FR-005-03 | Filtro de estado | 005 | Implementado | T-004 |
| FR-005-04 | Rango de fechas en hora de CDMX | 005 | Implementado | T-003, T-007 |
| FR-005-05 | Activas o archivadas | 005 | Implementado | T-004 |
| FR-005-06 | Paginación con cursor | 005 | Implementado | T-006, T-008 |
| FR-005-07 | `revisionCompleta: false` al llegar al tope | 005 | Implementado | T-008 |
| FR-005-08 | Resumen con contadores y mes en curso | 005 | Implementado | T-005, T-008, T-009 |
| FR-005-09 | Suma `decimal` de totales guardados | 005 | Implementado | T-005 |
| FR-005-10 | Resumen parcial con `completo: false` | 005 | Implementado | T-008 |
| FR-005-11 | Usuario sin cotizaciones | 005 | Implementado | T-005, T-009 |
| NFR-005-01 | Partición solo del token | 005 | Implementado | T-007, T-009 |
| NFR-005-02 | Validación estricta, 400 sin consultar DynamoDB | 005 | Implementado | T-006, T-009 |
| NFR-005-03 | Cursor ligado a los filtros | 005 | Implementado | T-006 |
| NFR-005-04 | Rango de ULID en la condición de clave, sin Scan | 005 | Implementado | T-003, T-007 |
| NFR-005-05 | Texto y estado filtrados en la Lambda | 005 | Implementado | T-004, T-008 |
| NFR-005-06 | Tope de 10 lecturas | 005 | Implementado | T-007 |
| NFR-005-07 | Sin atributos, índices, migraciones ni cambios de IAM | 005 | Implementado | T-011 |
| NFR-005-08 | `private, no-store` y sin caché compartida | 005 | Implementado | T-009 |
| NFR-005-09 | Logs sin texto buscado ni datos del cliente | 005 | Implementado | T-008 |
| NFR-005-10 | Autorizador, validador y `/resumen` antes de `{id}` | 005 | Implementado | T-009, T-010 |
| NFR-005-11 | Fechas con `IReloj` y `TimeZoneInfo` | 005 | Implementado | T-003, T-005 |
| NFR-005-12 | p95 de búsqueda y resumen | 005 | Pendiente de medición en producción | T-013 |
| NFR-005-13 | Contrato 0.4.0 aditivo | 005 | Implementado | T-001 |
| NFR-005-14 | DTOs `sealed record` y asincronía con `CancellationToken` | 005 | Implementado | T-009 |

## Spec 006: Catálogo personal (separación por cuenta validada manualmente en producción el 2026-12-14; p95 y E2E pendientes)

| ID | Resumen | Spec | Estado | Tareas |
|----|---------|------|--------|--------|
| FR-006-01 | `GET /v1/catalogo` devuelve el catálogo efectivo con el esquema actual | 006 | Implementado | T-003, T-008 |
| FR-006-02 | Sin capa personal, el efectivo es el catálogo base | 006 | Implementado | T-003, T-008 |
| FR-006-03 | `GET /v1/catalogo/personal` con origen, estado, precio base y límites | 006 | Implementado | T-003, T-006, T-008 |
| FR-006-04 | Crear vidrio propio con clave derivada del nombre | 006 | Implementado | T-006, T-008 |
| FR-006-05 | Crear perfil propio por línea y acabado | 006 | Implementado | T-006, T-008 |
| FR-006-06 | 409 `MATERIAL_DUPLICADO` si la clave ya existe | 006 | Implementado | T-006, T-008 |
| FR-006-07 | 400 `CATEGORIA_NO_PERMITIDA` al crear mano de obra | 006 | Implementado | T-006, T-008 |
| FR-006-08 | Ajustar precio o estado de un material base (sin renombrar) | 006 | Implementado | T-006, T-008 |
| FR-006-09 | Editar precio, estado o nombre de un propio | 006 | Implementado | T-006, T-008 |
| FR-006-10 | Borrar propio o quitar ajuste; 404 si no hay nada que borrar | 006 | Implementado | T-006, T-008 |
| FR-006-11 | Ajuste masivo por porcentaje a los activos de una categoría | 006 | Implementado | T-002, T-007, T-008 |
| FR-006-12 | Copiloto y calculadora usan el catálogo efectivo | 006 | Implementado | T-005 |
| FR-006-13 | Las cotizaciones guardadas no se recalculan solas | 006 | Implementado | T-005 |
| FR-006-14 | Material inactivo o inexistente deja la partida `sin_precio` | 006 | Implementado | T-003, T-005 |
| FR-006-15 | 409 `LIMITE_MATERIALES` al pasar de 200 propios | 006 | Implementado | T-006 |

| ID | Resumen | Spec | Estado | Tareas |
|----|---------|------|--------|--------|
| NFR-006-01 | Capa personal en la partición del usuario derivada del token | 006 | Implementado | T-004 |
| NFR-006-02 | Nadie escribe en `CATALOGO` ni ve la capa de otro usuario | 006 | Implementado | T-008 |
| NFR-006-03 | Validación estricta del cuerpo; 400 sin escribir | 006 | Implementado | T-002, T-008 |
| NFR-006-04 | Validar `{categoria}` y `{clave}` antes de leer | 006 | Implementado | T-008 |
| NFR-006-05 | Capa personal en un `Query` sin caché; el base sigue cacheado | 006 | Implementado | T-004 |
| NFR-006-06 | Precios solo en el back con `decimal`; el prompt no lleva precios | 006 | Implementado | T-002 |
| NFR-006-07 | Máximo 300 claves al copiloto; nombres validados y tratados como datos | 006 | Implementado | T-005 |
| NFR-006-08 | Auditoría por escritura sin nombres propios ni precios | 006 | Implementado | T-006 |
| NFR-006-09 | Ajuste masivo idempotente, por lotes y con reversión | 006 | Implementado | T-004, T-007 |
| NFR-006-10 | Rutas con Cognito y validadores; literales sin choque con parámetros | 006 | Implementado | T-008, T-009 |
| NFR-006-11 | `private, no-store` en todas las rutas de catálogo | 006 | Implementado | T-008 |
| NFR-006-12 | Contrato aditivo; el front 005 sigue funcionando | 006 | Implementado | T-001 |
| NFR-006-13 | p95 de `GET /v1/catalogo` < 400 ms | 006 | Pendiente de medición en producción | T-012 |
| NFR-006-14 | Escrituras en la tabla principal (incluidos `DeleteItem` y `BatchWriteItem`) solo sobre `USR#*` | 006 | Implementado | T-009, T-010 |

## Spec 007 (WhatsApp y vista pública validados manualmente en producción el 2026-12-14; p95, descarga real del PDF y E2E móvil pendientes): Compartir por WhatsApp, vista pública y PDF

| ID | Resumen | Spec | Estado | Tareas |
|----|---------|------|--------|--------|
| FR-007-01 | Obtener el perfil del taller o 404 | 007 | Implementado | T-007, T-009 |
| FR-007-02 | Guardar el perfil del taller completo | 007 | Implementado | T-002, T-007, T-009 |
| FR-007-03 | Plantilla de mensaje por defecto | 007 | Implementado | T-002, T-007, T-009 |
| FR-007-04 | Plantilla solo con marcadores permitidos y con `{enlace}` | 007 | Implementado | T-002, T-007, T-009 |
| FR-007-05 | Cambiar el nombre del cliente | 007 | Implementado | T-007, T-009 |
| FR-007-06 | Crear enlace o actualizar la instantánea conservando el token | 007 | Implementado | T-008, T-009 |
| FR-007-07 | 409 `COTIZACION_INCOMPLETA` con la lista ordenada de pendientes | 007 | Implementado | T-003, T-008, T-009 |
| FR-007-08 | No compartir archivadas; archivar revoca el enlace | 007 | Implementado | T-008, T-009 |
| FR-007-09 | Vigencia al fin del día en CDMX | 007 | Implementado | T-004, T-008, T-009 |
| FR-007-10 | Consultar el estado del enlace | 007 | Propuesto | T-008, T-009 |
| FR-007-11 | Marcar `desactualizado` si la cotización cambió | 007 | Implementado | T-008, T-009 |
| FR-007-12 | Revocar de forma idempotente | 007 | Implementado | T-008, T-009 |
| FR-007-13 | Emitir un enlace nuevo y revocar el anterior | 007 | Implementado | T-008, T-009 |
| FR-007-14 | Contenido de la instantánea pública | 007 | Implementado | T-004, T-008, T-009 |
| FR-007-15 | Partidas legibles con precio por pieza calculado por el back | 007 | Implementado | T-004, T-008, T-009 |
| FR-007-16 | La instantánea excluye ids, descripción, notas, preguntas y claves | 007 | Implementado | T-004, T-008, T-009 |
| FR-007-17 | Lectura pública con contador de vistas | 007 | Implementado | T-008, T-009 |
| FR-007-18 | 404 `ENLACE_NO_DISPONIBLE` idéntico en todos los casos negativos | 007 | Implementado | T-008, T-009 |

| ID | Resumen | Spec | Estado | Tareas |
|----|---------|------|--------|--------|
| NFR-007-01 | Token de 256 bits; llave pública por SHA-256 | 007 | Implementado | T-005, T-006 |
| NFR-007-02 | Logs sin token, instantánea ni datos personales | 007 | Implementado | T-008 |
| NFR-007-03 | Ruta pública sin autorizador con regla de WAF dedicada | 007 | Implementado | T-010 |
| NFR-007-04 | Encabezados `no-store`, `noindex` y `no-referrer` | 007 | Implementado | T-009 |
| NFR-007-05 | Escrituras atómicas con `TransactWriteItems` y condición | 007 | Implementado | T-006 |
| NFR-007-06 | TTL y comprobación de vigencia al leer | 007 | Implementado | T-006 |
| NFR-007-07 | Lectura pública O(1); falla del contador no rompe la respuesta | 007 | Implementado | T-006 |
| NFR-007-08 | Instantánea menor a 64 KB | 007 | Implementado | T-004 |
| NFR-007-09 | `DeleteItem` solo sobre `COMP#*`; TTL en la tabla | 007 | Implementado | T-006, T-010, T-011 |
| NFR-007-10 | p95 de la lectura pública < 500 ms | 007 | Propuesto | T-013 |
| NFR-007-11 | Contrato aditivo; el front 005 sigue funcionando | 007 | Implementado | T-001 |
| NFR-007-12 | Importes del back, sin recalcular en clientes | 007 | Implementado | T-004 |
| NFR-007-13 | Validación de teléfono, correo y textos del perfil | 007 | Implementado | T-002 |

## Spec 008 (imágenes en conversación validadas manualmente en producción el 2026-12-14; smoke autenticado, guardrail con imágenes, p95 y E2E pendientes): Conversación con imágenes y voz

| ID | Resumen | Spec | Estado | Tareas |
|----|---------|------|--------|--------|
| FR-008-01 | Solicitar hasta 3 cargas con POST prefirmado | 008 | Implementado | T-004, T-007, T-008 |
| FR-008-02 | Condiciones de la firma: llave, tipo, tamaño, KMS y 15 minutos | 008 | Implementado | T-004 |
| FR-008-03 | Borrador con imágenes; descripción vacía solo con imágenes | 008 | Implementado | T-007 |
| FR-008-04 | El borrador guarda el turno 1 | 008 | Implementado | T-007 |
| FR-008-05 | Mensaje nuevo con historial, estado actual e imágenes | 008 | Implementado | T-007, T-008 |
| FR-008-06 | Aplicar eliminar, actualizar y agregar; recalcular | 008 | Implementado | T-003, T-007 |
| FR-008-07 | Actualizar solo los campos enviados; `null` vacía el campo | 008 | Implementado | T-003, T-007 |
| FR-008-08 | Cambios inválidos se descartan completos; un reintento y luego 503 | 008 | Implementado | T-003, T-007 |
| FR-008-09 | Respuesta con cotización y turno | 008 | Implementado | T-003, T-007, T-008 |
| FR-008-10 | Turno sin cambios no modifica la cotización | 008 | Implementado | T-003, T-007 |
| FR-008-11 | Historial de la conversación | 008 | Implementado | T-007, T-008 |
| FR-008-12 | 409 en cotizaciones archivadas | 008 | Implementado | T-007 |
| FR-008-13 | 409 `CONVERSACION_LLENA` a los 30 turnos | 008 | Implementado | T-003, T-007 |
| FR-008-14 | 400 `IMAGEN_INVALIDA` sin invocar a Bedrock | 008 | Implementado | T-007 |
| FR-008-15 | 422 si el Guardrail interviene; no se guarda el turno | 008 | Implementado | T-007 |

| ID | Resumen | Spec | Estado | Tareas |
|----|---------|------|--------|--------|
| NFR-008-01 | Bucket privado, KMS, TLS, sin CORS y con expiración de 1 día | 008 | Implementado | T-009, T-010 |
| NFR-008-02 | IAM solo sobre `cargas/*` y KMS vía S3 | 008 | Implementado | T-009, T-010 |
| NFR-008-03 | Llave de S3 derivada del hash del token | 008 | Implementado | T-004 |
| NFR-008-04 | Validar tamaño, firma y dimensiones por bytes | 008 | Implementado | T-002 |
| NFR-008-05 | Borrar imágenes al terminar y uso único de la carga | 008 | Implementado | T-004, T-007 |
| NFR-008-06 | No persistir imágenes ni su contenido | 008 | Implementado | T-007 |
| NFR-008-07 | Turno y cotización en una transacción con `turnos` | 008 | Implementado | T-005 |
| NFR-008-08 | Salida de `aplicar_cambios` validada contra esquema | 008 | Implementado | T-006 |
| NFR-008-09 | Texto e imágenes tratados como datos; sin precios | 008 | Implementado | T-006 |
| NFR-008-10 | Guardrail con `TEXT` e `IMAGE` | 008 | Implementado | T-006, T-009, T-012 |
| NFR-008-11 | Límites de 22 s y 12 s; Lambda a 28 s | 008 | Implementado | T-006, T-009 |
| NFR-008-12 | Idempotencia de mensajes | 008 | Implementado | T-007 |
| NFR-008-13 | Cuota ponderada por imagen y tope de cargas | 008 | Implementado | T-007 |
| NFR-008-14 | Sin caché del copiloto con imágenes ni en mensajes | 008 | Implementado | T-007 |
| NFR-008-15 | Auditoría por conteos, sin texto ni imágenes | 008 | Implementado | T-007 |
| NFR-008-16 | Cuerpos JSON menores a 16 KB | 008 | Implementado | T-008 |
| NFR-008-17 | p95 de 10 s sin imágenes y 20 s con 3 | 008 | Pendiente de medición en producción | T-012 |
| NFR-008-18 | Contrato aditivo; el front 005 sigue funcionando | 008 | Implementado | T-001 |

## Transversales (aplican a toda spec)

**Cambio de MFA:** el ADR-0015 reemplaza parcialmente ADR-0003: MFA TOTP es opcional y cada usuario lo activa desde `/perfil`. Las cuentas existentes no conservan automáticamente su estado anterior; deben reactivar TOTP por sí mismas. La prueba manual del login (spec 003, T-013) y la activación real del 2FA siguen pendientes.

Redactados en EARS. Toda spec los hereda (constitución P12, P13 y P14).

| ID | Requisito | ADR |
|----|-----------|-----|
| NFR-T-01 | El sistema DEBERÁ mantener una cobertura de pruebas unitarias e integración de al menos 90 % de líneas y 90 % de ramas. | 0004 |
| NFR-T-02 | El sistema DEBERÁ mantener un puntaje de mutación de al menos 90 % medido con Stryker.NET. | 0004 |
| NFR-T-03 | Cuando se despliegue una versión, el sistema DEBERÁ ejecutar pruebas de smoke contra el entorno y DEBERÁ marcar el despliegue como fallido si alguna falla. | 0004 |
| NFR-T-04 | Las pruebas de integración DEBERÁN ejecutar la Api completa en memoria con DynamoDB Local y Bedrock simulado, sin llamar a AWS real. | 0004 |
| NFR-T-05 | El sistema DEBERÁ autenticar a los usuarios con Amazon Cognito usando Authorization Code con PKCE y DEBERÁ permitir que cada usuario active o desactive MFA TOTP desde su perfil. | 0003, 0015 |
| NFR-T-06 | Cuando un usuario acceda a un recurso, el sistema DEBERÁ verificar que le pertenece antes de leerlo o modificarlo. | 0003 |
| NFR-T-07 | El sistema DEBERÁ filtrar el tráfico con AWS WAF regional usando reglas administradas y una regla de tasa por IP. | 0003 |
| NFR-T-08 | Si un cliente supera su cuota, entonces el sistema DEBERÁ rechazar las solicitudes excedentes con estado 429. | 0003 |
| NFR-T-09 | El sistema DEBERÁ cifrar los datos en reposo con una llave KMS administrada por el cliente con rotación y en tránsito con TLS 1.2 o superior. | 0003 |
| NFR-T-10 | Si una solicitud tiene campos desconocidos, tipos inválidos o un cuerpo mayor a 16 KB, entonces el sistema DEBERÁ rechazarla con estado 400. | 0003 |
| NFR-T-11 | El sistema DEBERÁ responder con los encabezados HSTS, `X-Content-Type-Options`, `Content-Security-Policy` y `Cache-Control: no-store` en respuestas con datos del usuario. | 0003 |
| NFR-T-12 | Si ocurre una condición no controlada, entonces el sistema DEBERÁ fallar cerrado y responder 500 genérico con `solicitudId`, sin trazas ni detalles internos. | 0003 |
| NFR-T-13 | Cuando se cree o modifique un recurso, el sistema DEBERÁ registrar un evento de auditoría sin datos personales y DEBERÁ alertar ante errores 5xx, picos de 4xx y bloqueos de WAF. | 0003 |
| NFR-T-14 | El sistema DEBERÁ usar dependencias con versión fija, sin vulnerabilidades altas o críticas, y DEBERÁ generar un SBOM por versión. | 0003 |
| NFR-T-15 | Cuando se proponga un cambio, el sistema DEBERÁ ejecutar escaneo de secretos y análisis estático, y DEBERÁ bloquear el cambio ante hallazgos altos o críticos. | 0003 |
| NFR-T-16 | El sistema DEBERÁ tratar la salida del modelo como no confiable, validarla contra esquema y aplicar Bedrock Guardrails a la entrada. | 0003 |
| NFR-T-17 | El sistema DEBERÁ cachear lecturas repetibles en dos niveles con claves aisladas por usuario y DEBERÁ invalidarlas al escribir. | 0005 |
| NFR-T-18 | Cuando una operación de creación reciba un `Idempotency-Key` repetido, el sistema DEBERÁ devolver el resultado original sin repetir efectos. | 0005 |
| NFR-T-19 | El sistema DEBERÁ mantener los servicios sin estado y con concurrencia máxima configurada para escalar horizontalmente con techo de costo. | 0005 |
| NFR-T-20 | El sistema DEBERÁ pasar cdk-nag AwsSolutions sin errores y con toda supresión justificada. | 0003 |
| NFR-T-21 | Donde existan secretos, el sistema DEBERÁ guardarlos en AWS Secrets Manager o SSM SecureString cifrados con KMS. | 0003 |
| NFR-T-22 | El sistema DEBERÁ otorgar a cada rol solo las acciones y recursos que necesita, sin comodines de acción. | 0003 |
