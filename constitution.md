# Constitución del proyecto Corte Limpio

> Autoridad máxima del proyecto. Si cualquier documento, spec, plan, tarea o instrucción de un agente contradice este archivo, gana este archivo. Cambiarlo requiere un ADR en `docs/adr/`.

## 1. Propósito

Corte Limpio es un copiloto inteligente para talleres de vidriería y cancelería que convierte descripciones en lenguaje natural en cotizaciones estructuradas, trazables y editables. Participa en la vertical "Copilotos inteligentes" del Hackathon AWS / Código Facilito, con entrega el **14 de diciembre de 2026**.

## 2. Principios no negociables

| # | Principio | Regla verificable |
|---|-----------|-------------------|
| P1 | Cero secretos en el repositorio | Ningún archivo versionado contiene llaves, tokens, contraseñas, cadenas de conexión ni ARNs de cuentas personales. La configuración llega por variables de entorno, parámetros de CDK o AWS Systems Manager Parameter Store. |
| P2 | Todo dentro de AWS | Cómputo, datos, IA y hosting usan servicios de AWS. Cualquier excepción requiere ADR. |
| P3 | Serverless y pago por uso | Prohibidos para el MVP los recursos con costo fijo por hora: NAT Gateway, VPC dedicada, ElastiCache, RDS/Aurora provisionado, EC2, balanceadores. Se usan API Gateway, Lambda, DynamoDB on-demand y Amazon Bedrock bajo demanda. Solo se aceptan cargos fijos mensuales mínimos cuando los exige la seguridad (AWS WAF, llaves KMS) y quedan justificados en un ADR. |
| P4 | Región única | Todos los recursos viven en `us-east-2` (US East, Ohio). |
| P5 | Infraestructura como código | Toda la infraestructura se declara con AWS CDK en C#. No se crean recursos a mano en consola salvo habilitar acceso a modelos de Bedrock. |
| P6 | Spec antes que código (SDD) | Ningún cambio funcional se implementa sin spec en `specs/NNN-*/` con requisitos EARS, plan y tareas trazables. |
| P7 | La IA propone, el sistema calcula | El modelo de lenguaje interpreta y estructura. Precios, totales e impuestos se calculan con código determinista a partir del catálogo persistido. El modelo nunca inventa precios ni medidas faltantes. |
| P8 | Commits pequeños y frecuentes | Un commit por unidad lógica de cambio, con mensaje en formato Conventional Commits (`feat:`, `fix:`, `docs:`, `chore:`, `refactor:`, `test:`). Nada de commits masivos al final. |
| P9 | Contrato primero | El contrato HTTP en `specs/NNN-*/contracts/openapi.yaml` es la fuente de verdad entre backend y frontend. El backend es dueño del contrato y el frontend lo consume. |
| P10 | Simplicidad para el MVP | Se construye lo mínimo que demuestra valor en la demo. Lo demás se registra como spec futura, no como código especulativo. |
| P11 | Clean Architecture | Ambos repos se organizan en capas con la regla de dependencia hacia adentro: el dominio no depende de frameworks, AWS, HTTP ni UI; los casos de uso dependen solo del dominio y de puertos; los adaptadores implementan esos puertos. Cada funcionalidad nueva es un módulo nuevo. La regla se verifica con pruebas o reglas de lint automáticas. |
| P12 | Calidad medible | Cobertura mínima de **90 % de líneas y 90 % de ramas** sumando pruebas unitarias e integración, y **puntaje de mutación mínimo de 90 %**. Toda funcionalidad tiene pruebas unitarias, de integración y de smoke; las de smoke corren después de cada despliegue. Si un umbral no se cumple, el cambio no se integra. Solo se excluye código generado, documentado en la configuración de cobertura. |
| P13 | Seguridad nivel fintech | Cumplimiento obligatorio de OWASP Top 10:2025, OWASP Top 10 para aplicaciones LLM y OWASP ASVS nivel 2 como referencia de verificación. Defensa en profundidad: autenticación obligatoria, autorización por recurso, mínimo privilegio, cifrado en reposo con KMS y en tránsito con TLS 1.2 o superior, validación estricta de entradas, encabezados de seguridad, límites de tasa, WAF, registros de auditoría sin datos personales ni secretos, y escaneo de dependencias, secretos y código (SAST) en cada cambio. Ninguna excepción sin ADR. |
| P14 | Escalable y con caché en servidor | Servicios sin estado y escalado horizontal administrado. Caché en servidor en dos niveles (memoria local de la instancia y caché distribuida de pago por uso) para lecturas repetibles, con expiración explícita e invalidación al escribir. Nunca se cachean datos de un usuario para otro ni respuestas con datos sensibles sin aislamiento por usuario. Operaciones de escritura idempotentes. |
| P15 | Trabajo en ramas; solo `main` despliega | Todo cambio se hace en una rama corta (`feature/`, `fix/`, `chore/`, `docs/`, `refactor/`, `test/`) y entra a `main` por pull request con las puertas de calidad y seguridad en verde. `main` está protegida: sin commits directos, sin `push --force` y con historia lineal. Solo la integración a `main` despliega a AWS; ninguna otra rama crea ni modifica recursos. |

## 3. Reglas del hackatón

- Fecha límite de entrega: 14 de diciembre de 2026.
- Repositorios públicos en GitHub: todo lo versionado debe ser apto para publicarse.
- La demo debe correr sobre la cuenta de AWS del equipo en `us-east-2`.

## 4. Gobernanza

- Orden de autoridad: `constitution.md` → ADRs aceptados → `specs/requirements.md` → spec activa → plan → tareas.
- Cada spec incluye un "Constitution Check" en su `plan.md`.
- Los umbrales de P12 y los controles de P13 forman parte del Definition of Done de toda spec.
- Un cambio a esta constitución se registra en un ADR nuevo y se refleja en `memory.md`.
