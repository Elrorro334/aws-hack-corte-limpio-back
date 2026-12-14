# Plan 006: Catálogo personal de precios, materiales y líneas

- **Spec:** [spec.md](spec.md)
- **Estado:** Implementado y desplegado; E2E y p95 pendientes. El PR #37 amplió la edición de perfiles propios con línea y acabado.

## 1. Resumen técnico

El catálogo base queda igual y cacheado. Encima se agrega una **capa personal** en la partición del usuario: ajustes (precio/estado de un material base) y materiales propios. Un servicio de aplicación `CatalogoEfectivo` combina ambas capas en un `CatalogoPrecios` de dominio, que reciben el copiloto y la calculadora. No hay índices, tablas ni servicios nuevos; solo `DeleteItem` y `BatchWriteItem` acotados a `USR#*` en IAM.

## 2. Diseño por capas

| Capa | Componentes | Requisitos |
|------|-------------|------------|
| Dominio | `OrigenMaterial` (`Base`, `Ajustado`, `Propio`). `MaterialPersonal` (record: `Clave`, `Nombre`, `Categoria`, `Unidad`, `PrecioUnitario`, `Origen`, `Activo`, `PrecioBase?`, `Linea?`, `Acabado?`, `ActualizadoEn?`). `CapaPersonal` (ajustes + propios). `CombinadorCatalogo.Combinar(CatalogoPrecios base, CapaPersonal capa) → (CatalogoPrecios efectivo, IReadOnlyList<MaterialPersonal> vista)`. `AjusteMasivo.Aplicar(precio, porcentaje)` con `decimal` y `AwayFromZero`. `NombreMaterial.EsValido` (regex de NFR-006-03). `Material.Crear` sin cambios. | FR-006-01 a 05, 11, 14, NFR-006-03, 06 |
| Aplicación | Puerto `ICatalogoPersonalRepository` (`ObtenerAsync(propietarioId)`, `GuardarAsync(propietarioId, RegistroPersonal)`, `BorrarAsync(propietarioId, categoria, clave)`, `GuardarLoteAsync(propietarioId, registros)`). `ICatalogoEfectivo.ObtenerAsync(ct)` (usa `IUsuarioActual`, `ICatalogoRepository` base cacheado y el repositorio personal). Comandos y handlers: `CrearMaterialCommand`, `ActualizarMaterialCommand`, `BorrarMaterialCommand`, `AjusteMasivoCommand` (con idempotencia existente), query `ObtenerCatalogoPersonalQuery`. `GenerarBorrador` y `ActualizarPartidas` cambian `ICatalogoRepository` por `ICatalogoEfectivo`. Auditoría `CatalogoModificado`. | FR-006-01 a 15, NFR-006-01, 05, 08, 09 |
| Infraestructura | `DynamoCatalogoPersonalRepository`: `Query` `PK = :pk AND begins_with(SK, "MAT#")` (máximo 2 páginas), `PutItem`, `UpdateItem`, `DeleteItem`, `BatchWriteItem` con reintentos. `MapeoCatalogoPersonal`. `PromptCopiloto.Version` sube (las claves vienen del efectivo; tope de 300). | NFR-006-05, 07, 09 |
| API | `CatalogoController`: `GET /v1/catalogo` (efectivo, mismo DTO), `GET /v1/catalogo/personal`, `POST /v1/catalogo/materiales`, `PUT` y `DELETE /v1/catalogo/materiales/{categoria}/{clave}`, `POST /v1/catalogo/ajustes-masivos`. DTOs `sealed record`. `[RequestSizeLimit(2048)]`. `private, no-store` en todas. | FR-006-01 a 11, NFR-006-03, 04, 10, 11 |
| IaC | `Api.cs`: recursos `personal` (GET), `materiales` (POST) → `{categoria}` → `{clave}` (PUT, DELETE), `ajustes-masivos` (POST), con autorizador de Cognito y modelos. `Lambda`: `dynamodb:DeleteItem`, `dynamodb:BatchWriteItem` con `ForAllValues:StringLike dynamodb:LeadingKeys ["USR#*"]`. | NFR-006-10, 14 |

## 3. Modelo de datos

Ítems nuevos en la tabla principal (sin atributos nuevos en los existentes):

| PK | SK | Atributos |
|----|----|-----------|
| `USR#<hash>` | `MAT#<categoria>#<clave>` | `origen` (`ajuste` \| `propio`), `nombre` (solo propio), `precio` (N, 2 decimales, o ausente si el ajuste solo desactiva), `activo` (BOOL), `linea` y `acabado` (solo perfil propio), `actualizadoEn` (ISO-8601 UTC). |

Reglas de combinación (`CombinadorCatalogo`), en este orden:

1. Se parte del base. Para cada base con ajuste: `precio = ajuste.precio ?? base.precio`, `activo = ajuste.activo`, origen `Ajustado`, `PrecioBase = base.precio`.
2. Se agregan los propios (origen `Propio`). Si un propio choca con una clave base (no debería por FR-006-06; puede pasar si después el base agrega esa clave), **gana el base** y el propio se reporta como inactivo en la vista, con auditoría `conflicto_clave`.
3. El efectivo contiene solo los activos.

Patrones de acceso:

| Acceso | Operación | Clave |
|--------|-----------|-------|
| Capa personal | `Query` | `PK = USR#<hash>`, `begins_with(SK, "MAT#")` |
| Crear propio | `PutItem` con `attribute_not_exists(SK)` | `USR#<hash>` / `MAT#<cat>#<clave>` |
| Ajustar | `PutItem` (reemplaza el ajuste completo) | ídem |
| Borrar | `DeleteItem` con `attribute_exists(SK)` | ídem |
| Ajuste masivo | `BatchWriteItem` de `PutRequest` | ídem |

La consulta del listado de cotizaciones usa `begins_with(SK, "COT#")`, así que los ítems `MAT#` no se mezclan con cotizaciones. Se agrega una prueba que lo demuestra.

## 4. Contrato

Cambios aditivos al contrato único `specs/001-cotizacion-copiloto/contracts/openapi.yaml` (T-001):

```yaml
paths:
  /v1/catalogo/personal:
    get:
      operationId: obtenerCatalogoPersonal
      responses:
        "200": { content: { application/json: { schema: { $ref: "#/components/schemas/CatalogoPersonal" } } } }
        "401": { $ref: "#/components/responses/NoAutenticado" }
  /v1/catalogo/materiales:
    post:
      operationId: crearMaterial
      requestBody: { required: true, content: { application/json: { schema: { $ref: "#/components/schemas/CrearMaterialSolicitud" } } } }
      responses:
        "201": { content: { application/json: { schema: { $ref: "#/components/schemas/MaterialPersonal" } } } }
        "400": { $ref: "#/components/responses/ParametrosInvalidos" }   # también CATEGORIA_NO_PERMITIDA
        "409": { description: MATERIAL_DUPLICADO o LIMITE_MATERIALES }
  /v1/catalogo/materiales/{categoria}/{clave}:
    parameters:
      - { name: categoria, in: path, required: true, schema: { type: string, enum: [vidrio, perfil, mano_obra] } }
      - { name: clave, in: path, required: true, schema: { type: string, pattern: "^[a-z0-9_]{1,80}$" } }
    put:
      operationId: actualizarMaterial
      requestBody: { required: true, content: { application/json: { schema: { $ref: "#/components/schemas/ActualizarMaterialSolicitud" } } } }
      responses:
        "200": { content: { application/json: { schema: { $ref: "#/components/schemas/MaterialPersonal" } } } }
        "404": { description: MATERIAL_NO_ENCONTRADO }
    delete:
      operationId: borrarMaterial
      responses: { "204": { description: Borrado o ajuste quitado }, "404": { description: MATERIAL_NO_ENCONTRADO } }
  /v1/catalogo/ajustes-masivos:
    post:
      operationId: aplicarAjusteMasivo
      parameters: [ { $ref: "#/components/parameters/IdempotencyKey" } ]
      requestBody: { required: true, content: { application/json: { schema: { $ref: "#/components/schemas/AjusteMasivoSolicitud" } } } }
      responses:
        "200": { content: { application/json: { schema: { $ref: "#/components/schemas/AjusteMasivoResultado" } } } }
        "503": { description: CATALOGO_NO_DISPONIBLE }
components:
  schemas:
    CrearMaterialSolicitud:
      type: object
      additionalProperties: false
      required: [categoria, precioUnitario]
      properties:
        categoria: { type: string, enum: [vidrio, perfil, mano_obra] }   # mano_obra → 400 CATEGORIA_NO_PERMITIDA
        nombre: { type: string, minLength: 2, maxLength: 60 }            # obligatorio en vidrio
        linea: { type: string, minLength: 1, maxLength: 40 }             # obligatorio en perfil
        acabado: { type: string, minLength: 1, maxLength: 40 }           # obligatorio en perfil
        precioUnitario: { type: number, minimum: 0.01, maximum: 999999.99, multipleOf: 0.01 }
    ActualizarMaterialSolicitud:
      type: object
      additionalProperties: false
      minProperties: 1
      properties:
        precioUnitario: { type: number, minimum: 0.01, maximum: 999999.99, multipleOf: 0.01 }
        activo: { type: boolean }
        nombre: { type: string, minLength: 2, maxLength: 60 }            # solo propios
    AjusteMasivoSolicitud:
      type: object
      additionalProperties: false
      required: [categoria, porcentaje]
      properties:
        categoria: { type: string, enum: [vidrio, perfil, mano_obra] }
        porcentaje: { type: number, minimum: -50, maximum: 100, multipleOf: 0.01, not: { const: 0 } }
    AjusteMasivoResultado:
      type: object
      additionalProperties: false
      required: [categoria, porcentaje, actualizados]
      properties:
        categoria: { type: string, enum: [vidrio, perfil, mano_obra] }
        porcentaje: { type: number }
        actualizados: { type: integer, minimum: 0 }
    MaterialPersonal:
      type: object
      additionalProperties: false
      required: [clave, nombre, categoria, unidad, precioUnitario, moneda, origen, activo]
      properties:
        clave: { type: string }
        nombre: { type: string }
        categoria: { type: string, enum: [vidrio, perfil, mano_obra] }
        unidad: { type: string, enum: [m2, ml, pieza] }
        precioUnitario: { type: number }
        moneda: { type: string, enum: [MXN] }
        origen: { type: string, enum: [base, ajustado, propio] }
        activo: { type: boolean }
        precioBase: { type: number }            # solo origen=ajustado
        linea: { type: string }                 # solo perfiles propios
        acabado: { type: string }               # solo perfiles propios
        actualizadoEn: { type: string, format: date-time }
    CatalogoPersonal:
      type: object
      additionalProperties: false
      required: [materiales, limites]
      properties:
        materiales: { type: array, items: { $ref: "#/components/schemas/MaterialPersonal" } }
        limites:
          type: object
          additionalProperties: false
          required: [propios, maximoPropios]
          properties: { propios: { type: integer }, maximoPropios: { type: integer, const: 200 } }
```

Los modelos de API Gateway usan JSON Schema draft-04: no admiten `not`/`const`, así que esas reglas (porcentaje distinto de 0, `maximoPropios`) solo las valida la aplicación. El modelo conserva `additionalProperties: false`, tipos, rangos y longitudes.

Errores nuevos (esquema `Error` existente): `CATEGORIA_NO_PERMITIDA` (400), `MATERIAL_DUPLICADO` (409), `LIMITE_MATERIALES` (409), `MATERIAL_NO_ENCONTRADO` (404), `CATALOGO_NO_DISPONIBLE` (503). Mensajes en español, sin datos internos.

Orden de la vista `CatalogoPersonal`: categoría (`vidrio`, `perfil`, `mano_obra`), luego `linea` (perfiles), luego `nombre` con comparación ordinal ignorando mayúsculas.

## 5. Constitution Check

| Principio | Cumple | Evidencia |
|-----------|--------|-----------|
| P1 Cero secretos | ☑ | Sin secretos nuevos. |
| P2 Todo en AWS | ☑ | DynamoDB existente. |
| P3 Serverless pago por uso | ☑ | Sin recursos nuevos. |
| P4 Región us-east-2 | ☑ | Sin cambios. |
| P5 IaC con CDK | ☑ | Rutas e IAM en `Api.cs` y `CorteLimpioStack`. |
| P6 Spec antes que código | ☑ | Esta spec. |
| P7 La IA propone, el sistema calcula | ☑ | Ajuste masivo y precios en dominio con `decimal`; el prompt nunca recibe precios (NFR-006-06). |
| P8 Commits pequeños | ☑ | Tareas atómicas. |
| P9 Contrato primero | ☑ | T-001 antes del código. |
| P10 Simplicidad | ☑ | Capa sobre el base, sin copiar el catálogo por usuario. |
| P11 Clean Architecture | ☑ | Combinación en dominio; I/O en infraestructura. |
| P12 Calidad ≥ 90 % | ☑ | Pruebas de dominio, handlers, DynamoDB Local e integración. |
| P13 Seguridad fintech / OWASP | ☑ | Matriz 5.1. |
| P14 Escalable y caché en servidor | ☑ | Base cacheado; capa personal en un `Query` acotado (sección 6). |

## 5.1 Matriz OWASP Top 10:2025

| Riesgo | Control en esta spec |
|--------|----------------------|
| A01 Broken Access Control | Partición derivada del token; IAM con `LeadingKeys USR#*`; sin escritura en `CATALOGO`; pruebas con dos usuarios. |
| A02 Security Misconfiguration | Validadores de API Gateway con modelo; `no-store`; cdk-nag sin errores nuevos. |
| A03 Software Supply Chain Failures | Sin dependencias nuevas. |
| A04 Cryptographic Failures | Tabla con CMK existente; TLS. |
| A05 Injection | Regex de nombres; claves normalizadas; ningún texto del usuario arma expresiones de DynamoDB; el prompt trata los nombres como datos. |
| A06 Insecure Design | Límite de 200 propios y 300 claves al prompt; cuerpo de 2 KB. |
| A07 Authentication Failures | Autorizador de Cognito en todas las rutas. |
| A08 Software or Data Integrity Failures | `decimal`, redondeo definido, idempotencia del ajuste masivo y reversión ante escritura parcial. |
| A09 Security Logging and Alerting Failures | Auditoría por escritura sin nombres ni precios; alarmas existentes. |
| A10 Mishandling of Exceptional Conditions | `UnprocessedItems` con reintento y reversión; 503 controlado. |

## 6. Caché (excepción justificada a NFR-T-17)

- El base sigue en `HybridCache` con la clave `catalogo:v1`, igual que hoy.
- La capa personal **no** se cachea. Motivos: el usuario espera que el precio que acaba de cambiar aplique en la siguiente cotización, y la L1 en memoria no se puede invalidar entre instancias de Lambda (ADR-0005, actualización del 2026-12-13).
- Costo: un `Query` de ≤ 230 ítems pequeños (< 60 KB, una página) por cotización. Unidades de lectura mínimas, pago por uso.
- `CopilotoEnCache` ya incluye las claves ordenadas del catálogo en su llave. Con el efectivo, dos usuarios con claves distintas no comparten entradas, y un usuario que agrega una línea invalida sus entradas viejas sin trabajo extra. Los precios no forman parte de la llave porque el copiloto no los usa.

## 7. Riesgos

| Riesgo | Mitigación |
|--------|------------|
| Haiku confunde una línea propia con una base de nombre parecido. | Prompt con claves exactas; las pruebas de interpretación usan claves propias; si no coincide, la partida queda `sin_precio` (nunca un precio inventado). |
| Usuario baja precios por error con el ajuste masivo. | El front pide confirmación con vista previa; se puede revertir con el porcentaje inverso o `DELETE` del ajuste. |
| El catálogo base agrega una clave que ya era propia de alguien. | Regla 2 de la sección 3: gana el base y se audita `conflicto_clave`. |
