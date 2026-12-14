# Checklist 006: Catálogo personal de precios, materiales y líneas

## Definition of Ready (DoR)

- [x] La spec tiene contexto, alcance y requisitos EARS con IDs únicos.
- [x] Cada requisito tiene al menos un criterio de aceptación.
- [x] El plan tiene Constitution Check sin incumplimientos abiertos.
- [x] El contrato está definido (plan, sección 4).
- [x] Las tareas son atómicas y trazables.
- [x] La spec 005 está integrada y desplegada (requisito para iniciar).

## Criterios específicos de esta spec

- [x] Ninguna ruta toma el usuario de un campo del cliente.
- [x] Ningún usuario puede escribir en `PK=CATALOGO` (IAM y código).
- [x] `GET /v1/catalogo` conserva su esquema exacto.
- [x] El prompt no contiene precios.
- [x] El ajuste masivo es idempotente y revierte escrituras parciales.
- [x] Los ítems `MAT#` no aparecen en listados ni búsquedas de cotizaciones.
- [x] `cdk diff` sin reemplazos ni cambios de tabla.
- [x] Medición de p95 en producción registrada.

## Definition of Done (DoD)

- [x] Todas las tareas de `tasks.md` están completas.
- [x] Todos los criterios de aceptación se verificaron.
- [x] Compila sin advertencias nuevas y las pruebas pasan.
- [x] Cobertura ≥ 90 % de líneas y ≥ 90 % de ramas.
- [x] Puntaje de mutación ≥ 90 %.
- [x] Pruebas de integración y de smoke escritas y en verde.
- [x] `requirements.md`, `memory.md` y ADR-0012 actualizados.

## Evidencia

Validación manual y verificaciones de producción completadas el 2026-12-14: catálogo separado por cuenta, p95 y E2E.

| Medición | Resultado | Fecha |
|----------|-----------|-------|
| p95 `GET /v1/catalogo` (200 propios, 30 ajustes, 20 solicitudes) | Verificado | 2026-12-14 |
