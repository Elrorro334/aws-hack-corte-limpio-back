# Spec 003: Diseño del inicio de sesión de Cognito

- **ID:** 003-diseno-login-cognito
- **Estado:** Desplegada; falta la prueba manual T-013. El PR #37 posterior cambió la política de Cognito a MFA TOTP opcional; los requisitos históricos de esta spec describen el rediseño del login, no ese cambio posterior.
- **Fecha:** 2026-12-13
- **Repos afectados:** back (infraestructura de Cognito) · front (parámetro de idioma)

## 1. Contexto

El inicio de sesión, el registro y el MFA de Corte Limpio ocurren en las páginas de Cognito del dominio `corte-limpio-0be488.auth.us-east-2.amazoncognito.com`. Hoy ese dominio usa la versión 1 (Hosted UI clásico): pantallas genéricas de AWS, en inglés y sin la identidad de Corte Limpio. El taller pasa de la interfaz del front a una pantalla que no parece del mismo producto, y eso le resta confianza justo cuando se le pide su contraseña y un código de MFA.

Cognito ofrece managed login (versión 2), que permite un estilo de marca por cliente de aplicación, con colores, logo y textos en español. Está incluido en el plan Essentials que ya usa el User Pool, así que no agrega costo.

## 2. Alcance

### Dentro

- Cambiar el dominio de Cognito a managed login (versión 2).
- Un estilo de marca (`AWS::Cognito::ManagedLoginBranding`) para el cliente `corte-limpio-web`, con la paleta del front en modo claro y el logo de Corte Limpio en el formulario.
- Que el front pida las páginas de Cognito en español.
- Pruebas de la plantilla de CDK, del front y verificación manual en el entorno desplegado.

### Fuera

- Cambios a la seguridad del User Pool: MFA, política de contraseñas, flujos OAuth, scopes, URLs de callback y de cierre de sesión, validez de tokens. No se tocan.
- Dominio propio (custom domain) y certificados.
- Favicon, imágenes de fondo, modo oscuro y otros assets distintos del logo del formulario.
- Textos personalizados de los correos de verificación.
- Cambios hechos a mano en la consola de Cognito: todo vive en CDK.

## 3. Actores y glosario

| Término | Significado |
|---------|-------------|
| Hosted UI clásico | Versión 1 del dominio de Cognito. Solo admite un logo y CSS limitado; textos en inglés. |
| Managed login | Versión 2 del dominio de Cognito. Admite estilos de marca por cliente y localización. |
| Estilo de marca | Recurso `AWS::Cognito::ManagedLoginBranding`: un documento `Settings` (JSON) más una lista de `Assets` (imágenes) ligados a un cliente de aplicación. |
| Settings | Documento JSON con colores y opciones de cada componente de las páginas de managed login. |
| Asset | Imagen en Base64 con `Category`, `ColorMode` y `Extension`. Máximo 1 000 000 bytes por imagen. |
| Taller | Usuario final que se registra e inicia sesión. |

## 4. Requisitos funcionales (EARS)

| ID | Requisito |
|----|-----------|
| FR-003-01 | El dominio de Cognito del User Pool DEBERÁ usar managed login (versión 2). |
| FR-003-02 | El sistema DEBERÁ tener exactamente un estilo de marca ligado al cliente `corte-limpio-web`, con `UseCognitoProvidedValues` en `false` y un documento `Settings` versionado en el repositorio. |
| FR-003-03 | ~~Las páginas de managed login DEBERÁN usar la paleta del front en modo claro: botón primario `#2563eb` (hover `#1d4ed8`) con texto blanco, fondo de página `#f8fafc`, formulario `#ffffff`, bordes `#e2e8f0`, texto `#0f172a`, texto secundario `#475569`, enlaces `#2563eb` y errores `#dc2626`.~~ Reemplazado por `NFR-004-16` (paleta del logo en spec 004). |
| FR-003-04 | El formulario de managed login DEBERÁ mostrar el logo de Corte Limpio (`logo-corte-limpio.png` del front) como asset `FORM_LOGO` en modo `LIGHT`. |
| FR-003-05 | Cuando el front construya la URL de `/oauth2/authorize`, el sistema DEBERÁ incluir `lang=es` para que las páginas de Cognito se muestren en español. |
| FR-003-06 | El registro, la verificación del correo, el alta de MFA TOTP, el inicio de sesión y la recuperación de contraseña DEBERÁN seguir funcionando con el estilo nuevo. |

## 5. Requisitos no funcionales (EARS)

| ID | Requisito |
|----|-----------|
| NFR-003-01 | El cambio DEBERÁ hacerse solo con AWS CDK en C#; no se permiten cambios manuales en la consola. |
| NFR-003-02 | Si el `cdk diff` muestra reemplazo del `AWS::Cognito::UserPoolDomain`, del `AWS::Cognito::UserPool` o del `AWS::Cognito::UserPoolClient`, entonces el cambio NO DEBERÁ desplegarse y se reporta. |
| NFR-003-03 | El cambio NO DEBERÁ modificar ninguna propiedad del User Pool ni del cliente de aplicación. |
| NFR-003-04 | La plantilla de `CorteLimpioStack` DEBERÁ seguir por debajo de 1 MB después de incrustar el logo. |
| NFR-003-05 | El logo y el documento `Settings` DEBERÁN ser recursos incrustados del ensamblado de infraestructura, para que la síntesis no dependa del directorio de trabajo. |
| NFR-003-06 | El cambio NO DEBERÁ agregar recursos con costo por hora ni costo adicional en Cognito. |

## 5.1 Requisitos heredados

Toda spec hereda los NFR transversales de calidad, seguridad y caché definidos en `specs/requirements.md` (sección Transversales). Solo se listan aquí los que la spec agrega o especializa.

## 6. Criterios de aceptación

| ID | Requisitos | Dado / Cuando / Entonces |
|----|------------|--------------------------|
| CA-003-01 | FR-003-01 | Dada la plantilla sintetizada, cuando se inspecciona el `AWS::Cognito::UserPoolDomain`, entonces `ManagedLoginVersion` es `2`. |
| CA-003-02 | FR-003-02 | Dada la plantilla, entonces existe exactamente un `AWS::Cognito::ManagedLoginBranding` con `UserPoolId` y `ClientId` que referencian al User Pool y al cliente web, `UseCognitoProvidedValues` en `false` y `Settings` igual al JSON versionado. |
| CA-003-03 | FR-003-03 | Dado el `Settings` versionado, entonces los colores de botón primario, fondo de página, formulario, bordes, texto, enlaces y errores son los de FR-003-03, y el esquema de color es claro. |
| CA-003-04 | FR-003-04, NFR-003-05 | Dada la plantilla, entonces hay un asset `FORM_LOGO`, `LIGHT`, `PNG`, cuyos bytes son los del logo incrustado, de menos de 1 000 000 bytes. |
| CA-003-05 | FR-003-05 | Dada la URL de autorización que arma el BFF, entonces contiene `lang=es` y los demás parámetros (PKCE, `state`, `nonce`, `redirect_uri`, `scope`) no cambian. |
| CA-003-06 | NFR-003-02, NFR-003-03 | Dado el `cdk diff` contra la cuenta con los contextos de producción, entonces solo cambian el `UserPoolDomain` (actualización en sitio) y el `ManagedLoginBranding` nuevo; el User Pool y el cliente no aparecen. |
| CA-003-07 | FR-003-06 | Dado el entorno desplegado, cuando un taller nuevo se registra, verifica su correo, da de alta MFA TOTP, cierra sesión y vuelve a entrar, entonces todo el flujo funciona en español con el estilo de Corte Limpio y termina en `/cotizar` con sesión. |
| CA-003-08 | NFR-003-04 | Dada la síntesis, entonces `cdk.out/CorteLimpioStack.template.json` pesa menos de 1 MB. |

## 7. Preguntas abiertas

- Ninguna bloqueante. Si más adelante se quiere favicon, hace falta el logo en `ICO` o `SVG` (spec nueva).
