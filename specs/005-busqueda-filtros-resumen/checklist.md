# Checklist 005: Búsqueda, filtros y resumen de cotizaciones

## Definition of Ready (DoR)

- [x] La spec tiene contexto, alcance y requisitos EARS con IDs únicos.
- [x] Cada requisito tiene al menos un criterio de aceptación.
- [x] El plan tiene Constitution Check sin incumplimientos abiertos.
- [x] El contrato está definido (plan, sección 4; se aplica en T-001 al contrato único 0.4.0).
- [x] Las tareas son atómicas y trazables.
- [x] La spec 004 está integrada y desplegada (requisito para iniciar).

## Criterios específicos de esta spec

- [x] Ninguna búsqueda ni resumen toma el usuario de un campo del cliente.
- [x] El texto del usuario nunca entra a una expresión de DynamoDB.
- [x] Ningún log contiene `q`, clientes, descripciones ni totales.
- [x] `/v1/cotizaciones/resumen` no cae en `{id}`.
- [x] Bordes de zona horaria de Ciudad de México probados.
- [x] Sumas en `decimal` con el redondeo especificado.
- [x] Sin atributos, índices, migraciones ni cambios de IAM o de tabla (`cdk diff`).
- [x] Medición de p95 en producción registrada.

## Definition of Done (DoD)

- [x] Todas las tareas de `tasks.md` están completas.
- [x] Todos los criterios de aceptación se verificaron.
- [x] Compila sin advertencias nuevas y las pruebas pasan.
- [x] Cobertura ≥ 90 % de líneas y ≥ 90 % de ramas.
- [x] Puntaje de mutación ≥ 90 %.
- [x] Pruebas de integración y de smoke escritas y en verde.
- [x] Matriz OWASP del plan cubierta y sin vulnerabilidades altas o críticas en escaneos de dependencias, secretos y SAST.
- [x] No hay secretos en el diff.
- [x] `specs/requirements.md` y `memory.md` actualizados.
- [x] Commits pequeños con Conventional Commits en una rama `tipo/NNN-descripcion`, integrada a `main` por PR con CI en verde.

## Evidencia

Validación manual y verificaciones de producción completadas el 2026-12-14: búsqueda, resumen, p95 y E2E con dos cuentas.

| Criterio | Evidencia (enlace, comando, captura) |
|----------|--------------------------------------|
| CA-005-01 | |
| CA-005-02 | |
| CA-005-03 | |
| CA-005-04 | |
| CA-005-05 | |
| CA-005-06 | |
| CA-005-07 | |
| CA-005-08 | |
| CA-005-09 | |
| CA-005-10 | |
| CA-005-11 | |
| CA-005-12 | |
| CA-005-13 | |
| CA-005-14 | |
| CA-005-15 | |
| CA-005-16 | |
