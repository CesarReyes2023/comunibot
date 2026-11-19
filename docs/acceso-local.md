# Cuenta persistente para pruebas locales

Por decisión del usuario, se pospone la identidad externa y se incorpora acceso con usuario y contraseña independiente para Development. No requiere correo, Google Cloud ni acceso a Gmail. La contraseña no se incluye en el repositorio, configuración versionada ni documentación.

La migración explícita 010 crea `local_accounts` y `local_account_events`. Las cuentas usan un sujeto estable generado, rol Administrator y contraseña derivada con PBKDF2-HMAC-SHA256, 600000 iteraciones y sal aleatoria de 32 bytes. Referencia: [OWASP Password Storage](https://cheatsheetseries.owasp.org/cheatsheets/Password_Storage_Cheat_Sheet.html). Crear una cuenta existente falla; no cambia su contraseña silenciosamente.

Application define `ILocalAccounts`; Infrastructure implementa persistencia, hashing, bloqueo y eventos; Api expone el acceso y emite el JWT. `Program.cs` solo compone y despacha el comando de creación. No se alteran las migraciones anteriores.

## Preparar una cuenta

Configurar SDK, conexión y entorno según [desarrollo local](desarrollo-local.md). Aplicar migraciones explícitamente antes de crear la cuenta:

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet run --project backend/src/Comunibot.Api -- --migrate
./backend/scripts/New-LocalAdministrator.ps1 -Username admin
```

El script solicita la contraseña con entrada oculta y limpia las variables temporales. La API debe arrancar con `Authentication__DevelopmentSigningKey` de al menos 32 bytes, usando la configuración local existente. El comando `--create-local-admin` solo funciona en Development y no existe una ruta pública de registro. La cuenta persiste al reiniciar; no es necesario recrearla ni pegar un token en el panel.

## Inicio de sesión

En el panel, introducir Usuario y Contraseña y pulsar Iniciar sesión. `POST /api/auth/local/login` valida la cuenta y devuelve un JWT de 30 minutos con rol del servidor. La sesión se mantiene solo en memoria. La contraseña se elimina del estado del formulario tras el intento; nunca se almacena en localStorage o sessionStorage. El acceso por token se conserva para las pruebas anteriores.

Se permiten diez solicitudes de login por minuto por proceso; cinco errores de una cuenta bloquean el acceso durante quince minutos. Las respuestas no distinguen entre usuario inexistente, contraseña incorrecta y cuenta bloqueada. Los eventos de cuentas existentes registran creación, acceso o rechazo, sin credenciales.

Los tokens de cuenta local incluyen una marca validada por firma y comprueban `enabled` en cada petición autenticada. Para suspender esta cuenta local durante pruebas se puede actualizar `local_accounts.enabled` mediante mantenimiento autorizado de la base; no confundirla con el directorio de operadores externos. El rol Administrator conserva el acceso administrativo global existente.

## Límites

Validación: 147 pruebas de backend aprobadas sin omisiones con PostgreSQL real
(`TestResults/95b9e82b6a4443839791763cadeb4376/backend.trx`), compilación del panel y
10 pruebas de interfaz con HTTP simulado. Se creó la cuenta solicitada en la base
local, se aplicó la migración 010 y se verificaron login, autorización administrativa
y logout desde Chrome contra API/PostgreSQL reales. No se enviaron mensajes externos.

Esta implementación es exclusivamente local/Development: no habilita registro público, verificación de correo, recuperación de contraseña, MFA ni autenticación productiva. Usar la API en loopback para estas pruebas. Los cambios de contraseña y gestión visual de cuentas locales no forman parte de este incremento. WhatsApp permanece sin envíos reales habilitados.
