# Plan 004: Mis cotizaciones (gestor e historial por usuario)

- **Spec:** [spec.md](spec.md)
- **Estado:** Implementado y desplegado; E2E y p95 pendientes.

## 1. Resumen técnico

Dos operaciones nuevas sobre el modelo actual: `GET /v1/cotizaciones` consulta la partición del usuario (`USR#<sha256(sub)>`) con `Query` descendente por ULID y devuelve resúmenes paginados con cursor opaco; `PUT /v1/cotizaciones/{id}/archivo` marca o quita `archivadaEn` con una escritura condicionada. No hay índices nuevos, cambios de tabla, Bedrock ni recursos nuevos de costo.

## 2. Diseño por capas

| Capa | Componentes | Requisitos |
|------|-------------|------------|
| Presentación / API | `CotizacionesController`: `GET /v1/cotizaciones` (`ListarCotizacionesSolicitud` con `limite`, `cursor`, `archivadas`) y `PUT /v1/cotizaciones/{id}/archivo` (`CambiarArchivoSolicitud { archivada: bool }`). Rechazo de parámetros desconocidos con un filtro de acción que compara `Request.Query.Keys` contra la lista permitida. Respuestas como `sealed record` (`ListaCotizacionesRespuesta`, `ResumenCotizacionRespuesta`, `CotizacionRespuesta` existente), nunca la entidad de dominio; `[ProducesResponseType]` por cada estado del contrato; `CancellationToken` de la solicitud propagado hasta DynamoDB. `Cache-Control: no-store` por el middleware existente. | FR-004-01 a FR-004-12, NFR-004-03 a NFR-004-05, NFR-004-09 |
| Aplicación | `ListarCotizacionesQuery` + handler; `CambiarArchivoCommand` + handler con evento de auditoría; puerto `ICotizacionRepository.ListarAsync` y `GuardarArchivoAsync`; `CursorListado` (codificar y validar). Error de validación nuevo `PARAMETROS_INVALIDOS`. | FR-004-01 a FR-004-10, NFR-004-03, NFR-004-10 |
| Dominio | `Cotizacion.Archivar(DateTimeOffset)`, `Cotizacion.Restaurar()`, propiedad `ArchivadaEn` y `EstaArchivada`; `ActualizarPartidas` lanza la regla de no editable si está archivada. `ResumenCotizacion` (record) con `NumeroPartidas`, `PartidasPendientes`, `DescripcionCorta` (140 caracteres con `StringInfo` para no partir grafemas). | FR-004-04, FR-004-08 a FR-004-12 |
| Infraestructura | `DynamoCotizacionRepository.ListarAsync`: `Query` con `KeyConditionExpression = PK = :pk AND begins_with(SK, :cot)`, `ScanIndexForward = false`, `Limit = limite + 1` (para saber si hay más), `ProjectionExpression` de `id, cliente, descripcion, estado, partidas, totales, creadaEn, actualizadaEn, archivadaEn`, `FilterExpression` `attribute_not_exists(archivadaEn) OR archivadaEn = :nulo` (activas) o `attribute_exists(archivadaEn) AND archivadaEn <> :nulo` (archivadas), `ExclusiveStartKey` reconstruido desde la PK del token y el `id` del cursor. Bucle de hasta 5 lecturas. `GuardarArchivoAsync` con `UpdateItem` y `ConditionExpression attribute_exists(PK)`. `MapeoCotizacion` lee y escribe `archivadaEn`. | NFR-004-01, NFR-004-06 a NFR-004-08 |
| IaC | En `Api.cs`: `cotizaciones.AddMethod("GET", integracion, protegido)` con `RequestParameters` declarados como opcionales (`method.request.querystring.limite`, `cursor`, `archivadas`); `cotizacion.AddResource("archivo").AddMethod("PUT", integracion, ProtegidoCon(validadorCuerpo + modelo))`. Sin cambios de IAM ni de tabla. | NFR-004-07, NFR-004-11 |

## 3. Modelo de datos

Sin cambios de claves ni de tabla. Un atributo nuevo opcional en el ítem de la cotización:

| Atributo | Tipo | Uso |
|----------|------|-----|
| `archivadaEn` | `S` (ISO 8601 UTC) o ausente | Presente = archivada. Ausente o `NULL` = activa (compatibilidad con ítems anteriores). |

Patrones de acceso:

| Acceso | Operación | Clave |
|--------|-----------|-------|
| Listar activas o archivadas | `Query` descendente con filtro | `PK = USR#<hash>`, `begins_with(SK, "COT#")` |
| Siguiente página | `Query` con `ExclusiveStartKey = { PK: USR#<hash del token>, SK: COT#<id del cursor> }` | El cursor solo aporta el `id`; la `PK` siempre sale del token. |
| Archivar o restaurar | `UpdateItem` condicionado | `PK = USR#<hash>`, `SK = COT#<id>` |

Notas:

- Con `FilterExpression`, DynamoDB aplica `Limit` antes del filtro; por eso el bucle de hasta 5 lecturas (NFR-004-06). El `siguienteCursor` se arma con el `id` del último elemento devuelto, no con `LastEvaluatedKey`, para que el cliente nunca vea claves internas.
- Para saber si hay más resultados se pide `limite + 1` elementos que cumplan el filtro; si llegan `limite + 1`, se devuelve `limite` y el cursor apunta al último devuelto. Si se agotan las 5 lecturas sin llenar la página y DynamoDB aún tiene `LastEvaluatedKey`, se devuelve lo reunido con cursor al último elemento evaluado devuelto o, si no se reunió ninguno, al `SK` de `LastEvaluatedKey`.
- El ULID ordena por tiempo de creación, por eso no se necesita un índice por fecha.

## 4. Contrato

El contrato sigue siendo uno solo: `specs/001-cotizacion-copiloto/contracts/openapi.yaml`, que sube de 0.2.1 a 0.3.0. Cambios aditivos (T-001):

```yaml
paths:
  /v1/cotizaciones:
    get:
      operationId: listarCotizaciones
      parameters:
        - { name: limite, in: query, required: false, schema: { type: integer, minimum: 1, maximum: 50, default: 20 } }
        - { name: cursor, in: query, required: false, schema: { type: string, maxLength: 128, pattern: "^[A-Za-z0-9_-]+$" } }
        - { name: archivadas, in: query, required: false, schema: { type: boolean, default: false } }
      responses:
        "200": { content: { application/json: { schema: { $ref: "#/components/schemas/ListaCotizaciones" } } } }
        "400": { $ref: "#/components/responses/ParametrosInvalidos" }
        "401": { $ref: "#/components/responses/NoAutenticado" }
        "429": { $ref: "#/components/responses/LimiteExcedido" }
  /v1/cotizaciones/{id}/archivo:
    put:
      operationId: cambiarArchivo
      requestBody:
        required: true
        content:
          application/json:
            schema:
              type: object
              additionalProperties: false
              required: [archivada]
              properties: { archivada: { type: boolean } }
      responses:
        "200": { content: { application/json: { schema: { $ref: "#/components/schemas/Cotizacion" } } } }
        "400": { $ref: "#/components/responses/ParametrosInvalidos" }
        "401": { $ref: "#/components/responses/NoAutenticado" }
        "404": { $ref: "#/components/responses/NoEncontrada" }
components:
  schemas:
    ListaCotizaciones:
      type: object
      required: [cotizaciones]
      properties:
        cotizaciones: { type: array, maxItems: 50, items: { $ref: "#/components/schemas/ResumenCotizacion" } }
        siguienteCursor: { type: string, maxLength: 128 }
    ResumenCotizacion:
      type: object
      required: [id, estado, archivada, descripcionCorta, numeroPartidas, partidasPendientes, total, moneda, creadaEn]
      properties:
        id: { type: string, pattern: "^[0-9A-HJKMNP-TV-Z]{26}$" }
        cliente: { type: [string, "null"], maxLength: 120 }
        descripcionCorta: { type: string, maxLength: 140 }
        estado: { type: string, enum: [borrador] }
        archivada: { type: boolean }
        numeroPartidas: { type: integer, minimum: 0 }
        partidasPendientes: { type: integer, minimum: 0 }
        total: { type: number }
        moneda: { type: string, enum: [MXN] }
        creadaEn: { type: string, format: date-time }
        actualizadaEn: { type: [string, "null"], format: date-time }
    Cotizacion:
      properties:
        archivada: { type: boolean }
        archivadaEn: { type: [string, "null"], format: date-time }
    Error:
      properties:
        codigo:
          enum: [..., PARAMETROS_INVALIDOS]
```

Los nombres exactos de las respuestas reutilizables (`NoAutenticado`, `NoEncontrada`, `LimiteExcedido`) se ajustan a los que ya existen en el contrato; `ParametrosInvalidos` es nueva. `archivada` se agrega a `Cotizacion` como opcional en el esquema para no romper al front 0.2.1 (NFR-004-13), aunque el back siempre la envía.

## 5. Constitution Check

| Principio | Cumple | Evidencia |
|-----------|--------|-----------|
| P1 Cero secretos | ☑ | Sin secretos nuevos; el cursor no se firma porque no da acceso a nada fuera de la partición del token. |
| P2 Todo en AWS | ☑ | API Gateway, Lambda y DynamoDB existentes. |
| P3 Serverless pago por uso | ☑ | Sin recursos nuevos; DynamoDB bajo demanda. |
| P4 Región us-east-2 | ☑ | Sin cambios. |
| P5 IaC con CDK | ☑ | Métodos nuevos en `Api.cs` con pruebas de plantilla. |
| P6 Spec antes que código | ☑ | Esta spec y la del front antes de implementar. |
| P7 La IA propone, el sistema calcula | ☑ | Sin Bedrock; `total` y pendientes vienen de lo guardado por el back. |
| P8 Commits pequeños | ☑ | Una tarea por commit (tasks.md). |
| P9 Contrato primero | ☑ | T-001 actualiza el contrato antes del código; el front lo copia. |
| P10 Simplicidad | ☑ | Sin índices ni búsqueda; borrado lógico con un atributo. |
| P11 Clean Architecture | ☑ | Puerto en Application, implementación en Infrastructure, reglas en Domain. |
| P12 Calidad ≥ 90 % | ☑ | Pruebas unitarias, de integración con DynamoDB Local y smoke; mutación en CI. |
| P13 Seguridad fintech / OWASP | ☑ | Matriz 5.1. |
| P14 Escalable y caché en servidor | ☑ | `Query` por partición acotada; sin caché compartida de datos del usuario (NFR-T-17 especializado). |
| P15 Ramas; solo `main` despliega | ☑ | `feature/004-mis-cotizaciones` con PR y CI en verde. |

## 5.1 Matriz OWASP Top 10:2025

| Riesgo | Control en esta spec |
|--------|----------------------|
| A01 Broken Access Control | Partición derivada solo del `sub` validado (NFR-004-01); 404 indistinto para ajenos (NFR-004-02); el cursor no puede cambiar la `PK`; pruebas de integración con dos usuarios (CA-004-01, CA-004-07). |
| A02 Security Misconfiguration | Autorizador de Cognito y validador de solicitud en ambos métodos; `no-store`; WAF existente; `cdk-nag` sin errores nuevos. |
| A03 Software Supply Chain Failures | Sin dependencias nuevas; escaneo de dependencias y SBOM en CI. |
| A04 Cryptographic Failures | Datos cifrados con la KMS existente; TLS 1.2+. El cursor no contiene datos sensibles (solo un ULID del propio usuario). |
| A05 Injection | Sin expresiones armadas con texto del cliente: todos los valores van en `ExpressionAttributeValues`; el cursor se valida con patrón base64url, JSON estricto y ULID. |
| A06 Insecure Design | Borrado lógico reversible en vez de borrado físico; edición bloqueada en archivadas; tope de 5 lecturas por solicitud para acotar costo. |
| A07 Authentication Failures | JWT de acceso validado en la Lambda (emisor, `token_use = access`, `client_id`), además del autorizador. |
| A08 Software or Data Integrity Failures | `UpdateItem` condicionado a que exista el ítem del propietario; idempotente. |
| A09 Security Logging and Alerting Failures | Evento de auditoría en archivar y restaurar sin datos personales (NFR-004-10); alarmas existentes de 5xx y 4xx. |
| A10 Mishandling of Exceptional Conditions | Parámetros inválidos → 400 antes de tocar DynamoDB; errores de DynamoDB → 500 genérico con `solicitudId`; `ConditionalCheckFailed` → 404. |

## 6. Riesgos y mitigaciones

| Riesgo | Impacto | Mitigación |
|--------|---------|------------|
| Exponer la entidad de dominio o atributos internos (`PK`, `SK`, `expiraEn`) en la respuesta. | Alto | DTO `record` explícito y prueba de integración que compara las llaves del JSON contra el esquema del contrato. |
| Páginas incompletas o vacías por el filtro de archivadas. | Medio | Bucle de hasta 5 lecturas y prueba CA-004-12 con datos intercalados. |
| Un usuario con miles de archivadas hace lenta la lista de activas. | Bajo | Tope de 5 lecturas; la respuesta trae cursor para seguir. Se documenta como límite conocido del MVP. |
| Romper al front actual con campos nuevos obligatorios. | Alto | Cambios aditivos; `archivada` opcional en el esquema; prueba CA-004-15 con el esquema 0.2.1. |
| `cdk diff` reemplaza el despliegue del stage o toca la tabla. | Alto | Revisión del diff en el PR; cualquier reemplazo detiene la tarea. |
| El front se despliega antes que el back y la lista falla en producción. | Medio | Orden fijo: merge y despliegue del back primero; el PR del front se integra después del smoke del back. |
