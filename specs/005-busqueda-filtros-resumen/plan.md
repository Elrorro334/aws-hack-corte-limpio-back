# Plan 005: Búsqueda, filtros y resumen de cotizaciones

- **Spec:** [spec.md](spec.md)
- **Estado:** Implementado y desplegado; E2E y p95 pendientes.

## 1. Resumen técnico

Las dos operaciones nuevas leen la partición del usuario (`USR#<sha256(sub)>`) con `Query` descendente y filtran en la Lambda:

- El rango de fechas se traduce a límites de ULID en la condición de clave, así que reduce lo que se lee.
- Texto y estado se evalúan en memoria con una normalización de dominio probada.
- El resumen recorre la partición con tope de 10 lecturas y suma `decimal` con lo guardado por el back.

No hay índices, atributos, migraciones, caché ni recursos nuevos.

## 2. Diseño por capas

| Capa | Componentes | Requisitos |
|------|-------------|------------|
| Dominio | `TextoBusqueda.Normalizar(string)`. `FiltroCotizaciones` (record con `Texto?`, `Estado`, `Desde?`, `Hasta?`, `Archivadas`, con `Cumple(Cotizacion)`). `EstadoCotizacionResumen` (`Completa`, `PorCompletar`). `ResumenMensual` y `ResumenCotizaciones` con acumulación `decimal`. `RangoUlid.Desde(DateOnly, TimeZoneInfo)` y `RangoUlid.Hasta(...)`, que dan el ULID mínimo (timestamp, aleatorio en ceros) y máximo (timestamp del último milisegundo del día, aleatorio en `Z`). | FR-005-02 a 05, 08, 09, NFR-005-04, 11 |
| Aplicación | `BuscarCotizacionesQuery` y su handler. `ObtenerResumenQuery` y su handler. `CursorBusqueda` (base64url de `{ v: 1, id, f }`, donde `f` es la huella de 16 hex de los filtros normalizados). Validador estricto de `BuscarCotizacionesSolicitud`. Puerto `ICotizacionRepository.RecorrerAsync(propietarioId, rangoSk, idDesde, maxLecturas, ct)`, que devuelve un `IAsyncEnumerable` de páginas con `LecturasUsadas` y `QuedanMas`. Evento de auditoría con banderas. | FR-005-01, 06, 07, 10, 11, NFR-005-01 a 03, 05, 06, 09 |
| Infraestructura | `DynamoCotizacionRepository.RecorrerAsync`: `Query` con `KeyConditionExpression` `PK = :pk AND SK BETWEEN :min AND :max` (o `begins_with`), `ScanIndexForward = false`, `ExclusiveStartKey` armado con la `PK` del token y el `id` del cursor, y conteo de lecturas. Reutiliza `MapeoCotizacion`. | NFR-005-04, 06, 07 |
| API | `POST /v1/cotizaciones/busquedas` con cuerpo `BuscarCotizacionesSolicitud` (límite de 2 KB con `[RequestSizeLimit]`). `GET /v1/cotizaciones/resumen` declarado como ruta literal, que tiene prioridad sobre `{id}`. DTOs `ResultadoBusquedaRespuesta` y `ResumenCotizacionesRespuesta` (`sealed record`). `[ProducesResponseType]` por estado. `private, no-store`. | FR-005-01, 08, NFR-005-08, 10, 14 |
| IaC | En `Api.cs`: `cotizaciones.AddResource("busquedas").AddMethod("POST", integracion, ProtegidoCon(validadorCuerpo + modelo))` y `cotizaciones.AddResource("resumen").AddMethod("GET", integracion, protegido)`. Sin cambios de IAM ni de tabla. | NFR-005-07, 10 |

## 3. Modelo de datos

Sin cambios. Patrones de acceso nuevos:

| Acceso | Operación | Clave |
|--------|-----------|-------|
| Búsqueda sin fechas | `Query` descendente | `PK = USR#<hash>`, `begins_with(SK, "COT#")` |
| Búsqueda con fechas | `Query` descendente | `PK = USR#<hash>`, `SK BETWEEN COT#<ulidMin(desde)> AND COT#<ulidMax(hasta)>` |
| Resumen | `Query` descendente, hasta 10 lecturas | `PK = USR#<hash>`, `begins_with(SK, "COT#")` |

Notas:

- El ULID codifica el milisegundo de creación, así que el rango por fecha es exacto sin atributo adicional. Se prueba con el borde de medianoche de Ciudad de México (UTC−6, sin horario de verano desde 2022; se usa `TimeZoneInfo` y no un desfase fijo).
- `revisionCompleta = false` y `siguienteCursor` cuando se agotan las 10 lecturas con `LastEvaluatedKey` presente. El cursor apunta al último `SK` **evaluado** (no al último devuelto), para no revisar dos veces.
- Costo: `Query` cobra por el tamaño leído. Con cotizaciones de 2 a 5 KB, 10 lecturas cubren miles de cotizaciones por un costo de fracciones de centavo por solicitud, en pago por uso.

## 4. Contrato

Contrato único `specs/001-cotizacion-copiloto/contracts/openapi.yaml`, de 0.3.0 a 0.4.0, con cambios aditivos (T-001):

```yaml
paths:
  /v1/cotizaciones/busquedas:
    post:
      operationId: buscarCotizaciones
      requestBody:
        required: true
        content:
          application/json:
            schema:
              type: object
              additionalProperties: false
              properties:
                q: { type: string, minLength: 2, maxLength: 80 }
                estado: { type: string, enum: [todas, completas, por_completar], default: todas }
                desde: { type: string, format: date }
                hasta: { type: string, format: date }
                archivadas: { type: boolean, default: false }
                limite: { type: integer, minimum: 1, maximum: 50, default: 20 }
                cursor: { type: string, maxLength: 160, pattern: "^[A-Za-z0-9_-]+$" }
      responses:
        "200": { content: { application/json: { schema: { $ref: "#/components/schemas/ResultadoBusqueda" } } } }
        "400": { $ref: "#/components/responses/ParametrosInvalidos" }
        "401": { $ref: "#/components/responses/NoAutenticado" }
        "429": { $ref: "#/components/responses/LimiteExcedido" }
  /v1/cotizaciones/resumen:
    get:
      operationId: obtenerResumenCotizaciones
      responses:
        "200": { content: { application/json: { schema: { $ref: "#/components/schemas/ResumenCotizaciones" } } } }
        "401": { $ref: "#/components/responses/NoAutenticado" }
        "429": { $ref: "#/components/responses/LimiteExcedido" }
components:
  schemas:
    ResultadoBusqueda:
      type: object
      additionalProperties: false
      required: [cotizaciones, revisionCompleta]
      properties:
        cotizaciones: { type: array, maxItems: 50, items: { $ref: "#/components/schemas/ResumenCotizacion" } }
        siguienteCursor: { type: string, maxLength: 160 }
        revisionCompleta: { type: boolean }
    ResumenCotizaciones:
      type: object
      additionalProperties: false
      required: [activas, archivadas, porCompletar, mes, completo]
      properties:
        activas: { type: integer, minimum: 0 }
        archivadas: { type: integer, minimum: 0 }
        porCompletar: { type: integer, minimum: 0 }
        completo: { type: boolean }
        mes:
          type: object
          additionalProperties: false
          required: [periodo, cotizaciones, totalCotizado, moneda]
          properties:
            periodo: { type: string, pattern: "^\\d{4}-(0[1-9]|1[0-2])$" }
            cotizaciones: { type: integer, minimum: 0 }
            totalCotizado: { type: number, minimum: 0 }
            moneda: { type: string, enum: [MXN] }
```

## 5. Constitution Check

| Principio | Cumple | Evidencia |
|-----------|--------|-----------|
| P1 Cero secretos | ☑ | Sin secretos nuevos. |
| P2 Todo en AWS | ☑ | API Gateway, Lambda y DynamoDB existentes. |
| P3 Serverless pago por uso | ☑ | Se descartan OpenSearch y Kendra por su costo mínimo por hora; `Query` bajo demanda. |
| P4 Región us-east-2 | ☑ | Sin cambios. |
| P5 IaC con CDK | ☑ | Dos métodos nuevos con pruebas de plantilla. |
| P6 Spec antes que código | ☑ | Esta spec y la del front. |
| P7 La IA propone, el sistema calcula | ☑ | Sin Bedrock. Las sumas son `decimal` del back sobre totales ya calculados por el sistema. |
| P8 Commits pequeños | ☑ | Una tarea por commit. |
| P9 Contrato primero | ☑ | T-001 antes del código. |
| P10 Simplicidad | ☑ | Sin índices, migraciones ni contadores precalculados. |
| P11 Clean Architecture | ☑ | Normalización, rangos y filtros en dominio; recorrido en infraestructura. |
| P12 Calidad ≥ 90 % | ☑ | Unitarias, integración con DynamoDB Local, smoke; mutación en CI. |
| P13 Seguridad fintech / OWASP | ☑ | Matriz 5.1. |
| P14 Escalable y caché en servidor | ☑ | Lecturas acotadas por solicitud. La caché de datos del usuario queda fuera, con justificación en la spec 5.1. |
| P15 Ramas; solo `main` despliega | ☑ | `feature/005-busqueda-filtros-resumen`, después de integrar la 004. |

## 5.1 Matriz OWASP Top 10:2025

| Riesgo | Control en esta spec |
|--------|----------------------|
| A01 Broken Access Control | Partición solo del token; el cursor no puede cambiar la `PK`; pruebas con dos usuarios (CA-005-07). |
| A02 Security Misconfiguration | Autorizador, validador con modelo, WAF, `private, no-store`, ruta literal antes que `{id}`. |
| A03 Software Supply Chain Failures | Sin dependencias nuevas. |
| A04 Cryptographic Failures | Sin datos nuevos en reposo; huella SHA-256 del filtro en el cursor. |
| A05 Injection | Texto del usuario nunca entra a expresiones de DynamoDB; se compara en memoria después de normalizar. Caracteres de control rechazados. |
| A06 Insecure Design | Tope de 10 lecturas por solicitud contra abuso de costo; búsqueda por `POST` para no exponer nombres en URLs. |
| A07 Authentication Failures | JWT validado en la Lambda además del autorizador. |
| A08 Software or Data Integrity Failures | Cursor ligado a filtros; totales tomados de lo guardado. |
| A09 Security Logging and Alerting Failures | Auditoría solo con banderas y conteos (NFR-005-09). |
| A10 Mishandling of Exceptional Conditions | 400 antes de tocar DynamoDB; errores de DynamoDB → 500 genérico con `solicitudId`. |

## 6. Riesgos y mitigaciones

| Riesgo | Impacto | Mitigación |
|--------|---------|------------|
| Particiones grandes hacen lentas la búsqueda y el resumen. | Medio | Tope de 10 lecturas, `revisionCompleta` y `completo`; medición en T-013. Si no cumple, spec de `HybridCache` o contadores precalculados. |
| Errores de zona horaria en filtros y en el mes. | Alto | `TimeZoneInfo` de `America/Mexico_City`, `FakeTimeProvider` y pruebas en bordes. |
| `/resumen` capturado por `{id}`. | Alto | Ruta literal y pruebas de plantilla e integración. |
| Normalización distinta entre lo buscado y lo guardado. | Medio | Una sola función de dominio con pruebas de acentos, ñ, mayúsculas y espacios. La ñ se conserva como n tras quitar la tilde; se documenta. |
| Se integra antes de que la 004 esté desplegada. | Alto | Dependencia explícita: rama desde `main` con la 004 ya integrada. |
