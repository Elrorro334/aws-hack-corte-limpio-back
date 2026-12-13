# AGENTS.md — Reglas operativas para agentes (backend)

Este archivo aplica a cualquier agente de IA o persona que trabaje en este repositorio.

## 1. Orden de lectura obligatorio

1. `constitution.md`
2. `AGENTS.md` (este archivo)
3. `memory.md`
4. `docs/adr/README.md` y los ADR aceptados
5. `specs/README.md` y `specs/requirements.md`
6. La spec activa: `spec.md` → `plan.md` → `tasks.md` → `checklist.md` → `contracts/`

No se escribe código sin haber leído la spec activa y su plan.

## 2. Ejecución incremental

- Trabaja una tarea de `tasks.md` a la vez, en el orden indicado, y márcala al terminar.
- Cada tarea referencia al menos un requisito (`FR-NNN-nn` o `NFR-NNN-nn`). Si una tarea no tiene requisito, no se hace.
- Un commit por tarea o por unidad lógica menor. Mensajes en Conventional Commits.
- Si surge una idea nueva, no se mete a la spec activa: se crea `specs/NNN-nombre/` con las plantillas de `specs/_templates/` y se registra en `specs/README.md` y `specs/requirements.md`.
- Toda decisión de arquitectura relevante se registra como ADR y se resume en `memory.md`.
- Al cerrar una sesión de trabajo, actualiza `memory.md` (estado, siguiente paso, bloqueos).

## 3. Stack

| Capa | Tecnología |
|------|------------|
| Lenguaje y framework | .NET 10, ASP.NET Core (controladores) |
| Cómputo | AWS Lambda, runtime administrado `dotnet10` |
| Entrada HTTP | Amazon API Gateway HTTP API |
| IA | Amazon Bedrock (Converse API), modelo configurable por variable de entorno |
| Persistencia | Amazon DynamoDB on-demand |
| IaC | AWS CDK en C# (`infra/`) |
| Región | `us-east-2` |

## 4. Estructura del repositorio

```
CorteLimpio.slnx
src/CorteLimpio.Api/        API ASP.NET Core
infra/                      App de AWS CDK (C#), se crea en la spec 001
docs/adr/                   Decisiones de arquitectura
specs/                      Especificaciones SDD
```

## 5. Restricciones

- Prohibido versionar secretos, credenciales, perfiles de AWS, IDs de cuenta o archivos `.env`.
- Prohibido crear recursos con costo fijo por hora (ver constitución P3).
- Prohibido que el modelo de IA calcule precios o totales (constitución P7).
- No se agregan comentarios innecesarios en el código. El código se explica con nombres claros.
- No se cambia el contrato `openapi.yaml` sin actualizar la spec y avisar en `memory.md`, porque el frontend depende de él.
- No hacer `push --force` ni reescribir historia en `main`.

## 6. Comandos de referencia

```powershell
dotnet build CorteLimpio.slnx
```

```powershell
dotnet run --project src/CorteLimpio.Api
```

```powershell
cdk synth
```

## 7. Repositorio hermano

Frontend: https://github.com/Elrorro334/aws-hack-corte-limpio-front
