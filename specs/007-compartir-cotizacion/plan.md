# Plan 007: Compartir la cotización por WhatsApp, vista pública y PDF membretado

- **Spec:** [spec.md](spec.md)
- **Estado:** Implementado y desplegado; E2E y p95 pendientes.

## 1. Resumen técnico

- Un **perfil del taller** por usuario (`USR#<hash>` / `PERFIL`).
- Al compartir, el back valida pendientes, arma una **instantánea pública** (DTO de dominio) y escribe en una transacción:
  - el ítem público `COMP#<sha256(token)>`;
  - el bloque `compartido` en el ítem de la cotización.
- La ruta pública lee por hash del token, comprueba vigencia y revocación, y devuelve la instantánea.
- WhatsApp, la página pública y el PDF son del front (spec 007 del front), alimentados solo por esa instantánea.

Decisión de arquitectura en **ADR-0013**:

- El PDF se genera en el BFF del front con `@react-pdf/renderer`, a partir de la instantánea.
- El back no genera PDF. Así el diseño de marca vive en un solo lugar (el front) y la Lambda .NET no carga dependencias nativas de dibujo.

## 2. Diseño por capas

| Capa | Componentes | Requisitos |
|------|-------------|------------|
| Dominio | `PerfilTaller` (validaciones de longitudes, teléfono, correo y plantilla). `PlantillaMensaje` (marcadores permitidos, `{enlace}` obligatorio, plantilla por defecto). `Pendiente` y `TipoPendiente`. `ValidadorCompartir.Pendientes(Cotizacion, PerfilTaller?) → IReadOnlyList<Pendiente>`, en el orden de FR-007-07. `InstantaneaPublica` y `PartidaPublica` (records). `ConstructorInstantanea.Construir(Cotizacion, PerfilTaller, CatalogoPrecios efectivo, DateTimeOffset ahora, int vigenciaDias, TimeZoneInfo zona)`: concepto legible por `TipoPieza`, medidas en m con 2 decimales y separador `×`, nombres de catálogo, `precioUnitario = round(importe/cantidad, 2, AwayFromZero)`. `Folio.De(id)`. `Vigencia.FinDeDia(hoy + n)`. | FR-007-02 a 04, 07, 09, 14 a 16, NFR-007-12, 13 |
| Aplicación | Puertos `IPerfilTallerRepository`, `ICompartidoRepository` (`ObtenerPorTokenHashAsync`, `CrearAsync`, `ActualizarAsync`, `RevocarAsync`, `RegistrarVistaAsync`), `IGeneradorToken`. Handlers: `ObtenerPerfil`, `GuardarPerfil`, `CambiarCliente`, `Compartir` (crear, actualizar o enlace nuevo), `ObtenerCompartido`, `Revocar`, `LeerPublica`. `CambiarArchivo` revoca el enlace si se archiva. Auditoría `CotizacionCompartida`. | FR-007-01 a 18, NFR-007-02, 05 |
| Infraestructura | `DynamoPerfilTallerRepository`. `DynamoCompartidoRepository` con `TransactWriteItems`, `GetItem` por `COMP#<hash>` y `UpdateItem ADD vistas :uno SET ultimaVistaEn = :ahora` con `attribute_exists(PK) AND attribute_not_exists(revocadoEn)`. `GeneradorTokenSeguro` (`RandomNumberGenerator.GetBytes(32)`, base64url). `MapeoInstantanea` como mapa de DynamoDB (no un JSON en cadena) para validar tipos al leer. | NFR-007-01, 05 a 08 |
| API | `PerfilController` (`GET`, `PUT /v1/perfil`). `CotizacionesController`: `PUT /{id}/cliente`, `GET`/`PUT`/`DELETE /{id}/compartido`. `PublicoController` con `[AllowAnonymous]`: `GET /v1/publico/cotizaciones/{token}`, con validación de formato antes de cualquier I/O y encabezados de NFR-007-04. DTOs `sealed record`. | FR-007-01 a 18, NFR-007-04 |
| IaC | `Api.cs`: recursos `perfil` (GET, PUT), `{id}/cliente` (PUT), `{id}/compartido` (GET, PUT, DELETE) con Cognito, y raíz `publico/cotizaciones/{token}` (GET) **sin autorizador**. `Firewall.cs`: regla `TasaPublica` (prioridad antes de `TasaPorIp`, 300 por 5 min, `ScopeDownStatement` `ByteMatch STARTS_WITH /api/v1/publico/` sobre `UriPath` con transformación `LOWERCASE`). Lambda: `dynamodb:DeleteItem` con `LeadingKeys COMP#*`; `ConditionCheckItem` no es acción de IAM aparte (usa los permisos de `TransactWriteItems` sobre cada ítem). `ReglasNag`: supresiones APIG4 y COG4 para la ruta pública. TTL `expiraEn` en la tabla principal si no está activo. | NFR-007-03, 09 |

## 3. Modelo de datos

| PK | SK | Atributos |
|----|----|-----------|
| `USR#<hash>` | `PERFIL` | `nombreTaller`, `telefono?`, `correo?`, `ciudad?`, `vigenciaDias`, `condiciones?`, `plantillaMensaje`, `actualizadoEn`. |
| `USR#<hash>` | `COT#<id>` (existente) | Nuevo atributo opcional `compartido` (mapa): `token`, `tokenHash`, `creadoEn`, `instantaneaEn`, `expiraEn` (ISO). Se borra el atributo al revocar. |
| `COMP#<sha256(token)>` | `COMP` | `propietarioPk`, `cotizacionId`, `instantanea` (mapa), `creadoEn`, `instantaneaEn`, `expiraEn` (N, epoch en segundos, atributo TTL), `revocadoEn?`, `vistas` (N), `ultimaVistaEn?`. |

Transacciones (`TransactWriteItems`, máximo 3 ítems):

| Operación | Ítems |
|-----------|-------|
| Crear | `Update COT#` (`SET compartido`, condición `actualizadaEn = :leida AND attribute_not_exists(compartido)`) + `Put COMP#nuevo` (`attribute_not_exists(PK)`). |
| Actualizar instantánea | `Update COT#` (`SET compartido.instantaneaEn, compartido.expiraEn`, condición `actualizadaEn = :leida AND compartido.tokenHash = :hash`) + `Update COMP#` (`SET instantanea, instantaneaEn, expiraEn`, condición `attribute_not_exists(revocadoEn)`). |
| Enlace nuevo | `Update COT#` (`SET compartido` con el token nuevo, condición sobre `actualizadaEn` y el hash anterior) + `Delete COMP#anterior` + `Put COMP#nuevo`. |
| Revocar | `Update COT#` (`REMOVE compartido`, condición sobre el hash) + `Delete COMP#`. |
| Archivar con enlace | La transacción existente de archivar suma `Delete COMP#` y `REMOVE compartido`. |

El listado y la búsqueda (`begins_with(SK, "COT#")`) no leen ítems `COMP#` ni `PERFIL`, porque están en otra partición o tienen otro prefijo. Se agrega una prueba que lo confirma.

`actualizadaEn` es el control optimista. Si hoy no existe en borradores recién creados (vale `null`), la condición usa `attribute_not_exists(actualizadaEn)`.

## 4. Contrato

Cambios aditivos al contrato único (T-001):

```yaml
paths:
  /v1/perfil:
    get:
      operationId: obtenerPerfil
      responses: { "200": { content: { application/json: { schema: { $ref: "#/components/schemas/PerfilTaller" } } } }, "404": { description: PERFIL_NO_ENCONTRADO } }
    put:
      operationId: guardarPerfil
      requestBody: { required: true, content: { application/json: { schema: { $ref: "#/components/schemas/PerfilTallerEntrada" } } } }
      responses: { "200": { content: { application/json: { schema: { $ref: "#/components/schemas/PerfilTaller" } } } }, "400": { $ref: "#/components/responses/ParametrosInvalidos" } }
  /v1/cotizaciones/{id}/cliente:
    put:
      operationId: cambiarCliente
      requestBody: { required: true, content: { application/json: { schema: { type: object, additionalProperties: false, required: [cliente], properties: { cliente: { type: string, minLength: 1, maxLength: 120 } } } } } }
      responses: { "200": { content: { application/json: { schema: { $ref: "#/components/schemas/Cotizacion" } } } }, "404": { $ref: "#/components/responses/NoEncontrada" } }
  /v1/cotizaciones/{id}/compartido:
    get:
      operationId: obtenerCompartido
      responses: { "200": { content: { application/json: { schema: { $ref: "#/components/schemas/Compartido" } } } }, "404": { description: ENLACE_NO_ENCONTRADO o COTIZACION_NO_ENCONTRADA } }
    put:
      operationId: compartirCotizacion
      requestBody:
        required: false
        content:
          application/json:
            schema:
              type: object
              additionalProperties: false
              properties:
                vigenciaDias: { type: integer, minimum: 1, maximum: 90 }
                nuevoEnlace: { type: boolean, default: false }
      responses:
        "200": { content: { application/json: { schema: { $ref: "#/components/schemas/Compartido" } } } }
        "409":
          description: COTIZACION_INCOMPLETA, COTIZACION_ARCHIVADA, COTIZACION_EN_CONFLICTO o COTIZACION_DEMASIADO_GRANDE
          content: { application/json: { schema: { $ref: "#/components/schemas/ErrorCompartir" } } }
    delete:
      operationId: revocarCompartido
      responses: { "204": { description: Revocado (idempotente) } }
  /v1/publico/cotizaciones/{token}:
    get:
      operationId: leerCotizacionPublica
      security: []
      parameters: [ { name: token, in: path, required: true, schema: { type: string, pattern: "^[A-Za-z0-9_-]{43}$" } } ]
      responses:
        "200": { content: { application/json: { schema: { $ref: "#/components/schemas/CotizacionPublica" } } } }
        "404": { description: ENLACE_NO_DISPONIBLE }
        "429": { $ref: "#/components/responses/LimiteExcedido" }
components:
  schemas:
    PerfilTallerEntrada:
      type: object
      additionalProperties: false
      required: [nombreTaller]
      properties:
        nombreTaller: { type: string, minLength: 2, maxLength: 80 }
        telefono: { type: string, pattern: "^[0-9]{10}$" }
        correo: { type: string, maxLength: 120, format: email }
        ciudad: { type: string, maxLength: 60 }
        vigenciaDias: { type: integer, minimum: 1, maximum: 90, default: 15 }
        condiciones: { type: string, maxLength: 600 }
        plantillaMensaje: { type: string, maxLength: 600 }
    PerfilTaller:
      allOf: [ { $ref: "#/components/schemas/PerfilTallerEntrada" } ]
      # respuesta: mismos campos, más actualizadoEn (date-time); vigenciaDias y plantillaMensaje siempre presentes
    Compartido:
      type: object
      additionalProperties: false
      required: [token, ruta, creadoEn, instantaneaEn, expiraEn, vistas, desactualizado, plantillaMensaje]
      properties:
        token: { type: string, pattern: "^[A-Za-z0-9_-]{43}$" }
        ruta: { type: string, example: "/c/<token>" }
        creadoEn: { type: string, format: date-time }
        instantaneaEn: { type: string, format: date-time }
        expiraEn: { type: string, format: date-time }
        vistas: { type: integer, minimum: 0 }
        ultimaVistaEn: { type: [string, "null"], format: date-time }
        desactualizado: { type: boolean }
        plantillaMensaje: { type: string }     # la del perfil, para que el front arme el mensaje
        folio: { type: string }
        total: { type: number }
        moneda: { type: string, enum: [MXN] }
    ErrorCompartir:
      type: object
      additionalProperties: false
      required: [codigo, mensaje]
      properties:
        codigo: { type: string }
        mensaje: { type: string }
        solicitudId: { type: string }
        pendientes:
          type: array
          items:
            type: object
            additionalProperties: false
            required: [tipo]
            properties:
              tipo: { type: string, enum: [falta_perfil_taller, falta_cliente, sin_partidas, partida_incompleta, partida_sin_precio] }
              partidaId: { type: string }
    CotizacionPublica:
      type: object
      additionalProperties: false
      required: [folio, emitidaEn, vigenteHasta, taller, cliente, partidas, totales]
      properties:
        folio: { type: string, pattern: "^CL-[0-9A-HJKMNP-TV-Z]{8}$" }
        emitidaEn: { type: string, format: date-time }
        vigenteHasta: { type: string, format: date }      # YYYY-MM-DD en CDMX
        taller:
          type: object
          additionalProperties: false
          required: [nombre]
          properties: { nombre: { type: string }, telefono: { type: string }, correo: { type: string }, ciudad: { type: string } }
        cliente: { type: string }
        condiciones: { type: string }
        partidas:
          type: array
          minItems: 1
          maxItems: 50
          items:
            type: object
            additionalProperties: false
            required: [numero, concepto, cantidad, anchoMm, altoMm, medidas, linea, acabado, vidrio, areaVidrioM2, metrosLinealesPerfil, precioUnitario, importe]
            properties:
              numero: { type: integer, minimum: 1 }
              concepto: { type: string }
              cantidad: { type: integer, minimum: 1 }
              anchoMm: { type: integer }
              altoMm: { type: integer }
              medidas: { type: string, example: "1.50 m × 1.20 m" }
              linea: { type: string }
              acabado: { type: string }
              vidrio: { type: string }
              areaVidrioM2: { type: number }
              metrosLinealesPerfil: { type: number }
              precioUnitario: { type: number }
              importe: { type: number }
        totales:
          type: object
          additionalProperties: false
          required: [subtotal, ivaTasa, iva, total, moneda]
          properties: { subtotal: { type: number }, ivaTasa: { type: number }, iva: { type: number }, total: { type: number }, moneda: { type: string, enum: [MXN] } }
```

Errores nuevos: `PERFIL_NO_ENCONTRADO` (404), `ENLACE_NO_ENCONTRADO` (404, dueño), `ENLACE_NO_DISPONIBLE` (404, público), `COTIZACION_INCOMPLETA`, `COTIZACION_ARCHIVADA`, `COTIZACION_EN_CONFLICTO` y `COTIZACION_DEMASIADO_GRANDE` (409).

Conceptos legibles por `TipoPieza`: `ventana_corrediza` → "Ventana corrediza", `ventana_fija` → "Ventana fija", `puerta_abatible` → "Puerta abatible", `cancel_bano` → "Cancel de baño", `vitrina` → "Vitrina".

## 5. Constitution Check

| Principio | Cumple | Evidencia |
|-----------|--------|-----------|
| P1 Cero secretos | ☑ | El token no es un secreto de sistema; se guarda cifrado en reposo y solo el dueño lo lee. |
| P2 Todo en AWS | ☑ | DynamoDB, API Gateway y WAF existentes. |
| P3 Serverless pago por uso | ☑ | Sin recursos con costo por hora. La regla de WAF extra suma su costo mensual fijo por regla; ver ADR-0013. |
| P4 Región us-east-2 | ☑ | Sin cambios. |
| P5 IaC con CDK | ☑ | Rutas, regla de WAF, IAM y TTL en CDK. |
| P6 Spec antes que código | ☑ | Esta spec. |
| P7 La IA propone, el sistema calcula | ☑ | La instantánea usa importes guardados; `precioUnitario` lo calcula el back. |
| P8 Commits pequeños | ☑ | Tareas atómicas. |
| P9 Contrato primero | ☑ | T-001. |
| P10 Simplicidad | ☑ | Un enlace por cotización; WhatsApp por enlace universal, sin API de terceros. |
| P11 Clean Architecture | ☑ | Pendientes e instantánea en dominio. |
| P12 Calidad ≥ 90 % | ☑ | Pruebas de dominio, transacciones en DynamoDB Local e integración. |
| P13 Seguridad fintech / OWASP | ☑ | Matriz 5.1. |
| P14 Escalable y caché en servidor | ☑ | Lectura pública O(1); sin caché por ser datos revocables. |

## 5.1 Matriz OWASP Top 10:2025

| Riesgo | Control en esta spec |
|--------|----------------------|
| A01 Broken Access Control | La ruta pública solo expone la instantánea mínima; el token de 256 bits no se puede adivinar; respuesta 404 idéntica en todos los casos negativos; las rutas del dueño derivan la partición del token de Cognito. |
| A02 Security Misconfiguration | `noindex`, `no-referrer`, `no-store`; cdk-nag con supresión justificada solo para la ruta pública. |
| A03 Software Supply Chain Failures | Sin dependencias nuevas en el back. |
| A04 Cryptographic Failures | `RandomNumberGenerator`; llave pública por SHA-256; tabla con CMK. |
| A05 Injection | Validación de formato del token antes del I/O; plantilla con marcadores en lista blanca; sin texto del usuario en expresiones. |
| A06 Insecure Design | Bloqueo por pendientes; vigencia; revocación; enlace nuevo; un solo enlace activo; tope de 64 KB. |
| A07 Authentication Failures | Cognito en todo menos la ruta pública, que es de solo lectura. |
| A08 Software or Data Integrity Failures | Transacciones con condición; instantánea congelada y marcada como desactualizada. |
| A09 Security Logging and Alerting Failures | Auditoría sin token ni datos personales; la alarma de bloqueos de WAF cubre la regla nueva. |
| A10 Mishandling of Exceptional Conditions | Fallo del contador de vistas no rompe la lectura; conflictos con 409. |

## 6. Riesgos

| Riesgo | Mitigación |
|--------|------------|
| El enlace se reenvía a terceros. | Vigencia corta, revocación, enlace nuevo y contador de vistas visible para el dueño. |
| Enumeración de tokens. | 256 bits de entropía, regla de tasa dedicada y 404 uniforme. |
| El WAF ve las IP de salida de Amplify, no las del cliente final. | Límite de 300 por 5 minutos pensado para el agregado; el BFF limita por IP del cliente final (`x-forwarded-for` de Amplify) y la entropía del token impide la enumeración. |
| WhatsApp genera la vista previa del enlace con un bot, lo que suma vistas. | El contador se presenta como aproximado ("vistas, incluye vistas previas"). El front no pone datos del cliente en metadatos Open Graph (spec 007 del front). |
