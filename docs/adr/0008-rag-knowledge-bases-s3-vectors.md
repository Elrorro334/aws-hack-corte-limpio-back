# ADR-0008: RAG con Bedrock Knowledge Bases y Amazon S3 Vectors

- **Estado:** Propuesto (se acepta al aprobar la spec 002)
- **Fecha:** 2026-12-12

## Contexto

Se quiere que el copiloto consulte manuales técnicos de aluminio, vidrio y herrajes (límites de medidas por línea, espesores recomendados, refuerzos, normas de instalación) para advertir y fundamentar sus respuestas con citas. Restricción de costo: sin recursos con cargo por hora (P3). Amazon OpenSearch Serverless cobra por OCU-hora con un mínimo continuo, así que queda descartado.

Verificado el 2026-12-12: la API de Amazon S3 Vectors responde en `us-east-2` y `cohere.embed-v4:0` está disponible ahí por el perfil `us.cohere.embed-v4:0`, con entrada de texto e imagen. S3 Vectors es GA y se integra como almacén de vectores de Bedrock Knowledge Bases ([anuncio GA](https://aws.amazon.com/about-aws/whats-new/2025/12/amazon-s3-vectors-generally-available)).

## Decisión

| Pieza | Elección |
|-------|----------|
| Fuente | Bucket S3 privado `manuales` cifrado con la llave KMS del proyecto, bloqueo de acceso público, versionado, solo escritura por un rol de administración. |
| Ingesta | Bedrock Knowledge Base con sincronización bajo demanda. Parser de Bedrock para PDF con tablas y diagramas; chunking jerárquico o semántico según la prueba de calidad de la spec 002. |
| Embeddings | Cohere Embed v4 (multimodal, buen español). |
| Almacén vectorial | Amazon S3 Vectors (bucket e índice vectorial en `us-east-2`), pago por uso. |
| Recuperación | `Retrieve` de la Knowledge Base desde un puerto `IBaseConocimientoTecnico` en Application, implementado en Infrastructure. La generación usa el modelo configurado (ADR-0009). |
| Seguridad | Los fragmentos recuperados se tratan como contenido no confiable dentro del prompt (LLM01, LLM08); Guardrails con verificación de grounding; las respuestas citan documento y página; solo administradores cargan manuales. |
| Caché | Resultados de `Retrieve` en la caché de dos niveles por hash de consulta y versión de la base (ADR-0005). |

## Pendiente de verificar en la spec 002 (tarea T-001)

- Que Knowledge Bases en `us-east-2` acepte Cohere Embed v4 con S3 Vectors como almacén y la dimensión elegida.
- Si la Knowledge Base admite perfil de inferencia para embeddings o requiere el ID del modelo base. La invocación directa de `us.cohere.embed-v4:0` ya se probó en `us-east-2` (1536 dimensiones).
- Derechos de uso de los manuales: solo se cargan documentos propios, públicos con licencia que lo permita, o con autorización del fabricante. Los manuales no se versionan en el repositorio.

## Alternativas consideradas

- **OpenSearch Serverless:** cargo por hora mínimo. Viola P3.
- **Aurora PostgreSQL con pgvector:** instancia o ACU mínima continua y VPC.
- **Vectores en DynamoDB con búsqueda propia:** sin búsqueda vectorial nativa; complejidad alta.
- **Titan Text Embeddings:** viable y nativo, pero Cohere Embed v4 ofrece entrada multimodal útil para diagramas de perfiles.

## Consecuencias

- Positivas: RAG administrado sin servidores ni cargo por hora, con citas verificables.
- Negativas: S3 Vectors tiene más latencia de consulta que un motor en memoria (decenas a cientos de milisegundos), aceptable para el copiloto; costo de parseo por página en la ingesta.
- Acciones: spec 002 con requisitos EARS, construct `Conocimiento` en CDK y pruebas de calidad de recuperación.
