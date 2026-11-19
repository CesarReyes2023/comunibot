# Panel de operación React + TypeScript

Actualización del 7 de noviembre: se incorpora formulario Usuario/Contraseña para
una cuenta persistente local con rol Administrator. El botón Iniciar sesión consume
`POST /api/auth/local/login`; el acceso mediante token permanece como alternativa.
Ver [acceso local](acceso-local.md). Se verificó login y logout reales con la API y
PostgreSQL, además de 10 pruebas de interfaz con HTTP simulado. Las instrucciones
anteriores de pegar token aplican únicamente al acceso alternativo.

El 6 de noviembre de 2026 el usuario cambió la prioridad y pidió implementar el
frontend actual. Se conserva la ubicación `frontend/comunibot-test`, migrando JSX a
TSX con comprobación estricta de tipos y manteniendo el backend modular.

## Funcionalidades

El recorrido MVP incorpora **Fuentes** (solo administradores), **Revisión de borradores**,
**Atención humana** y **Casos**: confirmación de revisión, control de versión, colas
y seguimiento interno. La aprobación local no acredita consentimiento ciudadano
ni habilita envíos. Las fuentes de [fuentes-piloto.md](fuentes-piloto.md) están pendientes.

- Acceso local por token JWT y salida explícita. La API comprueba la credencial
  mediante su documento Swagger protegido; el navegador usa los claims solo para
  mostrar identidad y navegación. No genera tokens ni concede permisos.
- Resumen con readiness real y estado de sesión, sin estadísticas inventadas.
- Chat, nueva conversación e historial por UUID. Muestra el ID confirmado al guardar.
- Registro, consulta, habilitación y baja de operadores para administradores.
- Asignación y retiro de conversaciones para administradores.
- Preparación y consulta de acuses; aprobación y cancelación con estados del backend.
- Formularios con validación, bloqueo de envíos duplicados durante una operación,
  errores HTTP y confirmación de bajas/cancelaciones. No reintenta escrituras.
- Navegación y formularios adaptables a escritorio y móvil. El estado se conserva
  al cambiar de sección dentro de la sesión.

## Arranque

Desde la raíz, preparar SDK y PostgreSQL según `desarrollo-local.md`. En la terminal
que iniciará la API:

```powershell
Set-ExecutionPolicy -Scope Process Bypass
$env:DOTNET_ROOT = (Resolve-Path .local/dotnet10).Path
$env:PATH = "$env:DOTNET_ROOT;$env:PATH"
./backend/scripts/Use-LocalAdmin.ps1
$env:COMUNIBOT_OPERATOR_TOKEN | Set-Clipboard
dotnet run --project backend/src/Comunibot.Api --launch-profile http
```

En otra terminal:

```powershell
cd frontend/comunibot-test
npm.cmd ci
npm.cmd run dev
```

Abrir http://127.0.0.1:5180 y pegar el token. Limpiar el portapapeles al terminar.
El token dura 30 minutos y requiere la misma clave del proceso API. Una API que
ya estaba iniciada con otra clave no lo aceptará. Si la política local bloquea
scripts, el cambio mostrado afecta solo esa terminal.

Vite escucha en loopback y reenvía `/api`, `/chat` y `/swagger` a
`127.0.0.1:5105`; no se amplía CORS. El build genera archivos estáticos, pero un
hosting real requerirá proxy y autenticación productiva. Los endpoints operativos
siguen limitados a Development.

## Comprobación

```powershell
cd frontend/comunibot-test
npm.cmd run build
npm.cmd test
```

Build ejecuta TypeScript y Vite. Las pruebas Playwright utilizan Chrome instalado
y respuestas HTTP simuladas para verificar interfaz, permisos visuales, errores,
chat, asignación, outbox, expiración y móvil. No equivalen a integración con
PostgreSQL, Meta o un proveedor de identidad. Se puede seleccionar otro canal
instalado con `PLAYWRIGHT_CHANNEL`. No se graban traces, videos ni capturas de tokens.
Las pruebas usan un servidor exclusivo en el puerto 5184 y nunca reutilizan otro
sitio abierto en el equipo.

Para la prueba de integración real, iniciar previamente la API con PostgreSQL y
ejecutar desde una terminal que tenga un token Administrator válido para esa API:

```powershell
$env:COMUNIBOT_LIVE_TESTS = '1'
npm.cmd test
Remove-Item Env:COMUNIBOT_LIVE_TESTS
```

Este modo no simula HTTP: registra y deshabilita un operador ficticio, guarda y
consulta una conversación y aplica/retira su asignación. Conserva los datos
sintéticos y la auditoría; genera capturas del resumen en `entregables/`, sin
capturar tokens. No comprueba la integración real de outbox ni la cuenta Meta.

## Límites vigentes

Validación del 6 de noviembre de 2026: compilación TypeScript + Vite aprobada,
8 pruebas de interfaz aprobadas con HTTP simulado y 1 prueba de navegador aprobada
contra la API local y PostgreSQL reales. Esta última verificó acceso de administrador,
registro/consulta/baja de operador, escritura/lectura de historial y asignación/retiro.
Se inspeccionaron capturas de escritorio y móvil. La revisión de acuses se verificó
en la suite de interfaz con HTTP simulado; no se declara integración real de ese flujo.

El backend no ofrece listados paginados de conversaciones, operadores o acuses;
se consulta por identificador. El UUID de inbox debe provenir de una entrada real
procesada en pruebas, no del ID de Meta. No se fabrican entradas desde el panel.

Los datos y tokens solo viven en memoria: recargar cierra la sesión. No existe
todavía renovación automática ni login OIDC. Las respuestas del chat son fijas.
Aprobar un acuse no envía WhatsApp y no sustituye consentimiento ciudadano.
El backend incorpora despacho manual opcional, desactivado por defecto. El panel
solo consulta sus estados y bloquea revisión/cancelación una vez iniciado; no
ofrece todavía una acción de despacho. Ver `whatsapp-dispatch.md`.
Conocimiento, RAG, solicitudes formales, casos y plazos se presentan como próximos
módulos, sin pantallas que simulen persistencia inexistente.

Referencia de la migración: [React: TypeScript](https://react.dev/learn/typescript).

## Estabilización de las funciones actuales

Casos ofrece únicamente transiciones válidas para el estado cargado. La integración admite acceso local por variables de entorno y comprueba recuperación tras recargar. Ver [cobertura y ejecución reproducible](estabilizacion-local.md).

En el equipo preparado, **Abrir-Comunibot.cmd** inicia y abre el entorno completo. También se puede ejecutar **backend/scripts/Start-LocalPanel.ps1 -OpenBrowser**. Requisitos y migraciones explícitas en [desarrollo local](desarrollo-local.md).

## Bandeja de conversaciones (14 de noviembre)

GET /api/conversations incorpora metadatos paginados, permisos por asignación exacta y auditoría transaccional. El panel abre historiales desde la bandeja. No requiere migración nueva. Ver [contrato y límites](bandeja-conversaciones.md).

## Idioma principal — 19/11/2026

La interfaz web utiliza inglés, incluido lang=en, navegación, acceso, ayudas, errores y fechas en en-US. Los mensajes ciudadanos, respuestas del backend y fuentes conservan su contenido original. Las sugerencias del chat tienen etiquetas en inglés y envían los comandos españoles que admite el piloto actual; la interfaz indica esta limitación. No se declara soporte de conversación bilingüe ni se modifica conocimiento aprobado.

Validación de este cambio: compilación TypeScript/Vite correcta y 18 pruebas de interfaz con HTTP simulado aprobadas, incluyendo navegación, errores, historial, roles y pantalla móvil. Se actualizaron los selectores de integración real; esos recorridos no se ejecutaron en este cambio de idioma. No se realizó un despliegue remoto.

## Inglés en toda la experiencia — ampliación del 19/11/2026

El backend y las sugerencias del panel ya utilizan inglés. Se reemplaza la limitación anterior del chat en español: usar topics, garbage/recycling, confirm, restart y human. Las 50 fichas tienen preguntas, títulos y orientación en inglés; sus traducciones se importan como revisiones nuevas. Las claves basura/reciclaje se conservan por compatibilidad de persistencia y se presentan como Garbage/Recycling.
