# Plan 002: Base de conocimiento de manuales técnicos (RAG)

- **Spec:** [spec.md](spec.md)
- **Estado:** Borrador

## 1. Resumen técnico

Los manuales se cargan a un bucket S3 privado y se indexan en una Bedrock Knowledge Base con Cohere Embed v4 y Amazon S3 Vectors (ADR-0008). Application expone un puerto de recuperación que usan el caso de uso de borradores (advertencias por partida) y un caso de uso nuevo de consulta técnica. La generación usa el modelo configurado en `bedrockModelId`, hoy `us.anthropic.claude-haiku-4-5-20251001-v1:0` (ADR-0010).

## 2. Diseño por capas

| Capa | Componentes | Requisitos |
|------|-------------|------------|
| Domain | `Conocimiento/`: `Cita`, `AdvertenciaTecnica`, `Manual` (metadatos y versión). `Partida` agrega `advertencias`. | FR-002-04, 05 |
| Application | Puerto `IBaseConocimientoTecnico` (`RecuperarAsync`), `IRepositorioManuales`. Casos de uso `Conocimiento/CargarManual`, `Conocimiento/ConsultarTecnico`; `GenerarBorrador` y `ActualizarPartidas` consultan el puerto. Decorador de autorización por grupo `administradores`. | FR-002-01–08 |
| Infrastructure | `Conocimiento/BedrockKnowledgeBase` (`Retrieve` con filtros por metadatos y umbral), `Conocimiento/S3RepositorioManuales`, prompt con fragmentos delimitados y Guardrails con grounding; caché de recuperación. | NFR-002-03, 05 |
| Api | `POST /v1/manuales` (administradores), `POST /v1/consultas-tecnicas`. | FR-002-01, 02, 06, 07 |
| IaC | Construct `Conocimiento`: bucket de manuales (KMS, versionado, bloqueo público), bucket e índice de S3 Vectors, Knowledge Base con su fuente de datos y rol de servicio de mínimo privilegio; grupo `administradores` en Cognito. | NFR-002-01, 02 |
| Evaluación | `tests/CorteLimpio.Rag.Evaluacion`: conjunto de preguntas con respuesta y página esperadas; se corre contra el entorno desplegado. | NFR-002-06 |

## 3. Contrato

Se agregará a `contracts/openapi.yaml` de esta spec al aprobarla: `POST /v1/manuales`, `POST /v1/consultas-tecnicas`, y el campo `advertencias` en `Partida` (cambio compatible del contrato 0.2.0 a 0.3.0).

## 4. Constitution Check

| Principio | Cumple | Evidencia |
|-----------|--------|-----------|
| P2, P3 | ✅ | Knowledge Bases y S3 Vectors son de AWS y de pago por uso; sin OpenSearch Serverless. |
| P4 | ✅ | Bucket, índice y Knowledge Base en `us-east-2`. |
| P7 | ✅ | El RAG solo agrega advertencias; los importes no cambian. |
| P11 | ✅ | Puerto en Application, adaptador en Infrastructure. |
| P12 | ✅ | Unitarias, integración con la Knowledge Base simulada, evaluación de calidad y smoke. |
| P13 | ✅ | Matriz OWASP abajo; LLM01 y LLM08 cubiertos. |
| P14 | ✅ | Caché de recuperación. |
| P15 | ✅ | Rama `feature/002-*`, despliegue solo desde `main`. |

## 4.1 Matriz OWASP Top 10:2025 y LLM

| Riesgo | Control |
|--------|---------|
| A01 Broken Access Control | Carga solo para el grupo `administradores` (FR-002-02). |
| A04 Cryptographic Failures | KMS en bucket e índice. |
| A05 Injection / LLM01 | Fragmentos delimitados como datos, Guardrails, CA-002-07. |
| A08 Integrity / LLM04 | Solo administradores cargan; versiones de manual auditadas. |
| LLM08 Vector and Embedding Weaknesses | Filtros por metadatos, umbral de relevancia, índice privado. |
| LLM09 Misinformation | Respuestas solo con citas y grounding (FR-002-05, 07). |

## 5. Riesgos y mitigaciones

| Riesgo | Impacto | Mitigación |
|--------|---------|------------|
| Knowledge Bases no admite la combinación Cohere Embed v4 + S3 Vectors en `us-east-2` | Alto | T-001 lo verifica primero; plan B: Titan Text Embeddings V2. |
| Calidad pobre en tablas y diagramas de los PDF | Alto | Parser avanzado de Bedrock y evaluación con NFR-002-06. |
| Derechos de uso de los manuales | Alto | Solo manuales con permiso; no se versionan en el repo. |
| Latencia añadida al borrador | Medio | Caché de recuperación y recuperación en paralelo por partida. |
