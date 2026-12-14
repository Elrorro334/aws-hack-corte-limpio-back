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
| 001 | [Copiloto de cotización](001-cotizacion-copiloto/spec.md) | Desplegada; faltan verificaciones autenticadas | back, front | Incluida en 0.8.0 |
| 002 | [Base de conocimiento de manuales técnicos (RAG)](002-rag-manuales-tecnicos/spec.md) | Borrador | back, front | Versión por asignar al aprobar |
| 003 | [Diseño del inicio de sesión de Cognito](003-diseno-login-cognito/spec.md) | Desplegada; T-013 manual pendiente | back, front | Sin cambios |
| 004 | [Mis cotizaciones (gestor e historial por usuario)](004-mis-cotizaciones/spec.md) | Validación manual acotada (2026-12-14); E2E completo y p95 pendientes | back, front | Incluida en 0.8.0 |
| 005 | [Búsqueda, filtros y resumen de cotizaciones](005-busqueda-filtros-resumen/spec.md) | Búsqueda y resumen validados manualmente (2026-12-14); E2E y p95 pendientes | back, front | Incluida en 0.8.0 |
| 006 | [Catálogo personal de precios, materiales y líneas](006-catalogo-personal/spec.md) | Separación por cuenta validada manualmente (2026-12-14); E2E completo y p95 pendientes | back, front | Incluida en 0.8.0 |
| 007 | [Compartir por WhatsApp, vista pública y PDF membretado](007-compartir-cotizacion/spec.md) | WhatsApp y vista pública validados manualmente (2026-12-14); E2E móvil, descarga real del PDF y p95 pendientes | back, front | Incluida en 0.8.0 |
| 008 | [Cotización conversacional con imágenes y dictado por voz](008-conversacion-imagenes-voz/spec.md) | Imágenes en conversación validadas manualmente (2026-12-14); smoke autenticado, guardrail con imágenes, E2E y p95 pendientes | back, front | Incluida en 0.8.0 |

## Versiones del contrato

El [contrato único](001-cotizacion-copiloto/contracts/openapi.yaml) está en **0.8.0**. Las specs 006, 007 y 008 se incorporaron en 0.6.0, 0.7.0 y 0.8.0 respectivamente. RAG no forma parte del contrato publicado; su versión se asignará cuando se apruebe.

## Candidatas futuras (sin spec todavía)

Se crean solo cuando se decida trabajar en ellas.

- Multi-taller con roles (la autenticación base ya está en la spec 001).
- Optimización de cortes de perfiles y hojas de vidrio.
- Tipos de pieza y fórmulas de cálculo personalizadas por taller.
- Aceptación de la cotización por el cliente desde la vista pública.
- Transcripción de voz en el back para navegadores sin Web Speech API.
