# Checklist 002: Base de conocimiento de manuales técnicos (RAG)

## Definition of Ready (DoR)

- [x] La spec tiene contexto, alcance y requisitos EARS con IDs únicos.
- [x] Cada requisito tiene al menos un criterio de aceptación.
- [ ] Spec 001 cerrada.
- [ ] T-001 confirmó la combinación de Knowledge Base, Cohere Embed v4 y S3 Vectors en `us-east-2`; ADR-0008 aceptado.
- [ ] Manuales seleccionados con derechos de uso confirmados.
- [ ] Contrato 0.3.0 redactado.

## Criterios específicos de esta spec

- [ ] Ninguna advertencia ni respuesta técnica sin cita.
- [ ] Los fragmentos recuperados nunca alteran importes.
- [ ] Los manuales no están en el repositorio.
- [ ] Sin OpenSearch Serverless ni otro almacén con cargo por hora.

## Definition of Done (DoD)

- [ ] Todas las tareas de `tasks.md` están completas.
- [ ] CA-002-01 a CA-002-09 verificados.
- [ ] Cobertura ≥ 90 % de líneas y ramas; mutación ≥ 90 %.
- [ ] Pruebas de integración, evaluación de RAG y smoke en verde.
- [ ] Matriz OWASP y LLM verificada; sin hallazgos altos o críticos.
- [ ] `specs/requirements.md` y `memory.md` actualizados.
- [ ] Integrada a `main` por PR desde una rama `feature/002-*`.

## Evidencia

| Criterio | Evidencia |
|----------|-----------|
| CA-002-01 | |
| CA-002-02 | |
| CA-002-03 | |
| CA-002-04 | |
| CA-002-05 | |
| CA-002-06 | |
| CA-002-07 | |
| CA-002-08 | |
| CA-002-09 | |
| NFR-002-04 (p95) | |
