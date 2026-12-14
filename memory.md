# memory.md — Estado vivo del proyecto (backend)

Última actualización: 2026-12-13

## Estado actual

- Fase: arranque. Estructura documental SDD creada y spec `001-cotizacion-copiloto` activa en estado Borrador.
- Código: fases 0 a 4 de la spec 001 implementadas (T-001 a T-020, más avances parciales de T-024, T-033 y T-038). Domain con `Result`, `Medida`, `Dinero`, catálogo, `Cotizacion` y `CalculadoraCotizacion`; Application con los cuatro casos de uso; Infrastructure con opciones validadas, ULID, repositorios DynamoDB y Bedrock Converse con la herramienta `registrar_partidas`; Api con salud, catálogo, cotizaciones, mapeo de errores, CORS y hosting Lambda. CDK con constructs `Seguridad` (llave KMS), `Datos`, `Copiloto`, `Api` e `Identidad` (T-021 a T-023, T-030); la Lambda valida el JWT de Cognito, aplica encabezados de seguridad y limita el cuerpo a 16 KB (T-034). `cdk synth` correcto y sin desplegar.
- Calidad: 440 pruebas en verde (7 de smoke omitidas en local sin `SMOKE_BASE_URL`); cobertura de 99.4 % de líneas y 94.9 % de ramas; mutación ≥ 90 % en las cuatro capas (Domain 91.25 %, Application 99.37 %, Infrastructure 93.19 %, Api 94.05 %).
- Spec 003 (Diseño del inicio de sesión de Cognito): Entrega A desplegada en `main` (`run 49143372483`), front T-012 (`lang=es`) integrado en `main` (PR #8), y Entrega B lista en `feature/003-estilo-login-cognito` (T-005 a T-011: `Settings` exportado de Cognito con paleta de Corte Limpio en modo claro, `logo-corte-limpio.png` como `FORM_LOGO`/`LIGHT`/`PNG`, `RecursosIncrustados`, plantilla de 195 481 bytes < 1 MB y `cdk diff` actualizando solo `ManagedLoginBranding` sin reemplazos). Pendiente T-013 (prueba manual E2E con cuenta nueva tras despliegue).
- Fases 0 a 5 subidas a `origin/chore/estructura-base`; Cognito y JWT sin commit, pendientes de revisión del usuario.
- También listos WAF (T-029), guardrail (T-038), idempotencia (T-037) y cuotas (T-039).
- Spec 004 (Mis cotizaciones — gestor e historial por usuario): implementada en `feature/004-mis-cotizaciones` (T-001 a T-012, T-015, T-016). Contrato OpenAPI en `0.3.0` (aditivo), `GET /v1/cotizaciones` con paginación por cursor opaco y `Query` descendente (máx. 5 lecturas, sin `Scan`), `PUT /v1/cotizaciones/{id}/archivo` (borrado lógico idempotente, auditoría con hash de `sub` sin PII, bloqueo de edición 409 en archivadas), métodos en API Gateway con Cognito y validador, 9 pruebas smoke en `despliegue.yml`, y paleta del logo en `managed-login-settings.json` (NFR-004-16). Pendientes T-013 y T-014 en producción tras el merge y despliegue.

## Entorno

| Elemento | Valor |
|----------|-------|
| Carpeta local base | `C:\Users\Rodrigo\Desktop\aws-hackaton` |
| Backend local | `aws-hackaton-back` |
| Frontend local | `aws-hackaton-front` |
| Repo backend | https://github.com/Elrorro334/aws-hack-corte-limpio-back.git |
| Repo frontend | https://github.com/Elrorro334/aws-hack-corte-limpio-front.git |
| Rama principal | `main` (única que despliega) |
| Rama de trabajo actual | Una rama por tarea desde `main` (`tipo/NNN-desc`) |
| URL del API | `https://x53zup7yw2.execute-api.us-east-2.amazonaws.com/api/` (`GET v1/salud` responde 200) |
| Región AWS | `us-east-2` (US East, Ohio) |
| Fecha de entrega | 2026-12-14 |

## Stack

.NET 10 · ASP.NET Core · AWS Lambda (`dotnet10`) · API Gateway REST API + AWS WAF · Amazon Cognito · Amazon Bedrock · DynamoDB on-demand · AWS CDK (C#). Frontend: Next.js + Tailwind CSS en modo claro.

## Decisiones

| ID | Decisión | Fuente |
|----|----------|--------|
| D1 | Región única `us-east-2`. | Constitución P4 |
| D2 | Arquitectura serverless pago por uso: API Gateway (REST API regional desde ADR-0003) + Lambda + DynamoDB on-demand + Bedrock bajo demanda. Sin VPC, NAT, caché ni bases provisionadas. | ADR-0001 |
| D3 | La API ASP.NET Core corre en una sola Lambda mediante `Amazon.Lambda.AspNetCoreServer.Hosting`, conservando controladores y ejecución local con `dotnet run`. | ADR-0001 |
| D4 | DynamoDB con diseño de tabla única (`PK`/`SK`) para cotizaciones y catálogo de precios. | ADR-0001 |
| D5 | Bedrock vía Converse API con salida estructurada por herramienta (tool use). El ID del modelo o perfil de inferencia llega por variable de entorno `BEDROCK_MODEL_ID`; nunca se fija en código. | ADR-0001 |
| D6 | Infraestructura en AWS CDK C# dentro de `infra/`, desplegada a `us-east-2`. | ADR-0001 |
| D7 | La IA solo interpreta y estructura. Precios, IVA y totales se calculan en código con el catálogo de DynamoDB. | Constitución P7 |
| D8 | Moneda MXN, IVA configurable con valor inicial 16 %. | Spec 001 |
| D9 | ~~Sin autenticación en el MVP~~. Reemplazada por D12. | ADR-0001 |
| D10 | Normalización Git: el proyecto vivía en una subcarpeta `aws-hack-corte-limpio-back.git` (sin repositorio real). Se movió a `src/CorteLimpio.Api`, el namespace pasó a `CorteLimpio.Api` y la raíz Git es `aws-hackaton-back`. La carpeta original quedó respaldada fuera del repo en `C:\Users\Rodrigo\Desktop\aws-hackaton\_respaldo-back-original`. | Sesión 2026-12-12 |
| D11 | Clean Architecture con proyectos Domain, Application, Infrastructure y Api, organizados por módulo, con la regla de dependencia verificada por NetArchTest. Casos de uso con handlers propios y `Result<T>`, sin MediatR. Se eliminó el Dockerfile de plantilla porque el despliegue es en Lambda. | ADR-0002, constitución P11 |

| D12 | Seguridad nivel fintech: REST API regional con WAF (HTTP API no admite WAF), Cognito con MFA y PKCE, autorización por propietario, KMS administrado por el cliente, Bedrock Guardrails, cdk-nag, auditoría y alarmas. Matriz OWASP Top 10:2025 obligatoria por spec. | ADR-0003, constitución P13 |
| D13 | Umbrales: cobertura ≥ 90 % de líneas y ramas, mutación ≥ 90 % con Stryker.NET, pruebas de integración con WebApplicationFactory y smoke tras despliegue. Puerta en `scripts/calidad.ps1`. | ADR-0004, constitución P12 |
| D14 | Caché en servidor con `HybridCache`: L1 memoria de Lambda y L2 DynamoDB con TTL. Sin ElastiCache, DAX ni caché de API Gateway por su costo por hora. Claves aisladas por usuario. | ADR-0005, constitución P14 |
| D15 | Se aceptan cargos fijos mensuales mínimos de AWS WAF y KMS como excepción justificada a P3. | ADR-0003 |
| D16 | Todo cambio va en ramas `tipo/NNN-descripcion` con PR a `main`; `main` protegida e historia lineal; solo la integración a `main` ejecuta `cdk deploy` (OIDC) seguido de smoke. La estructura inicial vive en `chore/estructura-base`; `main` local quedó en el commit base `dab8c59`. | ADR-0006, constitución P15 |

| D17 | ~~Modelo `us.anthropic.claude-haiku-5-5`~~. Reemplazada por D19. Siguen vigentes: solo perfiles `us.`, nunca `global.`, y el modelo va en el contexto de CDK `bedrockModelId`. | ADR-0007 |
| D18 | RAG sobre manuales técnicos de aluminio, vidrio y herrajes como spec 002: Bedrock Knowledge Bases + Cohere Embed v4 (`us.cohere.embed-v4:0`) + Amazon S3 Vectors en `us-east-2`. Sin OpenSearch Serverless por su cargo por hora. Se implementa después de la spec 001. | ADR-0008 (propuesto), spec 002 |
| D19 | ~~Modelo por defecto `us.amazon.nova-2-lite-v1:0`~~. Reemplazada por D20. Modelo `us.amazon.nova-2-lite-v1:0` (probado con Converse en `us-east-2`, 563 ms). Haiku 5.5 dio `AccessDeniedException` en la cuenta y queda como opción futura. Cohere Embed v4 probado: 1536 dimensiones. | ADR-0009 |
| D20 | Modelo por defecto `us.anthropic.claude-haiku-4-5-20251001-v1:0`: probado con Converse en `us-east-2` (354 ms simple, 1544 ms con `registrar_partidas` forzada, cumpliendo CA-001-01 y CA-001-02). Solo Haiku 5.5 está bloqueado en la cuenta. IAM: perfil de inferencia en `us-east-2` y `foundation-model/anthropic.claude-haiku-4-5-20251001-v1:0` con región `*`. Nova 2 Lite queda como alternativa sin cambiar código. | ADR-0010 |
| D21 | La configuración de la Lambda vive en SSM Parameter Store bajo `/corte-limpio` (parámetros `String` creados por CDK); la función solo recibe `CONFIG_SSM_PATH` y la lee al arrancar con `GetParametersByPath`. Sin secretos; si aparece uno, irá como `SecureString` con la llave KMS. | ADR-0011 |
| D22 | El rol de CloudWatch de API Gateway (configuración de la cuenta, necesaria para los logs de acceso del stage) usa la política administrada `AmazonAPIGatewayPushToCloudWatchLogs`. API Gateway rechaza un rol acotado a un solo log group ("The role ARN does not have required permissions configured"). Solo lo asume `apigateway.amazonaws.com` y no tiene comodines de acción. | Despliegue del 2026-12-13 |
| D23 | El stage de API Gateway se llama `api`, no `v1`: la versión ya vive en las rutas del contrato (`/v1/...`) y un stage `v1` dejaba la URL con `/v1/v1/`. Las rutas de la app y el contrato OpenAPI no cambian. | Despliegue del 2026-12-13 |

## Bloqueos y riesgos abiertos

- Acceso a Anthropic Haiku 5.5 denegado en la cuenta (`AccessDeniedException`); se usa Haiku 4.5 (ADR-0010), que ya pasó una prueba manual de CA-001-01 y CA-001-02. Falta repetirla de punta a punta en T-026.
- Spec 002: verificar que Knowledge Bases acepte Cohere Embed v4 con S3 Vectors en `us-east-2` y definir qué manuales tienen derechos de uso.
- Confirmar el dominio final del frontend para CORS.
- El alcance de seguridad y la mutación al 90 % aumentan el trabajo antes del 14 de diciembre; priorizar el flujo de borrador de punta a punta.
- Preparación del despliegue hecha el 2026-12-13: bootstrap de CDK en us-east-2, stack `CorteLimpioDespliegue` desplegado, entorno `produccion` en GitHub (solo `main`, secreto `AWS_DEPLOY_ROLE_ARN` y variables con la URL de Amplify y `localhost:3000`) y `main` protegida con PR y los cinco checks de CI y CodeQL. Bedrock Haiku 4.5 autorizado en us-east-2. El primer `cdk deploy` ocurre al integrar en `main`.
- Cuota de concurrencia de Lambda en 10: con concurrencia reservada el despliegue falla.
- Para ejecutar localmente con `dotnet run`, los endpoints que usan AWS necesitan credenciales (`aws login`), una tabla `corte-limpio-dev` (o `TABLE_NAME`) con la semilla, y acceso a Haiku 4.5 en `us-east-2`. Sin `COGNITO_AUTHORITY` en `Development` se usa `USUARIO_DESARROLLO`. Sin credenciales, el borrador responde 500 porque el cliente de Bedrock no se puede construir.
- Spec 005 (Búsqueda, filtros y resumen): implementada en `feature/005-busqueda-filtros-resumen` (T-001 a T-012). Contrato 0.4.0 en `main` (PR #18). Pendientes T-013 (medición p95 con 200 cotizaciones), T-014 (E2E con el front 005) y T-015 (cierre).

## Bitácora

- 2026-12-13: La mutación (Stryker) deja de correr en `main` y en el despliegue: solo corre en PR hacia `main`. La protección de `main` exige ramas al día (`strict`), así que el PR ya probó el mismo código que se integra; el despliegue ahorra ~90 minutos. Decisión del usuario.

- 2026-12-13: Spec 006 implementada en `feature/006-catalogo-personal` (contrato 0.6.0, aditivo). Dominio: `RegistroPersonal`, `CombinadorCatalogo` (gana el base ante choque de clave), `NombreMaterial` (regex de NFR-006-03 y claves `[a-z0-9_]`), `AjusteMasivo` (`decimal`, `AwayFromZero`). Aplicación: `ICatalogoEfectivo` (base cacheado + capa personal sin caché) usado por `GET /v1/catalogo`, generar borrador y editar partidas; handlers de crear, actualizar, borrar, vista personal y ajuste masivo con idempotencia (`ajuste-masivo:<uuid>`) y reversión ante `UnprocessedItems`. Infraestructura: `DynamoCatalogoPersonalRepository` (`MAT#` en `USR#<hash>`, máx. 2 páginas, lotes de 25 con 3 reintentos). `PromptCopiloto.Version` 2026-12-13.3 con tope de 300 claves. API: `private, no-store`, cuerpo de 2 KB, `NumberHandling.Strict`. CDK: 5 métodos y 3 modelos nuevos; la sentencia IAM de tablas se partió en lectura de la principal, escritura de la principal solo con `dynamodb:LeadingKeys` `USR#*` (incluye `BatchWriteItem`) y caché. **La spec 007 debe agregar `COMP#*` a esa condición** para el enlace público. Pendientes: `cdk diff` en el PR, p95 con cuenta de prueba (T-012) y punta a punta con el front (T-013).

- 2026-12-13: specs 006 (catálogo personal: ajustes, desactivación, vidrios y líneas propias, ajuste masivo; ADR-0012), 007 (perfil del taller, enlace público con instantánea, bloqueo por pendientes, WhatsApp por `wa.me` y PDF en el BFF del front; ADR-0013) y 008 (conversación por operaciones `aplicar_cambios`, hasta 3 imágenes por POST prefirmado a S3, dictado con Web Speech API en el front; ADR-0014) en borrador, con su contraparte en el front. Corrección de hallazgos de CodeQL (PR #25).
- 2026-12-13: T-035 y T-036 de la spec 001: `HybridCache` (L1 en memoria) con `DynamoDbDistributedCache` como L2 sobre la tabla de caché (`CACHE#`, TTL, tope de 24 h; una falla de DynamoDB cuenta como ausencia). `CatalogoEnCache` (`catalogo:v1`, 5 min / 30 min) y `CopilotoEnCache` (clave con hash de usuario, prompt, modelo, claves de catálogo y descripción normalizada; 10 min / 24 h; no guarda fallas). La cotización por ID ya no se cachea: con L1 por instancia no hay invalidación entre instancias y un comando podría partir de una copia vieja. Se ajustaron NFR-001-14, CA-001-17, CA-001-18 y ADR-0005.
- 2026-12-13: Cierre de documentación. Spec 001: T-025 (URL del API publicada en Entorno y en el README; `GET v1/salud` responde 200) y T-028 (gitleaks corre en el job «Secretos, dependencias y SBOM» de cada PR y de cada despliegue). Spec 003: T-011 (PR #11 y #12 mergeados, despliegue en verde) y T-014. Siguen abiertas las tareas que necesitan una cuenta de prueba con MFA: 001 T-026, T-027 y T-041 (el smoke cubre salud y 401 sin token, falta el borrador autenticado), 003 T-013, 004 T-013 y T-014, 005 T-013 y T-014.
- 2026-12-13: T-032 de la spec 001: `cdk-nag` 2.38.2 (AwsSolutions) aplicado en `Program.cs` sobre `CorteLimpioStack`, así que `cdk synth` falla en CI si aparece un hallazgo nuevo; la misma regla corre en `Infra.Tests`. Se probó la 3.x y se descartó por ser experimental. Siete supresiones, cada una con motivo en `ReglasNag`: `/v1/salud` público (APIG4, COG4), sin logs de ejecución del stage porque guardan cuerpos y tokens sin cifrar (APIG6), políticas de servicio de AWS para logs de API Gateway y de la Lambda (IAM4), región comodín del modelo base por el perfil de inferencia entre regiones (IAM5, acotada por regex) y plan Plus de Cognito por costo por usuario (COG8).
- 2026-12-13: T-031 de la spec 001: construct `Observabilidad` con tema SNS cifrado con la llave KMS del stack y solo por TLS, y cinco alarmas de 5 minutos con acción SNS: 5xx del API (≥ 1), pico de 4xx (≥ 50), errores de la Lambda (≥ 1), bloqueos del WAF (≥ 20) y fallas de Bedrock (≥ 3, con filtro de métricas sobre los logs de la función). La llave permite `kms:Decrypt` y `kms:GenerateDataKey` a CloudWatch solo de la cuenta. El correo se pasa con la variable `ALERTAS_CORREO` del entorno `produccion`; sin ella, el tema queda sin suscriptores. Los logs ya estaban cifrados con retención de 7 días.
- 2026-12-13: T-040 de la spec 001: `AuditoriaCotizacion` registra `accion=crear|editar`, id de la cotización, hash SHA-256 del `sub`, número de partidas y `solicitudId` (el `TraceIdentifier`), sin cliente, descripción, notas ni totales. Se emite después de guardar; una repetición idempotente no duplica el evento. Prueba de integración que captura los logs de `POST /borradores` y `PUT /partidas`.
- 2026-12-13: Spec 005 (`feature/005-busqueda-filtros-resumen`, T-002 a T-012): `TextoBusqueda.Normalizar` (minúsculas, FormD sin marcas, espacios colapsados), `ZonaHoraria.CiudadMexico` con respaldo de desfase fijo −6 si el runtime no trae la base de zonas, `RangoUlid` para traducir fechas a `SK BETWEEN`, `FiltroCotizaciones` con huella SHA-256 de 16 hex ligada al cursor, `AcumuladorResumen` con suma `decimal` y redondeo `AwayFromZero`. Puerto `LeerAsync` (una `Query` por llamada); el tope de 10 lecturas y el cursor viven en los handlers con `LimitesRecorrido` (10 lecturas, 100 por lectura en búsqueda y 500 en resumen). `POST /v1/cotizaciones/busquedas` (cuerpo de 2 KB máx., sin parámetros en URL, `limite` numérico estricto) y `GET /v1/cotizaciones/resumen` (ruta literal antes de `{id}`), ambos `private, no-store`. Auditoría de búsqueda solo con banderas y conteos. Smoke a 11 pruebas con reintento ante 403 de propagación del stage. `cdk diff` de producción: solo recursos, métodos, modelo y permisos de invocación nuevos; sin reemplazos ni cambios de tabla o roles.
- 2026-12-13: pruebas de persistencia del listado y archivo (spec 004) contra DynamoDB Local real (`amazon/dynamodb-local:3.3.2` fijado por digest) como servicio en los jobs de pruebas, SonarCloud y mutación (NFR-T-04). La tabla se crea por clase de prueba con claves `PK`/`SK` bajo demanda y se borra al terminar. Sin `DYNAMODB_LOCAL_URL` se omiten en local; en CI faltar la variable hace fallar la suite. Las pruebas con dobles de NSubstitute se conservan para errores que DynamoDB Local no reproduce (tope de lecturas con `LastEvaluatedKey` vacío, `ConditionalCheckFailed`).
- 2026-12-13: Spec 004 (`feature/004-mis-cotizaciones`, T-001 a T-012, T-015 y T-016): contrato 0.3.0 aditivo, archivado reversible en `Cotizacion`, `ResumenCotizacion` con `StringInfo`, `CursorListado` base64url estricto (incluyendo manejo de `FormatException`), handlers de listado/archivo con auditoría sin PII, `MapeoCotizacion` compatible hacia atrás, `DynamoCotizacionRepository.ListarAsync` (Query descendente, tope 5 lecturas) y `GuardarArchivoAsync` (`UpdateItem` condicionado), endpoints con filtro de parámetros desconocidos y límite de 1 KB en `/archivo`, rutas CDK sin cambios de tabla ni IAM, paleta del logo en managed login (`NFR-004-16`), 9 pruebas smoke en `despliegue.yml`. Calidad: 541 pruebas en verde (9 smoke omitidas sin `SMOKE_BASE_URL`), 99.5 % líneas, 95.4 % ramas; mutación focalizada Stryker.NET: Domain 96.88 %, Application 94.26 %, Infrastructure 90.51 %, Api 98.53 %. `cdk diff` de producción sin reemplazos ni cambios de tabla/IAM.
- 2026-12-13: semilla del catálogo cargada en producción (T-024). `CatalogoPrecios.ClavePerfil` ya no duplica el acabado cuando el modelo devuelve la línea con el acabado incluido (`linea_2_natural` + `natural` buscaba `linea_2_natural_natural` y dejaba la partida sin precio); el prompt (versión 2026-12-13.2) pide la línea sin acabado.
- 2026-12-13: Spec 003 entrega B (`feature/003-estilo-login-cognito`): `Settings` exportado de Cognito con paleta de Corte Limpio en modo claro y `logo-corte-limpio.png` (85 641 bytes) incrustados con `RecursosIncrustados` (T-005 a T-011); `CorteLimpioStack.template.json` pesa 195 481 bytes (< 1 MB); `cdk diff` solo actualiza `ManagedLoginBranding` sin reemplazos; `scripts/calidad.ps1` en verde (440 pruebas, 99.4 % líneas, 94.9 % ramas, mutación ≥ 91.25 %).

- 2026-12-13: Spec 003 entrega A (`feature/003-diseno-login-cognito`): `ManagedLoginVersion.NEWER_MANAGED_LOGIN` en `Identidad` y `CfnManagedLoginBranding` `Marca` con valores por defecto de Cognito (T-001 a T-004); `cdk diff CorteLimpioStack` en producción sin reemplazos ni cambios al User Pool o cliente; `scripts/calidad.ps1` en verde (434 pruebas, 99.4 % líneas, 94.9 % ramas, mutación ≥ 91.25 %).

- 2026-12-13: CI/CD con GitHub Actions y OIDC (`docs/ci-cd.md`). Verificado en la cuenta: no hay bootstrap de CDK en `us-east-2`, no hay proveedor OIDC de GitHub y la cuota de concurrencia de Lambda es 10, así que el despliegue usa `reservedConcurrency=0` hasta pedir aumento.
- 2026-12-13: configuración de la Lambda movida de variables de entorno a SSM Parameter Store (ADR-0011).
- 2026-12-13: WAF regional (T-029), guardrail de Bedrock (T-038), idempotencia de borradores (T-037) y cuota por usuario con 429 (T-039). Contrato 0.2.1 con el 409 `IDEMPOTENCIA_EN_CONFLICTO`; URL de cierre de sesión de Cognito alineada con `/sesion-cerrada` del front.
- 2026-12-13: Cognito (T-030) con MFA TOTP, cliente público con Authorization Code y autorizador en la REST API; validación del JWT de acceso en la Lambda, encabezados de seguridad y límite de 16 KB (T-034).
- 2026-12-13: Haiku 4.5 verificado en `us-east-2`; pasa a ser el modelo por defecto (ADR-0010) y el rol IAM se ajusta a su perfil y modelo base.
- 2026-12-13: constructs de CDK `Seguridad`, `Datos`, `Copiloto` y `Api` con pruebas de plantilla y `scripts/publicar-api.ps1`; permisos IAM explícitos sin comodines.
- 2026-12-13: implementación de las fases 0 a 4 de la spec 001 con pruebas. Se corrigió `scripts/calidad.ps1`: el patrón de archivos de cobertura no encontraba nada, `-minimumCoverageThresholds` no existe en ReportGenerator 5.6.3 y el proyecto de smoke no tenía `coverlet.MTP`.

- 2026-12-12: estructura documental SDD, ADR-0001 y spec 001 creadas. Remote `origin` configurado.
- 2026-12-12: reestructura a Clean Architecture (ADR-0002) con proyecto CDK y pruebas de arquitectura.
- 2026-12-12: modelo `us.anthropic.claude-haiku-5-5` fijado (ADR-0007); spec 002 de RAG en borrador (ADR-0008).
- 2026-12-12: Haiku sin acceso en la cuenta; cambio a `us.amazon.nova-2-lite-v1:0` (ADR-0009).
- 2026-12-12: ADR-0003 (seguridad), ADR-0004 (pruebas) y ADR-0005 (caché); principios P12 a P14; proyectos de pruebas de infraestructura, integración, CDK y smoke.
