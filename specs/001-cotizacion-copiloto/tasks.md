# Tareas 001: Copiloto de cotización

- **Spec:** [spec.md](spec.md) · **Plan:** [plan.md](plan.md)

Reglas: cada tarea cabe en un commit, referencia requisitos y define su verificación. `[P]` indica que puede hacerse en paralelo con la anterior.

| ID | Tarea | Requisitos | Verificación | Estado |
|----|-------|------------|--------------|--------|
| T-001 | Quitar `WeatherForecast` y agregar `SaludController` en `GET /v1/salud`. | FR-001-12 | `dotnet run` y GET devuelve 200. | ☐ |
| T-002 | Agregar middleware de errores y modelo `Error` (`codigo`, `mensaje`). | NFR-001-10 | Prueba unitaria de una excepción controlada. | ☐ |
| T-003 | Crear opciones tipadas desde variables de entorno (`BEDROCK_MODEL_ID`, `TABLE_NAME`, `IVA_TASA`, `CORS_ORIGINS`). | NFR-001-03 | Arranque falla con mensaje claro si falta una obligatoria. | ☐ |
| T-004 | Integrar `Amazon.Lambda.AspNetCoreServer.Hosting` para HTTP API manteniendo ejecución local. | NFR-001-02 | `dotnet run` sigue funcionando; build Release correcto. | ☐ |
| T-005 | Crear `infra/CorteLimpio.Infra` (CDK C#) con stack en `us-east-2`: tabla on-demand, Lambda `dotnet10` arm64, HTTP API, CORS, throttling, logs de 7 días. | NFR-001-01, 02, 07, 09 | `cdk synth` sin errores; revisión de recursos. | ☐ |
| T-006 | Rol de Lambda de mínimo privilegio (Bedrock sobre el modelo configurado, tabla del proyecto). | NFR-001-08 | Plantilla sintetizada sin `*` en acciones. | ☐ |
| T-007 | Modelo de dominio `Cotizacion`, `Partida`, `Totales`, `EstadoPartida`. | FR-001-01, 02 | Compila; pruebas de construcción. | ☐ |
| T-008 | `CalculadoraCotizacion`: normalización a mm, área, metros lineales, importes, IVA y total con redondeo. | FR-001-03, 04, 06 | Pruebas unitarias incluyendo CA-001-01 y CA-001-04. | ☐ |
| T-009 | Manejo de materiales sin precio. | FR-001-05 | Prueba de CA-001-03. | ☐ |
| T-010 | `DynamoCatalogoRepository` y `GET /v1/catalogo`. | FR-001-11 | CA-001-08 contra la tabla desplegada. | ☐ |
| T-011 | Semilla del catálogo de ejemplo. | FR-001-11 | Ítems visibles en la tabla tras ejecutar la semilla. | ☐ |
| T-012 | `BedrockCopiloto`: Converse API con herramienta `registrar_partidas`, validación de esquema, un reintento, timeout de 12 s. | FR-001-01, 02, NFR-001-05 | Pruebas con respuesta simulada válida e inválida. | ☐ |
| T-013 | Validación de descripción (vacía o mayor a 2000). | NFR-001-06 | Prueba de CA-001-11. | ☐ |
| T-014 | `DynamoCotizacionRepository` (guardar y obtener). | FR-001-07, 08 | Prueba de integración contra la tabla. | ☐ |
| T-015 | `POST /v1/cotizaciones/borradores` de punta a punta. | FR-001-01, 07 | CA-001-01, CA-001-02 en el entorno desplegado. | ☐ |
| T-016 | `GET /v1/cotizaciones/{id}` con 404. | FR-001-08, 09 | CA-001-05, CA-001-06. | ☐ |
| T-017 | `PUT /v1/cotizaciones/{id}/partidas` con recálculo. | FR-001-10 | CA-001-07. | ☐ |
| T-018 | Logs estructurados con latencia de Bedrock. | NFR-001-09 | Revisión en CloudWatch. | ☐ |
| T-019 | `cdk deploy` a `us-east-2` y publicar la URL del API en `memory.md` de ambos repos. | NFR-001-01 | URL responde `/v1/salud`. | ☐ |
| T-020 | Medir latencia p95 con 20 solicitudes de hasta 5 partidas. | NFR-001-04 | Resultado anotado en `checklist.md`. | ☐ |
| T-021 | Escaneo de secretos del repositorio. | NFR-001-03 | CA-001-13. | ☐ |
