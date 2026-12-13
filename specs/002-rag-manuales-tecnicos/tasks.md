# Tareas 002: Base de conocimiento de manuales técnicos (RAG)

- **Spec:** [spec.md](spec.md) · **Plan:** [plan.md](plan.md)

Reglas de la spec 001 (una tarea por commit, pruebas en el mismo commit, umbrales de 90 %). Rama `feature/002-*`. No se inicia hasta cerrar la spec 001.

| ID | Tarea | Requisitos | Verificación | Estado |
|----|-------|------------|--------------|--------|
| T-001 | Prueba de concepto: confirmar en `us-east-2` Knowledge Base con Cohere Embed v4 y S3 Vectors, formato del ID de embeddings y dimensión. Registrar el resultado en ADR-0008. | NFR-002-01 | ADR-0008 actualizado y aceptado. | ☐ |
| T-002 | Construct `Conocimiento` (bucket, S3 Vectors, Knowledge Base, rol de servicio) y grupo `administradores`. | NFR-002-01, 02 | CA-002-09 en `Infra.Tests`. | ☐ |
| T-003 | Domain: `Cita`, `AdvertenciaTecnica`, `Manual`; `Partida.advertencias`. | FR-002-04, 05 | Pruebas unitarias. | ☐ |
| T-004 | Puertos `IBaseConocimientoTecnico` e `IRepositorioManuales`. | FR-002-01, 03 | `Architecture.Tests` en verde. | ☐ |
| T-005 | Caso de uso `CargarManual` con autorización por grupo. | FR-002-01, 02 | CA-002-01, CA-002-02. | ☐ |
| T-006 | Adaptador `BedrockKnowledgeBase` con filtros, umbral y caché. | FR-002-03, 05, NFR-002-05 | Pruebas con cliente simulado. | ☐ |
| T-007 | Advertencias técnicas en `GenerarBorrador` y `ActualizarPartidas`. | FR-002-03, 04, 05 | CA-002-03, CA-002-04. | ☐ |
| T-008 | Caso de uso `ConsultarTecnico` con Guardrails y grounding. | FR-002-06, 07, NFR-002-03 | CA-002-05, CA-002-07. | ☐ |
| T-009 | Endpoints `POST /v1/manuales` y `POST /v1/consultas-tecnicas`; contrato 0.3.0. | FR-002-01, 06 | Pruebas de integración. | ☐ |
| T-010 | Reemplazo de versiones de manual. | FR-002-08 | CA-002-06. | ☐ |
| T-011 | Conjunto de evaluación y proyecto `CorteLimpio.Rag.Evaluacion`. | NFR-002-06 | CA-002-08. | ☐ |
| T-012 | Medir p95 del borrador con recuperación. | NFR-002-04 | Resultado en `checklist.md`. | ☐ |
