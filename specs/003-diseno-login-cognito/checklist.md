# Checklist 003: Diseño del inicio de sesión de Cognito

## Definition of Ready (DoR)

- [x] La spec tiene contexto, alcance y requisitos EARS con IDs únicos.
- [x] Cada requisito tiene al menos un criterio de aceptación.
- [x] El plan tiene Constitution Check sin incumplimientos abiertos.
- [x] El contrato `contracts/openapi.yaml` está definido si hay cambios HTTP (no hay cambios).
- [x] Las tareas son atómicas y trazables.

## Criterios específicos de esta spec

- [ ] El `cdk diff` de cada entrega está en su PR y no muestra reemplazos ni cambios al User Pool o al cliente.
- [x] No se cambió nada en la consola de Cognito.
- [ ] El `Settings` parte del JSON exportado de Cognito; solo se editaron colores y el esquema claro.
- [x] MFA TOTP, política de contraseñas, flujos OAuth, scopes, URLs de callback y de cierre de sesión y validez de tokens siguen iguales.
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
| CA-003-01 | Entrega A: `CA_003_01_DominioUsaManagedLoginVersion2` y `T_002_MarcaManagedLoginPorDefectoDependeDelDominio` en `CorteLimpioStackTests.cs`; `cdk diff CorteLimpioStack` con contextos de producción muestra `[+] AWS::Cognito::ManagedLoginBranding` y `[~] AWS::Cognito::UserPoolDomain` (`ManagedLoginVersion: 2`) sin reemplazos. |
| CA-003-02 | |
| CA-003-03 | |
| CA-003-04 | |
| CA-003-05 | |
| CA-003-06 | Entrega A: `cdk diff CorteLimpioStack` confirma cero cambios en `AWS::Cognito::UserPool` y `AWS::Cognito::UserPoolClient`; pruebas existentes `T_030_*` en verde sin modificar (`scripts/calidad.ps1`: 434 pruebas, 99.4 % líneas, 94.9 % ramas, mutación ≥ 91.25 %). |
| CA-003-07 | |
| CA-003-08 | |
