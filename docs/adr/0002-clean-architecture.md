# ADR-0002: Clean Architecture en el backend

- **Estado:** Aceptado
- **Fecha:** 2026-12-12
- **Modifica la constitución:** sí, agrega el principio P11.

## Contexto

El proyecto debe crecer con nuevos módulos (autenticación, optimización de cortes, PDF, catálogo) sin reescribir lo existente, y debe poder pasar de una Lambda a varias si la carga lo pide. Un proyecto ASP.NET Core único mezcla dominio, IA, persistencia y HTTP, y vuelve costoso cambiar cualquiera de ellos.

## Decisión

Se adopta Clean Architecture con cuatro capas en proyectos separados y la regla de dependencia apuntando hacia adentro.

```
Api ─────────────► Application ──► Domain
 │                     ▲
 └──► Infrastructure ──┘
```

| Proyecto | Responsabilidad | Puede depender de | Prohibido |
|----------|-----------------|-------------------|-----------|
| `CorteLimpio.Domain` | Entidades, objetos de valor, reglas y cálculos deterministas (por ejemplo `CalculadoraCotizacion`), errores de dominio. | Nada | AWS SDK, ASP.NET Core, Application, Infrastructure |
| `CorteLimpio.Application` | Casos de uso (comandos y consultas con su handler), puertos (`ICopilotoCotizacion`, `ICotizacionRepository`, `ICatalogoRepository`, `IReloj`), DTOs, validación, patrón `Result`. | Domain | AWS SDK, ASP.NET Core, Infrastructure |
| `CorteLimpio.Infrastructure` | Adaptadores: Bedrock (Converse API), DynamoDB, opciones de configuración, reloj del sistema. | Application, Domain | Api |
| `CorteLimpio.Api` | Raíz de composición: controladores delgados, mapeo de `Result` a HTTP y al esquema `Error`, middleware, hosting en Lambda. | Application, Infrastructure | Lógica de negocio |
| `infra/CorteLimpio.Infra` | AWS CDK en C#. Un construct por responsabilidad (`Datos`, `Copiloto`, `ApiHttp`) compuesto en `CorteLimpioStack`. | Amazon.CDK | Código de la aplicación |

### Organización dentro de cada capa

Por módulo funcional (vertical slices dentro de las capas), para que una funcionalidad nueva sea una carpeta nueva y no cambios dispersos:

```
src/CorteLimpio.Domain/Cotizaciones/          Cotizacion, Partida, Totales, CalculadoraCotizacion
src/CorteLimpio.Domain/Catalogo/              Material, Categoria, Unidad
src/CorteLimpio.Domain/Comun/                 Result, Error
src/CorteLimpio.Application/Abstractions/     Puertos y contrato de handlers
src/CorteLimpio.Application/Cotizaciones/GenerarBorrador/
src/CorteLimpio.Application/Cotizaciones/ObtenerCotizacion/
src/CorteLimpio.Application/Cotizaciones/ActualizarPartidas/
src/CorteLimpio.Application/Catalogo/ObtenerCatalogo/
src/CorteLimpio.Infrastructure/Bedrock/
src/CorteLimpio.Infrastructure/Persistencia/
src/CorteLimpio.Infrastructure/Configuracion/
src/CorteLimpio.Api/Endpoints/  (o Controllers/) por módulo
```

### Convenciones

- Casos de uso como `ICommandHandler<TCommand, TResult>` e `IQueryHandler<TQuery, TResult>` propios, registrados por DI. No se usa MediatR para evitar dependencias y licencias de terceros.
- Errores esperados como `Result<T>` con `Error(codigo, mensaje)`; las excepciones quedan para fallas inesperadas.
- Cada capa expone `AddDomain`/`AddApplication`/`AddInfrastructure` como único punto de registro.
- Los modelos de persistencia de DynamoDB viven en Infrastructure y se mapean a entidades; el dominio no conoce atributos ni claves de DynamoDB.
- El prompt y el JSON Schema del copiloto viven en Infrastructure; Application solo ve `ICopilotoCotizacion.InterpretarAsync`.
- Gestión central de paquetes (`Directory.Packages.props`) y reglas comunes (`Directory.Build.props`, advertencias como error).

### Cumplimiento automático

`tests/CorteLimpio.Architecture.Tests` valida con NetArchTest que Domain no depende de nada externo, que Application no depende de Infrastructure, Api, AWS ni ASP.NET Core, y que Infrastructure no depende de Api. Romper la regla rompe la compilación de pruebas.

### Escalabilidad

- Hoy: una Lambda con la Api completa (ADR-0001).
- Mañana: como los casos de uso no dependen del host, cada módulo puede publicarse en su propia Lambda (por ejemplo, `GenerarBorrador` con más memoria y timeout) o procesarse en segundo plano con SQS, solo agregando un host nuevo y un construct de CDK, sin tocar Domain ni Application.
- Cambiar de modelo o proveedor dentro de Bedrock, o de DynamoDB a otro almacén, afecta solo a Infrastructure.

## Alternativas consideradas

- **Proyecto único por carpetas:** más rápido al inicio, pero la regla de dependencia no se puede verificar y se erosiona.
- **Arquitectura hexagonal pura con más proyectos (un proyecto por adaptador):** más aislamiento, pero demasiada ceremonia para el plazo del hackatón. Se puede llegar a ella dividiendo Infrastructure.
- **Microservicios por módulo desde el inicio:** costo operativo y de despliegue injustificado para el MVP.

## Consecuencias

- Positivas: módulos nuevos sin tocar los existentes, dominio probado sin AWS, infraestructura intercambiable, camino claro para dividir Lambdas.
- Negativas: más proyectos y algo más de código de mapeo.
- Acciones: el plan y las tareas de la spec 001 se reorganizan por capa; `AGENTS.md` incorpora la regla de dependencia; la constitución agrega P11.
