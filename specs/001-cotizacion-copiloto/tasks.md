# Tareas 001: Copiloto de cotización

- **Spec:** [spec.md](spec.md) · **Plan:** [plan.md](plan.md)

Estados: ✅ hecha · 🟡 parcial (ver notas al final) · ☐ pendiente.

Reglas: cada tarea cabe en un commit, referencia requisitos y define su verificación. `[P]` indica que puede hacerse en paralelo con la anterior. El orden va de adentro hacia afuera (Domain → Application → Infrastructure → Api → IaC), siguiendo ADR-0002. Cada tarea de código incluye sus pruebas unitarias o de integración en el mismo commit y no se cierra si baja la cobertura o el puntaje de mutación de 90 % (ADR-0004).

## Fase 0: Base

| ID | Tarea | Requisitos | Verificación | Estado |
|----|-------|------------|--------------|--------|
| T-000 | Solución en Clean Architecture con proyectos Domain, Application, Infrastructure, Api, Infra y pruebas de arquitectura. | P11 | `dotnet test --solution CorteLimpio.slnx` en verde. | ✅ |
| T-001 | `Comun/Result<T>` y `Error` en Domain; contratos `ICommandHandler` e `IQueryHandler` en Application. | NFR-001-10 | Pruebas unitarias de `Result`. | ✅ |

## Fase 1: Domain

| ID | Tarea | Requisitos | Verificación | Estado |
|----|-------|------------|--------------|--------|
| T-002 | Objetos de valor `Medida` (normaliza m, cm, pulgadas a mm) y `Dinero` (MXN, redondeo a 2 decimales). | FR-001-03, 06 | Pruebas en `Domain.Tests`. | ✅ |
| T-003 | `Material`, `CategoriaMaterial`, `Unidad` del módulo Catalogo. | FR-001-11 | Pruebas de construcción. | ✅ |
| T-004 | `Cotizacion`, `Partida`, `EstadoPartida`, `EstadoCotizacion`, `Totales`, con invariantes (solo un borrador es editable). | FR-001-01, 02, 10 | Pruebas de invariantes. | ✅ |
| T-005 | `CalculadoraCotizacion`: área, metros lineales, importes, `sin_precio`, IVA y total. | FR-001-04, 05, 06 | CA-001-01, CA-001-03, CA-001-04 como pruebas unitarias. | ✅ |

## Fase 2: Application

| ID | Tarea | Requisitos | Verificación | Estado |
|----|-------|------------|--------------|--------|
| T-006 | Puertos `ICopilotoCotizacion`, `ICotizacionRepository`, `ICatalogoRepository`, `IGeneradorId`, `IReloj`. | FR-001-01, 07, 08, 11 | Compila; `Architecture.Tests` en verde. | ✅ |
| T-007 | Caso de uso `ObtenerCatalogo`. | FR-001-11 | Prueba con doble del repositorio. | ✅ |
| T-008 | Caso de uso `GenerarBorrador` con validación de descripción. | FR-001-01, 02, 07, NFR-001-06 | CA-001-02 y CA-001-11 con dobles. | ✅ |
| T-009 | Caso de uso `ObtenerCotizacion`. | FR-001-08, 09 | CA-001-05 y CA-001-06 con dobles. | ✅ |
| T-010 | Caso de uso `ActualizarPartidas`. | FR-001-10 | CA-001-07 con dobles. | ✅ |

## Fase 3: Infrastructure

| ID | Tarea | Requisitos | Verificación | Estado |
|----|-------|------------|--------------|--------|
| T-011 | Opciones tipadas y validadas (`BEDROCK_MODEL_ID`, `TABLE_NAME`, `IVA_TASA`, `CORS_ORIGINS`). | NFR-001-03 | Arranque falla con mensaje claro si falta una. | ✅ |
| T-012 | `UlidGeneradorId` y `RelojSistema`. [P] | FR-001-07 | Pruebas unitarias. | ✅ |
| T-013 | `DynamoCatalogoRepository` con mapeo de ítems. | FR-001-11 | Prueba de integración contra la tabla. | 🟡 |
| T-014 | `DynamoCotizacionRepository` con mapeo de ítems. | FR-001-07, 08 | Prueba de integración contra la tabla. | 🟡 |
| T-015 | `BedrockCopilotoCotizacion` con herramienta `registrar_partidas`, validación de esquema, reintento y timeout. | FR-001-01, 02, NFR-001-05 | Pruebas con respuestas simuladas válidas e inválidas. | ✅ |
| T-016 | Logs estructurados con latencia de Bedrock. | NFR-001-09 | Revisión en CloudWatch. | 🟡 |

## Fase 4: Api

| ID | Tarea | Requisitos | Verificación | Estado |
|----|-------|------------|--------------|--------|
| T-017 | Quitar `WeatherForecast`; `SaludController` en `GET /v1/salud`. | FR-001-12 | CA-001-09. | ✅ |
| T-018 | Middleware de excepciones y mapeo de `Result` a HTTP con esquema `Error`. | NFR-001-10, NFR-001-05 | CA-001-10. | ✅ |
| T-019 | Controladores de Catalogo y Cotizaciones según el contrato. | FR-001-01, 07–11 | Respuestas comparadas con `openapi.yaml`. | ✅ |
| T-020 | CORS por configuración y hosting Lambda (`Amazon.Lambda.AspNetCoreServer.Hosting`) manteniendo `dotnet run`. | NFR-001-02, 07 | `dotnet run` funciona; build Release correcto. | ✅ |

## Fase 5: IaC y despliegue

| ID | Tarea | Requisitos | Verificación | Estado |
|----|-------|------------|--------------|--------|
| T-021 | Construct `Datos`: tabla principal y tabla de caché on-demand, `PK`/`SK`, TTL, PITR, KMS. | NFR-001-01, 02 | Pruebas en `Infra.Tests`. | ✅ |
| T-022 | Construct `Api`: Lambda `dotnet10` arm64 con concurrencia reservada, REST API regional, validación de solicitudes, throttling, CORS. | NFR-001-02, 07 | Pruebas en `Infra.Tests`. | ✅ |
| T-023 | Construct `Copiloto` y rol de mínimo privilegio. | NFR-001-08 | CA-001-12. | ✅ |
| T-024 | Semilla del catálogo de ejemplo. | FR-001-11 | CA-001-08. | ☑ |
| T-025 | `cdk deploy` a `us-east-2` y publicar la URL del API en `memory.md` de ambos repos. | NFR-001-01 | URL responde `/v1/salud`. | ☑ (back; el front la registra en su `memory.md`) |
| T-026 | Pruebas de punta a punta de CA-001-01 a CA-001-07 contra el entorno desplegado. | FR-001-01–10 | Evidencia en `checklist.md`. | ☐ |
| T-027 | Medir latencia p95 con 20 solicitudes de hasta 5 partidas. | NFR-001-04 | Resultado en `checklist.md`. | ☐ |
| T-028 | Escaneo de secretos del repositorio. | NFR-001-03 | CA-001-13. | ☑ (gitleaks en CI y en el despliegue) |

## Fase 6: Seguridad, caché y calidad

| ID | Tarea | Requisitos | Verificación | Estado |
|----|-------|------------|--------------|--------|
| T-029 | Construct `Seguridad`: llave KMS con rotación y WAF regional con reglas administradas y regla por tasa. | NFR-001-07, NFR-T-07, NFR-T-09 | Pruebas en `Infra.Tests`. | ✅ |
| T-030 | Construct `Identidad`: Cognito User Pool con MFA, cliente PKCE y autorizador en la REST API. | NFR-001-11, NFR-T-05 | Pruebas en `Infra.Tests`; CA-001-14. | ✅ |
| T-031 | Construct `Observabilidad`: logs cifrados, alarmas de 5xx, 4xx, WAF y Bedrock, SNS. | NFR-001-09, NFR-T-13 | Pruebas en `Infra.Tests`. | ☑ |
| T-032 | cdk-nag AwsSolutions en `Infra.Tests` sin errores ni supresiones sin justificar. | NFR-T-20 | Prueba en verde. | ☑ |
| T-033 | Puerto `IUsuarioActual` y adaptador desde claims; decorador de autorización por propietario. | NFR-001-12, NFR-T-06 | CA-001-15 en integración. | 🟡 |
| T-034 | Validación de JWT, encabezados de seguridad, límite de cuerpo y fallar cerrado en Api. | NFR-001-11, NFR-T-10, NFR-T-11, NFR-T-12 | Pruebas de integración. | ✅ |
| T-035 | Puerto `ICache`, `HybridCache` L1 y `DynamoDbDistributedCache` L2; decorador `CatalogoEnCache`. | NFR-001-14, NFR-T-17 | CA-001-17. | ☑ |
| T-036 | Caché de interpretación del modelo (`CopilotoEnCache`) por hash de usuario, descripción, prompt, modelo y claves de catálogo. | NFR-001-15 | CA-001-18. | ☑ |
| T-037 | Decorador de idempotencia con `Idempotency-Key`. | NFR-001-13, NFR-T-18 | CA-001-16. | ✅ |
| T-038 | Guardrail de Bedrock y mapeo a 422 `CONTENIDO_NO_PERMITIDO`. | NFR-001-16, NFR-T-16 | CA-001-19. | ✅ |
| T-039 | Cuotas por usuario y respuesta 429 `LIMITE_EXCEDIDO`. | NFR-001-17, NFR-T-08 | CA-001-20. | ✅ |
| T-040 | Auditoría de creación y edición de cotizaciones sin datos personales. | NFR-T-13 | Prueba de integración del evento. | ☑ |
| T-041 | Pruebas de smoke de salud, catálogo y borrador con usuario de prueba del entorno. | NFR-T-03 | Smoke en verde tras `cdk deploy`. | ☐ (cubre salud y 401 sin token; falta usuario de prueba para catálogo y borrador) |
| T-042 | Escaneo de dependencias, SBOM CycloneDX, gitleaks y CodeQL en CI para toda rama y PR. | NFR-T-14, NFR-T-15 | Pipeline en verde. | 🟡 |
| T-044 | Protección de `main`, rol de despliegue con OIDC y pipeline que ejecuta `cdk deploy` y smoke solo al integrar en `main`. | NFR-T-03, P15 | Un PR no despliega; la integración a `main` sí, con smoke en verde. | 🟡 |
| T-043 | Ejecutar `scripts/calidad.ps1` completo y registrar cobertura y mutación en `checklist.md`. | NFR-T-01, NFR-T-02 | CA-001-21. | ✅ |

## Notas de avance (2026-12-13)

- T-013 y T-014: repositorios y mapeos probados con dobles de `IAmazonDynamoDB`; falta la prueba de integración contra una tabla real (requiere T-021).
- T-016: logs estructurados con latencia, intento, resultado y tokens de Bedrock vía `LoggerMessage`; falta revisarlos en CloudWatch tras el despliegue.
- T-024: semilla en `scripts/semilla-catalogo.json` (15 materiales con precios de ejemplo) y carga con `scripts/semilla-catalogo.ps1 -Tabla <nombre>`; cargada en la tabla de producción el 2026-12-13.
- T-033: `UsuarioActualHttp` lee el claim `sub`, y el filtro global `RequiereUsuarioFilter` responde 401 si no hay usuario, salvo en `/v1/salud`. Los handlers filtran por propietario y la `PK` usa el hash del `sub`. En `Development` se usa `USUARIO_DESARROLLO`. El `sub` sale del JWT validado (T-034).
- T-038: guardrail `corte-limpio-copiloto` en el construct `Copiloto`: `PROMPT_ATTACK` en HIGH a la entrada y odio, insultos, sexual, violencia y conducta indebida en MEDIUM en entrada y salida. Versión fija por `CfnGuardrailVersion`, pasada a la Lambda por `BEDROCK_GUARDRAIL_ID` y `BEDROCK_GUARDRAIL_VERSION`, con permiso `bedrock:ApplyGuardrail` solo sobre ese ARN. `guardrail_intervened` → 422 `CONTENIDO_NO_PERMITIDO`. Falta CA-001-19 contra el entorno desplegado (T-026) para confirmar que no bloquea descripciones normales.
- T-037 y T-039: decorador `GenerarBorradorProtegido` sobre `GenerarBorradorHandler`. Orden: valida el `Idempotency-Key` (UUID obligatorio, 400) y la descripción; reserva la clave en la tabla de caché (`IDEM#<hash sub>#<clave>`, TTL 24 h, condicional); si ya existe con la misma huella SHA-256 de descripción y cliente devuelve la misma cotización sin Bedrock ni cuota, y si la huella cambia o sigue en proceso responde 409 `IDEMPOTENCIA_EN_CONFLICTO`. Luego consume la cuota por usuario (`CUOTA#<hash sub>#<yyyyMMddHH>`, contador atómico condicional; `CUOTA_BORRADORES_POR_HORA`, 30 por omisión, contexto `quotaPerHour`) y responde 429 `LIMITE_EXCEDIDO` con `Retry-After` hasta la siguiente hora. Si el borrador falla o lanza, la reserva se libera para reintentar con la misma clave. La cuota solo aplica al borrador, que es lo que invoca Bedrock; el resto queda cubierto por el throttling de la etapa y el WAF. Contrato 0.2.1 declara el 409.
- T-029: construct `Firewall` (WAF regional asociado a la etapa `v1`): IP Reputation, Anonymous IP, Core Rule Set y Known Bad Inputs; tasa de 1000 solicitudes por IP en 5 minutos y bloqueo de cuerpos mayores a 16 KB con inspección de cuerpo de 16 KB. `HostingProviderIPList` queda solo en conteo porque el BFF corre en Amplify (IPs de AWS) y la bloquearía; por la misma razón la tasa por IP es alta: todas las solicitudes llegan desde pocas IPs del BFF, y el límite real por persona es la cuota. `SizeRestrictions_BODY` del CRS queda en conteo porque corta en 8 KB y el contrato permite 16 KB. Costo fijo aproximado: 5 USD al mes por la ACL más 1 USD por regla (6), más 0.60 USD por millón de solicitudes. Sin logs de WAF todavía (T-031).
- T-021 a T-023: constructs `Seguridad` (solo llave KMS por ahora), `Datos`, `Copiloto` y `Api` en `infra/CorteLimpio.Infra/Constructos`, con 21 pruebas de plantilla. `cdk synth` correcto; no se ha desplegado.
- T-022: la Lambda usa `scripts/publicar-api.ps1` (publicación `linux-arm64`) y el contexto `lambdaCodePath`. Concurrencia reservada de 5 por contexto `reservedConcurrency` (0 la quita, por si la cuota de la cuenta es baja).
- T-022: los permisos de DynamoDB y KMS se declaran explícitos, sin los comodines `kms:*` que agregan los `Grant` de CDK (CA-001-12).
- T-030: construct `Identidad` con User Pool (plan Essentials, MFA TOTP obligatorio, contraseña de 12 con todos los tipos, recuperación solo por correo, protección contra borrado) y cliente público sin secreto, solo Authorization Code (PKCE lo aplica el BFF), scopes `openid email profile`, revocación de tokens y sin flujos de contraseña directos. URLs por contexto `callbackUrls`, `logoutUrls` (por omisión `/api/auth/callback` y `/sesion-cerrada`, las rutas del BFF) y `cognitoDomainPrefix` (por omisión `corte-limpio-<cuenta>`). Autorizador de Cognito en los 4 métodos protegidos con scope `openid`; `/v1/salud` queda público. Respuestas de gateway `UNAUTHORIZED` → 401 `NO_AUTENTICADO` y `REQUEST_TOO_LARGE` → 400.
- Nota histórica de T-030 (tarea cerrada): se implementó originalmente con TOTP obligatorio. El PR #37 y el ADR-0015 reemplazaron después esa parte por TOTP opcional autogestionado; la tarea se conserva sin reescribir su alcance original.
- T-034: la Lambda valida el JWT por segunda vez (defensa en profundidad): emisor, firma RS256 con JWKS del User Pool, expiración con 30 s de tolerancia, `token_use=access`, `client_id` del cliente y `sub` no vacío. Fuera de `Development` la API no arranca sin `COGNITO_AUTHORITY` y `COGNITO_CLIENT_ID` (fallar cerrado). Encabezados `nosniff`, `DENY`, CSP `default-src 'none'`, HSTS, `no-store`, `no-referrer` y CORP. Cuerpos de más de 16 KB → 400 con el código del endpoint. Se fijó `Microsoft.Bcl.Cryptography` 10.0.16 porque JwtBearer arrastra la 10.0.2, con una vulnerabilidad alta (GHSA-jhxf-6qff-p2jg).
- T-042 y T-044: workflows en `.github/workflows` (`ci.yml` en todas las ramas y PR, `codeql.yml`, `despliegue.yml` solo en `main`) y stack `CorteLimpioDespliegue` con el proveedor OIDC de GitHub y un rol que solo asume los roles de bootstrap de CDK desde el entorno `produccion`. Detalle y preparación en `docs/ci-cd.md`. Preparación de la cuenta y de GitHub hecha el 2026-12-13; CI y CodeQL en verde en la rama. Falta el primer despliegue al integrar en `main`.
- T-043: Stryker no corría: la ruta de la solución era relativa al proyecto de pruebas y usaba el runner `vstest`, que no ve las pruebas de xUnit v3 sobre Microsoft.Testing.Platform (0 % en Domain). Se pasó `--solution` absoluto desde `scripts/calidad.ps1` y `"test-runner": "mtp"` en `stryker-config.json`. Resultado del 2026-12-13: 419 pruebas, cobertura 99.4 % de líneas y 94.7 % de ramas; mutación Domain 91.25 %, Application 99.37 %, Infrastructure 93.19 %, Api 94.05 %. El prompt del copiloto quedó fijado con archivos aprobados en `tests/CorteLimpio.Infrastructure.Tests/Bedrock/Aprobados`; cambiarlo exige subir `PromptCopiloto.Version`.
- Configuración en SSM Parameter Store (ADR-0011): CDK crea los parámetros en `/corte-limpio` (contexto `ssmPath`) y la Lambda solo recibe `CONFIG_SSM_PATH`.
- `scripts/calidad.ps1 -SinMutacion` en verde: 358 pruebas, líneas 99.3 %, ramas 94.3 %. La mutación con Stryker aún no se ejecuta.
