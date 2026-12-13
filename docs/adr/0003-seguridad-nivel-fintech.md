# ADR-0003: Seguridad nivel fintech y OWASP

- **Estado:** Aceptado
- **Fecha:** 2026-12-12
- **Reemplaza parcialmente:** ADR-0001 en la entrada HTTP (HTTP API pasa a REST API regional) y en la decisión de no tener autenticación en el MVP.
- **Modifica la constitución:** sí, agrega P13 y ajusta P3 para permitir cargos fijos mensuales mínimos de seguridad.

## Contexto

El proyecto debe cumplir seguridad de nivel fintech, OWASP Top 10:2025 y buenas prácticas de ciberseguridad. Además usa un LLM, así que aplica el OWASP Top 10 para aplicaciones LLM. ADR-0001 eligió API Gateway HTTP API sin autenticación, pero AWS WAF no se asocia a HTTP APIs, solo a REST APIs regionales. La alternativa de poner CloudFront delante obliga a crear el WAF en `us-east-1` y rompe la regla de región única.

## Decisión

### Perímetro y red

| Control | Elección |
|---------|----------|
| Entrada | API Gateway **REST API regional** en `us-east-2`, con validación de solicitudes contra el modelo y throttling por etapa y por método. |
| WAF | AWS WAF regional asociado a la etapa: reglas administradas Core Rule Set, Known Bad Inputs, Amazon IP Reputation y Anonymous IP; regla por tasa por IP; límite de tamaño de cuerpo de 16 KB. |
| TLS | Solo HTTPS con política de seguridad TLS 1.2 o superior. |
| CORS | Lista blanca de orígenes desde configuración; sin comodines. |
| Red | Sin VPC: todos los servicios son administrados con endpoints públicos de AWS cifrados. |

### Identidad y acceso (A01, A07)

| Control | Elección |
|---------|----------|
| Autenticación | Amazon Cognito User Pool con managed login, Authorization Code + PKCE, MFA (TOTP) obligatorio, política de contraseñas fuerte, protección contra credenciales comprometidas cuando el plan de Cognito lo permita. |
| Autorizador | Autorizador de Cognito en API Gateway; la Api además valida firma, emisor, audiencia y expiración del JWT. |
| Autorización | Cada cotización pertenece al `sub` del usuario. Todo acceso filtra por propietario en la clave de DynamoDB; un recurso ajeno responde 404 para no revelar existencia. |
| Mínimo privilegio | Rol de Lambda con acciones explícitas sobre ARNs concretos. Sin comodines de acción. |

### Datos y criptografía (A04)

- DynamoDB cifrado con llave KMS administrada por el cliente con rotación automática, recuperación a un punto en el tiempo (PITR) y protección contra borrado.
- Logs de CloudWatch cifrados con la misma llave y retención definida.
- Secretos, si llegan a existir, en AWS Secrets Manager o SSM SecureString cifrados con KMS. Nunca en código ni variables en texto plano.
- Minimización de datos: el nombre del cliente es opcional y no se envía al modelo.

### Entradas, salidas y LLM (A05, LLM01, LLM02, LLM05, LLM06, LLM10)

- Validación estricta en dos niveles: modelo de API Gateway y validadores de Application. Se rechazan campos desconocidos.
- Amazon Bedrock Guardrails con filtros de ataques de prompt, temas denegados y filtro de información personal.
- La salida del modelo se trata como no confiable: se valida contra JSON Schema y se mapea a tipos del dominio; nunca se ejecuta ni se renderiza como HTML.
- El modelo no tiene herramientas con efectos secundarios: solo `registrar_partidas`, que devuelve datos.
- Límite de tokens de entrada y salida, y concurrencia reservada de Lambda para acotar abuso y costo.

### Errores y resiliencia (A10)

- Fallar cerrado: cualquier excepción no controlada responde 500 genérico con `solicitudId`, sin trazas ni mensajes internos.
- Timeouts explícitos en Bedrock y DynamoDB, reintentos con backoff exponencial y jitter, y circuit breaker en el adaptador de Bedrock.

### Registro, auditoría y alertas (A09)

- Logs estructurados JSON con `solicitudId`, `usuario` (hash del `sub`), operación y latencia. Sin texto de la descripción, tokens ni datos personales.
- Evento de auditoría por cada creación o modificación de cotización.
- CloudTrail para eventos de administración y alarmas de CloudWatch para 5xx, 4xx anómalos, bloqueos de WAF y errores de Bedrock, notificadas por SNS.

### Configuración e IaC (A02, A08)

- `cdk-nag` con el paquete AwsSolutions en las pruebas de `CorteLimpio.Infra.Tests`; cualquier supresión requiere justificación escrita.
- Encabezados de seguridad en la Api: `Strict-Transport-Security`, `X-Content-Type-Options: nosniff`, `Cache-Control: no-store` en respuestas con datos del usuario, `Content-Security-Policy: default-src 'none'`.
- Sin endpoints de documentación OpenAPI expuestos fuera de desarrollo.

### Cadena de suministro y código (A03, A08)

- Versiones centralizadas y fijas en `Directory.Packages.props` con lock files de NuGet.
- `dotnet list package --vulnerable --include-transitive` sin hallazgos altos o críticos.
- Escaneo de secretos con gitleaks y SAST con CodeQL en cada cambio.
- SBOM CycloneDX generado en cada versión.
- Commits firmados y rama `main` protegida cuando se habilite CI.

### Matriz OWASP Top 10:2025

| Riesgo | Controles |
|--------|-----------|
| A01 Broken Access Control | Autorizador de Cognito, filtro por propietario, 404 en recursos ajenos, CORS en lista blanca, sin SSRF porque no hay URLs de entrada. |
| A02 Security Misconfiguration | CDK con cdk-nag, encabezados de seguridad, sin OpenAPI público, TLS 1.2+. |
| A03 Software Supply Chain Failures | Versiones fijas, lock files, escaneo de vulnerabilidades, SBOM. |
| A04 Cryptographic Failures | KMS administrado por el cliente con rotación, TLS en todo. |
| A05 Injection | Validación de esquema, consultas DynamoDB con parámetros tipados, guardrails contra prompt injection. |
| A06 Insecure Design | Modelado de amenazas por spec, la IA no calcula precios, límites y cuotas. |
| A07 Authentication Failures | Cognito con MFA, PKCE, validación completa del JWT. |
| A08 Software or Data Integrity Failures | Validación de la salida del modelo, idempotencia, artefactos de despliegue construidos por CDK. |
| A09 Security Logging and Alerting Failures | Logs estructurados, auditoría, alarmas y CloudTrail. |
| A10 Mishandling of Exceptional Conditions | Fallar cerrado, middleware de errores, timeouts, circuit breaker. |

## Costos aceptados (excepción a P3)

| Recurso | Costo fijo aproximado | Motivo |
|---------|-----------------------|--------|
| AWS WAF | Web ACL y reglas con cargo mensual más cargo por millón de solicitudes | Perímetro exigido por P13. |
| Llave KMS administrada por el cliente | Cargo mensual por llave más solicitudes | Control de cifrado exigido por P13. |

Ninguno tiene cargo por hora. Cognito, Guardrails, CloudTrail (primer trail) y API Gateway REST son de pago por uso.

## Alternativas consideradas

- **Mantener HTTP API con CloudFront y WAF:** el WAF para CloudFront debe vivir en `us-east-1`, viola P4.
- **HTTP API sin WAF:** no cumple el perímetro esperado para fintech.
- **Llaves administradas por AWS en lugar de KMS del cliente:** sin costo, pero sin control de rotación ni políticas de llave.

## Consecuencias

- Positivas: perímetro con WAF, autenticación fuerte, cifrado controlado, trazabilidad de auditoría y cumplimiento verificable de OWASP.
- Negativas: REST API cuesta más por millón de solicitudes que HTTP API; WAF y KMS añaden un cargo fijo mensual pequeño; más trabajo antes de la demo.
- Acciones: contrato OpenAPI con esquema de seguridad, 401, 403 y 429; spec 001 con NFR de seguridad; constructs `Seguridad`, `Identidad` y `Observabilidad` en CDK.
