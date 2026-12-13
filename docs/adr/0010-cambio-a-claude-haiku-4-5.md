# ADR-0010: Claude Haiku 4.5 como modelo por defecto

- **Estado:** Aceptado
- **Fecha:** 2026-12-13
- **Reemplaza:** la elección de modelo de [ADR-0009](0009-cambio-a-nova-2-lite.md). Siguen vigentes su diseño agnóstico en Converse API y las reglas de perfiles `us.` y configuración de [ADR-0007](0007-modelo-de-bedrock.md).

## Contexto

ADR-0009 eligió Amazon Nova 2 Lite porque `us.anthropic.claude-haiku-5-5` respondía `AccessDeniedException` en la cuenta. El 2026-12-13 se comprobó que el bloqueo es solo de Haiku 5.5: el perfil `us.anthropic.claude-haiku-4-5-20251001-v1:0` sí está habilitado en `us-east-2`.

Pruebas con `aws bedrock-runtime converse --region us-east-2`:

| Prueba | Resultado |
|--------|-----------|
| Mensaje simple con `maxTokens` 20 y `temperature` 0 | `end_turn`, `latencyMs` 354 |
| Herramienta `registrar_partidas` forzada con `toolChoice`, descripción de CA-001-01 más un cancel sin alto | `tool_use`, `latencyMs` 1544. La ventana corrediza salió completa (1.5 × 1.2 m, cantidad 2, `linea_2`, `natural`, `claro_6mm`); el cancel salió con `alto` nulo, sin inventar materiales, y con una pregunta por dato faltante. |

## Decisión

- Modelo por defecto: **`us.anthropic.claude-haiku-4-5-20251001-v1:0`** en el contexto de CDK `bedrockModelId` y en `BEDROCK_MODEL_ID` de desarrollo.
- El adaptador sigue usando solo funciones comunes de Converse API (mensajes de sistema, herramienta con `toolChoice` específico, `maxTokens` explícito y `temperature`; nunca `temperature` y `topP` juntos). Volver a Nova 2 Lite o pasar a Haiku 5.5 es solo un cambio de contexto.
- El rol de la Lambda permite `bedrock:InvokeModel` únicamente sobre:
  - `arn:aws:bedrock:us-east-2:<cuenta>:inference-profile/us.anthropic.claude-haiku-4-5-20251001-v1:0`
  - `arn:aws:bedrock:*::foundation-model/anthropic.claude-haiku-4-5-20251001-v1:0`
  
  El comodín de región del modelo base es necesario porque el perfil `us.` enruta a varias regiones de EE. UU. La acción y el modelo siguen siendo explícitos (CA-001-12).

## Alternativas consideradas

| Opción | Motivo para descartarla |
|--------|-------------------------|
| Mantener `us.amazon.nova-2-lite-v1:0` | Funciona y es más barato, pero no se había validado con la herramienta `registrar_partidas`; Haiku 4.5 ya pasó esa prueba y es la elección inicial del equipo (ADR-0007). No se hizo una comparación formal de calidad entre ambos. Queda como alternativa sin cambiar código. |
| `us.anthropic.claude-haiku-5-5` | Sigue sin acceso en la cuenta (`AccessDeniedException`). |
| Listar regiones concretas en el ARN del modelo base | Se rompe si AWS agrega regiones al perfil `us.`. |

## Consecuencias

- Positivas: la prueba manual cumple la forma esperada de CA-001-01 y CA-001-02, con latencias muy por debajo del presupuesto de 12 s (NFR-001-05).
- Negativas: el costo por token es mayor que el de Nova 2 Lite. El comodín de región en el ARN del modelo base puede requerir una supresión justificada de cdk-nag (`AwsSolutions-IAM5`) en T-032.
- Acciones: actualizar `cdk.json`, `memory.md` (D20), la spec 001 y las pruebas de CDK. La versión del prompt y el modelo forman parte de la clave de la caché de interpretaciones (ADR-0005), así que el cambio de modelo invalida esa caché de forma natural.
