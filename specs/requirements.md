# Registro consolidado de requisitos (backend)

Fuente única de IDs de requisitos. El texto normativo está en cada `spec.md`; aquí se registra el resumen, el estado y la trazabilidad.

Estados: Propuesto · Aprobado · Implementado · Verificado · Retirado.

## Funcionales

| ID | Resumen | Spec | Estado | Tareas |
|----|---------|------|--------|--------|
| FR-001-01 | Interpretar descripción en partidas estructuradas con Bedrock | 001 | Propuesto | T-004, T-008, T-015, T-019 |
| FR-001-02 | Marcar partidas incompletas con preguntas, sin inventar datos | 001 | Propuesto | T-004, T-008, T-015 |
| FR-001-03 | Normalizar medidas a milímetros | 001 | Propuesto | T-002 |
| FR-001-04 | Calcular área, metros lineales e importe con el catálogo | 001 | Propuesto | T-005 |
| FR-001-05 | Marcar partidas `sin_precio` cuando falta el material | 001 | Propuesto | T-005 |
| FR-001-06 | Subtotal, IVA configurable y total en MXN | 001 | Propuesto | T-002, T-005 |
| FR-001-07 | Guardar borrador en DynamoDB | 001 | Propuesto | T-008, T-014 |
| FR-001-08 | Obtener cotización por ID | 001 | Propuesto | T-009, T-014 |
| FR-001-09 | 404 `COTIZACION_NO_ENCONTRADA` | 001 | Propuesto | T-009 |
| FR-001-10 | Editar partidas de un borrador y recalcular | 001 | Propuesto | T-004, T-010 |
| FR-001-11 | Consultar catálogo de precios | 001 | Propuesto | T-003, T-007, T-013, T-024 |
| FR-001-12 | Endpoint de salud sin dependencias | 001 | Propuesto | T-017 |

## No funcionales

| ID | Resumen | Spec | Estado | Tareas |
|----|---------|------|--------|--------|
| NFR-001-01 | Despliegue en `us-east-2` con CDK C# | 001 | Propuesto | T-021, T-025 |
| NFR-001-02 | Solo recursos de pago por uso | 001 | Propuesto | T-020, T-022 |
| NFR-001-03 | Configuración por variables de entorno, sin secretos | 001 | Propuesto | T-011, T-028 |
| NFR-001-04 | p95 menor a 15 s para hasta 5 partidas | 001 | Propuesto | T-027 |
| NFR-001-05 | 503 `COPILOTO_NO_DISPONIBLE` ante fallas de Bedrock | 001 | Propuesto | T-015, T-018 |
| NFR-001-06 | 400 `DESCRIPCION_INVALIDA` sin invocar Bedrock | 001 | Propuesto | T-008 |
| NFR-001-07 | Throttling y CORS restringido | 001 | Propuesto | T-020, T-022 |
| NFR-001-08 | Rol de Lambda de mínimo privilegio | 001 | Propuesto | T-023 |
| NFR-001-09 | Logs estructurados, retención 7 días | 001 | Propuesto | T-016, T-022 |
| NFR-001-10 | Errores con esquema `Error` en español | 001 | Propuesto | T-001, T-018 |
