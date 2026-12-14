# Checklist 007: Compartir la cotización por WhatsApp, vista pública y PDF membretado

## Definition of Ready (DoR)

- [x] La spec tiene contexto, alcance y requisitos EARS con IDs únicos.
- [x] Cada requisito tiene al menos un criterio de aceptación.
- [x] El plan tiene Constitution Check sin incumplimientos abiertos.
- [x] El contrato está definido (plan, sección 4).
- [x] Las tareas son atómicas y trazables.
- [ ] La spec 005 está integrada y desplegada (requisito para iniciar).

## Criterios específicos de esta spec

- [ ] El token nunca aparece en logs ni en la llave del ítem público.
- [ ] La instantánea no expone `id`, `propietarioId`, descripción, notas, preguntas ni claves internas.
- [ ] 404 idéntico para token mal formado, inexistente, revocado y expirado.
- [ ] Compartir está bloqueado con pendientes, con la lista exacta.
- [ ] Transacciones con condición; nunca dos enlaces activos por cotización.
- [ ] Archivar revoca el enlace.
- [ ] Solo la ruta pública y salud no tienen autorizador.
- [ ] Regla de WAF dedicada en la plantilla.
- [ ] Medición de p95 en producción registrada.

## Definition of Done (DoD)

- [ ] Todas las tareas de `tasks.md` están completas.
- [ ] Todos los criterios de aceptación se verificaron.
- [ ] Compila sin advertencias nuevas y las pruebas pasan.
- [ ] Cobertura ≥ 90 % de líneas y ≥ 90 % de ramas.
- [ ] Puntaje de mutación ≥ 90 %.
- [ ] Pruebas de integración y de smoke escritas y en verde.
- [ ] `requirements.md`, `memory.md` y ADR-0013 actualizados.

## Evidencia

Validación manual acotada en producción por el dueño del proyecto (2026-12-14): compartir por WhatsApp y vista pública. No acredita descarga real del PDF, prueba móvil, E2E completo ni medición p95.

| Medición | Resultado | Fecha |
|----------|-----------|-------|
| p95 `GET /v1/publico/cotizaciones/{token}` (20 solicitudes) | Pendiente | — |
