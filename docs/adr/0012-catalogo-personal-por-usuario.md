# ADR-0012: Catálogo personal como capa sobre el catálogo base

- **Estado:** Propuesto
- **Fecha:** 2026-12-13
- **Spec:** [006](../../specs/006-catalogo-personal/spec.md)

## Contexto

Cada taller compra a proveedores distintos, maneja sus propias líneas y cobra su propia mano de obra. El catálogo global de la spec 001 no sirve como precio final para todos. Hay que permitir que cada usuario personalice precios, active o desactive materiales y cree vidrios y líneas propias, sin romper a quien no configure nada.

## Decisión

- El catálogo base (`PK=CATALOGO`) no cambia y sigue cacheado (`catalogo:v1`).
- La personalización vive en la partición del usuario como **capa**: ítems `MAT#<categoria>#<clave>` con origen `ajuste` (precio y/o `activo` de un material base) o `propio` (vidrio o perfil nuevo).
- `CombinadorCatalogo` (dominio) produce el catálogo efectivo: base + ajustes + propios − inactivos. Si un propio choca con una clave base, gana el base.
- La capa personal se lee con un `Query` por cotización y **no se cachea**, para que un cambio de precio aplique de inmediato (la L1 no se invalida entre instancias, ADR-0005).
- `GET /v1/catalogo` conserva su esquema y devuelve el efectivo; la vista de administración es `GET /v1/catalogo/personal`.
- Las cotizaciones guardadas no se recalculan solas; los precios nuevos aplican al crear un borrador o al reenviar las partidas.
- La mano de obra solo se ajusta (no se crea): está ligada a los tipos de pieza fijos de la calculadora.

## Consecuencias

- Un usuario nuevo funciona igual que hoy, sin datos extra.
- Actualizar el catálogo base beneficia a todos los que no ajustaron ese material.
- Se suma un `Query` pequeño por cotización (pago por uso, sin costo fijo).
- La Lambda obtiene `DeleteItem` y `BatchWriteItem`, acotados con `dynamodb:LeadingKeys` a `USR#*`.

## Alternativas consideradas

- **Copiar el catálogo completo a cada usuario al registrarse.** Se descartó: duplica datos, pierde las mejoras del base y obliga a migrar a los usuarios existentes.
- **Tabla nueva por catálogos personales.** Se descartó: no aporta aislamiento adicional al diseño de una sola tabla y suma IaC y permisos.
- **Cachear la capa personal con invalidación.** Se descartó por la limitación de L1 entre instancias. Se reevalúa si la medición de NFR-006-13 no cumple.
