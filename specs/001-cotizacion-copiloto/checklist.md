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
- [ ] Ninguna clave de caché con datos de usuario omite el hash del usuario.
- [ ] Ningún log contiene descripciones completas, tokens ni datos personales.
- [ ] El modelo nunca recibe ni devuelve precios.
- [ ] Una partida con datos faltantes nunca tiene valores inventados.
- [ ] La plantilla de CDK no contiene VPC, NAT Gateway, ElastiCache, RDS ni EC2.
- [ ] Todos los recursos están en `us-east-2`.
- [ ] CORS acepta solo los orígenes configurados.
- [ ] El contrato publicado coincide con las respuestas reales.
- [ ] La copia del contrato en el frontend está sincronizada.

## Definition of Done (DoD)

- [ ] Todas las tareas de `tasks.md` están completas.
- [ ] CA-001-01 a CA-001-21 verificados.
- [x] `dotnet build` sin advertencias nuevas y pruebas en verde.
- [x] Cobertura ≥ 90 % de líneas y ≥ 90 % de ramas (ReportGenerator).
- [x] Puntaje de mutación ≥ 90 % (Stryker.NET).
- [ ] Pruebas de integración y de smoke en verde.
- [ ] Matriz OWASP del plan verificada; sin vulnerabilidades altas o críticas en dependencias, secretos ni SAST.
- [ ] cdk-nag sin errores.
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
| CA-001-14 | |
| CA-001-15 | |
| CA-001-16 | |
| CA-001-17 | |
| CA-001-18 | |
| CA-001-19 | |
| CA-001-20 | |
| CA-001-21 | `scripts/calidad.ps1` completo en verde el 2026-12-13. |
| NFR-001-04 (p95) | |
| Cobertura de líneas y ramas | 99.4 % de líneas y 94.7 % de ramas (419 pruebas). |
| Puntaje de mutación | Domain 91.25 %, Application 99.37 %, Infrastructure 93.19 %, Api 94.05 %. |
