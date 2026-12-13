# Checklist NNN: <Título>

## Definition of Ready (DoR)

- [ ] La spec tiene contexto, alcance y requisitos EARS con IDs únicos.
- [ ] Cada requisito tiene al menos un criterio de aceptación.
- [ ] El plan tiene Constitution Check sin incumplimientos abiertos.
- [ ] El contrato `contracts/openapi.yaml` está definido si hay cambios HTTP.
- [ ] Las tareas son atómicas y trazables.

## Criterios específicos de esta spec

- [ ] …

## Definition of Done (DoD)

- [ ] Todas las tareas de `tasks.md` están completas.
- [ ] Todos los criterios de aceptación se verificaron.
- [ ] Compila sin advertencias nuevas y las pruebas pasan.
- [ ] Cobertura ≥ 90 % de líneas y ≥ 90 % de ramas.
- [ ] Puntaje de mutación ≥ 90 %.
- [ ] Pruebas de integración y de smoke escritas y en verde.
- [ ] Matriz OWASP del plan cubierta y sin vulnerabilidades altas o críticas en escaneos de dependencias, secretos y SAST.
- [ ] No hay secretos en el diff.
- [ ] `specs/requirements.md` y `memory.md` actualizados.
- [ ] Commits pequeños con Conventional Commits en una rama `tipo/NNN-descripcion`, integrada a `main` por PR con CI en verde.

## Evidencia

| Criterio | Evidencia (enlace, comando, captura) |
|----------|--------------------------------------|
| CA-NNN-01 | … |
