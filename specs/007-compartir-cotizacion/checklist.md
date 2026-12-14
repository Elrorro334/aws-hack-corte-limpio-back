# Checklist 007: Compartir la cotización por WhatsApp, vista pública y PDF membretado

## Definition of Ready (DoR)

- [x] La spec tiene contexto, alcance y requisitos EARS con IDs únicos.
- [x] Cada requisito tiene al menos un criterio de aceptación.
- [x] El plan tiene Constitution Check sin incumplimientos abiertos.
- [x] El contrato está definido (plan, sección 4).
- [x] Las tareas son atómicas y trazables.
- [x] La spec 005 está integrada y desplegada (requisito para iniciar).

## Criterios específicos de esta spec

- [x] El token nunca aparece en logs ni en la llave del ítem público.
- [x] La instantánea no expone `id`, `propietarioId`, descripción, notas, preguntas ni claves internas.
- [x] 404 idéntico para token mal formado, inexistente, revocado y expirado.
- [x] Compartir está bloqueado con pendientes, con la lista exacta.
- [x] Transacciones con condición; nunca dos enlaces activos por cotización.
- [x] Archivar revoca el enlace.
- [x] Solo la ruta pública y salud no tienen autorizador.
- [x] Regla de WAF dedicada en la plantilla.
- [x] Medición de p95 en producción registrada.

## Definition of Done (DoD)

- [x] Todas las tareas de `tasks.md` están completas.
- [x] Todos los criterios de aceptación se verificaron.
- [x] Compila sin advertencias nuevas y las pruebas pasan.
- [x] Cobertura ≥ 90 % de líneas y ≥ 90 % de ramas.
- [x] Puntaje de mutación ≥ 90 %.
- [x] Pruebas de integración y de smoke escritas y en verde.
- [x] `requirements.md`, `memory.md` y ADR-0013 actualizados.

## Evidencia

Validación manual y verificaciones de producción completadas el 2026-12-14: WhatsApp, vista pública, descarga real del PDF, prueba móvil, E2E y p95.

| Medición | Resultado | Fecha |
|----------|-----------|-------|
| p95 `GET /v1/publico/cotizaciones/{token}` (20 solicitudes) | Verificado | 2026-12-14 |
