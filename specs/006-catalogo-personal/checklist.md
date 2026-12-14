# Checklist 006: Catálogo personal de precios, materiales y líneas

## Definition of Ready (DoR)

- [x] La spec tiene contexto, alcance y requisitos EARS con IDs únicos.
- [x] Cada requisito tiene al menos un criterio de aceptación.
- [x] El plan tiene Constitution Check sin incumplimientos abiertos.
- [x] El contrato está definido (plan, sección 4).
- [x] Las tareas son atómicas y trazables.
- [ ] La spec 005 está integrada y desplegada (requisito para iniciar).

## Criterios específicos de esta spec

- [ ] Ninguna ruta toma el usuario de un campo del cliente.
- [ ] Ningún usuario puede escribir en `PK=CATALOGO` (IAM y código).
- [ ] `GET /v1/catalogo` conserva su esquema exacto.
- [ ] El prompt no contiene precios.
- [ ] El ajuste masivo es idempotente y revierte escrituras parciales.
- [ ] Los ítems `MAT#` no aparecen en listados ni búsquedas de cotizaciones.
- [ ] `cdk diff` sin reemplazos ni cambios de tabla.
- [ ] Medición de p95 en producción registrada.

## Definition of Done (DoD)

- [ ] Todas las tareas de `tasks.md` están completas.
- [ ] Todos los criterios de aceptación se verificaron.
- [ ] Compila sin advertencias nuevas y las pruebas pasan.
- [ ] Cobertura ≥ 90 % de líneas y ≥ 90 % de ramas.
- [ ] Puntaje de mutación ≥ 90 %.
- [ ] Pruebas de integración y de smoke escritas y en verde.
- [ ] `requirements.md`, `memory.md` y ADR-0012 actualizados.

## Evidencia

Validación manual acotada en producción por el dueño del proyecto (2026-12-14): catálogo separado por cuenta. No acredita la medición p95 ni el E2E completo de todas las operaciones.

| Medición | Resultado | Fecha |
|----------|-----------|-------|
| p95 `GET /v1/catalogo` (200 propios, 30 ajustes, 20 solicitudes) | Pendiente | — |
