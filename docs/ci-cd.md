# CI/CD

Las pruebas corren en todas las ramas y solo `main` despliega (ADR-0006, P15). El despliegue usa OIDC: GitHub no guarda llaves de AWS.

## Workflows

| Archivo | Cuándo corre | Qué hace |
|---------|--------------|----------|
| `.github/workflows/ci.yml` | `push` a cualquier rama salvo `main`, todo `pull_request`, y llamado desde el despliegue | Pruebas, cobertura de 90 % y analizadores (`scripts/calidad.ps1 -SinMutacion`); gitleaks; dependencias vulnerables (`scripts/vulnerabilidades.ps1`); SBOM CycloneDX; `cdk synth`; SonarCloud con compilación y la cobertura real de las pruebas. En PR hacia `main` también corre la mutación con Stryker (90 %). No se repite en `main`: la protección de la rama exige que el PR esté al día con `main` antes del merge, así que la mutación del PR ya cubrió exactamente lo que se integra. |
| `.github/workflows/codeql.yml` | `push`, `pull_request` y cada lunes | Análisis de seguridad de C# con CodeQL, compilando la solución (`build-mode: manual`). |
| `.github/workflows/despliegue.yml` | `push` a `main` (o manual) | Corre el CI (pruebas, cobertura, seguridad, SonarCloud y `cdk synth`; la mutación ya pasó en el PR); si pasa, toma credenciales temporales por OIDC en el entorno `produccion`, publica la API, hace `cdk deploy CorteLimpioStack` y corre el smoke contra la URL desplegada: salud, encabezados de seguridad, 401 sin token en todos los endpoints de cotizaciones, 401 con un token falsificado y 403 del WAF a una petición sin `User-Agent`. Con `SMOKE_OBLIGATORIO=true` y `--minimum-expected-tests 9`, el smoke no puede omitirse. |

Si cualquier paso del CI falla, no hay despliegue. Ningún control se omite en silencio: si falta el secreto `SONAR_TOKEN` o la URL del API, el job falla. Fuera del despliegue, las pruebas de smoke aparecen como omitidas, nunca como aprobadas.

## Preparación única (la hace el dueño de la cuenta)

1. **Bootstrap de CDK** en `us-east-2`, con credenciales de administrador:

   ```
   npx aws-cdk@2.1149.0 bootstrap aws://<cuenta>/us-east-2
   ```

2. **Rol de despliegue con OIDC** (stack `CorteLimpioDespliegue`):

   ```
   npx aws-cdk@2.1149.0 deploy CorteLimpioDespliegue
   ```

   Crea el proveedor OIDC de GitHub y el rol `corte-limpio-despliegue-github`. El rol solo lo puede asumir este repositorio desde el entorno `produccion` de GitHub (`sub = repo:<propietario>/<repo>:environment:produccion`) y solo puede asumir los roles de bootstrap de CDK. La salida `RolDespliegueArn` es el valor del secreto `AWS_DEPLOY_ROLE_ARN`. Otro repositorio o entorno se pasa con `-c githubRepo=... -c githubEnvironment=...`.

3. **Entorno `produccion` en GitHub** (Settings → Environments):
   - Deployment branches: solo `main`.
   - Secreto del entorno: `AWS_DEPLOY_ROLE_ARN` con la salida `RolDespliegueArn`. No es una credencial, pero contiene el ID de la cuenta y el repositorio es público; como secreto no aparece en los logs, y `mask-aws-account-id` enmascara el ID en el resto de la salida del despliegue.
   - Variables:

     | Variable | Ejemplo |
     |----------|---------|
     | `CORS_ORIGINS` | `https://main.<id>.amplifyapp.com,http://localhost:3000` |
     | `CALLBACK_URLS` | `https://main.<id>.amplifyapp.com/api/auth/callback,http://localhost:3000/api/auth/callback` |
     | `LOGOUT_URLS` | `https://main.<id>.amplifyapp.com/sesion-cerrada,http://localhost:3000/sesion-cerrada` |
     | `COGNITO_DOMAIN_PREFIX` | Prefijo único global del dominio de Cognito, sin el ID de la cuenta |
     | `RESERVED_CONCURRENCY` | `0` mientras la cuota de concurrencia de Lambda de la cuenta sea 10 |
     | `ALERTAS_CORREO` | Opcional. Correo que recibe las alarmas de SNS; hay que confirmar la suscripción desde el correo que manda AWS. Vacío deja el tema sin suscriptores. |

   No hay llaves de AWS en GitHub: las credenciales son temporales y se obtienen por OIDC.

4. **SonarCloud** (sonarcloud.io → proyecto `Elrorro334_aws-hackaton-back`):
   - Administration → Analysis Method: desactivar *Automatic Analysis*. Con él activo, SonarCloud rechaza el análisis desde CI; además no compila C# y solo analizaba 56 líneas.
   - My Account → Security: generar un token y guardarlo como secreto del repositorio `SONAR_TOKEN` (`gh secret set SONAR_TOKEN --repo Elrorro334/aws-hack-corte-limpio-back`).

5. **Protección de `main`** (Settings → Rules o Branches): exigir PR, exigir que pasen los checks del CI y de CodeQL, sin `push` directo, sin `force push` y sin borrado.

## Notas

- La cuenta tiene una cuota de 10 ejecuciones concurrentes de Lambda; AWS exige dejar al menos 10 sin reservar, así que con `reservedConcurrency` mayor a 0 el despliegue falla. Para reservar 5 hay que pedir el aumento de la cuota `Concurrent executions` en Service Quotas.
- El stage de API Gateway se llama `api` y la versión vive en las rutas: `ApiUrl` termina en `/api/` y la salud queda en `{ApiUrl}v1/salud`.
- El cliente del smoke se identifica con `User-Agent: CorteLimpio-Smoke/1.0`, porque la regla `NoUserAgent_HEADER` del WAF bloquea peticiones sin ese encabezado. La prueba `Waf_SinUserAgent_Bloquea` confirma que el WAF está asociado al stage.
- El smoke verifica salud, respuestas sin sesión de rutas privadas (incluidas catálogo personal, perfil, cargas y mensajes) y el 404 de un enlace público inexistente. Las verificaciones autenticadas, incluida la comprobación del TOTP opcional si está habilitado para la cuenta, se registran aparte en los checklists de cada spec.
- SonarCloud excluye de la cobertura `scripts/**` (PowerShell que el propio CI ejecuta en cada corrida) e `infra/CorteLimpio.Infra/Program.cs` (solo arma los stacks; su lógica está en `ContextoCdk`, con pruebas, y el job `Síntesis de CDK` lo ejecuta en cada corrida). Siguen analizados por las reglas de calidad y seguridad.
- Las acciones de terceros (gitleaks, anchore, aws-actions) están fijadas por SHA con su versión en un comentario; las de `actions/*` y `github/*` van por versión mayor, todas en Node 24. El CDK se instala con `npm install --ignore-scripts` en lugar de `npx` para no ejecutar scripts de instalación (reglas S7637 y S6505 de SonarCloud).
