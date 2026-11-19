# Piloto local: Queens

Primer alcance confirmado: recolección de basura y reciclaje omitida en Queens.
La respuesta sigue siendo determinista: aún no interpreta un historial, genera documentos ni envía reportes.

## Requisitos y arranque

.NET SDK 10.0.403 (ver `global.json` y [configuración local del SDK](migracion-dotnet10.md)) y Docker Compose, o una instancia PostgreSQL accesible. Ejecutar desde la raíz en PowerShell:

```powershell
$env:POSTGRES_PASSWORD = Read-Host 'Contraseña para PostgreSQL local'
docker compose -f backend/infra/compose.yml up -d --wait
$env:ConnectionStrings__Comunibot = "Host=localhost;Port=5432;Database=comunibot;Username=comunibot;Password=$env:POSTGRES_PASSWORD"
dotnet run --project backend/src/Comunibot.Api -- --migrate
dotnet run --project backend/src/Comunibot.Api --launch-profile http
```

Usar una contraseña local alfanumérica en este ejemplo para evitar caracteres especiales de cadenas de conexión. No guardar credenciales en archivos versionados. Si el volumen ya existe, usar su contraseña original: cambiar la variable no cambia la contraseña almacenada.

La migración se ejecuta explícitamente, tiene registro de versión y bloqueo transaccional. No borra datos y puede repetirse. El volumen conserva los datos al reiniciar el contenedor. Evitar `down -v` si se desea conservarlos.

## Entorno Windows preparado para esta prueba

La instancia local de PostgreSQL 18 usa `127.0.0.1:5433`, guarda sus datos en `.local/pgdata` y contiene las bases `comunibot` y `comunibot_tests`. La contraseña generada está protegida con Windows DPAPI en `.local/postgres-password.dpapi`; se recupera con el mismo usuario de Windows. `.local/.gitignore` excluye estos archivos del control de versiones.

Para volver a arrancar desde la raíz del proyecto, si los procesos están apagados:

```powershell
& 'C:\Program Files\PostgreSQL\18\bin\pg_ctl.exe' -D .local/pgdata -l .local/postgres.log -o '-h 127.0.0.1 -p 5433' -w start
$localSecret = Get-Content .local/postgres-password.dpapi | ConvertTo-SecureString
$localPassword = [System.Net.NetworkCredential]::new('', $localSecret).Password
$env:ConnectionStrings__Comunibot = "Host=127.0.0.1;Port=5433;Database=comunibot;Username=comunibot;Password=$localPassword"
dotnet run --project backend/src/Comunibot.Api -- --migrate
dotnet run --project backend/src/Comunibot.Api --launch-profile http
```

En otra terminal:

```powershell
cd frontend/comunibot-test
npm.cmd run dev
```

Abrir <http://127.0.0.1:5180>. El panel React + TypeScript requiere conectar una sesión con JWT generado en la misma terminal de la API; ver [frontend](frontend.md). Vite conecta `/chat`, `/api` y `/swagger` con la API en el puerto `5105`. Enviar un ejemplo, copiar el ID, pulsar **Nueva conversación** y usar **Cargar historial** con ese ID para verificar la recuperación.

Para las pruebas de integración, en la terminal donde se recuperó la contraseña:

```powershell
$env:COMUNIBOT_TEST_DATABASE = "Host=127.0.0.1;Port=5433;Database=comunibot_tests;Username=comunibot;Password=$localPassword"
dotnet test backend/Comunibot.sln
```

Detener Vite y la API con `Ctrl+C` en sus terminales. Detener esta instancia de PostgreSQL sin borrar los datos:

```powershell
& 'C:\Program Files\PostgreSQL\18\bin\pg_ctl.exe' -D .local/pgdata -m fast -w stop
```

## API

Aplicar las migraciones hasta la 016. Habilitar al operador mediante un token Administrator antes de probar el chat. Ver [registro local de operadores](operadores.md). Un JWT Operator válido sin registro habilitado no basta para crear o consultar conversaciones. El despacho manual de WhatsApp permanece desactivado; ver [despacho](whatsapp-dispatch.md) y [consulta de entrega](whatsapp-delivery.md).

Usar `backend/src/Comunibot.Api/Comunibot.Api.http` o Swagger en la URL de arranque.

- `GET /api/health`: comprueba que el proceso responde; no verifica la base de datos.
- `GET /api/health/ready`: devuelve 200 si PostgreSQL responde y la migración 007 y las tablas están accesibles; 503 si faltan configuración, migración o conexión. No expone detalles de conexión.
- `POST /chat`: recibe `message` y opcionalmente `conversationId`; devuelve `response` y `conversationId`. Sin ID inicia una conversación; con ID agrega un intercambio. Un ID desconocido devuelve 404.
- `GET /api/conversations/{id}`: devuelve mensajes ordenados o 404.
- Mensajes vacíos, de más de 4000 caracteres o un GUID vacío se rechazan con 400.

Chat e historial solo se registran en Development y requieren Authorization: Bearer con rol Operator o Administrator. Antes de arrancar la API, configurar la identidad siguiendo security.md. Usar datos ficticios y acceso local: faltan proveedor de identidad real y controles de retención. El identificador por sí solo no constituye autorización. No se implementa todavía idempotencia para reintentos: corresponde al próximo incremento de webhooks.

## Pruebas

Para consumir la bandeja de WhatsApp, aplicar primero `--migrate` y establecer `$env:WhatsApp__ProcessingEnabled = 'true'` antes de iniciar la API. Ver [WhatsApp](whatsapp.md) para estados, reintentos y límites. Por defecto solo se reciben y almacenan los webhooks.

```powershell
dotnet test backend/Comunibot.sln
```

Para ejecutar la prueba de integración, crear una base dedicada, por ejemplo `comunibot_tests`, y configurar `COMUNIBOT_TEST_DATABASE` con su cadena de conexión antes de ejecutar las pruebas. La prueba aplica el esquema, comprueba persistencia con conexiones nuevas y rollback de un intercambio inválido, y elimina solo sus propios mensajes y conversación. Sin esa variable aparece como omitida, no como aprobada.

Persistencia implementada con consultas parametrizadas y transacciones siguiendo la [documentación de Npgsql](https://www.npgsql.org/doc/basic-usage.html).

Siguientes incrementos: configurar proveedor real de identidad, WhatsApp con deduplicación de eventos, fuentes curadas y RAG, borradores y aprobación ciudadana, casos y plazos validados.

Para validar las secciones de curación, revisión y outbox con datos sintéticos aislados, consultar [integración real aislada](estabilizacion-local.md). El ejecutor requiere compilación Release y limpia solo su esquema de pruebas; no activa envíos externos.

## Abrir el entorno preparado con un solo comando

En Windows, desde el explorador abre `Abrir-Comunibot.cmd` en la raíz del proyecto. Desde PowerShell también puedes usar:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File backend/scripts/Start-LocalPanel.ps1 -OpenBrowser
```

El iniciador comprueba la instancia existente de PostgreSQL en `.local/pgdata`, la API en 5105 y el panel en 5180. Inicia los componentes que falten, verifica también la disponibilidad de la API a través del proxy del panel y abre el navegador si se solicita. Los procesos nuevos se ejecutan en segundo plano. Un mutex evita arranques simultáneos y los puertos ocupados no se liberan matando procesos.

Requiere el entorno previamente preparado: PostgreSQL 18 instalado, SDK en `.local/dotnet10`, backend compilado en Release, dependencias del frontend y contraseña PostgreSQL protegida con DPAPI por el mismo usuario de Windows. No instala dependencias ni crea cuentas. Conserva la cuenta local existente. Una API recién iniciada desactiva el envío y el procesamiento de WhatsApp; una API ya disponible se reutiliza sin cambiar su configuración. Reiniciar la API requiere un nuevo inicio de sesión.

No aplica migraciones por defecto. Si necesitas aplicarlas, detén primero la API del proyecto y ejecuta el iniciador con `-ApplyMigrations`. No reutiliza ni elimina bases de pruebas. Los errores de arranque se consultan en `.local/panel-api.stderr.log`, `.local/panel-vite.stderr.log` y `.local/postgres.log`.

## Catálogo comunitario

La ampliación de preguntas necesita la migración explícita 017. Después de compilar y con la API detenida, Start-LocalPanel.ps1 -ApplyMigrations aplica las migraciones y arranca el panel. Las fuentes se importan mediante la API administrativa; no se aprueban en migraciones. Ver [comandos del catálogo](preguntas-comunitarias.md).

El lanzador espera a que pg_isready confirme disponibilidad después de iniciar PostgreSQL o encontrarlo en recuperación. No elimina archivos ni reinicia una recuperación en curso. Si supera la espera, revisar el log y volver a abrir cuando termine.

El incremento 018 añade el consentimiento de prueba al consumidor guiado. Aplicar migraciones explícitamente antes de iniciar una API nueva. Ver [consentimiento ciudadano](consentimiento-ciudadano.md); el panel normal conserva su condición de prueba de operador y no acepta por un ciudadano.

## Despliegue alojado

Para Railway/Vercel y el acceso de cuentas en Production, ver [despliegue](despliegue-railway-vercel.md). El arranque local conserva DevelopmentSigningKey. No definir Authentication__Accounts__Enabled en los scripts locales existentes ni mezclar claves de ambos modos. El repositorio remoto debe ser privado.
