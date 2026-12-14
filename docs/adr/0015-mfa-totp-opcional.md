# ADR-0015: MFA TOTP opcional y autogestionado

- **Estado:** Aceptado
- **Fecha:** 2026-12-14
- **Reemplaza parcialmente:** ADR-0003, solo en la obligatoriedad de MFA TOTP.

## Contexto

El PR #37 cambió el MFA del User Pool de obligatorio a opcional y añadió al cliente web el scope `aws.cognito.signin.user.admin`, necesario para que cada persona gestione TOTP desde `/perfil`. Con MFA opcional, Cognito no conserva automáticamente como preferencia la configuración anterior de las cuentas existentes. Se decidió no migrar ni marcar administrativamente sus factores como preferidos.

## Decisión

Amazon Cognito mantiene MFA TOTP como **opcional**. Cada usuario decide si activa o desactiva TOTP desde `/perfil`, con las restricciones de reautenticación implementadas por el frontend. No se conserva ni se migra automáticamente el estado MFA previo de las cuentas existentes; quienes quieran usarlo deben activarlo nuevamente desde su perfil.

El flujo de login PKCE solicita los scopes `openid email profile aws.cognito.signin.user.admin`. Este cambio no modifica la autenticación requerida para las rutas privadas, la validación de JWT ni la autorización por propietario.

## Alternativas consideradas

- **Mantener MFA obligatorio:** descartada para permitir que cada usuario gestione su segundo factor.
- **Marcar administrativamente TOTP como preferido para las cuentas existentes:** descartada; se decidió que cada persona lo reactive por sí misma.
- **Conservar implícitamente el MFA previo al pasar a opcional:** no es comportamiento garantizado por Cognito y no se considera una migración.

## Consecuencias

- Positivas: el usuario controla su TOTP desde el perfil y no se requiere intervención administrativa sobre cuentas existentes.
- Negativas: las cuentas anteriores pueden iniciar sesión sin TOTP hasta que su usuario lo active de nuevo; MFA opcional no equivale a MFA universalmente activo.
- Acciones: reflejar la política en NFR-T-05 y en `memory.md`. La activación real por cada cuenta y la prueba manual del flujo de login siguen pendientes; este ADR no constituye evidencia de esas verificaciones.
