# Plan 001: Copiloto de cotización

- **Spec:** [spec.md](spec.md)
- **Estado:** Implementado y verificado (2026-12-14). Este plan describe la entrega inicial; el contrato actual es 0.8.0.

## 1. Resumen técnico

Solución en Clean Architecture (ADR-0002). Una Lambda .NET 10 con la API ASP.NET Core recibe la descripción, pide a Bedrock (Converse API con una herramienta de esquema estricto) que devuelva partidas estructuradas, valida la salida, calcula importes con el catálogo de DynamoDB y guarda la cotización. API Gateway REST API regional con WAF y autorizador de Cognito expone los endpoints, con caché de dos niveles en servidor. Todo se despliega con CDK en C# en `us-east-2`.

## 2. Diseño por capas (Clean Architecture, ADR-0002)

Regla de dependencia: `Api` → `Application` → `Domain`, e `Infrastructure` → `Application`. Cada capa se organiza por módulo (`Cotizaciones`, `Catalogo`, `Salud`).

| Capa / proyecto | Componentes | Requisitos |
|-----------------|-------------|------------|
| Domain (`CorteLimpio.Domain`) | `Cotizaciones/`: `Cotizacion` (raíz de agregado), `Partida`, `Medida` (objeto de valor en mm), `Totales`, `EstadoPartida`, `EstadoCotizacion`, `CalculadoraCotizacion` determinista. `Catalogo/`: `Material`, `CategoriaMaterial`, `Unidad`, `Dinero`. `Comun/`: `Result<T>`, `Error`. | FR-001-02–06, P7 |
| Application (`CorteLimpio.Application`) | `Abstractions/`: `ICommandHandler`, `IQueryHandler`, puertos `ICopilotoCotizacion`, `ICotizacionRepository`, `ICatalogoRepository`, `IGeneradorId`, `IReloj`. Casos de uso: `Cotizaciones/GenerarBorrador`, `Cotizaciones/ObtenerCotizacion`, `Cotizaciones/ActualizarPartidas`, `Catalogo/ObtenerCatalogo`, cada uno con comando o consulta, handler, validador y DTO de respuesta. | FR-001-01, 07–11, NFR-001-06 |
| Infrastructure (`CorteLimpio.Infrastructure`) | `Bedrock/`: `BedrockCopilotoCotizacion` (Converse API, herramienta `registrar_partidas`, validación de esquema, un reintento, timeout de 12 s), prompt y esquema. `Persistencia/`: `DynamoCotizacionRepository`, `DynamoCatalogoRepository`, modelos y mapeadores de ítems. `Configuracion/`: opciones tipadas validadas al arranque. `Comun/`: `UlidGeneradorId`, `RelojSistema`. | FR-001-01, 04, 07, 08, 11, NFR-001-03, 05, 09 |
| Api (`CorteLimpio.Api`) | Controladores delgados por módulo (`Cotizaciones`, `Catalogo`, `Salud`), mapeo de `Result` a HTTP y al esquema `Error`, middleware de excepciones, CORS, hosting Lambda con `Amazon.Lambda.AspNetCoreServer.Hosting`. | FR-001-09, 12, NFR-001-07, 10 |
| Transversal en Application | `Behaviors/`: decoradores de registro, validación, autorización por propietario, idempotencia (comandos) y caché (consultas). Puertos `IUsuarioActual`, `ICache`, `IAuditoria`. | NFR-001-11–15 |
| Transversal en Infrastructure | `Caching/` (`HybridCache` L1 + `DynamoDbDistributedCache` L2), `Seguridad/` (usuario actual desde claims), `Auditoria/` (eventos estructurados), resiliencia (timeouts, reintentos con jitter, circuit breaker) en `Bedrock/`, Guardrails de Bedrock. | NFR-001-05, 13–16 |
| Transversal en Api | `Seguridad/` (validación JWT de Cognito, encabezados de seguridad, CORS), `Errores/` (ProblemDetails mapeado a `Error`, fallar cerrado), límite de tamaño de cuerpo. | NFR-001-07, 10, 11, 17 |
| IaC (`infra/CorteLimpio.Infra`) | `CorteLimpioStack` compuesto por constructs `Seguridad` (llave KMS con rotación, WAF regional), `Identidad` (Cognito User Pool con MFA, cliente PKCE), `Datos` (tabla principal y tabla de caché on-demand con TTL, PITR, KMS), `Copiloto` (permisos de Bedrock y Guardrail), `Api` (Lambda `dotnet10` arm64 con concurrencia reservada, REST API regional con autorizador de Cognito, validación de solicitudes, throttling, WAF asociado) y `Observabilidad` (logs cifrados de 7 días, alarmas, SNS). cdk-nag AwsSolutions. Entorno fijado a `us-east-2`. | NFR-001-01, 02, 07, 08, 09 |
| Pruebas (`tests/`) | `Domain.Tests` (cálculos y reglas), `Application.Tests` (handlers con dobles de los puertos), `Architecture.Tests` (regla de dependencia). | Todos los CA |

### Prompting y salida estructurada

- El prompt de sistema define el dominio, las unidades y la regla de no inventar datos. Los tipos, líneas, acabados y vidrios válidos se toman del catálogo y se inyectan en el prompt.
- La herramienta `registrar_partidas` define un JSON Schema con campos nulos permitidos para datos faltantes y `preguntas` por partida.
- La respuesta del modelo se valida contra el esquema. Si no cumple, se reintenta una vez y después se responde 503.
- El modelo nunca recibe ni devuelve precios.

## 3. Modelo de datos (tabla única)

| Entidad | PK | SK | Atributos principales |
|---------|----|----|------------------------|
| Cotización | `USR#<hashSub>` | `COT#<id>` | `estado`, `descripcion`, `partidas` (lista), `totales`, `creadaEn`, `actualizadaEn` |
| Material del catálogo | `CATALOGO` | `MAT#<categoria>#<clave>` | `nombre`, `categoria` (`vidrio`, `perfil`, `mano_obra`), `unidad` (`m2`, `ml`, `pieza`), `precioUnitario`, `moneda` |

Patrones de acceso: obtener cotización por usuario e ID (`GetItem` con `PK` del usuario autenticado, lo que impide leer cotizaciones ajenas), guardar cotización (`PutItem` con condición de no existencia), listar catálogo (`Query PK = CATALOGO`). Los IDs son ULID para orden temporal.

Tabla de caché separada: `PK = clave`, atributo `valor` cifrado por KMS, `expiraEn` como TTL nativo. La idempotencia usa la misma tabla con prefijo `idem:`.

## 4. Contrato

[contracts/openapi.yaml](contracts/openapi.yaml), versión 0.2.1 (0.2.0 agrega seguridad Cognito, 401, 422, 429 e `Idempotency-Key`; 0.2.1 declara el 409 `IDEMPOTENCIA_EN_CONFLICTO` de `POST /v1/cotizaciones/borradores`). El frontend consume una copia sincronizada de este archivo.

## 5. Constitution Check

| Principio | Cumple | Evidencia |
|-----------|--------|-----------|
| P1 Cero secretos | ✅ | Configuración en SSM Parameter Store creada por CDK (ADR-0011); sin llaves. NFR-001-03. |
| P2 Todo en AWS | ✅ | Bedrock, Lambda, API Gateway, DynamoDB. |
| P3 Serverless pago por uso | ✅ | Sin VPC, NAT, caché ni bases provisionadas. NFR-001-02. |
| P4 Región us-east-2 | ✅ | `Env` del stack fijado a `us-east-2`. NFR-001-01. |
| P5 IaC con CDK | ✅ | `infra/` en C#. |
| P6 Spec antes que código | ✅ | Esta spec y plan preceden a las tareas. |
| P7 La IA propone, el sistema calcula | ✅ | `CalculadoraCotizacion` determinista; el modelo no ve precios. |
| P8 Commits pequeños | ✅ | Una tarea por commit en `tasks.md`. |
| P9 Contrato primero | ✅ | `openapi.yaml` definido antes de implementar. |
| P10 Simplicidad | ✅ | Una Lambda y una tabla de datos más una de caché. |
| P11 Clean Architecture | ✅ | Cuatro capas con regla de dependencia verificada por `Architecture.Tests`; módulos por funcionalidad. |
| P12 Calidad ≥ 90 % | ✅ | Pruebas unitarias, de integración, de CDK, de arquitectura y de smoke; umbrales en `scripts/calidad.ps1` (ADR-0004). |
| P13 Seguridad fintech | ✅ | Matriz OWASP en 5.1 y controles del ADR-0003. |
| P14 Escalable y caché | ✅ | Lambda sin estado, DynamoDB on-demand, `HybridCache` de dos niveles (ADR-0005). |

## 5.1 Matriz OWASP Top 10:2025

| Riesgo | Control en esta spec |
|--------|----------------------|
| A01 Broken Access Control | Autorizador de Cognito, `PK` por usuario, 404 en recursos ajenos (NFR-001-11, 12), CORS en lista blanca. |
| A02 Security Misconfiguration | cdk-nag, encabezados de seguridad, sin OpenAPI público fuera de desarrollo, TLS 1.2+. |
| A03 Software Supply Chain Failures | Versiones centralizadas con lock files, escaneo de vulnerabilidades y SBOM (NFR-T-14). |
| A04 Cryptographic Failures | KMS del cliente con rotación en tablas, caché y logs. |
| A05 Injection | Validación en API Gateway y Application, rechazo de campos desconocidos, Guardrails contra inyección de prompt (NFR-001-16). |
| A06 Insecure Design | La IA no calcula precios (P7), cuotas, idempotencia, límites de tokens. |
| A07 Authentication Failures | Cognito con MFA y PKCE, validación completa del JWT (NFR-001-11). |
| A08 Software or Data Integrity Failures | Validación de la salida del modelo contra esquema; escritura condicional en DynamoDB. |
| A09 Security Logging and Alerting Failures | Logs estructurados sin datos personales, auditoría y alarmas (NFR-001-09). |
| A10 Mishandling of Exceptional Conditions | Fallar cerrado, timeouts, circuit breaker, 503 controlado (NFR-001-05). |

Riesgos LLM cubiertos: LLM01 inyección de prompt (Guardrails y esquema), LLM02 divulgación de información (sin datos personales al modelo), LLM05 manejo inseguro de la salida (validación y mapeo), LLM06 agencia excesiva (sin herramientas con efectos), LLM10 consumo sin límites (cuotas y límites de tokens).

## 6. Riesgos y mitigaciones

| Riesgo | Impacto | Mitigación |
|--------|---------|------------|
| Acceso al modelo de Bedrock no habilitado en `us-east-2` | Alto | Habilitarlo el primer día; el modelo es configurable para cambiar a otro disponible o a un perfil de inferencia cruzada. |
| El modelo devuelve JSON inválido o inventa medidas | Alto | Tool use con esquema estricto, validación, un reintento y regla explícita de dejar nulos; CA-001-02 lo prueba. |
| Arranque en frío de .NET en Lambda | Medio | arm64, 1024 MB, ReadyToRun; aceptable para demo. |
| Latencia de Bedrock mayor a la esperada | Medio | Timeout de 12 s, límite de 2000 caracteres y máximo de tokens acotado. |
| Alcance de seguridad y umbral de mutación del 90 % frente al plazo | Alto | Construir el flujo de borrador de punta a punta primero, con pruebas desde la primera tarea; no posponer pruebas. |
| Configuración de Cognito y WAF más lenta de lo previsto | Medio | Constructs de CDK dedicados y pruebas de plantilla desde el inicio. |
| Caché sirviendo datos de otro usuario | Alto | Claves con hash del usuario y pruebas de aislamiento (CA-001-15, CA-001-17). |
| Costo inesperado | Bajo | Solo servicios de pago por uso, retención corta de logs, AWS Budgets. |
| Plazo corto (entrega 14 de diciembre) | Alto | Orden de tareas que deja una demo funcional temprano (salud, catálogo, borrador) antes de edición. |
