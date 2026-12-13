# Plan 001: Copiloto de cotización

- **Spec:** [spec.md](spec.md)
- **Estado:** Borrador

## 1. Resumen técnico

Solución en Clean Architecture (ADR-0002). Una Lambda .NET 10 con la API ASP.NET Core recibe la descripción, pide a Bedrock (Converse API con una herramienta de esquema estricto) que devuelva partidas estructuradas, valida la salida, calcula importes con el catálogo de DynamoDB y guarda la cotización. API Gateway HTTP API expone los endpoints. Todo se despliega con CDK en C# en `us-east-2`.

## 2. Diseño por capas (Clean Architecture, ADR-0002)

Regla de dependencia: `Api` → `Application` → `Domain`, e `Infrastructure` → `Application`. Cada capa se organiza por módulo (`Cotizaciones`, `Catalogo`, `Salud`).

| Capa / proyecto | Componentes | Requisitos |
|-----------------|-------------|------------|
| Domain (`CorteLimpio.Domain`) | `Cotizaciones/`: `Cotizacion` (raíz de agregado), `Partida`, `Medida` (objeto de valor en mm), `Totales`, `EstadoPartida`, `EstadoCotizacion`, `CalculadoraCotizacion` determinista. `Catalogo/`: `Material`, `CategoriaMaterial`, `Unidad`, `Dinero`. `Comun/`: `Result<T>`, `Error`. | FR-001-02–06, P7 |
| Application (`CorteLimpio.Application`) | `Abstractions/`: `ICommandHandler`, `IQueryHandler`, puertos `ICopilotoCotizacion`, `ICotizacionRepository`, `ICatalogoRepository`, `IGeneradorId`, `IReloj`. Casos de uso: `Cotizaciones/GenerarBorrador`, `Cotizaciones/ObtenerCotizacion`, `Cotizaciones/ActualizarPartidas`, `Catalogo/ObtenerCatalogo`, cada uno con comando o consulta, handler, validador y DTO de respuesta. | FR-001-01, 07–11, NFR-001-06 |
| Infrastructure (`CorteLimpio.Infrastructure`) | `Bedrock/`: `BedrockCopilotoCotizacion` (Converse API, herramienta `registrar_partidas`, validación de esquema, un reintento, timeout de 12 s), prompt y esquema. `Persistencia/`: `DynamoCotizacionRepository`, `DynamoCatalogoRepository`, modelos y mapeadores de ítems. `Configuracion/`: opciones tipadas validadas al arranque. `Comun/`: `UlidGeneradorId`, `RelojSistema`. | FR-001-01, 04, 07, 08, 11, NFR-001-03, 05, 09 |
| Api (`CorteLimpio.Api`) | Controladores delgados por módulo (`Cotizaciones`, `Catalogo`, `Salud`), mapeo de `Result` a HTTP y al esquema `Error`, middleware de excepciones, CORS, hosting Lambda con `Amazon.Lambda.AspNetCoreServer.Hosting`. | FR-001-09, 12, NFR-001-07, 10 |
| IaC (`infra/CorteLimpio.Infra`) | `CorteLimpioStack` compuesto por constructs `Datos` (tabla on-demand), `Copiloto` (permisos de Bedrock) y `ApiHttp` (Lambda `dotnet10` arm64, HTTP API, CORS, throttling, logs de 7 días). Entorno fijado a `us-east-2`. | NFR-001-01, 02, 07, 08, 09 |
| Pruebas (`tests/`) | `Domain.Tests` (cálculos y reglas), `Application.Tests` (handlers con dobles de los puertos), `Architecture.Tests` (regla de dependencia). | Todos los CA |

### Prompting y salida estructurada

- El prompt de sistema define el dominio, las unidades y la regla de no inventar datos. Los tipos, líneas, acabados y vidrios válidos se toman del catálogo y se inyectan en el prompt.
- La herramienta `registrar_partidas` define un JSON Schema con campos nulos permitidos para datos faltantes y `preguntas` por partida.
- La respuesta del modelo se valida contra el esquema. Si no cumple, se reintenta una vez y después se responde 503.
- El modelo nunca recibe ni devuelve precios.

## 3. Modelo de datos (tabla única)

| Entidad | PK | SK | Atributos principales |
|---------|----|----|------------------------|
| Cotización | `COT#<id>` | `META` | `estado`, `descripcion`, `partidas` (lista), `totales`, `creadaEn`, `actualizadaEn` |
| Material del catálogo | `CATALOGO` | `MAT#<categoria>#<clave>` | `nombre`, `categoria` (`vidrio`, `perfil`, `mano_obra`), `unidad` (`m2`, `ml`, `pieza`), `precioUnitario`, `moneda` |

Patrones de acceso: obtener cotización por ID (`GetItem`), guardar cotización (`PutItem`), listar catálogo (`Query PK = CATALOGO`). Los IDs son ULID para orden temporal.

## 4. Contrato

[contracts/openapi.yaml](contracts/openapi.yaml), versión 0.1.0. El frontend consume una copia sincronizada de este archivo.

## 5. Constitution Check

| Principio | Cumple | Evidencia |
|-----------|--------|-----------|
| P1 Cero secretos | ✅ | Configuración por variables de entorno en CDK; sin llaves. NFR-001-03. |
| P2 Todo en AWS | ✅ | Bedrock, Lambda, API Gateway, DynamoDB. |
| P3 Serverless pago por uso | ✅ | Sin VPC, NAT, caché ni bases provisionadas. NFR-001-02. |
| P4 Región us-east-2 | ✅ | `Env` del stack fijado a `us-east-2`. NFR-001-01. |
| P5 IaC con CDK | ✅ | `infra/` en C#. |
| P6 Spec antes que código | ✅ | Esta spec y plan preceden a las tareas. |
| P7 La IA propone, el sistema calcula | ✅ | `CalculadoraCotizacion` determinista; el modelo no ve precios. |
| P8 Commits pequeños | ✅ | Una tarea por commit en `tasks.md`. |
| P9 Contrato primero | ✅ | `openapi.yaml` definido antes de implementar. |
| P10 Simplicidad | ✅ | Una Lambda, una tabla, sin autenticación en el MVP. |
| P11 Clean Architecture | ✅ | Cuatro capas con regla de dependencia verificada por `Architecture.Tests`; módulos por funcionalidad. |

## 6. Riesgos y mitigaciones

| Riesgo | Impacto | Mitigación |
|--------|---------|------------|
| Acceso al modelo de Bedrock no habilitado en `us-east-2` | Alto | Habilitarlo el primer día; el modelo es configurable para cambiar a otro disponible o a un perfil de inferencia cruzada. |
| El modelo devuelve JSON inválido o inventa medidas | Alto | Tool use con esquema estricto, validación, un reintento y regla explícita de dejar nulos; CA-001-02 lo prueba. |
| Arranque en frío de .NET en Lambda | Medio | arm64, 1024 MB, ReadyToRun; aceptable para demo. |
| Latencia de Bedrock mayor a la esperada | Medio | Timeout de 12 s, límite de 2000 caracteres y máximo de tokens acotado. |
| Endpoint público sin autenticación | Medio | Throttling por etapa, CORS restringido, presupuesto de AWS con alerta. |
| Costo inesperado | Bajo | Solo servicios de pago por uso, retención corta de logs, AWS Budgets. |
| Plazo corto (entrega 14 de diciembre) | Alto | Orden de tareas que deja una demo funcional temprano (salud, catálogo, borrador) antes de edición. |
