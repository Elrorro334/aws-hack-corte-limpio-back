# ADR-0005: Caché en servidor y escalabilidad

- **Estado:** Aceptado
- **Fecha:** 2026-12-12
- **Modifica la constitución:** sí, agrega P14.

## Contexto

Se requiere caché en servidor y escalabilidad, sin romper la regla de cero costo fijo por hora (P3). Amazon ElastiCache, DynamoDB Accelerator (DAX) y la caché de etapa de API Gateway cobran por hora, así que quedan descartados.

## Decisión

### Caché de dos niveles con `HybridCache`

| Nivel | Implementación | Uso |
|-------|----------------|-----|
| L1 | Memoria de la instancia de Lambda (`HybridCache` de .NET) | Lecturas repetidas dentro de la misma instancia caliente, en microsegundos. |
| L2 | `IDistributedCache` sobre una tabla DynamoDB on-demand con TTL nativo, cifrada con KMS | Compartida entre instancias, pago por uso. |

| Dato | Clave | Expiración | Invalidación |
|------|-------|------------|--------------|
| Catálogo de precios | `catalogo:v{version}` | L1 5 min, L2 30 min | Al cambiar la versión del catálogo (semilla o admin futuro). |
| Cotización por ID | `cot:{hashUsuario}:{id}` | L1 1 min, L2 10 min | Al actualizar partidas, se elimina la clave. |
| Interpretación del modelo | `copiloto:{sha256(descripcion normalizada + version prompt + modelo)}` | L2 24 h | Al cambiar versión de prompt o modelo, cambia la clave. Ahorra invocaciones a Bedrock en descripciones repetidas. |
| Idempotencia de POST | `idem:{hashUsuario}:{Idempotency-Key}` | 24 h | No se invalida; expira. |

Reglas:

- Toda clave con datos de usuario incluye el hash del `sub`; nunca se comparte entre usuarios.
- La caché se aplica con un decorador de consultas en Application (`CachingQueryHandlerDecorator`) que usa el puerto `ICache`; la implementación vive en Infrastructure. Los handlers no saben que hay caché.
- La caché nunca es fuente de verdad: si falla, se consulta el origen.
- Los precios se recalculan siempre con el catálogo vigente al generar o editar; solo se cachea la interpretación del modelo, no los importes.

### Capas transversales en Application

Decoradores en este orden: registro → validación → autorización → idempotencia (comandos) o caché (consultas) → handler. Se registran por DI, así que agregar o quitar uno no toca los casos de uso.

### Escalabilidad

- Lambda sin estado, escalado automático, arm64, con concurrencia reservada como techo de costo y abuso.
- DynamoDB on-demand; claves de partición con alta cardinalidad (`USR#{hash}`) para evitar particiones calientes.
- Cada módulo puede moverse a su propia Lambda o a procesamiento asíncrono con SQS sin cambiar Domain ni Application (ADR-0002).
- Bedrock: perfiles de inferencia entre regiones si la cuota de `us-east-2` se queda corta, configurable por `BEDROCK_MODEL_ID`.

## Alternativas consideradas

- **ElastiCache Serverless o Valkey:** tienen un cargo mínimo continuo y requieren VPC. Violan P3.
- **DAX:** nodos por hora y VPC.
- **Caché de etapa de API Gateway:** cobro por hora según tamaño.
- **Solo caché en memoria:** se pierde en cada arranque en frío y no se comparte entre instancias.

## Actualización del 2026-12-13: alcance de la implementación

| Dato | Implementado | Clave | Expiración |
|------|--------------|-------|------------|
| Catálogo de precios | `CatalogoEnCache` (Application) | `catalogo:v1` | L1 5 min, L2 30 min |
| Interpretación del modelo | `CopilotoEnCache` (Infrastructure, conoce la versión del prompt y el modelo) | `copiloto:{hashUsuario}:{sha256(versión prompt, modelo, claves de catálogo, descripción normalizada)}` | L1 10 min, L2 24 h |
| Cotización por ID | No se cachea | | |

- La cotización por ID se lee siempre de la tabla principal. La L1 vive en cada instancia de Lambda y no hay forma barata de invalidarla en las demás: después de editar partidas o archivar, otra instancia podría servir la versión anterior hasta un minuto, y un comando que partiera de esa copia podría deshacer el archivado. La lectura por clave en DynamoDB ya es de milisegundos de un dígito, así que la ganancia no compensa el riesgo.
- La clave de interpretación incluye el hash del usuario (la descripción es dato del usuario) y nunca contiene la descripción en claro. Solo se guardan interpretaciones exitosas; una falla del modelo no se cachea.
- La L2 usa la tabla de caché con el prefijo `CACHE#`, TTL nativo y un tope de 24 h. Una falla de DynamoDB se registra como advertencia y se trata como ausencia de valor.

## Consecuencias

- Positivas: menos latencia y menos invocaciones a Bedrock y DynamoDB, sin costo fijo.
- Negativas: la L2 en DynamoDB es más lenta que Redis (milisegundos de un dígito); suficiente para el volumen del MVP.
- Acciones: tabla de caché con TTL en el construct `Datos`; puerto `ICache` y decoradores en Application; adaptador `DynamoDbDistributedCache` en Infrastructure; pruebas de aislamiento por usuario.
