# Tareas 003: Diseño del inicio de sesión de Cognito

- **Spec:** [spec.md](spec.md) · **Plan:** [plan.md](plan.md)

Reglas: una tarea es atómica (cabe en un commit), referencia al menos un requisito y define su verificación. Se ejecutan en orden salvo las marcadas `[P]` (paralelizables).

Ramas: en el back `feature/003-diseno-login-cognito` (entrega A) y `feature/003-estilo-login-cognito` (entrega B), cada una desde `main` actualizado; en el front `feature/003-login-en-espanol`. Solo `main` despliega. Ninguna rama crea recursos en AWS.

## Entrega A (back): managed login con el estilo por defecto

| ID | Tarea | Requisitos | Verificación | Estado |
|----|-------|------------|--------------|--------|
| T-001 | En `Identidad.cs`, poner `ManagedLoginVersion = ManagedLoginVersion.NEWER_MANAGED_LOGIN` en el dominio. | FR-003-01 | Prueba: el `AWS::Cognito::UserPoolDomain` tiene `ManagedLoginVersion` igual a `2`. | ☑ |
| T-002 | En `Identidad.cs`, agregar `CfnManagedLoginBranding` `Marca` con `UserPoolId`, `ClientId`, `UseCognitoProvidedValues = true`, sin `Settings` ni `Assets`, que dependa del dominio; exponer `Marca`. Agregar `"AWS::Cognito::ManagedLoginBranding"` a `TiposPermitidos` en `CorteLimpioStackTests`. | FR-003-02 | Pruebas: un solo `ManagedLoginBranding`; `UserPoolId` y `ClientId` con `Ref` al User Pool y al cliente; `DependsOn` incluye el dominio; las pruebas existentes de User Pool, cliente y dominio siguen sin cambios. | ☑ |
| T-003 | Correr `cdk diff CorteLimpioStack` con los contextos de producción (ver `docs/ci-cd.md`) y pegar el resultado en el PR. | NFR-003-02, NFR-003-03 | El diff solo muestra `[~] UserPoolDomain` sin reemplazo y `[+] ManagedLoginBranding`. Si hay reemplazo o cambia el User Pool o el cliente, se detiene y se reporta. | ☑ |
| T-004 | `scripts/calidad.ps1` en verde y PR a `main`. Tras el merge, verificar que el despliegue y el smoke pasan. | NFR-003-01 | CI en verde; despliegue en verde; la página de login abre con managed login. | ☑ |
| T-005 | Exportar el `Settings` con el comando del plan (2.3) y guardarlo sin editar en `infra/CorteLimpio.Infra/Recursos/managed-login-settings.json`. | FR-003-02 | El archivo es JSON válido y es exactamente la salida de Cognito. | ☑ |

## Entrega B (back): estilo de Corte Limpio

| ID | Tarea | Requisitos | Verificación | Estado |
|----|-------|------------|--------------|--------|
| T-006 | Copiar `public/logo-corte-limpio.png` del front a `infra/CorteLimpio.Infra/Recursos/logo-corte-limpio.png` y declarar los dos archivos como `EmbeddedResource` con `LogicalName` en el `.csproj`. | FR-003-04, NFR-003-05 | El logo pesa 85 641 bytes y el ensamblado expone ambos recursos. | ☑ |
| T-007 | Crear `RecursosIncrustados` con `Bytes` y `Json` (plan 2.2). | NFR-003-05 | Pruebas: `Bytes` devuelve los bytes del logo; `Json` devuelve `Dictionary<string, object>` con arreglos como `object[]`, números como `double` y booleanos; un nombre inexistente lanza `InvalidOperationException`. | ☑ |
| T-008 | Editar en `managed-login-settings.json` solo los colores de FR-003-03 y el esquema claro (plan 2.3). | FR-003-03 | Prueba: lee el JSON incrustado y comprueba cada color de la tabla del plan y el esquema claro. | ☑ |
| T-009 | Cambiar `Marca` a `UseCognitoProvidedValues = false` con `Settings = RecursosIncrustados.Json(...)` y el asset `FORM_LOGO` / `LIGHT` / `PNG`. | FR-003-02, FR-003-04 | Pruebas: `UseCognitoProvidedValues` es `false`; `Settings` de la plantilla es igual al JSON incrustado; hay un solo asset con esas tres propiedades y `Bytes` igual al Base64 del logo. | ☑ |
| T-010 | Prueba de tamaño: la plantilla sintetizada de `CorteLimpioStack` pesa menos de 1 000 000 bytes. | NFR-003-04 | Prueba en `CorteLimpioStackTests`. | ☑ |
| T-011 | `cdk diff` con contextos de producción en el PR, `scripts/calidad.ps1` en verde y PR a `main`. | NFR-003-02, NFR-003-03 | El diff solo cambia el `ManagedLoginBranding`. CI y despliegue en verde. | ☑ (PR #11 y #12 mergeados, despliegue en verde) |

## Front

| ID | Tarea | Requisitos | Verificación | Estado |
|----|-------|------------|--------------|--------|
| T-012 [P] | Agregar `lang: "es"` a los parámetros de `/oauth2/authorize` en `src/server/auth/cognito.ts` y ampliar la prueba de la URL en `src/server/auth/auth.test.ts`. | FR-003-05 | La prueba exige `lang=es` y que `client_id`, `response_type`, `scope`, `redirect_uri`, `state`, `nonce`, `code_challenge_method` y `code_challenge` no cambien. `npm run calidad` en verde. | ☑ |

## Cierre

| ID | Tarea | Requisitos | Verificación | Estado |
|----|-------|------------|--------------|--------|
| T-013 | Prueba manual en el entorno desplegado con una cuenta nueva: registro, verificación de correo, alta de MFA TOTP, cierre de sesión, inicio de sesión y recuperación de contraseña. | FR-003-06 | Capturas de cada pantalla en el PR o en `checklist.md`: en español, con el logo y los colores; el flujo termina en `/cotizar` con sesión. | ☐ |
| T-014 | Actualizar `specs/requirements.md`, `memory.md` del back y del front, y el README del back si menciona el login. | Todos | Estados en `Implementado`. | ☑ (back; FR-003-06 sigue en Propuesto hasta T-013) |
