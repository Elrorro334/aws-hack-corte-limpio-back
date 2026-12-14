# ADR-0014: Conversación por operaciones e imágenes por carga prefirmada a S3

- **Estado:** Aceptado
- **Fecha:** 2026-12-13
- **Spec:** [008](../../specs/008-conversacion-imagenes-voz/spec.md)

## Contexto

La cotización debe poder seguir creciendo con más mensajes, y Haiku 4.5 debe ver hasta 3 imágenes por mensaje. El WAF bloquea cuerpos mayores a 16 KB (NFR-T-10) y Lambda acepta como máximo 6 MB de carga útil síncrona. El dictado por voz se pidió con la API nativa del navegador.

## Decisión

- **Imágenes.**
  - El back emite un POST prefirmado de S3 por imagen. Las condiciones son la llave exacta `cargas/<hashUsuario>/<ULID>`, el tipo exacto, un tamaño máximo de 1.5 MB, SSE-KMS con la CMK del stack y 15 minutos de validez.
  - El BFF del front sube la imagen; el navegador no habla con S3 y el bucket no tiene CORS.
  - El back lee la imagen y la valida por bytes: firma, coherencia con el tipo y dimensiones de hasta 2000 px leídas del encabezado, sin decodificar ni usar librerías de imagen.
  - La envía a Converse como `ImageBlock`, la borra al terminar y marca la carga como usada (una sola vez).
  - El bucket es privado, TLS obligatorio, sin versionado y con ciclo de vida de 1 día.
- **Conversación por operaciones.**
  - Haiku recibe:
    - el historial de texto (10 turnos);
    - el estado actual de las partidas, sin precios;
    - el mensaje nuevo.
  - Responde con la herramienta `aplicar_cambios` (`agregar`, `actualizar` y `eliminar` por `partidaId`, más un texto corto).
  - El dominio valida y aplica los cambios; la calculadora recalcula solo lo tocado.
  - Turno y cotización se guardan en una transacción con `turnos` como versión optimista.
- **Voz en el navegador** (Web Speech API, `es-MX`). El back solo recibe texto; el usuario revisa la transcripción antes de enviarla.
- **Guardrail** con filtros de contenido para `TEXT` e `IMAGE` (`PROMPT_ATTACK` y `MISCONDUCT` solo admiten `TEXT`: Bedrock rechaza `IMAGE` en ambos, como mostró el primer despliegue).
  - El mensaje del usuario y las imágenes JPEG y PNG van dentro de `guardContent`.
  - **Límite conocido:** el bloque de imagen del Guardrail en Converse (`GuardrailConverseImageBlock`) solo acepta `jpeg` y `png`. Las imágenes WebP van como `ImageBlock` normal y el Guardrail no las evalúa. Las cubren el esquema de `aplicar_cambios` sin campos de precio, la validación del dominio y la calculadora. Para que el Guardrail evalúe todas las imágenes, el front convierte a JPEG antes de subir.

## Consecuencias

- Los cuerpos JSON siguen bajo 16 KB; el WAF no cambia.
- Las imágenes no se guardan: sin riesgo de retener fotos personales y sin costo de almacenamiento.
- La IA no puede borrar ni reescribir en silencio partidas no mencionadas: cada operación nombra la partida, y un `partidaId` inválido descarta el turno completo.
- El dictado depende del navegador: en Chrome y Edge el audio lo procesa el servicio de voz del navegador; en Firefox no hay soporte y el botón se oculta. El front lo informa.
- Una imagen WebP no pasa por el filtro de imágenes del Guardrail (ver arriba). El riesgo es acotado porque el modelo no puede escribir precios ni tocar partidas sin nombrarlas.
- La Lambda sube su timeout a 28 s: 22 s de presupuesto para Bedrock con imágenes y 12 s sin ellas, con un reintento solo si quedan al menos 8 s.
- Costo por turno con 3 imágenes: unos 6 000 a 8 000 tokens de entrada en Haiku 4.5, pago por uso.

## Alternativas consideradas

- **Imágenes en base64 dentro del JSON.** Se descartó por el WAF de 16 KB y el límite de 6 MB de Lambda.
- **Regenerar la lista completa de partidas en cada turno.** Se descartó: el modelo podría alterar partidas editadas a mano por el usuario.
- **Amazon Transcribe en el back.** Se descartó para esta entrega: requiere streaming de audio y suma costo. Queda para navegadores sin Web Speech API.
- **Guardar las imágenes para mostrarlas en el historial.** Se descartó por privacidad.
