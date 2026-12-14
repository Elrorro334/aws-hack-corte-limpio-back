# Spec 007: Compartir la cotización por WhatsApp, vista pública y PDF membretado

- **ID:** 007-compartir-cotizacion
- **Estado:** Compartir por WhatsApp y vista pública validados manualmente en producción el 2026-12-14; p95 (T-013) y E2E completo (T-014, incluido móvil y PDF real) pendientes.
- **Fecha:** 2026-12-13
- **Depende de:** spec 001 y spec 005 desplegadas. Es independiente de la 006 (puede integrarse antes o después).
- **Repos afectados:** back (dueño del contrato, de los datos públicos y de estos requisitos) · front (spec 007: diálogo de compartir, WhatsApp, página pública y PDF)
- **Contrato:** cambios aditivos; toma la siguiente versión menor libre al integrarse (prevista **0.7.0**).

## 1. Contexto

Cuando la cotización está lista, el aluminero hoy la copia a mano en WhatsApp. Esta spec cierra el ciclo:

1. En la cotización, el aluminero toca **Compartir**.
2. Se abre un diálogo con un **mensaje editable** que ya trae el **enlace público**.
3. **Enviar por WhatsApp** abre la app nativa de WhatsApp con el mensaje listo (opcionalmente a un número).
4. El cliente abre el enlace sin cuenta y ve la cotización en una **vista pública** de solo lectura.
5. Desde ahí descarga un **PDF membretado** con el diseño de Corte Limpio y el detalle completo.

**Compartir se bloquea mientras haya algo pendiente:** partidas incompletas o sin precio, falta el nombre del cliente o falta el perfil del taller. El diálogo dice exactamente qué falta y lleva a resolverlo.

El back es dueño de los datos: genera el enlace, congela una **instantánea pública** con importes ya calculados y la sirve sin autenticación por un token imposible de adivinar. El front arma el mensaje, abre WhatsApp, pinta la vista pública y genera el PDF a partir de esa instantánea, sin recalcular nada.

## 2. Alcance

### Dentro

- **Perfil del taller** por usuario: nombre comercial, teléfono, correo, ciudad, vigencia de las cotizaciones, condiciones comerciales y plantilla del mensaje de WhatsApp. `GET` y `PUT /v1/perfil`.
- **Nombre del cliente** editable: `PUT /v1/cotizaciones/{id}/cliente` (hoy solo se fija al crear el borrador).
- **Enlace público** por cotización: crear o actualizar (`PUT`), consultar (`GET`) y revocar (`DELETE`) en `/v1/cotizaciones/{id}/compartido`.
- **Validación de pendientes** al compartir: 409 `COTIZACION_INCOMPLETA` con la lista exacta de pendientes.
- **Instantánea pública** congelada al compartir, con folio, fechas, datos del taller, cliente, partidas legibles, importes y totales calculados por el back.
- **Lectura pública** `GET /v1/publico/cotizaciones/{token}` sin autenticación, con contador de vistas.
- Contrato, IaC (ruta pública, regla de WAF dedicada, permisos), pruebas, smoke y documentación.

### Fuera

- Envío automático por la API de WhatsApp Business (requiere cuenta de negocio y costos por mensaje). Se usa el enlace universal `wa.me`, que abre la app del usuario.
- Firma o aceptación de la cotización por el cliente, pagos o anticipos en línea.
- Logo propio del taller en el PDF (el membrete es el de Corte Limpio con los datos del taller). Spec futura.
- Envío por correo o SMS desde el sistema.
- Varias versiones o enlaces simultáneos por cotización (hay como máximo un enlace activo).

## 3. Actores y glosario

| Término | Significado |
|---------|-------------|
| Aluminero | Usuario autenticado, dueño de la cotización. |
| Cliente final | Persona que recibe el enlace. No tiene cuenta; solo lee. |
| Perfil del taller | Datos del negocio del aluminero que aparecen en la vista pública y en el PDF. |
| Enlace público | URL del front `https://<front>/c/<token>`. |
| Token | 32 bytes aleatorios de `RandomNumberGenerator`, en base64url sin relleno (43 caracteres). En la llave del ítem público solo se guarda su SHA-256. |
| Instantánea | Copia congelada de lo que ve el cliente final, armada por el back al compartir. No cambia si el aluminero edita la cotización después, hasta que la actualice. |
| Pendiente | Algo que impide compartir: `partida_incompleta`, `partida_sin_precio`, `sin_partidas`, `falta_cliente` o `falta_perfil_taller`. |
| Folio | Identificador corto y legible: `CL-` seguido de los últimos 8 caracteres del ULID de la cotización (por ejemplo, `CL-7Q2M9XKD`). |
| Vigencia | Días que el taller respeta el precio. Por defecto vienen del perfil (15); el enlace expira el mismo día que la vigencia. |

## 4. Requisitos funcionales (EARS)

### 4.1 Perfil del taller

| ID | Requisito |
|----|-----------|
| FR-007-01 | Cuando un usuario solicite `GET /v1/perfil`, el sistema DEBERÁ devolver su perfil del taller, o 404 `PERFIL_NO_ENCONTRADO` si nunca lo ha guardado. |
| FR-007-02 | Cuando un usuario envíe `PUT /v1/perfil` con `nombreTaller` (2 a 80) y, opcionales, `telefono` (10 dígitos de México), `correo` (máximo 120, formato de correo), `ciudad` (máximo 60), `vigenciaDias` (1 a 90, 15 por defecto), `condiciones` (máximo 600) y `plantillaMensaje` (máximo 600), el sistema DEBERÁ reemplazar el perfil completo y responder 200 con lo guardado. |
| FR-007-03 | Si `plantillaMensaje` no se envía, entonces el sistema DEBERÁ guardar la plantilla por defecto: `Hola {cliente}, te comparto la cotización {folio} de {taller} por {total}. Puedes verla y descargar el PDF aquí: {enlace}`. |
| FR-007-04 | Si `plantillaMensaje` contiene marcadores distintos de `{cliente}`, `{folio}`, `{taller}`, `{total}` y `{enlace}`, o no contiene `{enlace}`, entonces el sistema DEBERÁ responder 400 `PARAMETROS_INVALIDOS`. |

### 4.2 Cliente de la cotización

| ID | Requisito |
|----|-----------|
| FR-007-05 | Cuando el dueño envíe `PUT /v1/cotizaciones/{id}/cliente` con `cliente` (1 a 120 caracteres, sin caracteres de control), el sistema DEBERÁ guardarlo, actualizar `actualizadaEn` y responder 200 con la `Cotizacion`. |

### 4.3 Enlace público

| ID | Requisito |
|----|-----------|
| FR-007-06 | Cuando el dueño envíe `PUT /v1/cotizaciones/{id}/compartido` y la cotización no tenga pendientes, el sistema DEBERÁ crear el enlace (si no hay uno activo) o **actualizar la instantánea conservando el mismo token** (si ya hay uno activo), y DEBERÁ responder 200 con `Compartido`. |
| FR-007-07 | Si al compartir hay pendientes, entonces el sistema DEBERÁ responder 409 `COTIZACION_INCOMPLETA` con `pendientes`, una lista de `{ tipo, partidaId? }` en este orden: `falta_perfil_taller`, `falta_cliente`, `sin_partidas`, y luego `partida_incompleta`/`partida_sin_precio` en el orden de las partidas, sin crear ni modificar nada. |
| FR-007-08 | Si la cotización está archivada, entonces el sistema DEBERÁ responder 409 `COTIZACION_ARCHIVADA` al compartir. Si se archiva una cotización con enlace activo, el sistema DEBERÁ revocar el enlace en la misma operación. |
| FR-007-09 | El sistema DEBERÁ fijar `expiraEn` del enlace en el fin del día (23:59:59.999, `America/Mexico_City`) de `hoy + vigenciaDias`, donde `vigenciaDias` es el del cuerpo (1 a 90) o, si no viene, el del perfil. Al actualizar la instantánea, la vigencia DEBERÁ recalcularse desde hoy. |
| FR-007-10 | Cuando el dueño solicite `GET /v1/cotizaciones/{id}/compartido`, el sistema DEBERÁ devolver `Compartido` (token, ruta, fechas, `vistas`, `ultimaVistaEn` y `desactualizado`) o 404 `ENLACE_NO_ENCONTRADO` si no hay enlace activo. |
| FR-007-11 | El sistema DEBERÁ marcar `desactualizado: true` cuando `actualizadaEn` de la cotización sea posterior a `instantaneaEn` del enlace. |
| FR-007-12 | Cuando el dueño envíe `DELETE /v1/cotizaciones/{id}/compartido`, el sistema DEBERÁ revocar el enlace de inmediato y responder 204; si no había enlace, DEBERÁ responder 204 igualmente (idempotente). |
| FR-007-13 | Cuando el dueño solicite `PUT /v1/cotizaciones/{id}/compartido` con `nuevoEnlace: true`, el sistema DEBERÁ revocar el token anterior y emitir uno nuevo, para cuando el enlace llegó a quien no debía. |

### 4.4 Instantánea y lectura pública

| ID | Requisito |
|----|-----------|
| FR-007-14 | El sistema DEBERÁ armar la instantánea con: `folio`, `emitidaEn`, `vigenteHasta`, `taller` (`nombre`, `telefono?`, `correo?`, `ciudad?`), `cliente`, `partidas` y `totales` (`subtotal`, `ivaTasa`, `iva`, `total`, `moneda`), y `condiciones?`. |
| FR-007-15 | El sistema DEBERÁ describir cada partida de la instantánea con: `numero` (1..n), `concepto` (texto legible armado por el back, por ejemplo "Ventana corrediza"), `cantidad`, `anchoMm`, `altoMm`, `medidas` (texto "1.50 m × 1.20 m"), `linea`, `acabado`, `vidrio` (nombres del catálogo efectivo, no claves), `areaVidrioM2`, `metrosLinealesPerfil`, `precioUnitario` (`round(importe / cantidad, 2, AwayFromZero)`) e `importe`. |
| FR-007-16 | La instantánea no DEBERÁ incluir el `id` de la cotización, `propietarioId`, la `descripcion` original, las `notas` de partidas, las preguntas, las claves internas del catálogo ni precios unitarios de materiales. |
| FR-007-17 | Cuando cualquiera solicite `GET /v1/publico/cotizaciones/{token}` con un token activo y vigente, el sistema DEBERÁ responder 200 con la instantánea, DEBERÁ sumar 1 a `vistas` y DEBERÁ fijar `ultimaVistaEn`. |
| FR-007-18 | Si el token no tiene el formato `^[A-Za-z0-9_-]{43}$`, no existe, fue revocado o ya expiró, entonces el sistema DEBERÁ responder 404 `ENLACE_NO_DISPONIBLE` con el mismo cuerpo en todos los casos. |

## 5. Requisitos no funcionales (EARS)

| ID | Requisito |
|----|-----------|
| NFR-007-01 | El sistema DEBERÁ generar el token con `RandomNumberGenerator.GetBytes(32)`, DEBERÁ guardar el ítem público con llave `PK=COMP#<sha256(token) en hex>` y DEBERÁ guardar el token en claro solo en el ítem de la cotización, dentro de la partición del dueño (tabla cifrada con la CMK), para poder mostrárselo de nuevo. |
| NFR-007-02 | El sistema no DEBERÁ registrar el token, su hash completo, la instantánea, nombres, teléfonos ni importes en logs. La auditoría DEBERÁ registrar hash del usuario, acción (`compartir`, `actualizar`, `revocar`, `nuevo_enlace`, `vista_publica`), los primeros 8 caracteres del hash del token y `solicitudId`. |
| NFR-007-03 | La ruta pública DEBERÁ estar en API Gateway sin autorizador, con el WAF existente y además una regla de tasa dedicada `TasaPublica` de 300 solicitudes por IP de origen cada 5 minutos con alcance `URI path starts with /api/v1/publico/`, que responda 429. Como el BFF del front consulta esta ruta desde las IP de salida de Amplify (compartidas por todos los clientes finales), el límite protege contra llamadas directas y el costo; la protección contra enumeración es la entropía del token (256 bits), y el front aplica su propio límite por IP del cliente final (spec 007 del front). |
| NFR-007-04 | La respuesta pública DEBERÁ llevar `Cache-Control: private, no-store`, `X-Robots-Tag: noindex, nofollow, noarchive`, `Referrer-Policy: no-referrer` y los encabezados de seguridad existentes. |
| NFR-007-05 | Crear, actualizar, revocar y emitir enlace nuevo DEBERÁN ser atómicos con `TransactWriteItems` (ítem de la cotización con condición sobre su `actualizadaEn` leído, ítem público nuevo con `attribute_not_exists(PK)` y borrado del anterior). Si la condición falla, el sistema DEBERÁ responder 409 `COTIZACION_EN_CONFLICTO`. |
| NFR-007-06 | El sistema DEBERÁ fijar en el ítem público el atributo TTL `expiraEn` (segundos epoch) y DEBERÁ comprobar `expiraEn` y `revocadoEn` también al leer, porque el TTL de DynamoDB borra con retraso. |
| NFR-007-07 | La lectura pública DEBERÁ hacer como máximo un `GetItem` y un `UpdateItem` (vistas). Si el `UpdateItem` de vistas falla, la respuesta DEBERÁ seguir siendo 200 y la falla DEBERÁ registrarse como advertencia. |
| NFR-007-08 | La instantánea DEBERÁ medir menos de 64 KB serializada (50 partidas como máximo); si la superara, el sistema DEBERÁ responder 409 `COTIZACION_DEMASIADO_GRANDE` al compartir. |
| NFR-007-09 | El rol de la Lambda DEBERÁ obtener `dynamodb:DeleteItem` sobre la tabla principal con `dynamodb:LeadingKeys` `StringLike` `COMP#*` (además de lo que otorgue la spec 006 para `USR#*`), sin comodines de acción. Si la tabla tiene TTL desactivado, DEBERÁ activarse con `expiraEn` en la IaC. |
| NFR-007-10 | El sistema DEBERÁ responder la lectura pública con p95 menor a 500 ms en caliente, medido con 20 solicitudes contra el entorno desplegado. |
| NFR-007-11 | El contrato DEBERÁ cambiar solo de forma aditiva y el front de la spec 005 DEBERÁ seguir funcionando sin cambios. Como la respuesta de `PUT /v1/cotizaciones/{id}/archivo` no cambia, revocar al archivar no altera ese contrato. |
| NFR-007-12 | Los importes de la instantánea DEBERÁN ser los guardados por el back; el back DEBERÁ calcular `precioUnitario` por partida con `decimal`, y ningún cliente DEBERÁ recalcularlos (P7). |
| NFR-007-13 | El sistema DEBERÁ validar `telefono` con `^[0-9]{10}$` (el front quita espacios y guiones antes de enviarlo) y `correo` con el validador de `System.Net.Mail.MailAddress` más un límite de 120 caracteres; todos los textos del perfil DEBERÁN rechazar caracteres de control. |

## 5.1 Requisitos heredados

Se heredan todos los NFR transversales de `specs/requirements.md`. Esta spec especializa NFR-T-06 (propiedad: la lectura pública solo prueba la posesión del token), NFR-T-07 (WAF con regla dedicada), NFR-T-10, NFR-T-11, NFR-T-13 y NFR-T-22. La única ruta sin autenticación además de `/v1/salud` es la pública, y cdk-nag la suprime con justificación (APIG4 y COG4).

## 5.2 Lecciones aplicadas de fallas anteriores

| Falla anterior | Control obligatorio en esta spec |
|----------------|----------------------------------|
| Smoke bloqueado por el WAF sin `User-Agent`. | El smoke de la ruta pública usa el cliente existente con `User-Agent` y espera 404 `ENLACE_NO_DISPONIBLE` con un token bien formado inexistente. |
| Rutas nuevas tapadas por parámetros. | `/v1/publico/...` es un recurso raíz aparte; prueba de plantilla de que no tiene autorizador y de que el resto sigue con Cognito. |
| Datos personales en logs. | NFR-007-02 con captura del logger en integración. |
| Diferencias de zona horaria. | `expiraEn` con `IReloj` y `TimeZoneInfo` de Ciudad de México; pruebas a las 23:59 y 00:00. |
| Fallas de CI por causas externas. | Se relanza el job; no se tocan scripts, workflows ni umbrales. |

## 6. Criterios de aceptación

| ID | Requisitos | Dado / Cuando / Entonces |
|----|------------|--------------------------|
| CA-007-01 | FR-007-01 a 03 | Dado un usuario sin perfil, `GET /v1/perfil` responde 404; tras `PUT` con solo `nombreTaller`, responde 200 con `vigenciaDias: 15` y la plantilla por defecto. |
| CA-007-02 | FR-007-04 | Una plantilla sin `{enlace}` o con `{precio}` responde 400. |
| CA-007-03 | FR-007-07 | Dada una cotización sin cliente, con una partida incompleta y otra sin precio, y un usuario sin perfil, al compartir responde 409 con `[falta_perfil_taller, falta_cliente, partida_incompleta(p1), partida_sin_precio(p2)]` y no se crea ningún ítem `COMP#`. |
| CA-007-04 | FR-007-05, 06 | Tras completar el perfil, poner el cliente y corregir partidas, compartir responde 200 con un token de 43 caracteres y `ruta: "/c/<token>"`. |
| CA-007-05 | FR-007-17, 14 a 16 | `GET /v1/publico/cotizaciones/<token>` sin autenticación responde 200 con la instantánea; el JSON no contiene `id`, `propietarioId`, `descripcion`, `notas`, `preguntas` ni claves como `claro_6mm`; `vistas` del dueño sube a 1. |
| CA-007-06 | FR-007-11, 06 | Después de editar partidas, `GET compartido` dice `desactualizado: true`; un nuevo `PUT` conserva el token, actualiza la instantánea y vuelve a `false`. |
| CA-007-07 | FR-007-12, 18 | Tras `DELETE`, la lectura pública responde 404 `ENLACE_NO_DISPONIBLE`, igual que un token inexistente, uno mal formado y uno expirado (reloj simulado). |
| CA-007-08 | FR-007-13 | Con `nuevoEnlace: true`, el token anterior responde 404 y el nuevo 200. |
| CA-007-09 | FR-007-08 | Archivar una cotización compartida revoca su enlace; compartir una archivada responde 409 `COTIZACION_ARCHIVADA`. |
| CA-007-10 | FR-007-09 | Con `vigenciaDias=15` y hoy 13-dic a las 23:30 de CDMX, `expiraEn` es el 28-dic 23:59:59.999 de CDMX. |
| CA-007-11 | FR-007-15, NFR-007-12 | Una partida de 3 piezas con importe 1000.00 muestra `precioUnitario: 333.33` e `importe: 1000.00`; el total coincide con el guardado. |
| CA-007-12 | NFR-007-01, 06 | En DynamoDB Local, el ítem `COMP#` no contiene el token en claro en ninguna llave ni atributo y tiene `expiraEn`. |
| CA-007-13 | NFR-007-02 | Ningún log contiene el token, la instantánea, el cliente, el teléfono ni importes (captura del logger). |
| CA-007-14 | NFR-007-03, 04 | La ruta pública no tiene autorizador; responde con `no-store`, `X-Robots-Tag` y `Referrer-Policy`; la regla `TasaPublica` (300 por 5 minutos, alcance `/api/v1/publico/`) existe en la plantilla. |
| CA-007-15 | NFR-007-05 | Dos `PUT compartido` concurrentes: uno gana y el otro recibe 409 `COTIZACION_EN_CONFLICTO`; nunca quedan dos ítems `COMP#` activos para la misma cotización. |
| CA-007-16 | FR-007-10, 12 | B no puede consultar, crear ni revocar el enlace de A (404). |
| CA-007-17 | NFR-007-10 | p95 de la lectura pública < 500 ms. |
| CA-007-18 | NFR-007-11 | El front 005 sigue funcionando con el back nuevo. |

## 7. Preguntas abiertas

- ¿El cliente final debería poder "aceptar" la cotización desde la vista pública? Queda como spec futura (necesita registro de aceptación y aviso al taller).
- ¿Se requiere aviso de privacidad visible en la vista pública? El front muestra una nota fija con los datos del taller como responsable; el texto legal definitivo lo da el negocio.
