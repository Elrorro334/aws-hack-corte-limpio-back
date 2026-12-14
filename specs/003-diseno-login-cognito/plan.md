# Plan 003: Diseño del inicio de sesión de Cognito

- **Spec:** [spec.md](spec.md)
- **Estado:** Implementado y desplegado; T-013 manual pendiente. Este plan describe el cambio de marca previo al MFA opcional del PR #37.

## 1. Resumen técnico

El construct `Identidad` del back cambia el dominio a managed login y agrega un `CfnManagedLoginBranding` para el cliente web, con un `Settings` JSON y el logo incrustados en el ensamblado de infraestructura. El front agrega `lang=es` a la URL de autorización. Se hace en dos entregas al back, porque el documento `Settings` completo se obtiene de Cognito después de la primera.

## 2. Diseño por capas

| Capa | Componentes | Requisitos |
|------|-------------|------------|
| IaC (back) | `infra/CorteLimpio.Infra/Constructos/Identidad.cs`: `ManagedLoginVersion` del dominio y `CfnManagedLoginBranding` | FR-003-01, FR-003-02 |
| IaC (back) | `infra/CorteLimpio.Infra/Recursos/managed-login-settings.json` y `infra/CorteLimpio.Infra/Recursos/logo-corte-limpio.png` como `EmbeddedResource` | FR-003-03, FR-003-04, NFR-003-05 |
| IaC (back) | `infra/CorteLimpio.Infra/RecursosIncrustados.cs`: lee bytes y JSON incrustados | NFR-003-05 |
| Pruebas (back) | `tests/CorteLimpio.Infra.Tests/CorteLimpioStackTests.cs` y una prueba nueva de `RecursosIncrustados` | CA-003-01 a CA-003-04, CA-003-08 |
| BFF (front) | `src/server/auth/cognito.ts`, función que arma `/oauth2/authorize` | FR-003-05 |
| Pruebas (front) | `src/server/auth/auth.test.ts` | CA-003-05 |

### 2.1 Cambios en `Identidad.cs` (back)

El dominio solo agrega una propiedad:

```csharp
Dominio = UserPool.AddDomain("Dominio", new UserPoolDomainOptions
{
    CognitoDomain = new CognitoDomainOptions { DomainPrefix = prefijo },
    ManagedLoginVersion = ManagedLoginVersion.NEWER_MANAGED_LOGIN
});
```

El estilo de marca se agrega después del dominio y depende de él:

```csharp
Marca = new CfnManagedLoginBranding(this, "Marca", new CfnManagedLoginBrandingProps
{
    UserPoolId = UserPool.UserPoolId,
    ClientId = Cliente.UserPoolClientId,
    UseCognitoProvidedValues = false,
    Settings = RecursosIncrustados.Json("managed-login-settings.json"),
    Assets = new object[]
    {
        new CfnManagedLoginBranding.AssetTypeProperty
        {
            Category = "FORM_LOGO",
            ColorMode = "LIGHT",
            Extension = "PNG",
            Bytes = Convert.ToBase64String(RecursosIncrustados.Bytes("logo-corte-limpio.png"))
        }
    }
});
Marca.Node.AddDependency(Dominio);
```

`Marca` se expone como propiedad pública `CfnManagedLoginBranding Marca { get; }`, igual que `UserPool`, `Cliente` y `Dominio`.

### 2.2 `RecursosIncrustados` (back)

- Clase `public static` en `infra/CorteLimpio.Infra/`, igual que `ContextoCdk` (el proyecto no usa `InternalsVisibleTo`). Las pruebas la usan directamente; no se duplica la lectura en las pruebas.
- `Bytes(string nombre)`: lee `Assembly.GetExecutingAssembly().GetManifestResourceStream(...)` y lanza `InvalidOperationException` si el recurso no existe.
- `Json(string nombre)`: parsea el JSON y lo convierte a tipos que JSII sabe serializar: `Dictionary<string, object>`, `object[]`, `string`, `double`, `bool`. No se pasa un `JsonElement` ni un `JsonNode` a CDK: JSII no los serializa.
- Los nombres de recurso del manifiesto dependen del `LogicalName`. En el `.csproj` se declara así para que el nombre sea estable:

```xml
<ItemGroup>
  <EmbeddedResource Include="Recursos\managed-login-settings.json" LogicalName="managed-login-settings.json" />
  <EmbeddedResource Include="Recursos\logo-corte-limpio.png" LogicalName="logo-corte-limpio.png" />
</ItemGroup>
```

### 2.3 Documento `Settings` (back)

El esquema de `Settings` es largo y no está documentado campo por campo. Para no inventar claves, se obtiene de Cognito:

1. **Entrega A:** el dominio pasa a versión 2 y el `CfnManagedLoginBranding` se despliega con `UseCognitoProvidedValues = true`, sin `Settings` ni `Assets` (Cognito exige omitirlos en ese caso). Con eso el login ya funciona con managed login y el estilo por defecto.
2. **Exportación:** quien tenga acceso a AWS corre, con los IDs que dan las salidas del stack:

   ```powershell
   aws cognito-idp describe-managed-login-branding-by-client --user-pool-id <CognitoUserPoolId> --client-id <CognitoClientId> --return-merged-resources --region us-east-2 --query "ManagedLoginBranding.Settings" --output json
   ```

   y guarda la salida tal cual en `infra/CorteLimpio.Infra/Recursos/managed-login-settings.json`.
3. **Entrega B:** se editan en ese JSON solo los valores de color de FR-003-03 y el esquema de color claro, conservando el formato que trae el archivo (los colores vienen como `RRGGBBAA` en hexadecimal, sin `#`; por ejemplo `2563ebff`). Después se cambia a `UseCognitoProvidedValues = false` con `Settings` y `Assets`.

Mapa de colores (FR-003-03). Las claves exactas se buscan en el JSON exportado; si una clave de la tabla no existe tal cual, se usa la equivalente del archivo y se anota en el PR:

| Elemento | Valor |
|----------|-------|
| Botón primario, fondo | `2563ebff` |
| Botón primario, fondo en hover | `1d4ed8ff` |
| Botón primario, texto | `ffffffff` |
| Fondo de página | `f8fafcff` |
| Fondo del formulario | `ffffffff` |
| Bordes del formulario y de los campos | `e2e8f0ff` |
| Texto principal | `0f172aff` |
| Texto secundario y descripciones | `475569ff` |
| Enlaces | `2563ebff` |
| Mensajes de error | `dc2626ff` |
| Esquema de color | claro (`LIGHT`) |

Solo se editan valores en modo claro; los bloques de modo oscuro se dejan como vienen.

### 2.4 Front

En la función que arma la URL de `/oauth2/authorize` se agrega `lang: "es"` al `URLSearchParams`. No se toca ningún otro parámetro ni el flujo PKCE. La prueba existente de la URL se amplía para exigir `lang=es`.

## 3. Modelo de datos

Sin cambios.

## 4. Contrato

Sin cambios en `contracts/openapi.yaml`.

## 5. Constitution Check

| Principio | Cumple | Evidencia |
|-----------|--------|-----------|
| P1 Cero secretos | ✅ | Solo colores y un logo público. |
| P2 Todo en AWS | ✅ | Managed login de Cognito. |
| P3 Serverless pago por uso | ✅ | Incluido en el plan Essentials; sin costo por hora. |
| P4 Región us-east-2 | ✅ | Mismo User Pool. |
| P5 IaC con CDK | ✅ | Todo en `Identidad.cs`; nada en consola. |
| P6 Spec antes que código | ✅ | Esta spec. |
| P7 La IA propone, el sistema calcula | ✅ | No aplica. |
| P8 Commits pequeños | ✅ | Una tarea por commit. |
| P9 Contrato primero | ✅ | Sin cambios de contrato. |
| P10 Simplicidad | ✅ | Un recurso nuevo y un parámetro. |
| P11 Clean Architecture | ✅ | Solo IaC y BFF. |
| P12 Calidad ≥ 90 % | ✅ | Pruebas de plantilla, de recursos incrustados y del BFF. |
| P13 Seguridad fintech / OWASP | ✅ | No cambia MFA, contraseñas, OAuth ni tokens. |
| P14 Escalable y caché en servidor | ✅ | No aplica. |

## 5.1 Matriz OWASP Top 10:2025

| Riesgo | Control en esta spec |
|--------|----------------------|
| A01 Broken Access Control | Sin cambios en autorizaciones ni en el authorizer. |
| A02 Security Misconfiguration | Solo CDK; el `cdk diff` debe mostrar que el User Pool y el cliente no cambian. |
| A03 Software Supply Chain Failures | Sin dependencias nuevas. |
| A04 Cryptographic Failures | Sin cambios. |
| A05 Injection | Sin CSS ni HTML libre: solo valores de color en el `Settings`. |
| A06 Insecure Design | El flujo sigue siendo Authorization Code + PKCE. |
| A07 Authentication Failures | MFA TOTP obligatorio y política de contraseñas intactos; CA-003-07 prueba el flujo completo. |
| A08 Software or Data Integrity Failures | `Settings` y logo versionados en el repo e incrustados en el ensamblado. |
| A09 Security Logging and Alerting Failures | Sin cambios. |
| A10 Mishandling of Exceptional Conditions | Si falta un recurso incrustado, la síntesis falla con error claro. |

Nota histórica: este plan describe el rediseño de marca anterior al PR #37. La mención de MFA TOTP obligatorio refleja el estado de aquel momento; el ADR-0015 lo reemplazó parcialmente por MFA TOTP opcional. La prueba manual de login T-013 sigue pendiente.

## 6. Riesgos y mitigaciones

| Riesgo | Impacto | Mitigación |
|--------|---------|------------|
| El cambio de versión del dominio reemplaza el dominio | Alto | `cdk diff` obligatorio con contextos de producción antes del PR; si dice reemplazo, se detiene (NFR-003-02). |
| `Settings` con claves inventadas rechazado por Cognito | Medio | Se parte del JSON exportado de Cognito (entrega A). |
| JSII no serializa el `Settings` | Medio | `RecursosIncrustados.Json` convierte a diccionarios y arreglos; prueba que lo verifica. |
| La plantilla crece con el logo en Base64 | Bajo | El logo pesa 85 KB; CA-003-08 vigila el límite de 1 MB. |
| El login se rompe a mitad del hackathon | Alto | Se despliega fuera de una demo y se verifica CA-003-07 justo después. |
