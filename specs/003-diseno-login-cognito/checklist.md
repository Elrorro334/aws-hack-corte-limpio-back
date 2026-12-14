# Checklist 003: Diseño del inicio de sesión de Cognito

## Definition of Ready (DoR)

- [x] La spec tiene contexto, alcance y requisitos EARS con IDs únicos.
- [x] Cada requisito tiene al menos un criterio de aceptación.
- [x] El plan tiene Constitution Check sin incumplimientos abiertos.
- [x] El contrato `contracts/openapi.yaml` está definido si hay cambios HTTP (no hay cambios).
- [x] Las tareas son atómicas y trazables.

## Criterios específicos de esta spec

- [x] El `cdk diff` de cada entrega está en su PR y no muestra reemplazos ni cambios al User Pool o al cliente.
- [x] No se cambió nada en la consola de Cognito.
- [x] El `Settings` parte del JSON exportado de Cognito; solo se editaron colores y el esquema claro.
- [x] En el alcance original de esta spec no se modificaron MFA TOTP, política de contraseñas, flujos OAuth, scopes, URLs ni validez de tokens. Nota histórica: el ADR-0015 cambió después MFA TOTP obligatorio a opcional.
- [ ] El flujo completo funciona en español con el estilo nuevo (T-013).

## Definition of Done (DoD)

- [ ] Todas las tareas de `tasks.md` están completas.
- [ ] Todos los criterios de aceptación se verificaron.
- [ ] Compila sin advertencias nuevas y las pruebas pasan.
- [ ] Cobertura ≥ 90 % de líneas y ≥ 90 % de ramas.
- [ ] Puntaje de mutación ≥ 90 %.
- [ ] Pruebas de integración y de smoke escritas y en verde.
- [ ] Matriz OWASP del plan cubierta y sin vulnerabilidades altas o críticas en escaneos de dependencias, secretos y SAST.
- [ ] No hay secretos en el diff.
- [ ] `specs/requirements.md` y `memory.md` actualizados.
- [ ] Commits pequeños con Conventional Commits en una rama `tipo/NNN-descripcion`, integrada a `main` por PR con CI en verde.

## Evidencia

| Criterio | Evidencia (enlace, comando, captura) |
|----------|--------------------------------------|
| CA-003-01 | Entrega A desplegada (`run 49143372483`): `CA_003_01_DominioUsaManagedLoginVersion2` en `CorteLimpioStackTests.cs` y `cdk diff` verificado sin reemplazos. |
| CA-003-02 | `CA_003_02_Y_04_MarcaConSettingsPersonalizadoYLogoDeCorteLimpio` en `CorteLimpioStackTests.cs` verifica un único `ManagedLoginBranding` con `UseCognitoProvidedValues: false`, `UserPoolId`/`ClientId` por `Ref` y `Settings` idéntico al JSON incrustado. |
| CA-003-03 | `CA_003_03_SettingsUsaPaletaDeCorteLimpioYEsquemaClaro` en `RecursosIncrustadosTests.cs` verifica todos los colores de FR-003-03 en modo claro y `colorSchemeMode: LIGHT`. |
| CA-003-04 | `CA_003_02_Y_04_MarcaConSettingsPersonalizadoYLogoDeCorteLimpio` y `Bytes_DevuelveLogoPngCompleto` verifican `FORM_LOGO`/`LIGHT`/`PNG` con `logo-corte-limpio.png` (85 641 bytes < 1 000 000 bytes). |
| CA-003-05 | Front PR #8 integrado en `main`: `lang=es` en `construirUrlAuthorize` (`src/server/auth/cognito.ts`) y prueba en `src/server/auth/auth.test.ts` (`npm run calidad` 91.81 % mutación). |
| CA-003-06 | `cdk diff CorteLimpioStack` (Entrega A y Entrega B) confirma cero reemplazos y cero cambios en `UserPool`, `UserPoolClient` y `UserPoolDomain` (en Entrega B solo actualiza `[~] ManagedLoginBranding`); `scripts/calidad.ps1`: 440 pruebas, 99.4 % líneas, 94.9 % ramas, mutación ≥ 91.25 %. |
| CA-003-07 | Pendiente verificación manual E2E con cuenta nueva tras despliegue de Entrega B (T-013). |
| CA-003-08 | `CA_003_08_PlantillaSintetizadaPesaMenosDeUnMegabyte` en verde y `cdk.out/CorteLimpioStack.template.json` pesa 195 481 bytes (< 1 000 000 bytes). |
