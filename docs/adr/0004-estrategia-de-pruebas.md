# ADR-0004: Estrategia de pruebas y umbrales de calidad

- **Estado:** Aceptado
- **Fecha:** 2026-12-12
- **Modifica la constitución:** sí, agrega P12.

## Contexto

Se exige una cobertura mínima de 90 % con pruebas unitarias, de integración, de mutación y de smoke. La cobertura de líneas sola no garantiza que las pruebas detecten errores; por eso se suma la prueba de mutación.

## Decisión

### Tipos de prueba

| Tipo | Proyecto | Alcance | Herramientas |
|------|----------|---------|--------------|
| Unitarias | `CorteLimpio.Domain.Tests`, `CorteLimpio.Application.Tests`, `CorteLimpio.Infrastructure.Tests` | Reglas y cálculos del dominio; handlers y decoradores con dobles de los puertos; adaptadores con clientes de AWS simulados. | xUnit v3 |
| Integración | `CorteLimpio.Api.IntegrationTests` | Api completa en memoria con `WebApplicationFactory`, autenticación de prueba, DynamoDB Local y Bedrock simulado en el borde del SDK. | xUnit v3, Microsoft.AspNetCore.Mvc.Testing |
| Infraestructura | `CorteLimpio.Infra.Tests` | Plantilla sintetizada: recursos, permisos, cifrado, región y reglas de cdk-nag. | Amazon.CDK.Assertions, cdk-nag |
| Arquitectura | `CorteLimpio.Architecture.Tests` | Regla de dependencia de Clean Architecture. | NetArchTest |
| Mutación | Sobre los proyectos de pruebas unitarias e integración | Calidad real de las aserciones. | Stryker.NET (`stryker-config.json`) |
| Smoke | `CorteLimpio.Smoke.Tests` | Rutas críticas contra el entorno desplegado (`SMOKE_BASE_URL`); se omiten si la variable no existe. | xUnit v3 |

### Umbrales

| Métrica | Mínimo | Cómo se mide |
|---------|--------|--------------|
| Cobertura de líneas | 90 % | coverlet.MTP (Cobertura) combinado con ReportGenerator `minimumCoverageThresholds`. |
| Cobertura de ramas | 90 % | Igual que líneas. |
| Puntaje de mutación | 90 % | Stryker.NET con `break: 90`. |
| Smoke | 100 % en verde | Después de cada `cdk deploy`. |

Exclusiones permitidas: solo código generado y la raíz de composición del host de Lambda, declaradas con `[ExcludeFromCodeCoverage(Justification = "...")]`. Toda exclusión se revisa en el PR.

### Ejecución

```powershell
pwsh scripts/calidad.ps1
```

El script ejecuta todas las pruebas con cobertura, falla si líneas o ramas quedan por debajo de 90 % y después corre Stryker con corte en 90 %. `-SinMutacion` sirve para ciclos locales rápidos; el umbral completo se exige antes de integrar.

### Convenciones

- Nombres de prueba `Metodo_Escenario_Resultado` en español.
- Patrón Arrange-Act-Assert y una razón de fallo por prueba.
- Cada criterio de aceptación `CA-NNN-nn` tiene al menos una prueba que lo nombra.
- Las pruebas de integración no llaman a AWS real; solo las de smoke tocan el entorno desplegado.

## Alternativas consideradas

- **Solo cobertura de líneas:** fácil de inflar con pruebas sin aserciones.
- **Pruebas de integración contra AWS real:** lentas, con costo y frágiles; se reservan para smoke.

## Consecuencias

- Positivas: calidad medible y verificable en cada cambio.
- Negativas: la mutación al 90 % es exigente y alarga la ejecución; se ejecuta por proyecto y con concurrencia.
- Acciones: tareas de pruebas en cada fase de la spec 001; pipeline de CI que ejecute `scripts/calidad.ps1`, gitleaks y CodeQL.
