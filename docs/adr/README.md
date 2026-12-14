# Registro de decisiones de arquitectura (ADR)

Cada decisión relevante se documenta en un archivo `NNNN-titulo-corto.md` con el formato:

1. **Estado:** Propuesto · Aceptado · Reemplazado por ADR-NNNN · Obsoleto
2. **Contexto:** problema y restricciones.
3. **Decisión:** qué se eligió.
4. **Alternativas consideradas:** y por qué se descartaron.
5. **Consecuencias:** positivas, negativas y acciones derivadas.

Reglas:

- Los ADR no se editan una vez aceptados. Para cambiar una decisión se crea un ADR nuevo que reemplaza al anterior.
- Toda decisión aceptada se resume en `memory.md` con su ID `Dn`.
- Un ADR que modifique la constitución debe decirlo explícitamente.

## Índice

| ADR | Título | Estado | Fecha |
|-----|--------|--------|-------|
| [0001](0001-arquitectura-serverless-aws-cdk.md) | Arquitectura serverless en AWS con CDK en C# | Aceptado, parcialmente reemplazado por 0003 | 2026-12-12 |
| [0002](0002-clean-architecture.md) | Clean Architecture en el backend | Aceptado | 2026-12-12 |
| [0003](0003-seguridad-nivel-fintech.md) | Seguridad nivel fintech y OWASP | Aceptado | 2026-12-12 |
| [0004](0004-estrategia-de-pruebas.md) | Estrategia de pruebas y umbrales de calidad | Aceptado | 2026-12-12 |
| [0005](0005-cache-y-escalabilidad.md) | Caché en servidor y escalabilidad | Aceptado | 2026-12-12 |
| [0006](0006-flujo-de-ramas-y-despliegue.md) | Flujo de ramas y despliegue solo desde `main` | Aceptado | 2026-12-12 |
| [0007](0007-modelo-de-bedrock.md) | Modelo de Bedrock para el copiloto | Elección de modelo reemplazada por 0009 | 2026-12-12 |
| [0008](0008-rag-knowledge-bases-s3-vectors.md) | RAG con Bedrock Knowledge Bases y Amazon S3 Vectors | Propuesto | 2026-12-12 |
| [0009](0009-cambio-a-nova-2-lite.md) | Amazon Nova 2 Lite como modelo por defecto | Elección de modelo reemplazada por 0010 | 2026-12-12 |
| [0010](0010-cambio-a-claude-haiku-4-5.md) | Claude Haiku 4.5 como modelo por defecto | Aceptado | 2026-12-13 |
| [0011](0011-configuracion-en-ssm-parameter-store.md) | Configuración de la API en SSM Parameter Store | Aceptado | 2026-12-13 |
| [0012](0012-catalogo-personal-por-usuario.md) | Catálogo personal como capa sobre el catálogo base | Propuesto | 2026-12-13 |
| [0013](0013-enlace-publico-y-pdf.md) | Enlace público con instantánea y PDF generado en el front | Propuesto | 2026-12-13 |
| [0014](0014-conversacion-multimodal-y-cargas-s3.md) | Conversación por operaciones e imágenes por carga prefirmada a S3 | Aceptado | 2026-12-14 |
| [0015](0015-mfa-totp-opcional.md) | MFA TOTP opcional y autogestionado | Aceptado; reemplaza parcialmente 0003 | 2026-12-14 |
