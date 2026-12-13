# ADR-0007: Modelo de Bedrock para el copiloto

- **Estado:** Elección de modelo reemplazada por [ADR-0009](0009-cambio-a-nova-2-lite.md); las reglas de perfiles `us.`, IAM y configuración siguen vigentes
- **Fecha:** 2026-12-12

## Contexto

La spec 001 convierte descripciones en partidas estructuradas con Converse API y `toolChoice` forzado. Necesita latencia baja (timeout de 12 s), costo bajo, buen español y que deje datos faltantes en `null` en lugar de inventarlos. Los precios los calcula el código (P7), así que no hace falta un modelo grande.

Perfiles verificados como `ACTIVE` en la cuenta en `us-east-2` el 2026-12-12 con `aws bedrock list-inference-profiles --region us-east-2`:

| Perfil | Uso |
|--------|-----|
| `us.anthropic.claude-haiku-5-5` | Elegido |
| `us.amazon.nova-2-lite-v1:0` | Alternativa nativa de AWS |
| `us.cohere.embed-v4:0` | Embeddings para la spec 002 (texto e imagen) |
| `global.*` de los anteriores | No se usan |

## Decisión

- `BEDROCK_MODEL_ID = us.anthropic.claude-haiku-5-5`, definido como contexto de CDK (`cdk.json`, clave `bedrockModelId`) y entregado a la Lambda como variable de entorno. Ningún ID de modelo se escribe en el código de la aplicación.
- Se usan solo perfiles de inferencia **`us.`** (geografía de EE. UU.). Los perfiles **`global.`** quedan prohibidos porque pueden enrutar a regiones fuera de EE. UU., lo que complica la residencia de datos exigida por P13.
- Permisos IAM de mínimo privilegio: `bedrock:InvokeModel` y `bedrock:Converse` sobre el ARN del perfil de inferencia y sobre los ARNs del modelo base en las regiones de destino del perfil, sin comodines de modelo.
- Alternativa probada en pruebas de integración: `us.amazon.nova-2-lite-v1:0`. Cambiar de modelo es solo cambiar el contexto de CDK; la versión del prompt y el modelo forman parte de la clave de caché (ADR-0005).
- Se usa prompt caching de Bedrock para el prompt de sistema y el catálogo inyectado cuando el modelo lo soporte.

## Alternativas consideradas

- **Modelos más grandes (familia Sonnet u Opus):** más caros y lentos sin beneficio para extracción estructurada.
- **Perfiles `global.`:** más capacidad, pero sin control de geografía.

## Consecuencias

- Positivas: respuestas rápidas y baratas; cambio de modelo sin tocar código.
- Negativas: el perfil `us.` puede enrutar entre regiones de EE. UU. (por ejemplo `us-east-1` o `us-west-2`); los datos no salen de EE. UU., pero la inferencia no ocurre siempre en `us-east-2`. Se acepta y se documenta como excepción acotada a P4 solo para la inferencia.
- Acciones: agregar `bedrockModelId` al contexto de CDK; política IAM con los ARNs del perfil y del modelo base; confirmar el acceso al modelo de Anthropic en la consola de Bedrock (formulario de caso de uso) antes de desplegar.
