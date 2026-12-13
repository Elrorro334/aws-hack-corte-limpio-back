# Checklist 001: Copiloto de cotización

## Definition of Ready (DoR)

- [x] La spec tiene contexto, alcance y requisitos EARS con IDs únicos.
- [x] Cada requisito tiene al menos un criterio de aceptación.
- [x] El plan tiene Constitution Check sin incumplimientos abiertos.
- [x] El contrato `contracts/openapi.yaml` está definido.
- [x] Las tareas son atómicas y trazables.
- [ ] Acceso al modelo de Bedrock habilitado en `us-east-2`.
- [ ] Credenciales de AWS configuradas localmente fuera del repositorio (perfil o `aws login`).

## Criterios específicos de esta spec

- [ ] `CorteLimpio.Architecture.Tests` en verde: Domain y Application sin dependencias de AWS ni ASP.NET Core.
- [ ] Ningún controlador contiene lógica de negocio; todo pasa por casos de uso de Application.
- [ ] El modelo nunca recibe ni devuelve precios.
- [ ] Una partida con datos faltantes nunca tiene valores inventados.
- [ ] La plantilla de CDK no contiene VPC, NAT Gateway, ElastiCache, RDS ni EC2.
- [ ] Todos los recursos están en `us-east-2`.
- [ ] CORS acepta solo los orígenes configurados.
- [ ] El contrato publicado coincide con las respuestas reales.
- [ ] La copia del contrato en el frontend está sincronizada.

## Definition of Done (DoD)

- [ ] Todas las tareas de `tasks.md` están completas.
- [ ] CA-001-01 a CA-001-13 verificados.
- [ ] `dotnet build` sin advertencias nuevas y pruebas en verde.
- [ ] No hay secretos en el diff.
- [ ] `specs/requirements.md` y `memory.md` actualizados.
- [ ] Commits pequeños con Conventional Commits.

## Evidencia

| Criterio | Evidencia |
|----------|-----------|
| CA-001-01 | |
| CA-001-02 | |
| CA-001-03 | |
| CA-001-04 | |
| CA-001-05 | |
| CA-001-06 | |
| CA-001-07 | |
| CA-001-08 | |
| CA-001-09 | |
| CA-001-10 | |
| CA-001-11 | |
| CA-001-12 | |
| CA-001-13 | |
| NFR-001-04 (p95) | |
