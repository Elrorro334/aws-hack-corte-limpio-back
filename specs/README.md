# Índice maestro de especificaciones (backend)

Desarrollo guiado por especificaciones (SDD). Cada funcionalidad vive en `specs/NNN-slug/` con `spec.md`, `plan.md`, `tasks.md`, `checklist.md` y, si expone HTTP, `contracts/openapi.yaml`.

## Cómo crear una spec nueva

1. Copia las cuatro plantillas de `_templates/` a `specs/NNN-slug/` con el siguiente número libre.
2. Redacta los requisitos con sintaxis EARS usando "DEBERÁ" e IDs `FR-NNN-nn` y `NFR-NNN-nn`.
3. Registra los requisitos en [requirements.md](requirements.md) y la spec en la tabla de abajo.
4. Completa el Constitution Check del plan antes de crear tareas.

## Especificaciones

| ID | Spec | Estado | Repos | Contrato |
|----|------|--------|-------|----------|
| 001 | [Copiloto de cotización](001-cotizacion-copiloto/spec.md) | Borrador | back, front | [openapi.yaml](001-cotizacion-copiloto/contracts/openapi.yaml) |
| 002 | [Base de conocimiento de manuales técnicos (RAG)](002-rag-manuales-tecnicos/spec.md) | Borrador, después de la 001 | back, front | Se agrega al aprobar (0.5.0) |
| 003 | [Diseño del inicio de sesión de Cognito](003-diseno-login-cognito/spec.md) | Borrador | back, front | Sin cambios |
| 004 | [Mis cotizaciones (gestor e historial por usuario)](004-mis-cotizaciones/spec.md) | Borrador | back, front | [openapi.yaml](001-cotizacion-copiloto/contracts/openapi.yaml) (v0.3.0) |
| 005 | [Búsqueda, filtros y resumen de cotizaciones](005-busqueda-filtros-resumen/spec.md) | Borrador, después de la 004 | back, front | Contrato único 0.4.0 (plan 005, sección 4) |

## Candidatas futuras (sin spec todavía)

Se crean solo cuando se decida trabajar en ellas.

- Multi-taller con roles (la autenticación base ya está en la spec 001).
- Optimización de cortes de perfiles y hojas de vidrio.
- Exportación de cotización a PDF y envío al cliente.
- Administración del catálogo de precios desde la interfaz.
