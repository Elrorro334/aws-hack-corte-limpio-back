# Plan 001: Copiloto de cotización

- **Spec:** [spec.md](spec.md)
- **Estado:** Borrador

## 1. Resumen técnico

Una Lambda .NET 10 con la API ASP.NET Core recibe la descripción, pide a Bedrock (Converse API con una herramienta de esquema estricto) que devuelva partidas estructuradas, valida la salida, calcula importes con el catálogo de DynamoDB y guarda la cotización. API Gateway HTTP API expone los endpoints. Todo se despliega con CDK en C# en `us-east-2`.

## 2. Diseño por capas

| Capa | Componentes | Requisitos |
|------|-------------|------------|
| API | `CotizacionesController` (`POST /v1/cotizaciones/borradores`, `GET /v1/cotizaciones/{id}`, `PUT /v1/cotizaciones/{id}/partidas`), `CatalogoController` (`GET /v1/catalogo`), `SaludController` (`GET /v1/salud`), middleware de errores con esquema `Error`, validación de entrada. | FR-001-01, 07–12, NFR-001-05, 06, 10 |
| Aplicación | `GenerarBorradorHandler`, `ObtenerCotizacionHandler`, `ActualizarPartidasHandler`. Orquestan copiloto, cálculo y repositorio. | FR-001-01, 07, 08, 10 |
| Dominio | `Cotizacion`, `Partida`, `Totales`, `EstadoPartida` (`completa`, `incompleta`, `sin_precio`). `CalculadoraCotizacion` determinista: normaliza medidas, calcula área, metros lineales, importes, IVA y total. | FR-001-02–06, P7 |
| Infraestructura | `BedrockCopiloto` (Converse API, `toolChoice` forzado a la herramienta `registrar_partidas`, timeout 12 s), `DynamoCotizacionRepository`, `DynamoCatalogoRepository`, opciones tipadas desde variables de entorno. | FR-001-01, 04, 07, NFR-001-03, 05 |
| IaC | `infra/CorteLimpio.Infra`: `CorteLimpioStack` con tabla DynamoDB on-demand, Lambda `dotnet10` (arm64), HTTP API con CORS y throttling, log group de 7 días, rol con permisos mínimos. Entorno fijado a `us-east-2`. | NFR-001-01, 02, 07, 08, 09 |
| Semilla | Script o comando de CDK que carga el catálogo de ejemplo en la tabla. | FR-001-11 |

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
