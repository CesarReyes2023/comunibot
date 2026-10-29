# Identidad, permisos y auditoría

## Alcance de este incremento

La API valida tokens JWT y aplica roles a los endpoints del piloto. No es un servidor de identidad: no registra usuarios, almacena contraseñas ni expone un endpoint que emita tokens. El proveedor real de identidad y la asignación de operadores siguen pendientes de configuración.

Se usa el middleware oficial de [JWT bearer de ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-jwt-bearer-authentication?view=aspnetcore-8.0). Se validan firma, emisor, audiencia y vencimiento. Los claims `sub` e `iss` deben ser únicos, no vacíos y de hasta 256 caracteres. El claim de rol se llama `role`, con valores sensibles a mayúsculas.

| Credencial / rol | Chat e historial |
| --- | --- |
| Sin token, token vencido o inválido | 401 |
| Operator | Permitido |
| Administrator | Permitido |
| Curator u otro rol | 403 |

Los operadores autorizados pueden acceder a todas las conversaciones del piloto. No existe aún separación por organización, asignación de casos ni acceso ciudadano al historial. `/chat` e historial se mantienen disponibles únicamente en Development. Salud y readiness permiten acceso anónimo; las futuras rutas requieren autenticación por defecto.

## Proveedor externo

Configurar `Authentication__Authority` con la URL HTTPS del proveedor OIDC y `Authentication__Audience` con la audiencia de la API. La configuración y claves públicas se obtienen del proveedor; se aceptan firmas RS256 y ES256. El proveedor debe emitir `sub`, `iss` y `role` conforme al contrato anterior.

Sin configuración válida no se aceptan tokens. No se ha validado todavía un proveedor real. No guardar tokens, claves ni credenciales en appsettings versionados. El login interactivo, MFA y administración de usuarios deben integrarse con el proveedor seleccionado.

## Pruebas locales

En PowerShell, desde la raíz y antes de iniciar la API:

```powershell
# Si la política local bloquea scripts, permite su ejecución solo en esta terminal.
Set-ExecutionPolicy -Scope Process Bypass
$token = & ./backend/scripts/New-LocalOperatorToken.ps1 -Role Operator
# Mantener también ConnectionStrings__Comunibot en esta terminal.
dotnet run --project backend/src/Comunibot.Api -- --migrate
dotnet run --project backend/src/Comunibot.Api --launch-profile http
```

El helper crea una clave aleatoria en `Authentication__DevelopmentSigningKey` si falta y devuelve un token de 30 minutos. La clave vive en el entorno de esa terminal y se hereda al arrancar la API. Un token generado con otra clave no funciona. Esta firma simétrica se rechaza fuera de Development; no usarla en producción.

El archivo `.http` lee `COMUNIBOT_OPERATOR_TOKEN` del entorno del cliente HTTP. Esa variable debe contener el token y estar disponible en el proceso del IDE que envía las solicitudes; cambiarla en otra terminal no modifica el entorno de un IDE ya abierto.

Para probar solicitudes, en otra terminal que tenga el token (sin guardarlo en el repositorio), usar `Authorization: Bearer <token>`. También puede iniciarse la API en otra terminal que comparta explícitamente la misma variable de clave. No se reintentan automáticamente escrituras, pues la idempotencia se implementará con WhatsApp.

## Auditoría persistida

La migración 002 crea `audit_events`: sujeto, emisor, acción, ID de conversación y fecha UTC. No tiene campos de mensaje, respuesta, cabeceras, tokens, IP ni datos de contacto. Acciones: `conversation.created`, `conversation.appended`, `conversation.read`, `conversation.not_found`.

Crear/agregar mensajes y registrar su evento se realiza en una sola transacción. Si falla la auditoría, no se guardan mensajes. Leer un historial requiere persistir el evento antes de devolver el resultado. El evento de lectura registra el acceso realizado en la base; no garantiza que el cliente haya recibido la respuesta HTTP.

Los rechazos 401/403 se producen antes del acceso a persistencia; no generan eventos de conversación. La auditoría de cambios de conocimiento, usuarios, envíos y aprobaciones se añadirá junto con esos módulos. No existe aún exportación administrativa ni almacenamiento inmutable. Antes de producción hacen falta credenciales de migración separadas de las de ejecución, privilegios mínimos y política de retención revisada.

## Verificación

La revisión de acuses de WhatsApp usa las mismas credenciales y roles, con rutas limitadas a Development. La migración 005 agrega auditoría separada en `whatsapp_outbox_events`; creación, aprobación y cancelación son atómicas con su evento, y las lecturas se auditan antes de responder. No se aceptan actores desde el cuerpo ni textos libres. Aprobar un acuse no autoriza solicitudes en nombre del ciudadano. Ver [outbox](whatsapp-outbox.md) para contratos y limitaciones.

Las pruebas HTTP utilizan JWT reales y middleware real, con persistencia simulada. Verifican 401, 403, roles permitidos y rechazo por firma, emisor, audiencia, vencimiento o sujeto incorrectos. La prueba PostgreSQL, activada mediante `COMUNIBOT_TEST_DATABASE`, verifica migraciones repetibles, eventos, persistencia y rollback si falla la auditoría. Son verificaciones distintas; una no sustituye a la otra.

Validación de este incremento: 22 pruebas aprobadas, sin omisiones, incluyendo PostgreSQL en la base local `comunibot_tests`. Las migraciones se aplicaron a esa base de pruebas; ejecutar `--migrate` explícitamente para actualizar la base del piloto. El proveedor OIDC real aún no se ha probado. NuGet mostró una advertencia de consulta de vulnerabilidades por restricciones de red.
