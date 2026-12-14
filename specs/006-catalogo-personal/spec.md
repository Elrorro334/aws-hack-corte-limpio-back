# Spec 006: Catálogo personal de precios, materiales y líneas

- **ID:** 006-catalogo-personal
- **Estado:** Separación del catálogo por cuenta validada manualmente en producción el 2026-12-14; p95 (T-012) y E2E completo (T-013) pendientes. El PR #37 añadió edición de líneas y acabados propios y retiró la línea base 1¾ de la semilla.
- **Fecha:** 2026-12-13
- **Depende de:** spec 001 (catálogo base, calculadora, copiloto) y spec 005 desplegadas.
- **Repos afectados:** back (dueño del contrato y de estos requisitos) · front (spec 006 de interfaz)
- **Contrato:** cambios aditivos; toma la siguiente versión menor libre al integrarse (prevista **0.6.0**).

## 1. Contexto

Hoy todos los usuarios cotizan con un único catálogo global (`PK=CATALOGO`). Cada taller compra a proveedores distintos, maneja sus propias líneas de aluminio y cobra su propia mano de obra. Si el precio no es el del taller, la cotización no le sirve. Esta spec deja que **cada usuario personalice su catálogo**:

1. **Ajustar** el precio de cualquier material del catálogo base (vidrio, perfil o mano de obra).
2. **Desactivar** materiales base que no maneja (por ejemplo, una línea que no vende).
3. **Crear** materiales propios: vidrios nuevos y **líneas de aluminio** nuevas con sus acabados (cada combinación línea + acabado es un perfil con precio por metro lineal).
4. **Ajuste masivo** por porcentaje (por ejemplo, +8 % a todos los perfiles por aumento del proveedor).

El catálogo base sigue siendo el punto de partida: un usuario nuevo cotiza con él sin configurar nada.

## 2. Alcance

### Dentro

- Catálogo efectivo por usuario = catálogo base + ajustes del usuario + materiales propios − materiales desactivados.
- `GET /v1/catalogo` devuelve el **catálogo efectivo** del usuario, con la **misma forma** que hoy (sin campos nuevos).
- `GET /v1/catalogo/personal`: vista de administración con origen, estado, precio base y límites.
- `POST /v1/catalogo/materiales`: crear material propio (vidrio o perfil).
- `PUT /v1/catalogo/materiales/{categoria}/{clave}`: cambiar precio, activar/desactivar o renombrar (solo propios).
- `DELETE /v1/catalogo/materiales/{categoria}/{clave}`: borrar un propio o quitar el ajuste de uno base.
- `POST /v1/catalogo/ajustes-masivos`: subir o bajar por porcentaje los precios de una categoría.
- El copiloto y la calculadora usan el catálogo efectivo del usuario.
- Contrato, IaC, pruebas, smoke y documentación.

### Fuera

- Tipos de pieza nuevos (ventana corrediza, fija, puerta abatible, cancel de baño y vitrina siguen fijos): cambian la calculadora y el prompt; queda como spec futura.
- Fórmulas de cálculo personalizadas (factor de perfil, desperdicio, herrajes, accesorios). Spec futura.
- Importar catálogos desde Excel o CSV.
- Historial de precios y catálogos compartidos entre usuarios o por taller.
- Recalcular automáticamente cotizaciones existentes al cambiar un precio (ver FR-006-13).
- Edición del catálogo base desde la interfaz (sigue siendo de administración).

## 3. Actores y glosario

| Término | Significado |
|---------|-------------|
| Usuario | Persona autenticada; su identidad es el `sub` del access token. |
| Catálogo base | Materiales en `PK=CATALOGO`, iguales para todos. Solo lectura para el usuario. |
| Ajuste | Registro del usuario que cambia el precio y/o el estado `activo` de un material base. No cambia su clave, nombre, categoría ni unidad. |
| Material propio | Material creado por el usuario. Categorías permitidas: `vidrio` y `perfil`. |
| Línea | Línea de aluminio (`linea_2`, `eurovent_35`…). Una línea con N acabados son N perfiles, uno por combinación, con clave `CatalogoPrecios.ClavePerfil(linea, acabado)`. |
| Catálogo efectivo | Resultado de combinar base, ajustes y propios, excluyendo los inactivos. Es el que usan copiloto y calculadora. |
| Origen | `base` (sin ajuste), `ajustado` (base con ajuste) o `propio`. |
| Clave | Identificador normalizado con `Material.ClaveNormalizada` (minúsculas, sin acentos, `_`). |

## 4. Requisitos funcionales (EARS)

| ID | Requisito |
|----|-----------|
| FR-006-01 | Cuando un usuario solicite `GET /v1/catalogo`, el sistema DEBERÁ devolver su catálogo efectivo (solo activos) con exactamente el esquema `Catalogo` vigente, ordenado por categoría y nombre. |
| FR-006-02 | Mientras un usuario no tenga ajustes ni propios, el sistema DEBERÁ devolver como catálogo efectivo el catálogo base completo. |
| FR-006-03 | Cuando un usuario solicite `GET /v1/catalogo/personal`, el sistema DEBERÁ devolver todos los materiales base (activos e inactivos) y propios con `origen`, `activo`, `precioUnitario` vigente, `precioBase` (solo si `origen=ajustado`), `linea` y `acabado` (solo perfiles) y `actualizadoEn` (solo ajustados y propios), más `limites.propios` y `limites.maximoPropios`. |
| FR-006-04 | Cuando un usuario envíe `POST /v1/catalogo/materiales` con `categoria=vidrio`, `nombre` y `precioUnitario`, el sistema DEBERÁ crear un material propio con clave `ClaveNormalizada(nombre)` y unidad `m2`, y DEBERÁ responder 201 con el material. |
| FR-006-05 | Cuando un usuario envíe `POST /v1/catalogo/materiales` con `categoria=perfil`, `linea`, `acabado` y `precioUnitario` (y `nombre` opcional), el sistema DEBERÁ crear un perfil propio con clave `ClavePerfil(linea, acabado)`, unidad `ml` y, si falta `nombre`, el nombre "Línea {linea} {acabado}" con la línea y el acabado tal como los escribió el usuario. |
| FR-006-06 | Si la clave del material nuevo ya existe en el catálogo base o entre los propios del usuario, entonces el sistema DEBERÁ responder 409 `MATERIAL_DUPLICADO` sin modificar nada. |
| FR-006-07 | Si `categoria` es `mano_obra` en `POST /v1/catalogo/materiales`, entonces el sistema DEBERÁ responder 400 `CATEGORIA_NO_PERMITIDA` (la mano de obra está ligada a los tipos de pieza fijos y solo se ajusta). |
| FR-006-08 | Cuando un usuario envíe `PUT /v1/catalogo/materiales/{categoria}/{clave}` sobre un material base, el sistema DEBERÁ crear o actualizar su ajuste con `precioUnitario` y/o `activo`; si viene `nombre`, DEBERÁ responder 400 `PARAMETROS_INVALIDOS`. |
| FR-006-09 | Cuando un usuario envíe `PUT /v1/catalogo/materiales/{categoria}/{clave}` sobre un material propio, el sistema DEBERÁ actualizar `precioUnitario`, `activo` y/o `nombre` sin cambiar su clave. |
| FR-006-10 | Cuando un usuario envíe `DELETE /v1/catalogo/materiales/{categoria}/{clave}`, el sistema DEBERÁ borrar el material si es propio o borrar el ajuste si es base ajustado (vuelve al precio base y activo), y DEBERÁ responder 204. Si es base sin ajuste o no existe, DEBERÁ responder 404 `MATERIAL_NO_ENCONTRADO`. |
| FR-006-11 | Cuando un usuario envíe `POST /v1/catalogo/ajustes-masivos` con `categoria` y `porcentaje` (−50 a +100, hasta 2 decimales, distinto de 0), el sistema DEBERÁ multiplicar el precio vigente de cada material **activo** de esa categoría por `1 + porcentaje/100`, redondear a 2 decimales con `MidpointRounding.AwayFromZero`, guardar el resultado como ajuste (base) o precio (propio) y responder con el número de materiales actualizados. |
| FR-006-12 | Cuando el usuario genere un borrador o edite partidas, el sistema DEBERÁ interpretar con las claves del catálogo efectivo del usuario y DEBERÁ calcular importes solo con los precios del catálogo efectivo del usuario. |
| FR-006-13 | El sistema no DEBERÁ modificar importes de cotizaciones ya guardadas cuando cambie el catálogo; los nuevos precios aplican cuando se cree un borrador o se envíen sus partidas con `PUT /v1/cotizaciones/{id}/partidas` (que ya recalcula). |
| FR-006-14 | Si un material referido por una partida está inactivo o no existe en el catálogo efectivo, entonces el sistema DEBERÁ marcar la partida `sin_precio` con el material en `materialesFaltantes`, igual que en la spec 001. |
| FR-006-15 | Si un usuario intenta crear un material propio teniendo ya 200, entonces el sistema DEBERÁ responder 409 `LIMITE_MATERIALES`. |

## 5. Requisitos no funcionales (EARS)

| ID | Requisito |
|----|-----------|
| NFR-006-01 | El sistema DEBERÁ guardar ajustes y propios en la partición del usuario (`PK=USR#<sha256(sub)>`, `SK=MAT#<categoria>#<clave>`), derivada solo del `sub` del token; ningún campo del cuerpo ni de la ruta DEBERÁ seleccionar el usuario. |
| NFR-006-02 | El sistema no DEBERÁ permitir que un usuario escriba en `PK=CATALOGO` ni lea ajustes o propios de otro usuario; la prueba de integración con dos usuarios DEBERÁ demostrarlo. |
| NFR-006-03 | Si el cuerpo trae campos desconocidos, tipos inválidos, `nombre` fuera de 2 a 60 caracteres o con caracteres fuera de `^[\p{L}\p{N} .,/()"+×x-]+$`, `linea` o `acabado` fuera de 1 a 40 caracteres con ese mismo conjunto, `precioUnitario` fuera de 0.01 a 999999.99 o con más de 2 decimales, `porcentaje` fuera de rango, `categoria` fuera del enumerado, o un cuerpo mayor a 2 KB, entonces el sistema DEBERÁ responder 400 `PARAMETROS_INVALIDOS` sin escribir en DynamoDB. |
| NFR-006-04 | El sistema DEBERÁ validar `{categoria}` contra el enumerado y `{clave}` contra `^[a-z0-9_]{1,80}$` antes de cualquier lectura. |
| NFR-006-05 | El sistema DEBERÁ leer los ajustes y propios del usuario con un solo `Query` (`begins_with(SK, "MAT#")`, máximo 2 páginas) y DEBERÁ seguir cacheando solo el catálogo base (`catalogo:v1`, sin cambios); el catálogo personal no se cachea para que un cambio de precio aplique en la siguiente cotización (justificación de la excepción a NFR-T-17 en el plan, sección 6). |
| NFR-006-06 | El sistema DEBERÁ hacer todo cálculo de precios (incluido el ajuste masivo) en el back con `decimal`; la IA no DEBERÁ recibir precios en el prompt. |
| NFR-006-07 | El sistema DEBERÁ enviar al copiloto, como máximo, 300 claves en total del catálogo efectivo; los nombres de materiales propios DEBERÁN pasar la validación de NFR-006-03 y el prompt DEBERÁ seguir tratándolos solo como datos. |
| NFR-006-08 | El sistema DEBERÁ registrar auditoría por cada escritura con hash del usuario, acción (`crear`, `ajustar`, `desactivar`, `activar`, `borrar`, `ajuste_masivo`), categoría, clave, número de materiales afectados y `solicitudId`; no DEBERÁ registrar nombres de materiales propios ni precios. |
| NFR-006-09 | El sistema DEBERÁ exigir `Idempotency-Key` en `POST /v1/catalogo/ajustes-masivos` y, ante una clave repetida, DEBERÁ devolver el resultado original sin volver a aplicar el porcentaje (NFR-T-18). DEBERÁ escribir con `BatchWriteItem` en lotes de 25 con reintento de `UnprocessedItems` (máximo 3, espera exponencial); si al final quedan elementos sin escribir, DEBERÁ revertir los ya escritos a su precio anterior y responder 503 `CATALOGO_NO_DISPONIBLE`. |
| NFR-006-10 | El sistema DEBERÁ exponer las rutas nuevas con el autorizador de Cognito, el WAF existente y validador de cuerpo con modelo en `POST` y `PUT`; `GET /v1/catalogo/personal` y `POST /v1/catalogo/ajustes-masivos` DEBERÁN ser recursos literales que no choquen con `/v1/catalogo/materiales/{categoria}/{clave}`. |
| NFR-006-11 | El sistema DEBERÁ responder todas las rutas de catálogo con `Cache-Control: private, no-store`, porque ahora dependen del usuario. |
| NFR-006-12 | El contrato DEBERÁ cambiar solo de forma aditiva: `GET /v1/catalogo` conserva su esquema y el front de la spec 005 DEBERÁ seguir funcionando sin cambios. |
| NFR-006-13 | El sistema DEBERÁ responder `GET /v1/catalogo` con p95 menor a 400 ms en caliente para un usuario con 200 propios y 30 ajustes, medido con 20 solicitudes contra el entorno desplegado. |
| NFR-006-14 | El rol de la Lambda DEBERÁ obtener `dynamodb:DeleteItem` y `dynamodb:BatchWriteItem` sobre la tabla principal con condición `dynamodb:LeadingKeys` `StringLike` `USR#*`, sin comodines de acción y sin acceso de escritura a `CATALOGO`. |

## 5.1 Requisitos heredados

Se heredan todos los NFR transversales de `specs/requirements.md`. Esta spec especializa NFR-T-06 (propiedad), NFR-T-10 (validación), NFR-T-11 (`no-store`), NFR-T-13 (auditoría), NFR-T-17 (caché, con excepción justificada) y NFR-T-22 (IAM mínimo).

## 5.2 Lecciones aplicadas de fallas anteriores

| Falla anterior | Control obligatorio en esta spec |
|----------------|----------------------------------|
| Catálogo vacío en producción por datos cargados a mano. | El catálogo base no cambia y el efectivo cae al base si no hay nada personal (FR-006-02); el smoke verifica que `GET /v1/catalogo` sin token da 401 y la prueba de integración que un usuario nuevo recibe el base completo. |
| Rutas nuevas tapadas por parámetros (`/resumen` contra `{id}`). | Pruebas de plantilla e integración de que `/personal` y `/ajustes-masivos` no caen en `{categoria}/{clave}` (NFR-006-10). |
| Caché L1 imposible de invalidar entre instancias (ADR-0005). | El catálogo personal no se cachea (NFR-006-05). |
| Fallas de CI por causas externas. | Se relanza el job; no se tocan scripts, workflows ni umbrales. |
| Respuestas estrictas en el front que rompen con campos nuevos. | `GET /v1/catalogo` conserva el esquema (NFR-006-12); la vista con campos nuevos es una ruta aparte. |

## 6. Criterios de aceptación

| ID | Requisitos | Dado / Cuando / Entonces |
|----|------------|--------------------------|
| CA-006-01 | FR-006-01, 02 | Dado un usuario nuevo, cuando pide `GET /v1/catalogo`, entonces recibe exactamente el catálogo base. |
| CA-006-02 | FR-006-08, 01 | Cuando A ajusta `vidrio/claro_6mm` a 520.50, entonces su `GET /v1/catalogo` muestra 520.50 y el de B sigue con el precio base. |
| CA-006-03 | FR-006-08, 14 | Cuando A desactiva `perfil/linea_2_natural` y genera un borrador con "ventana línea 2 natural", entonces la partida queda `sin_precio` con `perfil:linea_2_natural` en faltantes. |
| CA-006-04 | FR-006-05, 12 | Cuando A crea la línea `Eurovent 35` con acabados `natural` (310.00) y `negro` (365.00) y genera un borrador "ventana corrediza 1.20 x 1.00 eurovent 35 negro vidrio claro 6mm", entonces la partida queda completa con el perfil `eurovent_35_negro` a 365.00. |
| CA-006-05 | FR-006-06 | Cuando A crea un vidrio llamado "Claro 6mm" (clave base existente), entonces recibe 409 `MATERIAL_DUPLICADO`. |
| CA-006-06 | FR-006-07 | Cuando A intenta crear mano de obra, entonces recibe 400 `CATEGORIA_NO_PERMITIDA`. |
| CA-006-07 | FR-006-10 | Cuando A borra el ajuste de `vidrio/claro_6mm`, entonces vuelve al precio base; cuando borra un propio, desaparece de ambos catálogos; cuando borra un base sin ajuste, recibe 404. |
| CA-006-08 | FR-006-11 | Dados perfiles activos a 300.00, 333.33 y uno inactivo a 100.00, cuando A aplica +8 % a `perfil`, entonces quedan 324.00 y 360.00, el inactivo sigue en 100.00 y la respuesta dice `actualizados: 2`. |
| CA-006-09 | FR-006-13 | Dada una cotización guardada con importe 1000.00, cuando A sube el vidrio 10 %, entonces la cotización sigue en 1000.00 hasta que A reenvía sus partidas con `PUT`. |
| CA-006-10 | NFR-006-02 | A no puede ver ni modificar los ajustes de B (pruebas con dos usuarios: B nunca aparece en respuestas de A). |
| CA-006-11 | NFR-006-03, 04 | Cuando A envía precio 0, 1000000, 10.001, nombre de 1 o 61 caracteres, `<script>`, campo desconocido, categoría `x` o clave `ABC`, entonces recibe 400 sin escrituras. |
| CA-006-12 | FR-006-15 | Con 200 propios, el 201º responde 409 `LIMITE_MATERIALES`. |
| CA-006-13 | NFR-006-10, 11 | Sin token, todas las rutas responden 401 con `User-Agent`; con token, `/personal` no se interpreta como `{categoria}`; todas responden `private, no-store`. |
| CA-006-14 | NFR-006-12 | El front 005 desplegado sigue mostrando el catálogo y cotizando con el back nuevo. |
| CA-006-15 | NFR-006-13 | p95 de `GET /v1/catalogo` < 400 ms con 200 propios y 30 ajustes. |
| CA-006-16 | NFR-006-08 | Ningún log contiene nombres de materiales propios ni precios (captura del logger en integración). |

## 7. Preguntas abiertas

- ¿El taller necesita precios distintos por cliente (mayoreo y menudeo)? Queda fuera; se resolvería con listas de precios.
- ¿Tipos de pieza propios (por ejemplo, "domo" o "barandal")? Spec futura que toca calculadora y prompt.
