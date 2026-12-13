# ADR-0009: Amazon Nova 2 Lite como modelo por defecto

- **Estado:** Aceptado
- **Fecha:** 2026-12-12
- **Reemplaza:** la elección de modelo de [ADR-0007](0007-modelo-de-bedrock.md). Siguen vigentes sus reglas de perfiles `us.`, IAM y configuración.

## Contexto

El perfil `us.anthropic.claude-haiku-5-5` aparece `ACTIVE`, pero al invocarlo con `aws bedrock-runtime converse` en `us-east-2` la cuenta recibió `AccessDeniedException: anthropic.claude-haiku-5-5 is not available for this account`. En la misma prueba, `us.amazon.nova-2-lite-v1:0` respondió correctamente en 563 ms. También se verificó que `us.cohere.embed-v4:0` responde en `us-east-2` con embeddings de 1536 dimensiones (spec 002).

## Decisión

- Modelo por defecto: **`us.amazon.nova-2-lite-v1:0`** en el contexto de CDK `bedrockModelId`.
- `us.anthropic.claude-haiku-5-5` queda como opción futura cuando la cuenta tenga acceso; el cambio es solo de contexto de CDK, sin tocar código.
- El adaptador de Bedrock usa solo funciones de Converse API comunes a ambos modelos (tool use con `toolChoice` de herramienta específica, mensajes de sistema, `maxTokens`, `temperature`), para que el cambio de modelo no requiera cambios de código.
- Las pruebas de integración y la evaluación del copiloto se corren con el modelo configurado; si se cambia de modelo, se repiten antes de integrar.

## Consecuencias

- Positivas: el desarrollo no se bloquea por el acceso a Anthropic; Nova es nativo de AWS y barato.
- Negativas: la calidad de extracción en español y la regla de no inventar datos deben validarse con Nova en la spec 001 (CA-001-01 y CA-001-02).
- Acciones: actualizar `cdk.json`, `memory.md` y la spec 001. Si se quiere Haiku, revisar el acceso al modelo en la consola de Bedrock o con el soporte de AWS.
