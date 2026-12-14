# Spec 005: Búsqueda, filtros y resumen de cotizaciones

- **ID:** 005-busqueda-filtros-resumen
- **Estado:** Búsqueda y resumen validados manualmente en producción el 2026-12-14; medición p95 (T-013) y E2E completo (T-014) pendientes.
- **Fecha:** 2026-12-13
- **Depende de:** spec 004 (listado por usuario, archivado y contrato 0.3.0) implementada y desplegada.
- **Repos afectados:** back (dueño del contrato y de estos requisitos) · front (spec 005 de interfaz)

## 1. Contexto

Con la spec 004 el usuario ve su historial, pero en una lista larga no encuentra rápido "la cotización de la señora Martínez" ni sabe de un vistazo cuánto lleva cotizado. Esta spec agrega lo que convierte el historial en un gestor:

- Búsqueda por cliente o texto.
- Filtros por fecha y por estado.
- Un resumen arriba: "12 activas · 3 por completar · $45,000 cotizado este mes".

Todo se resuelve dentro de la partición del usuario, sin servicios de búsqueda con costo por hora, sin índices nuevos y sin migrar datos.

## 2. Alcance

### Dentro

- `POST /v1/cotizaciones/busquedas`: búsqueda y filtros combinables (texto, estado, rango de fechas, activas o archivadas) con paginación por cursor. Es un `POST` para que el texto buscado, que puede traer nombres de clientes, no viaje en URLs ni quede en registros de acceso.
- `GET /v1/cotizaciones/resumen`: contadores de activas, archivadas y por completar, y el total cotizado y el número de cotizaciones del mes en curso.
- Normalización de texto (minúsculas, sin acentos, espacios colapsados) en el back.
- Contrato 0.4.0 (aditivo), IaC, pruebas, smoke y documentación.

### Fuera

- Servicios de búsqueda dedicados (OpenSearch, Kendra): tienen costo mínimo por hora (P3).
- Búsqueda difusa, sinónimos o por similitud semántica.
- Métricas históricas (meses anteriores, gráficas, conversión) y exportaciones.
- Ordenamientos distintos al cronológico descendente.
- Contadores precalculados en la tabla. Se calculan al leer, con tope; se documenta como evolución si una partición crece.
- Cambios al copiloto de Bedrock, al prompt o al catálogo.

## 3. Actores y glosario

| Término | Significado |
|---------|-------------|
| Usuario | Persona autenticada; su identidad es el `sub` del access token. |
| Texto buscado (`q`) | De 2 a 80 caracteres. Se compara normalizado contra `cliente` y `descripcion`. |
| Normalizar | Minúsculas con `ToLowerInvariant`, descomposición Unicode FormD sin marcas diacríticas (`NonSpacingMark`), recomposición FormC y espacios colapsados. "Martínez" y "martinez" coinciden. |
| Estado de la cotización | `completa` si todas sus partidas están completas; `por_completar` si tiene al menos una partida `incompleta` o `sin_precio`. |
| Mes en curso | Mes calendario actual en la zona `America/Mexico_City`, según `IReloj`. |
| Cotizado del mes | Suma de `totales.total` (calculado y guardado por el back) de las cotizaciones activas creadas en el mes en curso. |
| Lectura | Una llamada `Query` a DynamoDB (máximo 1 MB por página). |

## 4. Requisitos funcionales (EARS)

| ID | Requisito |
|----|-----------|
| FR-005-01 | Cuando un usuario envíe `POST /v1/cotizaciones/busquedas`, el sistema DEBERÁ devolver solo cotizaciones del usuario que cumplan **todos** los filtros enviados, en orden cronológico descendente, con el mismo `ResumenCotizacion` de la spec 004. |
| FR-005-02 | Donde venga `q`, el sistema DEBERÁ incluir solo cotizaciones cuyo `cliente` o `descripcion` normalizados contengan `q` normalizado. |
| FR-005-03 | Donde venga `estado` (`todas`, `completas` o `por_completar`), el sistema DEBERÁ filtrar por el estado de la cotización; por defecto `todas`. |
| FR-005-04 | Donde vengan `desde` o `hasta` (fechas `YYYY-MM-DD`), el sistema DEBERÁ incluir solo cotizaciones creadas en ese rango, inclusivo, interpretado en `America/Mexico_City`. |
| FR-005-05 | El sistema DEBERÁ aplicar `archivadas` (por defecto `false`) igual que en la spec 004. |
| FR-005-06 | El sistema DEBERÁ paginar con `limite` (1 a 50, 20 por defecto) y `cursor`, y DEBERÁ devolver `siguienteCursor` solo cuando queden cotizaciones por revisar. |
| FR-005-07 | Si se alcanza el tope de lecturas antes de llenar la página y aún quedan cotizaciones por revisar, entonces el sistema DEBERÁ devolver las encontradas, `siguienteCursor` y `revisionCompleta: false`, para que el cliente ofrezca "Seguir buscando". |
| FR-005-08 | Cuando un usuario solicite `GET /v1/cotizaciones/resumen`, el sistema DEBERÁ devolver `activas`, `archivadas`, `porCompletar` (activas con al menos una partida pendiente), `mes.periodo` (`YYYY-MM`), `mes.cotizaciones`, `mes.totalCotizado`, `mes.moneda` y `completo`. |
| FR-005-09 | El sistema DEBERÁ calcular `mes.totalCotizado` sumando en `decimal` los `totales.total` guardados por el back, sin recalcular partidas, y DEBERÁ redondearlo a 2 decimales con `MidpointRounding.AwayFromZero`. |
| FR-005-10 | Si el resumen supera el tope de lecturas, entonces el sistema DEBERÁ devolver los valores contados hasta ese punto con `completo: false`. |
| FR-005-11 | Si el usuario no tiene cotizaciones, entonces el sistema DEBERÁ responder el resumen en ceros con `completo: true` y la búsqueda con lista vacía. |

## 5. Requisitos no funcionales (EARS)

| ID | Requisito |
|----|-----------|
| NFR-005-01 | El sistema DEBERÁ derivar la partición solo del `sub` del token validado; ningún campo del cuerpo, cursor ni encabezado DEBERÁ seleccionar el usuario. |
| NFR-005-02 | Si el cuerpo de la búsqueda trae campos desconocidos, tipos inválidos, `q` fuera de 2 a 80 caracteres o con caracteres de control, fechas inválidas, `desde` posterior a `hasta`, un rango mayor a 366 días, `hasta` posterior a hoy, `estado` fuera del enumerado o un cuerpo mayor a 2 KB, entonces el sistema DEBERÁ responder 400 `PARAMETROS_INVALIDOS` sin consultar DynamoDB. |
| NFR-005-03 | El sistema DEBERÁ ligar el cursor a los filtros: el cursor DEBERÁ incluir una huella SHA-256 (16 caracteres hex) de los filtros normalizados, y si la huella no coincide con los filtros de la solicitud, el sistema DEBERÁ responder 400 `PARAMETROS_INVALIDOS`. |
| NFR-005-04 | El sistema DEBERÁ traducir `desde`/`hasta` a límites de ULID y DEBERÁ consultar con `KeyConditionExpression` `PK = :pk AND SK BETWEEN :min AND :max`; sin fechas, DEBERÁ usar `begins_with(SK, "COT#")`. Nunca DEBERÁ usar `Scan`. |
| NFR-005-05 | El sistema DEBERÁ aplicar `q` y `estado` en la Lambda, después del `Query`, con la misma normalización probada en dominio; no DEBERÁ armar expresiones de DynamoDB con texto del usuario. |
| NFR-005-06 | El sistema DEBERÁ limitar cada búsqueda a 10 lecturas y cada resumen a 10 lecturas. |
| NFR-005-07 | El sistema DEBERÁ funcionar sin atributos nuevos, sin migración de datos, sin índices secundarios y sin cambios de tabla ni de IAM (la Lambda ya tiene `dynamodb:Query` sobre la tabla). |
| NFR-005-08 | El sistema DEBERÁ responder búsqueda y resumen con `Cache-Control: private, no-store`, y no DEBERÁ guardarlos en caché compartida (consistente con NFR-004-09). |
| NFR-005-09 | El sistema no DEBERÁ registrar `q`, fechas, clientes, descripciones ni totales en logs. La auditoría de la búsqueda DEBERÁ registrar solo el hash del usuario, qué filtros venían (booleanos), el número de resultados, las lecturas usadas y el `solicitudId`. |
| NFR-005-10 | El sistema DEBERÁ exponer las dos rutas con el autorizador de Cognito, el WAF existente y validador de cuerpo con modelo en el `POST`. `GET /v1/cotizaciones/resumen` DEBERÁ resolverse antes que `GET /v1/cotizaciones/{id}` en API Gateway y en ASP.NET. |
| NFR-005-11 | El sistema DEBERÁ calcular el mes en curso y los límites de fecha con `IReloj` y `TimeZoneInfo` de `America/Mexico_City`, nunca con la hora local del servidor ni `DateTimeOffset.UtcNow` directo. |
| NFR-005-12 | El sistema DEBERÁ responder la búsqueda con p95 menor a 1.2 s y el resumen con p95 menor a 1 s en caliente, para un usuario con 200 cotizaciones, medido con 20 solicitudes contra el entorno desplegado. |
| NFR-005-13 | El contrato DEBERÁ subir a 0.4.0 solo con cambios aditivos; el front de la spec 004 DEBERÁ seguir funcionando sin cambios. |
| NFR-005-14 | El sistema DEBERÁ responder con DTOs `sealed record` del contrato, con todo el I/O asíncrono y el `CancellationToken` propagado hasta DynamoDB. |

## 5.1 Requisitos heredados

Se heredan todos los NFR transversales de `specs/requirements.md` y los de la spec 004. Esta spec especializa NFR-T-06 (propiedad), NFR-T-10 (validación), NFR-T-11 (`no-store`), NFR-T-13 (auditoría sin datos personales) y NFR-T-22 (IAM mínimo).

Sobre NFR-T-17 (caché en dos niveles): esta spec no cachea búsqueda ni resumen. Son datos del usuario que cambian con cada escritura y su lectura está acotada a 10 páginas. Si la medición de T-013 no cumple NFR-005-12, se abre una spec para `HybridCache` con clave por usuario e invalidación al escribir (D14).

## 5.2 Lecciones aplicadas de fallas anteriores

| Falla anterior | Control obligatorio en esta spec |
|----------------|----------------------------------|
| Datos cargados a mano o faltantes en producción (catálogo vacío). | No hay migración ni semilla: el diseño evita atributos nuevos a propósito (NFR-005-07). |
| Smoke bloqueado por el WAF sin `User-Agent`. | El smoke nuevo usa el cliente existente con `User-Agent` y espera 401 sin token. |
| Rutas `/v1/v1` y rutas nuevas tapadas por un parámetro. | Prueba de plantilla y de integración de que `/v1/cotizaciones/resumen` no cae en `{id}` (NFR-005-10). |
| Fallas de CI por causas externas. | Se relanza el job; no se tocan scripts, workflows ni umbrales. |
| Diferencias de zona horaria y de redondeo. | Pruebas con `FakeTimeProvider` en los bordes de mes (23:59 y 00:00 de Ciudad de México) y sumas `decimal` con casos de redondeo. |
| Texto del usuario en logs o URLs. | Búsqueda por `POST` y logs solo con banderas (NFR-005-09). |

## 6. Criterios de aceptación

| ID | Requisitos | Dado / Cuando / Entonces |
|----|------------|--------------------------|
| CA-005-01 | FR-005-01, FR-005-02 | Dadas cotizaciones de "Sra. Martínez", "Juan Pérez" y una con "cancel de baño" en la descripción, cuando A busca `martinez`, `PÉREZ` y `cancel de bano`, entonces cada búsqueda devuelve solo la cotización esperada. |
| CA-005-02 | FR-005-03 | Dadas 2 completas y 3 por completar, cuando A filtra `completas` y luego `por_completar`, entonces recibe 2 y 3. |
| CA-005-03 | FR-005-04, NFR-005-11 | Dada una cotización creada el 30 de noviembre a las 23:59 y otra el 1 de diciembre a las 00:00 (hora de Ciudad de México), cuando A filtra `desde=2026-12-01`, entonces solo aparece la segunda. |
| CA-005-04 | FR-005-01 | Cuando A combina `q`, `estado`, fechas y `archivadas=true`, entonces cada resultado cumple todos los filtros. |
| CA-005-05 | FR-005-06, NFR-005-03 | Cuando A pagina una búsqueda y luego reusa el cursor con otro `q`, entonces la segunda llamada responde 400. |
| CA-005-06 | FR-005-07, NFR-005-06 | Dada una partición que requiere más de 10 lecturas para llenar la página, cuando A busca un texto poco frecuente, entonces recibe lo encontrado, `revisionCompleta: false` y cursor, y siguiendo el cursor termina la revisión. |
| CA-005-07 | NFR-005-01 | Dadas cotizaciones de B que coinciden con `q`, cuando A busca, entonces no aparece ninguna de B. |
| CA-005-08 | NFR-005-02 | Cuando A envía `q` de 1 u 81 caracteres o con `\u0000`, `desde > hasta`, un rango de 400 días, `hasta` en el futuro, `estado: "x"`, un campo desconocido o 2 KB + 1, entonces responde 400 sin llamar a DynamoDB. |
| CA-005-09 | FR-005-08, FR-005-09 | Dadas 12 activas (3 por completar), 2 archivadas y 4 activas de este mes con totales 10000.10, 15000.20, 9999.70 y 10000.00, cuando A pide el resumen, entonces recibe `activas=12`, `archivadas=2`, `porCompletar=3`, `mes.cotizaciones=4` y `mes.totalCotizado=45000.00`. |
| CA-005-10 | FR-005-09 | Dada una cotización de este mes que A archiva, cuando pide el resumen, entonces ya no suma en `mes.totalCotizado`; al restaurarla, vuelve a sumar. |
| CA-005-11 | FR-005-10 | Dada una partición que excede 10 lecturas, cuando A pide el resumen, entonces recibe `completo: false`. |
| CA-005-12 | FR-005-11 | Dado un usuario nuevo, entonces el resumen está en ceros con `completo: true`. |
| CA-005-13 | NFR-005-09 | Cuando A busca "Martínez", entonces ningún log contiene el texto, el cliente ni los totales (se verifica capturando el logger en integración). |
| CA-005-14 | NFR-005-10 | Cuando se llama `GET /v1/cotizaciones/resumen` y `POST /v1/cotizaciones/busquedas` sin token y con `User-Agent`, entonces responden 401; con token, el resumen no responde como cotización con id "resumen". |
| CA-005-15 | NFR-005-12 | Con 200 cotizaciones de prueba en producción y 20 solicitudes en caliente, se cumplen los p95. |
| CA-005-16 | NFR-005-13 | El front de la spec 004 sigue funcionando con el back 0.4.0. |

## 7. Preguntas abiertas

- La spec 002 (RAG) pasa a reservar el contrato 0.5.0.
- ¿"Cotizado del mes" debe excluir cotizaciones con partidas sin precio? Por ahora suma el total guardado, que ya excluye lo que no tiene precio.
