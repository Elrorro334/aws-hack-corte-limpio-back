# Checklist 004: Mis cotizaciones (gestor e historial por usuario)

## Definition of Ready (DoR)

- [x] La spec tiene contexto, alcance y requisitos EARS con IDs únicos.
- [x] Cada requisito tiene al menos un criterio de aceptación.
- [x] El plan tiene Constitution Check sin incumplimientos abiertos.
- [x] El contrato está definido (plan, sección 4; se aplica en T-001 al contrato único 0.3.0).
- [x] Las tareas son atómicas y trazables.

## Criterios específicos de esta spec

- [ ] Ninguna consulta toma el usuario de un parámetro, cursor o encabezado del cliente (revisión de código y pruebas con dos usuarios).
- [ ] Un recurso ajeno responde 404, nunca 403 ni 200.
- [ ] El `cdk diff` del PR no muestra reemplazos ni cambios de tabla o de IAM.
- [ ] El front 0.2.1 sigue funcionando contra el back 0.3.0 (el PR del front se integra después).
- [ ] Ninguna respuesta de lista o archivo se cachea.
- [ ] El prompt aprobado y su versión no cambiaron.
- [ ] El smoke nuevo envía `User-Agent` y espera 401.
- [ ] Prueba de punta a punta con cuentas reales hecha en producción (T-013).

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
| CA-004-01 | |
| CA-004-02 | |
| CA-004-03 | |
| CA-004-04 | |
| CA-004-05 | |
| CA-004-06 | |
| CA-004-07 | |
| CA-004-08 | |
| CA-004-09 | |
| CA-004-10 | |
| CA-004-11 | |
| CA-004-12 | |
| CA-004-13 | |
| CA-004-14 | |
| CA-004-15 | |
