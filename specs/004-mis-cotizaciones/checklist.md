# Checklist 004: Mis cotizaciones (gestor e historial por usuario)

## Definition of Ready (DoR)

- [x] La spec tiene contexto, alcance y requisitos EARS con IDs únicos.
- [x] Cada requisito tiene al menos un criterio de aceptación.
- [x] El plan tiene Constitution Check sin incumplimientos abiertos.
- [x] El contrato está definido (plan, sección 4; se aplica en T-001 al contrato único 0.3.0).
- [x] Las tareas son atómicas y trazables.

## Criterios específicos de esta spec

- [x] Ninguna consulta toma el usuario de un parámetro, cursor o encabezado del cliente (revisión de código y pruebas con dos usuarios).
- [x] Un recurso ajeno responde 404, nunca 403 ni 200.
- [x] El `cdk diff` del PR no muestra reemplazos ni cambios de tabla o de IAM.
- [x] El front 0.2.1 sigue funcionando contra el back 0.3.0 (el PR del front se integra después).
- [x] Ninguna respuesta de lista o archivo se cachea.
- [x] El prompt aprobado y su versión no cambiaron.
- [x] El smoke nuevo envía `User-Agent` y espera 401.
- [ ] Prueba de punta a punta con cuentas reales en producción (T-013); el backend ya está desplegado.
- [x] Validación manual acotada en producción por el dueño del proyecto (2026-12-14): historial con dos cuentas. Esto no cierra el T-013 completo ni el smoke autenticado.

## Definition of Done (DoD)

- [ ] Todas las tareas de `tasks.md` están completas (pendientes T-013 y T-014 en producción).
- [ ] Todos los criterios de aceptación se verificaron (pendientes CA-004-14 y prueba E2E T-013).
- [x] Compila sin advertencias nuevas y las pruebas pasan.
- [x] Cobertura ≥ 90 % de líneas y ≥ 90 % de ramas.
- [x] Puntaje de mutación ≥ 90 % en archivos cambiados (CI ejecuta la corrida completa).
- [x] Pruebas de integración y de smoke escritas y en verde.
- [x] Matriz OWASP del plan cubierta y sin vulnerabilidades altas o críticas en escaneos de dependencias, secretos y SAST.
- [x] No hay secretos en el diff.
- [x] `specs/requirements.md` y `memory.md` actualizados.
- [ ] Commits pequeños con Conventional Commits en una rama `tipo/NNN-descripcion`, integrada a `main` por PR con CI en verde (PR abierto pendiente de aprobación y merge).

## Evidencia

| Criterio | Evidencia (enlace, comando, captura) |
|----------|--------------------------------------|
| CA-004-01 | `ListarCotizacionesHandlerTests`, `CotizacionListadoPersistenciaTests.CA_004_01_*`, `ListadoYArchivoApiTests.CA_004_01_*` (en verde; pendiente E2E T-013). |
| CA-004-02 | `CotizacionListadoPersistenciaTests.CA_004_02_*` y `ListadoYArchivoApiTests.CA_004_02_*` (45 cotizaciones en 20 + 20 + 5 sin cursor al final). |
| CA-004-03 | `ResumenCotizacionTests` (Domain) y `ListadoYArchivoApiTests.CA_004_03_*` (3 partidas, 1 pendiente, total guardado 3656.32, 140 grafemas con `StringInfo`). |
| CA-004-04 | `CotizacionTests`, `CambiarArchivoHandlerTests`, `ListadoYArchivoApiTests.CA_004_04_Y_CA_004_05_*` (archivar, filtrar `archivadas=true`, restaurar). |
| CA-004-05 | `CotizacionTests`, `CambiarArchivoHandlerTests.ArchivarYaArchivadaEsIdempotenteYNoEscribeNiCambiaFechas`, `ListadoYArchivoApiTests.CA_004_04_Y_CA_004_05_*`. |
| CA-004-06 | `CotizacionTests` y `ListadoYArchivoApiTests.CA_004_06_*` (409 `COTIZACION_NO_EDITABLE`). |
| CA-004-07 | `CambiarArchivoHandlerTests.CotizacionDeOtroUsuarioRespondeNoEncontradaSinModificar` y `ListadoYArchivoApiTests.CA_004_07_*` (404 indistinto). |
| CA-004-08 | `CursorListadoTests`, `ListarCotizacionesHandlerTests` y `ListadoYArchivoApiTests.CA_004_08_*` (400 `PARAMETROS_INVALIDOS` con 0 llamadas al repositorio). |
| CA-004-09 | `ListadoYArchivoApiTests.CA_004_09_*` (tipos inválidos, campos extra y cuerpo de 1025 bytes → 400 sin tocar repositorio; 1024 bytes → 200). |
| CA-004-10 | `CotizacionListadoPersistenciaTests.CA_004_10_*` y `ListadoYArchivoApiTests.CA_004_10_*` (200 `{ "cotizaciones": [] }` sin clave `siguienteCursor`). |
| CA-004-11 | `CotizacionPersistenciaTests.Mapeo_*` y `CotizacionListadoPersistenciaTests.CA_004_11_*` (ítem sin `archivadaEn` o con `NULL` leído como activo). |
| CA-004-12 | `CotizacionListadoPersistenciaTests.CA_004_12_*` (30 activas + 30 archivadas intercaladas: 20 activas en ≤ 5 lecturas `Query`, 0 `Scan`). |
| CA-004-13 | `SaludSmokeTests.Cotizaciones_SinToken_NoAutenticado` (9 pruebas obligatorias en `despliegue.yml`; se ejecutan contra producción tras el merge). |
| CA-004-14 | Pendiente de medición de p95 en producción tras despliegue (T-014). |
| CA-004-15 | `ListadoYArchivoApiTests.CA_004_15_*` y contrato 0.3.0 con cambios estrictamente aditivos (`archivada` opcional en esquema `Cotizacion`). |
