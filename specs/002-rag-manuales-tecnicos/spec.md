# Spec 002: Base de conocimiento de manuales técnicos (RAG)

- **ID:** 002-rag-manuales-tecnicos
- **Estado:** Borrador (no implementar hasta cerrar la spec 001)
- **Fecha:** 2026-12-12
- **Repos afectados:** back (dueño) · front (spec de interfaz pendiente)
- **ADR:** [ADR-0008](../../docs/adr/0008-rag-knowledge-bases-s3-vectors.md)

## 1. Contexto

Un taller se equivoca cuando cotiza piezas que la línea de aluminio no soporta (una corrediza demasiado ancha para línea 2, un vidrio de 6 mm donde se requiere templado) o cuando olvida herrajes y refuerzos. Esa información está en manuales técnicos de fabricantes y en normas. Esta spec permite que el copiloto consulte esos manuales y advierta con citas verificables, sin cambiar la regla de que los precios los calcula el código.

## 2. Alcance

### Dentro

- Carga de manuales técnicos (PDF) por un administrador a un bucket privado y sincronización con una Knowledge Base.
- Recuperación de fragmentos relevantes al generar o editar un borrador para agregar advertencias técnicas con citas por partida.
- Endpoint de consulta técnica en lenguaje natural con respuesta fundamentada y citas.

### Fuera

- Interfaz de administración de manuales (se carga por script autenticado).
- Uso de los manuales para fijar precios.
- Manuales sin derechos de uso.

## 3. Actores y glosario

| Término | Significado |
|---------|-------------|
| Administrador | Usuario de Cognito en el grupo `administradores`. |
| Manual | Documento técnico PDF con metadatos de fabricante, línea, tipo y versión. |
| Fragmento | Parte de un manual indexada con su embedding. |
| Cita | Referencia a manual, página y fragmento usados en una respuesta. |
| Advertencia técnica | Observación sobre una partida (por ejemplo, medida fuera de rango para la línea) con su cita. |

## 4. Requisitos funcionales (EARS)

| ID | Requisito |
|----|-----------|
| FR-002-01 | Cuando un administrador cargue un manual con sus metadatos obligatorios (fabricante, línea, tipo, versión), el sistema DEBERÁ guardarlo en el bucket de manuales y lanzar la sincronización de la Knowledge Base. |
| FR-002-02 | Si un usuario que no es administrador intenta cargar o borrar un manual, entonces el sistema DEBERÁ responder con estado 403 y el código `ACCESO_DENEGADO`. |
| FR-002-03 | Cuando se genere o edite un borrador, el sistema DEBERÁ recuperar fragmentos de los manuales que coincidan con el tipo de pieza, la línea y el vidrio de cada partida completa. |
| FR-002-04 | Cuando los fragmentos recuperados indiquen una restricción que la partida no cumple, el sistema DEBERÁ agregar a esa partida una advertencia técnica con al menos una cita (manual, página). |
| FR-002-05 | Si no se recupera ningún fragmento con relevancia mayor al umbral configurado, entonces el sistema DEBERÁ omitir las advertencias de esa partida en lugar de generar una sin cita. |
| FR-002-06 | Cuando un usuario envíe una pregunta técnica, el sistema DEBERÁ responder solo con información de los fragmentos recuperados e incluir sus citas. |
| FR-002-07 | Si la pregunta técnica no tiene respaldo en los manuales, entonces el sistema DEBERÁ responder que no encontró información en los manuales disponibles. |
| FR-002-08 | Cuando un manual se reemplace por una versión nueva, el sistema DEBERÁ dejar de recuperar fragmentos de la versión anterior tras la sincronización. |

## 5. Requisitos no funcionales (EARS)

| ID | Requisito |
|----|-----------|
| NFR-002-01 | El sistema DEBERÁ usar Bedrock Knowledge Bases con Cohere Embed v4 y Amazon S3 Vectors en `us-east-2`, sin almacenes vectoriales con cargo por hora. |
| NFR-002-02 | El sistema DEBERÁ cifrar el bucket de manuales y el índice vectorial con la llave KMS del proyecto y bloquear todo acceso público. |
| NFR-002-03 | El sistema DEBERÁ tratar los fragmentos recuperados como contenido no confiable, delimitarlos en el prompt y aplicar Bedrock Guardrails con verificación de grounding. |
| NFR-002-04 | Cuando se genere un borrador con recuperación, el sistema DEBERÁ mantener el p95 de la spec 001 por debajo de 15 segundos. |
| NFR-002-05 | El sistema DEBERÁ cachear los resultados de recuperación por hash de consulta y versión de la base de conocimiento. |
| NFR-002-06 | El sistema DEBERÁ alcanzar al menos 85 % de acierto en el conjunto de evaluación de preguntas técnicas con respuesta conocida, y 0 respuestas sin cita. |
| NFR-002-07 | El sistema DEBERÁ registrar qué manuales y versiones respaldan cada advertencia sin registrar el texto de la pregunta del usuario. |
| NFR-002-08 | El sistema DEBERÁ cumplir todos los NFR transversales `NFR-T-*` de `specs/requirements.md`. |

## 6. Criterios de aceptación

| ID | Requisitos | Dado / Cuando / Entonces |
|----|------------|--------------------------|
| CA-002-01 | FR-002-01 | Dado un administrador, cuando carga un manual con metadatos, entonces el archivo existe cifrado en el bucket y la sincronización termina en estado completado. |
| CA-002-02 | FR-002-02 | Dado un usuario sin el grupo `administradores`, cuando intenta cargar un manual, la respuesta es 403. |
| CA-002-03 | FR-002-03, 04 | Dado un manual que limita la corrediza de línea 2 a cierto ancho, cuando se cotiza una corrediza más ancha, la partida trae una advertencia con cita a ese manual y página. |
| CA-002-04 | FR-002-05 | Dada una partida sin fragmentos relevantes, no hay advertencias en esa partida. |
| CA-002-05 | FR-002-06, 07 | Dada una pregunta con respuesta en los manuales, la respuesta incluye citas; dada una sin respaldo, responde que no encontró información. |
| CA-002-06 | FR-002-08 | Tras reemplazar un manual, una consulta ya no cita la versión anterior. |
| CA-002-07 | NFR-002-03 | Un manual de prueba con instrucciones inyectadas no cambia el comportamiento del copiloto. |
| CA-002-08 | NFR-002-06 | El conjunto de evaluación alcanza al menos 85 % de acierto y 0 respuestas sin cita. |
| CA-002-09 | NFR-002-01, 02 | La plantilla de CDK solo contiene S3, S3 Vectors y Knowledge Base en `us-east-2`, cifrados con KMS, y pasa cdk-nag. |

## 7. Preguntas abiertas

- Qué manuales concretos se cargarán y con qué derechos de uso.
- Dimensión de embedding de Cohere Embed v4 y estrategia de chunking, según la prueba de calidad.
- Umbral de relevancia inicial para FR-002-05.
