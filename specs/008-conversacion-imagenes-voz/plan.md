# Plan 008: Cotización conversacional con imágenes y dictado por voz

- **Spec:** [spec.md](spec.md)
- **Estado:** Implementado y desplegado; verificaciones de producción pendientes. El despliegue usa un permiso de invocación compartido para API Gateway (PR #34).

## 1. Resumen técnico

- **Imágenes.** Las sube el BFF del front directo a S3 con un POST prefirmado que emite el back. El back las lee de S3, las valida por bytes y las manda a Haiku 4.5 como `ImageBlock` de Converse. Después las borra.
- **Turnos.** Cada mensaje invoca a Haiku con:
  - el historial de texto (últimos 10 turnos);
  - el estado actual de las partidas;
  - el mensaje nuevo con sus imágenes.

  Haiku devuelve operaciones con la herramienta `aplicar_cambios`. El dominio las aplica, la calculadora recalcula, y turno y cotización se guardan en una transacción con control optimista.
- **Voz.** Es 100 % del navegador y no toca el back.

Decisión de arquitectura en **ADR-0014**: carga por POST prefirmado a S3 en vez de base64 en el cuerpo, que chocaría con el WAF de 16 KB y con los 6 MB de carga útil de Lambda. También fija la conversación por operaciones en vez de regenerar todas las partidas.

## 2. Diseño por capas

| Capa | Componentes | Requisitos |
|------|-------------|------------|
| Dominio | `IdCarga` (ULID). `FormatoImagen` (`Jpeg`, `Png`, `Webp`). `InspectorImagen.Inspeccionar(ReadOnlySpan<byte>, FormatoImagen declarado) → Result<(ancho, alto)>`, que lee firmas y encabezados sin decodificar. `CambiosCotizacion` (`Agregar`, `Actualizar`, `Eliminar`). `ActualizacionPartida` con campos opcionales y distinción entre "no enviado" y `null` explícito (`Opcional<T>`). `AplicadorCambios.Aplicar(Cotizacion, CambiosCotizacion, CatalogoPrecios, Func<string> nuevoId) → Result<(Cotizacion, ResumenCambios)>`, que aplica el orden de FR-008-06 y las validaciones de FR-008-08. `Turno` (número, texto, imágenes, respuesta, cambios, fecha). `Conversacion.MaximoTurnos = 30`. | FR-008-06 a 10, 13, NFR-008-04 |
| Aplicación | Puertos `IAlmacenCargas` (`FirmarAsync(llave, tipo, bytes)`, `LeerAsync(llave)`, `BorrarAsync(llave)`), `IRegistroCargas` (`MarcarUsadaAsync`, condición de uso único), `IConversacionRepository` (`ListarAsync`, `GuardarTurnoAsync` transaccional con la cotización), `ICopilotoConversacion.ContinuarAsync(contexto, ct) → Result<SalidaTurno>`. Handlers: `SolicitarCargasCommand`, `EnviarMensajeCommand` (cuota + idempotencia + validación de cargas + copiloto + aplicador + guardado + borrado en `finally`), `ListarMensajesQuery`. `GenerarBorrador` acepta imágenes y guarda el turno 1. | FR-008-01 a 15, NFR-008-03, 05, 07, 12 a 15 |
| Infraestructura | `S3AlmacenCargas` con `AmazonS3Client.CreatePresignedPost` (condiciones de FR-008-02), `GetObjectAsync` con lectura acotada a 1 572 865 bytes y `DeleteObjectAsync`. `DynamoRegistroCargas` (tabla de caché, `CARGA#<hash>#<id>`, TTL 24 h). `DynamoConversacionRepository` (`Query` `begins_with(SK, "CONV#<id>#")` y `TransactWriteItems`). `BedrockCopilotoConversacion` sobre `ConverseAsync`: `system` con `PromptConversacion.Sistema(catalogo)`, `messages` alternados usuario/asistente con los turnos previos en texto, y el último mensaje del usuario con un `ContentBlock` de texto del estado actual (JSON compacto sin precios), el texto nuevo y hasta 3 `ImageBlock` (`Format` = `jpeg`/`png`/`webp`, `Source.Bytes`). `ToolConfig` con `aplicar_cambios` y `ToolChoice` forzado. `guardrailConfig` y `guardContent`. `InterpreteCambios` (validación de esquema). | NFR-008-04, 08 a 11 |
| API | `CargasController` `POST /v1/cargas/imagenes`. `CotizacionesController`: `POST /{id}/mensajes` (con `Idempotency-Key`), `GET /{id}/mensajes`. `GenerarBorradorSolicitud` con `imagenes`. DTOs `sealed record`. Errores nuevos mapeados. | FR-008-01, 03, 05, 09, 11 |
| IaC | Constructo `Cargas` (bucket de NFR-008-01). `Api.cs`: recursos `cargas/imagenes` (POST), `{id}/mensajes` (GET, POST) con Cognito y modelos; `Timeout = 28 s`; variables `CARGAS_BUCKET`. `Copiloto.cs`: `InputModalities = [TEXT, IMAGE]` en los filtros de contenido del Guardrail y una versión nueva. IAM de NFR-008-02. `ReglasNag`: supresión justificada de S1 (registros de acceso del servidor) en el bucket temporal. | NFR-008-01, 02, 10, 11 |

## 3. Modelo de datos

| Tabla | PK | SK | Atributos |
|-------|----|----|-----------|
| Principal | `USR#<hash>` | `CONV#<idCotizacion>#<turno 001..030>` | `texto`, `imagenes` (N), `respuesta`, `agregadas`, `actualizadas`, `eliminadas` (listas de ids), `creadoEn`, `tokensEntrada`, `tokensSalida`. |
| Principal | `USR#<hash>` | `COT#<id>` (existente) | Nuevo atributo `turnos` (N). |
| Caché | `CARGA#<hash>#<idCarga>` | — | `usadaEn`, `expiraEn` (TTL, 24 h). |
| S3 | — | `cargas/<hash>/<idCarga>` | Objeto temporal con `Content-Type`, SSE-KMS, expira a 1 día por ciclo de vida. |

Notas:

- El listado (`begins_with(SK, "COT#")`) no lee `CONV#`. Se agrega una prueba que lo confirma.
- Las cotizaciones anteriores a esta spec no tienen `turnos`. Su primer mensaje usa `attribute_not_exists(turnos)` y graba `turnos = 2`, porque la descripción original cuenta como turno 1, reconstruido desde `descripcion` para el historial.
- 30 turnos × ~3 KB < 100 KB por cotización: una página de `Query`.

### 3.1 Herramienta `aplicar_cambios`

```json
{
  "name": "aplicar_cambios",
  "input_schema": {
    "type": "object",
    "additionalProperties": false,
    "required": ["respuesta", "agregar", "actualizar", "eliminar"],
    "properties": {
      "respuesta": { "type": "string", "minLength": 1, "maxLength": 600 },
      "agregar": { "type": "array", "maxItems": 20, "items": { "$ref": "#/definitions/especificacion" } },
      "actualizar": {
        "type": "array", "maxItems": 50,
        "items": {
          "type": "object", "additionalProperties": false, "required": ["partidaId", "campos"],
          "properties": {
            "partidaId": { "type": "string" },
            "campos": { "$ref": "#/definitions/especificacionParcial" }
          }
        }
      },
      "eliminar": { "type": "array", "maxItems": 50, "items": { "type": "string" } }
    }
  }
}
```

- `especificacion` es la misma de `registrar_partidas` (spec 001): `tipoPieza`, `ancho {valor, unidad}`, `alto`, `cantidad`, `lineaAluminio`, `acabado`, `vidrio`, `notas`, `preguntas`.
- `especificacionParcial` tiene los mismos campos, todos opcionales y con `null` permitido.
- No existe ningún campo de precio, importe ni total.

### 3.2 Estado actual enviado al modelo

```json
{"partidas":[{"id":"p1","tipoPieza":"ventana_corrediza","anchoMm":1500,"altoMm":1200,"cantidad":2,"lineaAluminio":"linea_2","acabado":"natural","vidrio":"claro_6mm","estado":"completa","preguntas":[]}]}
```

Sin importes, sin cliente y sin la descripción original (que va como turno 1).

## 4. Contrato

Cambios aditivos al contrato único (T-001):

```yaml
paths:
  /v1/cargas/imagenes:
    post:
      operationId: solicitarCargasImagenes
      requestBody:
        required: true
        content:
          application/json:
            schema:
              type: object
              additionalProperties: false
              required: [imagenes]
              properties:
                imagenes:
                  type: array
                  minItems: 1
                  maxItems: 3
                  items:
                    type: object
                    additionalProperties: false
                    required: [tipo, bytes]
                    properties:
                      tipo: { type: string, enum: [image/jpeg, image/png, image/webp] }
                      bytes: { type: integer, minimum: 1, maximum: 1572864 }
      responses:
        "201":
          content:
            application/json:
              schema:
                type: object
                additionalProperties: false
                required: [cargas]
                properties:
                  cargas:
                    type: array
                    items:
                      type: object
                      additionalProperties: false
                      required: [id, url, campos, expiraEn]
                      properties:
                        id: { type: string, pattern: "^[0-9A-HJKMNP-TV-Z]{26}$" }
                        url: { type: string, format: uri }
                        campos: { type: object, additionalProperties: { type: string } }
                        expiraEn: { type: string, format: date-time }
        "429": { $ref: "#/components/responses/LimiteExcedido" }
  /v1/cotizaciones/{id}/mensajes:
    get:
      operationId: listarMensajes
      responses: { "200": { content: { application/json: { schema: { $ref: "#/components/schemas/Conversacion" } } } } }
    post:
      operationId: enviarMensaje
      parameters: [ { $ref: "#/components/parameters/IdempotencyKey" } ]
      requestBody:
        required: true
        content:
          application/json:
            schema:
              type: object
              additionalProperties: false
              properties:
                texto: { type: string, maxLength: 2000 }
                imagenes: { type: array, maxItems: 3, uniqueItems: true, items: { type: string, pattern: "^[0-9A-HJKMNP-TV-Z]{26}$" } }
      responses:
        "200": { content: { application/json: { schema: { $ref: "#/components/schemas/ResultadoMensaje" } } } }
        "400": { description: PARAMETROS_INVALIDOS o IMAGEN_INVALIDA }
        "409": { description: COTIZACION_ARCHIVADA, CONVERSACION_LLENA, COTIZACION_EN_CONFLICTO o IDEMPOTENCIA_EN_CONFLICTO }
        "422": { $ref: "#/components/responses/ContenidoNoPermitido" }
        "429": { $ref: "#/components/responses/LimiteExcedido" }
        "503": { $ref: "#/components/responses/CopilotoNoDisponible" }
components:
  schemas:
    GenerarBorradorSolicitud:        # aditivo
      properties:
        descripcion: { type: string, minLength: 0, maxLength: 2000 }   # vacía solo con imágenes (regla de aplicación)
        imagenes: { type: array, maxItems: 3, uniqueItems: true, items: { type: string, pattern: "^[0-9A-HJKMNP-TV-Z]{26}$" } }
    CambiosTurno:
      type: object
      additionalProperties: false
      required: [agregadas, actualizadas, eliminadas]
      properties:
        agregadas: { type: array, items: { type: string } }
        actualizadas: { type: array, items: { type: string } }
        eliminadas: { type: array, items: { type: string } }
    Turno:
      type: object
      additionalProperties: false
      required: [turno, texto, imagenes, respuesta, cambios, creadoEn]
      properties:
        turno: { type: integer, minimum: 1, maximum: 30 }
        texto: { type: string }
        imagenes: { type: integer, minimum: 0, maximum: 3 }
        respuesta: { type: string }
        cambios: { $ref: "#/components/schemas/CambiosTurno" }
        creadoEn: { type: string, format: date-time }
    Conversacion:
      type: object
      additionalProperties: false
      required: [turnos, maximoTurnos]
      properties:
        turnos: { type: array, items: { $ref: "#/components/schemas/Turno" } }
        maximoTurnos: { type: integer, const: 30 }
    ResultadoMensaje:
      type: object
      additionalProperties: false
      required: [cotizacion, mensaje]
      properties:
        cotizacion: { $ref: "#/components/schemas/Cotizacion" }
        mensaje: { $ref: "#/components/schemas/Turno" }
```

- Errores nuevos: `IMAGEN_INVALIDA` (400, con el id de la carga en el mensaje), `CONVERSACION_LLENA` (409), `COTIZACION_ARCHIVADA` (409, compartido con la 007) y `COTIZACION_EN_CONFLICTO` (409, compartido con la 007).
- En `GenerarBorradorSolicitud`, `minLength` de `descripcion` baja de 1 a 0. Es aditivo para clientes que ya mandan texto. La aplicación responde 400 `DESCRIPCION_INVALIDA` si viene vacía sin imágenes.

## 5. Constitution Check

| Principio | Cumple | Evidencia |
|-----------|--------|-----------|
| P1 Cero secretos | ☑ | Firmas temporales con el rol de la Lambda; sin llaves. |
| P2 Todo en AWS | ☑ | S3, Bedrock y DynamoDB. |
| P3 Serverless pago por uso | ☑ | S3 por uso; sin costo por hora. Haiku 4.5 cobra por token; imagen de ~1568 px ≈ 1.6k a 2.5k tokens de entrada. |
| P4 Región us-east-2 | ☑ | Bucket en `us-east-2`. |
| P5 IaC con CDK | ☑ | Constructo `Cargas`, Guardrail y rutas en CDK. |
| P6 Spec antes que código | ☑ | Esta spec. |
| P7 La IA propone, el sistema calcula | ☑ | La herramienta no tiene campos de precio; la calculadora recalcula. |
| P8 Commits pequeños | ☑ | Tareas atómicas. |
| P9 Contrato primero | ☑ | T-001. |
| P10 Simplicidad | ☑ | Operaciones acotadas; imágenes no persistentes. |
| P11 Clean Architecture | ☑ | Aplicador e inspector en dominio. |
| P12 Calidad ≥ 90 % | ☑ | Imágenes reales de prueba en `tests/Recursos` (generadas, sin datos personales). |
| P13 Seguridad fintech / OWASP | ☑ | Matriz 5.1. |
| P14 Escalable y caché en servidor | ☑ | Sin estado en la Lambda; turnos sin caché por ser únicos. |

## 5.1 Matriz OWASP Top 10:2025

| Riesgo | Control en esta spec |
|--------|----------------------|
| A01 Broken Access Control | Llave de S3 derivada del hash del token; uso único de la carga; turnos en la partición del dueño. |
| A02 Security Misconfiguration | Bucket privado, sin CORS, TLS obligatorio, KMS, ciclo de vida; cdk-nag. |
| A03 Software Supply Chain Failures | Sin dependencias nuevas de procesamiento de imágenes: el inspector lee encabezados con código propio. |
| A04 Cryptographic Failures | SSE-KMS con la CMK; firma SigV4 de 15 minutos. |
| A05 Injection | Prompt injection en texto e imágenes tratada como datos; salida validada; sin precios en el esquema. |
| A06 Insecure Design | Topes de imágenes, bytes, píxeles, turnos y cuota ponderada por imagen. |
| A07 Authentication Failures | Cognito en todas las rutas nuevas. |
| A08 Software or Data Integrity Failures | Transacción con `turnos` como versión; idempotencia. |
| A09 Security Logging and Alerting Failures | Auditoría por conteos; métrica de fallas de Bedrock existente. |
| A10 Mishandling of Exceptional Conditions | Borrado de imágenes en `finally`; cambios descartados ante validación fallida; 503 controlado. |

## 6. Riesgos

| Riesgo | Mitigación |
|--------|------------|
| Haiku elimina o cambia partidas que el usuario no pidió. | El prompt exige tocar solo lo pedido. La respuesta lista los cambios y el front los resalta con "Deshacer" (reenvía las partidas anteriores con el `PUT` existente). |
| Fotos con datos personales (rostros, direcciones). | No se guardan; se borran tras el turno; el front avisa antes de subir. |
| Tiempo con 3 imágenes cerca del límite de API Gateway. | Front reduce a 1568 px; límite de 22 s; medición de p95. |
| El Guardrail no evalúa imágenes en alguna región o versión. | T-012 lo verifica en producción. Si no está disponible, se documenta en el ADR y las imágenes siguen protegidas por esquema y calculadora. |
