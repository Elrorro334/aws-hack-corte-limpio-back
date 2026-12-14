# Spec 001: Copiloto de cotización

- **ID:** 001-cotizacion-copiloto
- **Estado:** Desplegada; verificaciones autenticadas pendientes. El contrato acumulado vigente es 0.8.0.
- **Fecha:** 2026-12-12
- **Repos afectados:** back (dueño del contrato) · front (consumidor)

## 1. Contexto

En talleres de vidriería y cancelería la cotización se hace a mano: el encargado toma medidas, consulta precios de perfiles de aluminio, vidrio y herrajes, y calcula en libreta o en una hoja de cálculo. Es lento, propenso a errores y difícil de repetir. Corte Limpio permite describir el trabajo en lenguaje natural ("dos ventanas corredizas de 1.50 por 1.20, aluminio natural línea 2, vidrio claro de 6 mm") y obtener un borrador de cotización estructurado, editable y guardado.

## 2. Alcance

### Dentro

- Interpretar una descripción en español con Amazon Bedrock y convertirla en partidas estructuradas.
- Detectar datos faltantes y devolver preguntas aclaratorias en lugar de suponer valores.
- Calcular área de vidrio, metros lineales de perfil, importes, IVA y total con el catálogo de precios persistido.
- Guardar, consultar y editar cotizaciones en DynamoDB.
- Consultar el catálogo de precios vigente.
- Autenticación con Amazon Cognito y aislamiento de cotizaciones por usuario.
- Caché en servidor de catálogo, cotizaciones e interpretaciones del modelo.
- Infraestructura serverless con CDK en `us-east-2`, con WAF, KMS y alarmas.

### Fuera

- Multi-taller con varios usuarios y roles por taller (spec futura).
- Optimización avanzada de cortes y aprovechamiento de tramos (spec futura).
- Exportación a PDF, envío por WhatsApp o correo (spec futura).
- Administración del catálogo desde la interfaz (en el MVP se carga por script de semilla).

## 3. Actores y glosario

| Término | Significado |
|---------|-------------|
| Usuario | Encargado o vendedor del taller que cotiza. |
| Partida | Una pieza a fabricar: tipo, medidas, cantidad y materiales. |
| Tipo de pieza | `ventana_corrediza`, `ventana_fija`, `puerta_abatible`, `cancel_bano`, `vitrina`. |
| Línea de aluminio | Familia de perfiles (por ejemplo, línea 2, línea 3, línea 1¾"). |
| Acabado | Color del aluminio (natural, blanco, negro, champagne). |
| Vidrio | Tipo y espesor (claro 6 mm, esmerilado 6 mm, templado 10 mm, etc.). |
| Catálogo | Precios unitarios vigentes por m² de vidrio, metro lineal de perfil por línea y acabado, y mano de obra por tipo de pieza. |
| Borrador | Cotización guardada aún no enviada al cliente. |

## 4. Requisitos funcionales (EARS)

| ID | Requisito |
|----|-----------|
| FR-001-01 | Cuando el usuario envíe una descripción en lenguaje natural de uno o más trabajos, el sistema DEBERÁ interpretarla con Amazon Bedrock y devolver una lista de partidas estructuradas con tipo de pieza, ancho y alto en milímetros, cantidad, línea de aluminio, acabado y vidrio. |
| FR-001-02 | Si a una partida le falta un dato obligatorio para cotizarla, entonces el sistema DEBERÁ marcarla como `incompleta`, dejar ese campo vacío y devolver al menos una pregunta aclaratoria por dato faltante, sin inventar el valor. |
| FR-001-03 | Cuando el usuario exprese medidas en metros, centímetros o pulgadas, el sistema DEBERÁ normalizarlas a milímetros enteros. |
| FR-001-04 | Cuando una partida esté completa, el sistema DEBERÁ calcular su área de vidrio en m², sus metros lineales de perfil y su importe usando exclusivamente los precios del catálogo persistido. |
| FR-001-05 | Si una partida hace referencia a un material que no existe en el catálogo, entonces el sistema DEBERÁ marcarla como `sin_precio` e indicar el material faltante, sin asignar un precio estimado. |
| FR-001-06 | Cuando se calculen los importes, el sistema DEBERÁ devolver subtotal, IVA y total en MXN, con la tasa de IVA tomada de configuración y redondeo a dos decimales. |
| FR-001-07 | Cuando se genere un borrador, el sistema DEBERÁ guardarlo en DynamoDB con identificador único, estado `borrador`, descripción original, partidas, totales y fecha de creación, y devolver su identificador. |
| FR-001-08 | Cuando el usuario solicite una cotización por su identificador, el sistema DEBERÁ devolverla completa. |
| FR-001-09 | Si el identificador solicitado no existe, entonces el sistema DEBERÁ responder con estado 404 y el código de error `COTIZACION_NO_ENCONTRADA`. |
| FR-001-10 | Cuando el usuario envíe partidas corregidas para una cotización en estado `borrador`, el sistema DEBERÁ reemplazar las partidas, recalcular importes y totales con el catálogo vigente y guardar la fecha de actualización. |
| FR-001-11 | Cuando el usuario solicite el catálogo de precios, el sistema DEBERÁ devolver los materiales y precios vigentes. |
| FR-001-12 | El sistema DEBERÁ exponer un endpoint de salud que responda sin invocar Bedrock ni DynamoDB. |

## 5. Requisitos no funcionales (EARS)

| ID | Requisito |
|----|-----------|
| NFR-001-01 | El sistema DEBERÁ desplegar todos sus recursos en la región `us-east-2` mediante AWS CDK en C#. |
| NFR-001-02 | El sistema DEBERÁ usar solo recursos sin cargo por hora: API Gateway REST API, Lambda, DynamoDB on-demand, Cognito y Bedrock bajo demanda, más las excepciones mensuales de WAF y KMS del ADR-0003. |
| NFR-001-03 | El sistema DEBERÁ leer el modelo de Bedrock, el nombre de la tabla, la tasa de IVA y los orígenes CORS desde variables de entorno, sin valores sensibles en el código. |
| NFR-001-04 | Cuando se genere un borrador con una descripción de hasta 5 partidas, el sistema DEBERÁ responder en menos de 15 segundos en el percentil 95. |
| NFR-001-05 | Si Bedrock falla, excede 12 segundos o devuelve una salida que no cumple el esquema, entonces el sistema DEBERÁ responder con estado 503 y el código `COPILOTO_NO_DISPONIBLE`, sin exponer detalles internos. |
| NFR-001-06 | Si la descripción está vacía o supera 2000 caracteres, entonces el sistema DEBERÁ responder con estado 400 y el código `DESCRIPCION_INVALIDA` sin invocar Bedrock. |
| NFR-001-07 | El sistema DEBERÁ proteger la API con AWS WAF regional, throttling de API Gateway y CORS limitado a los orígenes configurados. |
| NFR-001-08 | El rol de la Lambda DEBERÁ tener solo permisos para invocar el modelo configurado y leer y escribir en la tabla del proyecto. |
| NFR-001-09 | El sistema DEBERÁ registrar logs estructurados con identificador de solicitud y latencia de Bedrock, con retención de 7 días. |
| NFR-001-10 | Todas las respuestas de error DEBERÁN seguir el esquema `Error` del contrato, con `codigo` y `mensaje` en español. |
| NFR-001-11 | Si una solicitud a un endpoint distinto de `/v1/salud` no trae un JWT de Cognito válido, entonces el sistema DEBERÁ responder con estado 401 y el código `NO_AUTENTICADO`. |
| NFR-001-12 | Cuando un usuario consulte o edite una cotización que no le pertenece, el sistema DEBERÁ responder con estado 404 y `COTIZACION_NO_ENCONTRADA`, sin revelar que existe. |
| NFR-001-13 | Cuando se reciba `POST /v1/cotizaciones/borradores` con un `Idempotency-Key` ya usado por el mismo usuario en las últimas 24 horas, el sistema DEBERÁ devolver la misma cotización sin invocar Bedrock ni crear otra. |
| NFR-001-14 | Mientras una entrada de caché siga vigente, el sistema DEBERÁ servir el catálogo de precios desde la caché de dos niveles. Las cotizaciones se leen siempre del origen (ver ADR-0005, actualización del 2026-12-13). |
| NFR-001-15 | Cuando el mismo usuario repita una descripción con la misma versión de prompt, el mismo modelo y las mismas claves de catálogo, el sistema DEBERÁ reutilizar la interpretación en caché sin invocar Bedrock y DEBERÁ recalcular los importes con el catálogo vigente. |
| NFR-001-16 | Si Amazon Bedrock Guardrails bloquea la descripción, entonces el sistema DEBERÁ responder con estado 422 y el código `CONTENIDO_NO_PERMITIDO`. |
| NFR-001-17 | Si un cliente excede la cuota de solicitudes, entonces el sistema DEBERÁ responder con estado 429 y el código `LIMITE_EXCEDIDO`. |
| NFR-001-18 | El sistema DEBERÁ cumplir todos los NFR transversales `NFR-T-*` de `specs/requirements.md`. |

## 6. Criterios de aceptación

| ID | Requisitos | Dado / Cuando / Entonces |
|----|------------|--------------------------|
| CA-001-01 | FR-001-01, FR-001-03, FR-001-04 | Dado un catálogo con aluminio línea 2 natural y vidrio claro 6 mm, cuando el usuario envía "2 ventanas corredizas de 1.50 x 1.20 aluminio natural línea 2 vidrio claro 6mm", entonces recibe una partida `completa` con ancho 1500, alto 1200, cantidad 2, área de vidrio 3.60 m² y un importe mayor a cero. |
| CA-001-02 | FR-001-02 | Dado que el usuario envía "un cancel de baño de 1.20 de ancho", cuando se genera el borrador, entonces la partida es `incompleta`, `altoMm` es nulo y hay una pregunta sobre el alto. |
| CA-001-03 | FR-001-05 | Dado que el catálogo no tiene vidrio templado 10 mm, cuando el usuario lo pide, entonces la partida es `sin_precio` y nombra ese material. |
| CA-001-04 | FR-001-06 | Dado un subtotal de 1000.00 y IVA de 0.16, cuando se calculan totales, entonces IVA es 160.00 y total 1160.00. |
| CA-001-05 | FR-001-07, FR-001-08 | Dado un borrador creado, cuando se consulta por su `id`, entonces se devuelve con estado `borrador` y las mismas partidas. |
| CA-001-06 | FR-001-09 | Dado un `id` inexistente, cuando se consulta, entonces la respuesta es 404 con `COTIZACION_NO_ENCONTRADA`. |
| CA-001-07 | FR-001-10 | Dado un borrador con una partida incompleta, cuando el usuario envía la partida con el alto corregido, entonces la partida pasa a `completa` y los totales se recalculan. |
| CA-001-08 | FR-001-11 | Cuando se consulta el catálogo, se devuelven todos los materiales de la semilla con precio unitario y unidad. |
| CA-001-09 | FR-001-12 | Cuando se llama a `/v1/salud`, la respuesta es 200 en menos de 1 segundo con Bedrock deshabilitado. |
| CA-001-10 | NFR-001-05 | Dado un modelo configurado inválido, cuando se genera un borrador, entonces la respuesta es 503 con `COPILOTO_NO_DISPONIBLE`. |
| CA-001-11 | NFR-001-06 | Dada una descripción de 2001 caracteres, cuando se envía, entonces la respuesta es 400 con `DESCRIPCION_INVALIDA` y no hay invocación a Bedrock en logs. |
| CA-001-12 | NFR-001-01, NFR-001-02, NFR-001-08 | Cuando se ejecuta `cdk synth`, la plantilla solo contiene recursos permitidos en `us-east-2` y el rol de Lambda no tiene comodines de acción. |
| CA-001-13 | NFR-001-03 | Una búsqueda de patrones de secretos en el repositorio no encuentra coincidencias. |
| CA-001-14 | NFR-001-11 | Dada una solicitud sin token o con token expirado a `/v1/catalogo`, la respuesta es 401 con `NO_AUTENTICADO`. |
| CA-001-15 | NFR-001-12 | Dada una cotización del usuario A, cuando el usuario B la consulta o edita, la respuesta es 404. |
| CA-001-16 | NFR-001-13 | Dado un `Idempotency-Key` repetido, cuando se envía dos veces el mismo borrador, se devuelve el mismo `id` y Bedrock se invoca una sola vez. |
| CA-001-17 | NFR-001-14 | Dado el catálogo leído dos veces, la segunda lectura no llega a DynamoDB; otra instancia lo lee de la L2 sin consultar el origen. |
| CA-001-18 | NFR-001-15 | Dada la misma descripción enviada por segunda vez por el mismo usuario, Bedrock no se invoca y los importes usan el catálogo vigente; otro usuario no reutiliza la interpretación; una falla del modelo no se guarda. |
| CA-001-19 | NFR-001-16 | Dada una descripción con un intento de inyección de prompt bloqueado por el guardrail, la respuesta es 422 con `CONTENIDO_NO_PERMITIDO`. |
| CA-001-20 | NFR-001-17 | Al superar la cuota configurada, la respuesta es 429 con `LIMITE_EXCEDIDO`. |
| CA-001-21 | NFR-001-18 | `pwsh scripts/calidad.ps1` termina en verde con cobertura y mutación ≥ 90 %, y las pruebas de smoke pasan contra el entorno desplegado. |

## 7. Preguntas abiertas

- Resuelta: el modelo es `us.anthropic.claude-haiku-4-5-20251001-v1:0` (ADR-0010, reemplaza la elección de ADR-0009), entregado en `BEDROCK_MODEL_ID` sin cambiar código. Nova 2 Lite queda como alternativa y Haiku 5.5 como opción futura.
- Precios reales del catálogo de semilla: se usan valores de ejemplo marcados como tales hasta tener precios del taller.
- Regla exacta de metros lineales de perfil por tipo de pieza: el MVP usa el perímetro más travesaños según el tipo; se afina con el taller.
