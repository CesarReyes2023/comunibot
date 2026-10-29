# Comunibot

Monolito modular con Clean Architecture y frontend independiente. Piloto: recolección de basura y reciclaje omitida en Queens.

```text
backend/
  Comunibot.sln
  src/
    Comunibot.Domain/
    Comunibot.Application/
    Comunibot.Infrastructure/
    Comunibot.WhatsApp/
    Comunibot.Api/
  tests/Comunibot.Tests/
  scripts/
  infra/
frontend/
  comunibot-test/
docs/
```

Domain contiene reglas y modelos; Application los utiliza para ejecutar casos de uso y definir contratos. Infrastructure y el adaptador WhatsApp implementan detalles externos. Api compone las dependencias y expone HTTP. El frontend consume HTTP y tiene su propio `package.json`; no referencia proyectos .NET.

Desde la raíz:

Requiere SDK .NET 10.0.403 o parche compatible de su banda. Para usar la instalación local de este workspace, preparar `DOTNET_ROOT` y `PATH` según [migración a .NET 10](docs/migracion-dotnet10.md).

```powershell
dotnet build backend/Comunibot.sln
dotnet test backend/Comunibot.sln
```

Configurar PostgreSQL e identidad antes de iniciar la API según [desarrollo local](docs/desarrollo-local.md) y [seguridad](docs/security.md). Las pruebas PostgreSQL requieren `COMUNIBOT_TEST_DATABASE` con una base dedicada.

El frontend se conserva como prototipo; su desarrollo funcional sigue pospuesto. Para iniciarlo: `cd frontend/comunibot-test` y `npm.cmd run dev`. La integración de autenticación en la interfaz está pendiente.

Consultar [arquitectura](docs/architecture.md) y [roadmap](docs/roadmap-backend.md).

Para la validación completa en Release con PostgreSQL, usar `./backend/scripts/Test-Backend.ps1`; exige `COMUNIBOT_TEST_DATABASE` y falla si se omite alguna prueba. Ver [verificación y CI](docs/verificacion-backend.md).
