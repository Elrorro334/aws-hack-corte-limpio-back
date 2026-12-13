# ADR-0006: Flujo de ramas y despliegue solo desde `main`

- **Estado:** Aceptado
- **Fecha:** 2026-12-12
- **Modifica la constitución:** sí, agrega P15.

## Contexto

Los cambios deben manejarse en ramas y solo `main` debe desplegar. Con un despliegue que crea infraestructura real en AWS (WAF, Cognito, KMS, tablas), desplegar desde cualquier rama arriesga costos, recursos huérfanos y cambios sin revisar.

## Decisión

- Modelo de ramas cortas sobre `main` (GitHub Flow con historia lineal).
- Nombres: `tipo/NNN-descripcion-corta`; tipos `feature`, `fix`, `chore`, `docs`, `refactor`, `test`.
- Protección de `main` en GitHub: pull request obligatorio, checks obligatorios (compilación, `scripts/calidad.ps1`, pruebas de arquitectura, cdk-nag, gitleaks, CodeQL, escaneo de dependencias), historia lineal, sin force push ni borrado, ramas actualizadas antes de integrar.
- Integración con rebase para conservar los commits pequeños (P8).
- Despliegue: un pipeline que solo se dispara al integrar en `main` ejecuta `cdk deploy` a `us-east-2` con credenciales temporales por OIDC (sin llaves de larga duración) y después las pruebas de smoke (NFR-T-03). Si el smoke falla, el despliegue se marca fallido y se abre un `fix/` o un revert.
- Las ramas solo ejecutan `cdk synth` y pruebas; nunca `cdk deploy`.

## Alternativas consideradas

- **GitFlow con `develop` y `release`:** demasiada ceremonia para el plazo y un solo entorno.
- **Entornos de vista previa por rama:** multiplican recursos con cargo mensual (WAF, KMS). Descartado mientras haya un solo entorno.

## Consecuencias

- Positivas: `main` siempre desplegable y auditada; ningún recurso sale de una rama sin revisar.
- Negativas: sin entorno de pruebas previo a `main`; se compensa con integración, CDK assertions y smoke.
- Acciones: configurar la protección de `main` en GitHub, el rol de despliegue con OIDC y el pipeline de despliegue (tareas de CI de la spec 001).
