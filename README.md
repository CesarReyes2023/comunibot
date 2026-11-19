# Comunibot

Monolito modular con Clean Architecture y frontend independiente. Piloto: recolección de basura y reciclaje omitida en Queens.

Consultar el [roadmap actualizado](docs/roadmap-backend.md) y la [revisión de AIBOT](docs/revision-aibot.md). El [informe de avance](docs/avance-proyecto.md) presenta el recorrido disponible y los criterios pendientes para cerrar el MVP.

Último incremento: captura guiada opcional desde la inbox de WhatsApp (migración 016), con respuestas en el historial, citas y derivación humana; no entrega mensajes al teléfono. Incluye casos internos y revisión local del borrador. Backend validado con 207 pruebas y PostgreSQL real. Ver [captura local](docs/whatsapp-captura-guiada.md) y [avance actualizado](docs/avance-proyecto.md).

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

El frontend es un panel React + TypeScript para conversaciones, operadores, asignaciones y revisión de acuses. Para iniciarlo: `cd frontend/comunibot-test` y `npm.cmd run dev`. Acceso local mediante JWT en memoria; no incluye aún login con proveedor externo. Ver [frontend](docs/frontend.md).

Consultar [arquitectura](docs/architecture.md) y [roadmap](docs/roadmap-backend.md).

Para la validación completa en Release con PostgreSQL, usar `./backend/scripts/Test-Backend.ps1`; exige `COMUNIBOT_TEST_DATABASE` y falla si se omite alguna prueba. Ver [verificación y CI](docs/verificacion-backend.md).

## Abrir el panel local preparado

En Windows, abre **Abrir-Comunibot.cmd** desde la carpeta del proyecto. Requisitos, arranque por PowerShell y migraciones explícitas: [desarrollo local](docs/desarrollo-local.md).

El chat también ofrece un [catálogo comunitario de 50 preguntas](docs/preguntas-comunitarias.md): escribe **temas** para comenzar. Requiere migración 017 y fuentes importadas/aprobadas.

### Presentación de avances — 14/11/2026

[Informe PDF](entregables/Comunibot-Avances-2026-11-14.pdf) · [Guion de demostración](docs/presentacion-avances-2026-11-14.md) · [Estado y validaciones](docs/avance-proyecto.md).

## Despliegue

Repositorio privado: https://github.com/CesarReyes2023/comunibot. Configuración de Railway, Vercel y cuentas en Production: [guía de despliegue](docs/despliegue-railway-vercel.md). La preparación local está validada; el despliegue remoto sigue pendiente.
