# Spec 004: Mis cotizaciones (gestor e historial por usuario)

- **ID:** 004-mis-cotizaciones
- **Estado:** Historial con dos cuentas validado manualmente en producción el 2026-12-14; E2E completo (T-013) y medición p95 (T-014) pendientes.
- **Fecha:** 2026-12-13
- **Repos afectados:** back (dueño del contrato y de estos requisitos) · front (spec 004 de interfaz)

## 1. Contexto

Hoy el usuario genera una cotización y solo puede volver a ella si guardó el enlace. No hay forma de ver lo que cotizó antes, retomar un borrador pendiente ni ordenar su trabajo. Para que Corte Limpio se use como herramienta diaria del taller, cada usuario necesita su propio espacio: una lista de sus cotizaciones, de la más reciente a la más antigua, con lo esencial a la vista, y la posibilidad de archivar las que ya no le interesan sin perderlas.

Esta spec define el API. La interfaz está en la spec 004 del front. Los datos ya están particionados por usuario (`PK = USR#<sha256(sub)>`, `SK = COT#<ULID>`), así que el historial se resuelve con una consulta por partición, sin índices nuevos ni cambios de tabla.

## 2. Alcance

### Dentro

- `GET /v1/cotizaciones`: lista paginada de las cotizaciones del usuario autenticado, de la más reciente a la más antigua.
- Resumen por cotización, calculado y guardado por el back (nada de montos calculados en el cliente).
- Archivar y restaurar una cotización (borrado lógico reversible) con `PUT /v1/cotizaciones/{id}/archivo`.
- Filtro de activas o archivadas.
- Campos `archivada` y `archivadaEn` en la cotización.
- Bloqueo de edición de partidas en cotizaciones archivadas.
- Contrato 0.3.0 (aditivo), IaC, pruebas, smoke y documentación.

### Fuera

- Búsqueda por texto o por cliente, filtros por fecha y ordenamientos alternos (spec futura; exigen atributos normalizados y su migración).
- Borrado físico de cotizaciones.
- Duplicar cotizaciones, exportar a PDF y compartir con el cliente final.
- Métricas agregadas (total cotizado por mes, conversión).
- Multi-taller, roles y cotizaciones compartidas entre usuarios.
- Cambios al copiloto de Bedrock, al prompt o al catálogo.

## 3. Actores y glosario

| Término | Significado |
|---------|-------------|
| Usuario | Persona autenticada en Cognito. Su identidad es el `sub` del access token; nunca un parámetro del cliente. |
| Propietario | Usuario cuyo `sub` creó la cotización. Solo él puede verla, listarla, editarla o archivarla. |
| Resumen | Vista reducida de una cotización para la lista (sin partidas completas). |
| Archivada | Cotización oculta de la lista por defecto, consultable y restaurable, no editable. |
| Cursor | Texto opaco que el API entrega para pedir la siguiente página. |

## 4. Requisitos funcionales (EARS)

| ID | Requisito |
|----|-----------|
| FR-004-01 | Cuando un usuario autenticado solicite `GET /v1/cotizaciones`, el sistema DEBERÁ devolver únicamente las cotizaciones de ese usuario, ordenadas de la más reciente a la más antigua por su identificador ULID. |
| FR-004-02 | El sistema DEBERÁ paginar la lista con el parámetro `limite` (entero de 1 a 50, 20 por defecto) y DEBERÁ incluir `siguienteCursor` solo cuando existan más cotizaciones que cumplan el filtro. |
| FR-004-03 | Cuando el cliente envíe un `cursor` recibido del API, el sistema DEBERÁ devolver la página siguiente sin repetir ni omitir cotizaciones. |
| FR-004-04 | El sistema DEBERÁ devolver por cada cotización de la lista: `id`, `cliente` (o null), `descripcionCorta` (máximo 140 caracteres, cortada por el servidor sin partir caracteres), `estado`, `archivada`, `numeroPartidas`, `partidasPendientes` (partidas `incompleta` o `sin_precio`), `total`, `moneda`, `creadaEn` y `actualizadaEn`. |
| FR-004-05 | El sistema DEBERÁ tomar `total` del valor guardado por el back al crear o recalcular la cotización, sin recalcularlo al listar. |
| FR-004-06 | Mientras el parámetro `archivadas` sea `false` o no venga, el sistema DEBERÁ listar solo cotizaciones activas; cuando sea `true`, DEBERÁ listar solo las archivadas. |
| FR-004-07 | Si el usuario no tiene cotizaciones que cumplan el filtro, entonces el sistema DEBERÁ responder 200 con `cotizaciones` vacío y sin `siguienteCursor`. |
| FR-004-08 | Cuando el propietario envíe `PUT /v1/cotizaciones/{id}/archivo` con `{ "archivada": true }`, el sistema DEBERÁ marcarla como archivada con `archivadaEn` en UTC y DEBERÁ devolver la cotización completa. |
| FR-004-09 | Cuando el propietario envíe `PUT /v1/cotizaciones/{id}/archivo` con `{ "archivada": false }`, el sistema DEBERÁ restaurarla, dejar `archivadaEn` en null y devolver la cotización completa. |
| FR-004-10 | Cuando se archive una cotización ya archivada o se restaure una activa, el sistema DEBERÁ responder 200 con la cotización sin cambiar `archivadaEn` ni `actualizadaEn` (operación idempotente). |
| FR-004-11 | El sistema DEBERÁ incluir `archivada` y `archivadaEn` en la respuesta de `GET /v1/cotizaciones/{id}`, de la generación de borradores y de la actualización de partidas. |
| FR-004-12 | Si se intenta actualizar las partidas de una cotización archivada, entonces el sistema DEBERÁ responder 409 `COTIZACION_NO_EDITABLE` sin modificarla. |

## 5. Requisitos no funcionales (EARS)

| ID | Requisito |
|----|-----------|
| NFR-004-01 | El sistema DEBERÁ derivar la partición a consultar solo del `sub` del access token validado; ningún parámetro, cursor ni encabezado del cliente DEBERÁ seleccionar el usuario. |
| NFR-004-02 | Si el `id` no existe o pertenece a otro usuario, entonces el sistema DEBERÁ responder 404 `COTIZACION_NO_ENCONTRADA` en archivar y restaurar, igual que en la consulta, sin distinguir ambos casos. |
| NFR-004-03 | El sistema DEBERÁ emitir el cursor como base64url de un JSON `{ "v": 1, "id": "<ULID>" }` de máximo 128 caracteres y DEBERÁ rechazar con 400 `PARAMETROS_INVALIDOS` cualquier cursor que no decodifique, no tenga versión 1 o no traiga un ULID válido. |
| NFR-004-04 | Si la consulta trae parámetros desconocidos, `limite` fuera de rango o no entero, o `archivadas` distinto de `true` o `false`, entonces el sistema DEBERÁ responder 400 `PARAMETROS_INVALIDOS` sin consultar DynamoDB. |
| NFR-004-05 | Si el cuerpo de archivar trae campos desconocidos, un tipo distinto de booleano o pesa más de 1 KB, entonces el sistema DEBERÁ responder 400 `PARAMETROS_INVALIDOS`. |
| NFR-004-06 | El sistema DEBERÁ resolver cada página con `Query` sobre la partición del usuario (`begins_with(SK, "COT#")`, `ScanIndexForward = false`, `ProjectionExpression`) y DEBERÁ repetir la consulta hasta llenar `limite` o agotar la partición, con un máximo de 5 lecturas por solicitud; nunca DEBERÁ usar `Scan`. |
| NFR-004-07 | El sistema DEBERÁ funcionar sin índices secundarios nuevos, sin cambiar las claves ni la configuración de la tabla y sin recursos con costo por hora. |
| NFR-004-08 | El sistema DEBERÁ tratar como activa toda cotización guardada sin el atributo `archivada`, sin migración de datos. |
| NFR-004-09 | El sistema DEBERÁ responder la lista y el archivado con `Cache-Control: no-store` y no DEBERÁ cachear la lista en ningún nivel compartido. |
| NFR-004-10 | Cuando se archive o restaure una cotización, el sistema DEBERÁ registrar un evento de auditoría con el hash del usuario, el `id`, la acción y el `solicitudId`, sin correo, cliente ni descripción. |
| NFR-004-11 | El sistema DEBERÁ exponer las dos operaciones nuevas en API Gateway con el autorizador de Cognito, validación de solicitud y el WAF existente, y DEBERÁ conservar la política actual de la Lambda (ya incluye `dynamodb:Query` sobre el ARN de la tabla) sin agregar acciones ni comodines. |
| NFR-004-12 | El sistema DEBERÁ responder `GET /v1/cotizaciones` con p95 menor a 1 s en caliente para 20 cotizaciones, medido con 20 solicitudes contra el entorno desplegado. |
| NFR-004-13 | El contrato DEBERÁ subir a la versión 0.3.0 solo con cambios aditivos; las respuestas actuales DEBERÁN seguir siendo válidas para el front 0.2.1. |

| NFR-004-15 | El sistema DEBERÁ fijar `archivadaEn` y `actualizadaEn` con el `IReloj` existente (respaldado por `TimeProvider`), nunca con `DateTimeOffset.UtcNow` directo; el dominio recibe la fecha como parámetro. |
| NFR-004-16 | El managed login de Cognito DEBERÁ usar la paleta del logo definida en la spec 004 del front (botón y enlaces `#0154d6`, hover `#0644a4`, texto `#111e2f`, secundario `#646d78`, fondo `#f8f8f9`, formulario `#ffffff`, bordes `#dbdde0`, errores sin cambio), reemplazando los colores de FR-003-03. |
| NFR-004-14 | El sistema DEBERÁ responder con DTOs explícitos del contrato y nunca DEBERÁ serializar la entidad de dominio ni atributos internos de la tabla (`PK`, `SK`, `expiraEn`). |

## 5.1 Requisitos heredados

Se heredan todos los NFR transversales de `specs/requirements.md`. Esta spec especializa NFR-T-06 (propiedad del recurso), NFR-T-10 (validación de entrada), NFR-T-11 (`no-store`), NFR-T-13 (auditoría), NFR-T-17 (sin caché compartida de datos del usuario) y NFR-T-22 (IAM mínimo).

## 5.2 Lecciones aplicadas de fallas anteriores

Cada fila es una falla real del proyecto y el control que esta spec exige para no repetirla.

| Falla anterior | Control obligatorio en esta spec |
|----------------|----------------------------------|
| La API se desplegó pero el catálogo estaba vacío y las cotizaciones salían sin precio; nadie lo detectó hasta probar a mano. | T-013 exige prueba de punta a punta con una cuenta real en producción antes de cerrar, con evidencia. Las pruebas unitarias en verde no cierran la spec. |
| El WAF bloqueó el smoke porque el cliente no enviaba `User-Agent` (`NoUserAgent_HEADER`). | Toda prueba de smoke nueva usa el cliente con `User-Agent` existente; se agrega una prueba sin token que espera 401, no 403. |
| El stage se llamaba `v1` y las rutas quedaban `/v1/v1/...`. | Las rutas nuevas cuelgan del recurso `v1` existente; el smoke llama `.../api/v1/cotizaciones`. |
| El despliegue falló porque faltaba el rol de CloudWatch de API Gateway y la confianza OIDC. | `cdk diff CorteLimpioStack` con contextos de producción en el PR; solo se aceptan `[+]` de métodos y recursos de API Gateway, `[~]` del despliegue del stage y del código de la Lambda. Ningún reemplazo ni cambio de IAM. |
| La IA devolvió `linea_2_natural` y la clave del perfil se duplicó. | Esta spec no toca Bedrock, el prompt ni el catálogo; el prompt aprobado (`2026-12-13.2`) y su prueba de foto no cambian. |
| La revisión de dependencias falló por una caída de NuGet. | Si un paso de seguridad falla por una causa externa comprobada, se relanza el job; nunca se modifica `scripts/vulnerabilidades.ps1`, `ci.yml` ni un umbral. |
| La mutación completa en Windows estimaba horas. | En local se corre Stryker solo sobre los archivos cambiados (`--mutate`) y el gate completo en CI. |
| Datos de usuario expuestos por caché compartida (riesgo identificado en el BFF del catálogo). | La lista nunca entra en una caché compartida (NFR-004-09). |
| ID de cuenta en salidas y documentos. | Toda evidencia redacta el ID de la cuenta (`<cuenta>`). |

## 6. Criterios de aceptación

| ID | Requisitos | Dado / Cuando / Entonces |
|----|------------|--------------------------|
| CA-004-01 | FR-004-01, NFR-004-01 | Dado que el usuario A tiene 3 cotizaciones y el usuario B tiene 2, cuando A pide `GET /v1/cotizaciones`, entonces recibe solo sus 3, de la más reciente a la más antigua. |
| CA-004-02 | FR-004-02, FR-004-03 | Dado que A tiene 45 cotizaciones activas, cuando pide páginas de 20 siguiendo `siguienteCursor`, entonces recibe 20, 20 y 5, sin repetidas ni faltantes, y la última página no trae cursor. |
| CA-004-03 | FR-004-04, FR-004-05 | Dada una cotización con 3 partidas (una `sin_precio`) y total 3656.32, cuando aparece en la lista, entonces trae `numeroPartidas = 3`, `partidasPendientes = 1`, `total = 3656.32` y `descripcionCorta` de máximo 140 caracteres. |
| CA-004-04 | FR-004-06, FR-004-08, FR-004-09 | Dada una cotización activa, cuando A la archiva, entonces desaparece de la lista por defecto y aparece con `archivadas=true`; cuando la restaura, vuelve a la lista activa con `archivadaEn` null. |
| CA-004-05 | FR-004-10 | Dada una cotización archivada, cuando A la archiva de nuevo, entonces responde 200 y `archivadaEn` no cambia. |
| CA-004-06 | FR-004-12 | Dada una cotización archivada, cuando A intenta actualizar sus partidas, entonces responde 409 `COTIZACION_NO_EDITABLE` y la cotización no cambia. |
| CA-004-07 | NFR-004-02 | Dada una cotización de B, cuando A intenta archivarla, restaurarla o consultarla, entonces responde 404 `COTIZACION_NO_ENCONTRADA` y la cotización de B no cambia. |
| CA-004-08 | NFR-004-03, NFR-004-04 | Cuando A envía un cursor alterado, `limite=0`, `limite=51`, `limite=abc`, `archivadas=si` o un parámetro desconocido, entonces responde 400 `PARAMETROS_INVALIDOS` sin consultar DynamoDB. |
| CA-004-09 | NFR-004-05 | Cuando A envía `{ "archivada": "true" }`, `{ "archivada": true, "x": 1 }` o un cuerpo de más de 1 KB, entonces responde 400. |
| CA-004-10 | FR-004-07 | Dado un usuario sin cotizaciones, cuando pide la lista, entonces recibe 200 con `cotizaciones: []` y sin cursor. |
| CA-004-11 | NFR-004-08 | Dada una cotización guardada antes de esta spec (sin atributo `archivada`), cuando A pide la lista, entonces aparece como activa con `archivada = false`. |
| CA-004-12 | NFR-004-06 | Dadas 30 cotizaciones activas intercaladas con 30 archivadas, cuando A pide 20 activas, entonces recibe 20 en una sola respuesta, con a lo más 5 lecturas a DynamoDB. |
| CA-004-13 | NFR-004-11 | Cuando se llama `GET /v1/cotizaciones` o `PUT /v1/cotizaciones/{id}/archivo` sin token y con `User-Agent`, entonces responde 401. |
| CA-004-14 | NFR-004-12 | Cuando se miden 20 solicitudes de la lista con 20 cotizaciones contra producción, entonces el p95 en caliente es menor a 1 s. |
| CA-004-15 | NFR-004-13 | Cuando el front 0.2.1 consulta una cotización con el back 0.3.0, entonces la respuesta sigue siendo válida contra su esquema. |

## 7. Preguntas abiertas

- La spec 002 (RAG) tenía reservada la versión 0.3.0 del contrato; pasa a 0.4.0. Confirmar al aprobar.
- ¿Se agrega búsqueda por cliente en una spec siguiente? Requiere guardar `clienteNormalizado` y migrar las cotizaciones existentes.
