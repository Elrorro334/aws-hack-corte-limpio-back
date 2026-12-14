# Checklist 008: Cotización conversacional con imágenes y dictado por voz

## Definition of Ready (DoR)

- [x] La spec tiene contexto, alcance y requisitos EARS con IDs únicos.
- [x] Cada requisito tiene al menos un criterio de aceptación.
- [x] El plan tiene Constitution Check sin incumplimientos abiertos.
- [x] El contrato está definido (plan, sección 4).
- [x] Las tareas son atómicas y trazables.
- [x] La spec 005 está integrada y desplegada (requisito para iniciar).

## Criterios específicos de esta spec

- [x] Las imágenes nunca pasan por API Gateway ni se guardan fuera del bucket temporal.
- [x] Cada imagen se valida por bytes, firma y dimensiones antes de Bedrock.
- [x] Cada imagen se borra al terminar el turno, con éxito o con error.
- [x] Una carga solo se usa una vez y solo por su dueño.
- [x] La herramienta del modelo no tiene campos de precio.
- [x] Cambios inválidos no tocan la cotización.
- [x] Transacción turno + cotización con control optimista.
- [ ] Guardrail con `TEXT` e `IMAGE` verificado en producción.
- [x] Ningún log contiene texto de mensajes, respuestas ni imágenes.
- [ ] Medición de p95 en producción registrada.

## Definition of Done (DoD)

- [ ] Todas las tareas de `tasks.md` están completas.
- [ ] Todos los criterios de aceptación se verificaron.
- [x] Compila sin advertencias nuevas y las pruebas pasan (CI del PR #31: 1531 pruebas, con DynamoDB Local).
- [x] Cobertura ≥ 90 % de líneas y ≥ 90 % de ramas (local sin DynamoDB Local: 96.9 % y 93.9 %; el CI exige el umbral).
- [x] Puntaje de mutación ≥ 90 % (CI del PR #31: Domain 92.94 %, Application 90.77 %, Infrastructure 93.95 %, Api 94.54 %).
- [x] Pruebas de integración y de smoke escritas y en verde.
- [x] `requirements.md`, `memory.md` y ADR-0014 actualizados.

## Evidencia

Validación manual acotada en producción por el dueño del proyecto (2026-12-14): conversación con imágenes. No acredita el smoke autenticado, la evaluación del Guardrail con imágenes, el E2E en dispositivos ni la medición p95.

| Medición | Resultado | Fecha |
|----------|-----------|-------|
| p95 turno sin imágenes (20 turnos) | Pendiente | — |
| p95 turno con 3 imágenes (20 turnos) | Pendiente | — |
| Guardrail evalúa imágenes en producción | Pendiente. Solo JPEG y PNG van en `guardContent`; WebP no lo admite el Guardrail (ADR-0014). | — |
