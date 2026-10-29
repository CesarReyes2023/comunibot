# Migración a .NET 10

Los seis proyectos apuntan a `net10.0`; `global.json` solicita SDK 10.0.403 con `latestPatch`, sin versiones preliminares. JWT Bearer y MVC Testing usan 10.0.14. Se elimina la referencia no utilizada a `Microsoft.AspNetCore.OpenApi`; la documentación HTTP sigue usando Swashbuckle. Las migraciones SQL y los contratos HTTP no cambian.

## SDK local de este workspace

El SDK oficial se descarga en `.local/dotnet10`, verificando SHA512 contra los metadatos de Microsoft. Esa carpeta no se versiona y no modifica la instalación global. En una nueva terminal PowerShell, desde la raíz:

```powershell
$env:DOTNET_ROOT = (Resolve-Path .local/dotnet10).Path
$env:PATH = "$env:DOTNET_ROOT;$env:PATH"
dotnet --version
```

En otros equipos, instalar el SDK indicado en `global.json` desde [Microsoft](https://dotnet.microsoft.com/en-us/download/dotnet/10.0). El SDK local de este workspace no se distribuye con Git. El IDE también debe usar .NET 10; abrirlo desde una terminal con este entorno si no tiene una instalación global compatible.

## Validación

Resultado del 28 de octubre de 2026: restauración completada desde NuGet, compilación Release y 73 pruebas aprobadas sin omisiones con PostgreSQL local real. Incluye la comprobación de Swagger autenticada con JWT de operador; se conserva la política de autorización existente. La consulta `dotnet list backend/Comunibot.sln package --vulnerable --include-transitive --no-restore` no reportó vulnerabilidades conocidas en los orígenes consultados. Esto no equivale a una auditoría completa de seguridad.

Configurar `COMUNIBOT_TEST_DATABASE` con una base dedicada y ejecutar `./backend/scripts/Test-Backend.ps1` para restaurar, compilar en Release y comprobar que no se omiten pruebas. La suite incluye generación del documento Swagger, además de autenticación, webhooks, persistencia, consumidor y outbox. La CI obtiene el SDK de `global.json`; todavía requiere ejecución en un remoto.

Referencia de versiones y checksums: [metadatos oficiales de .NET 10](https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json).
