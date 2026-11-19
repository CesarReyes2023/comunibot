# WhatsApp: recepción segura

## Alcance implementado

La preparación y revisión local de acuses está implementada en una [bandeja de salida](whatsapp-outbox.md), con migración 005. La migración 008 agrega [despacho manual opcional](whatsapp-dispatch.md), desactivado por defecto. Aprobar una entrada no envía mensajes. Los callbacks se registran y consultan con la migración 009; ver [entrega](whatsapp-delivery.md). La cuenta real sigue pendiente.

`GET /api/webhooks/whatsapp` verifica la suscripción y devuelve el challenge como texto. `POST` valida la firma sobre los bytes originales, normaliza los mensajes y los guarda en una bandeja PostgreSQL. No requiere JWT de operador: la autenticidad de los POST depende de la firma HMAC-SHA256 de Meta.

El consumidor opcional transforma textos pendientes en mensajes de conversación. Todavía no ejecuta clasificación, procesa archivos ni envía respuestas automáticamente. El despacho se invoca por separado. No se ha conectado una cuenta real de Meta ni publicado la API.

## Arquitectura

- `Comunibot.WhatsApp/Webhooks`: firma y lectura del contrato del proveedor; depende de Application, no de ASP.NET ni PostgreSQL.
- `Application/Messaging`: mensaje normalizado y contrato `IWhatsAppInbox`.
- `Api/WhatsApp`: HTTP, límite de cuerpo, configuración y códigos de respuesta.
- `Infrastructure/Persistence`: implementación de la bandeja (003) y su procesamiento transaccional (004).

El receptor no utiliza `ICurrentOperator`: la entrada de un ciudadano por Meta no es una acción de un operador. El registro de bandeja conserva procedencia e instante de recepción. No se fabrica identidad de operador ni se reutiliza un ID de mensaje como ID de conversación.

## Configuración

Variables de entorno del proceso API:

| Variable | Uso |
| --- | --- |
| `WhatsApp__VerifyToken` | Valor elegido para verificar la suscripción GET; debe coincidir con la configuración en Meta. |
| `WhatsApp__AppSecret` | App Secret de Meta utilizado para comprobar la firma de POST. Es distinto del verify token y del access token. |
| `WhatsApp__PhoneNumberId` | ID del número de negocio receptor permitido para el piloto. |
| `ConnectionStrings__Comunibot` | Conexión PostgreSQL, con migración 010 aplicada. |

No guardar secretos en appsettings versionados ni en logs. Sin alguna de las tres opciones de WhatsApp, el webhook devuelve 503. La validación local puede usar valores ficticios; no constituyen una conexión con WhatsApp real.

Antes de arrancar la API:

```powershell
dotnet run --project backend/src/Comunibot.Api -- --migrate
dotnet run --project backend/src/Comunibot.Api --launch-profile http
```

Para conectar Meta posteriormente se necesita una URL HTTPS accesible que termine en `/api/webhooks/whatsapp`, configurar la suscripción de mensajes y cargar los secretos en el entorno de despliegue. El callback está registrado también fuera de Development, pero no se debe publicar el piloto solo por tener este endpoint. No registrar la query de verificación, pues contiene el verify token.

## Contrato de recepción

| Situación | Resultado |
| --- | --- |
| GET válido | 200, challenge en texto plano |
| GET con token incorrecto | 403 |
| Configuración incompleta | 503 |
| Firma ausente, malformada o incorrecta | 401; no accede a la base |
| Cuerpo mayor de 1 MiB | 413, incluso sin Content-Length |
| JSON o mensaje inválido | 400, no persiste parcialmente el lote |
| Mensaje para otro PhoneNumberId | 403 |
| Lote guardado o repetido | 200 |
| Fallo de persistencia | 5xx, no confirma recepción |

Se recorren todas las entradas y cambios de tipo `messages`. Máximo local: 1000 mensajes por petición y profundidad JSON 32. El texto se conserva sin truncarlo, con límite local de 65536 caracteres; esto no modifica los límites del proveedor.

Los mensajes de texto se guardan con estado `pending`. Los demás tipos se registran como `unsupported` con identificadores, remitente, tipo y fechas, pero sin descargar archivos ni guardar su contenido o referencias multimedia. Por tanto, el contenido de medios no se podrá recuperar desde esta bandeja: su soporte sigue pendiente. Las notificaciones de entrega se validan y persisten según [estados de entrega](whatsapp-delivery.md); otros campos no utilizados se omiten.

La bandeja contiene datos personales (identificador del remitente y texto), a diferencia de los eventos de auditoría de operadores. No se guarda el JSON original, perfiles de contactos, firmas o secretos. Usar mensajes sintéticos durante el desarrollo; faltan controles de retención, tratamiento de medios y flujo de consentimiento antes del piloto con ciudadanos.

## Idempotencia y transacciones

La combinación `(phone_number_id, provider_message_id)` es única. Un reintento no crea otra fila ni sobrescribe la primera versión. El lote de mensajes se guarda en una transacción; si falla una fila, se revierte ese lote. En peticiones mixtas, el lote de estados tiene una transacción independiente; ambos se deduplican al reintentar y solo se devuelve 200 cuando terminan los dos. El orden estable de inserción reduce conflictos entre lotes concurrentes. Esto garantiza deduplicación de recepción, no procesamiento o envío exactamente una vez.

El timestamp del proveedor se conserva como dato del mensaje; no se usa como barrera contra reintentos tardíos. La firma y la clave única protegen la recepción. Readiness exige migración 010 y acceso a bandeja, conversaciones, outbox, intentos y eventos, incluidos los de entrega.

## Pruebas y siguiente incremento

Las pruebas HTTP usan firmas reales calculadas con secretos sintéticos y un almacén simulado. Las pruebas PostgreSQL verifican ocho reintentos simultáneos, persistencia desde otra conexión, ausencia de sobrescritura y rollback de un lote inválido. Se activan con `COMUNIBOT_TEST_DATABASE` sobre una base dedicada.

Validación de este incremento: 39 pruebas aprobadas, sin omisiones, con PostgreSQL en `comunibot_tests`. La migración 003 se aplicó a la base de pruebas, no a la base del piloto. NuGet conservó una advertencia de consulta de vulnerabilidades por restricciones de red.

La outbox con preparación y revisión local está implementada; ver `whatsapp-outbox.md`. El despacho manual y el tratamiento conservador de fallos ambiguos se describen en `whatsapp-dispatch.md`. El registro de estados y su conciliación por identificador están implementados; falta recuperar intentos sin identificador y conectar el proveedor real para verificar el recorrido completo. El cierre del módulo requiere validar ese recorrido completo.

## Consumo de bandeja y conversaciones (27 de octubre de 2026)

La migración 004 amplía los estados y crea `whatsapp_conversations` y `whatsapp_processing_events`, sin modificar las migraciones anteriores. Para activarlo, desde la raíz y con la conexión configurada:

```powershell
dotnet run --project backend/src/Comunibot.Api -- --migrate
$env:WhatsApp__ProcessingEnabled = 'true'
dotnet run --project backend/src/Comunibot.Api --launch-profile http
```

El consumidor está desactivado por defecto. `ProcessWhatsAppInbox` en Application decide si el texto cumple las reglas de Domain. Infrastructure selecciona un pendiente y confirma su procesamiento en una transacción. El servicio alojado en Api solo programa la ejecución, crea scopes y gestiona parada y reintentos; no contiene SQL ni reglas de mensajes.

- Cada combinación de número de negocio y remitente mantiene una conversación; números o remitentes distintos no se mezclan. Aún no hay cierre o rotación de sesiones.
- Un texto válido crea un mensaje `citizen`, conserva la referencia a la entrada y pasa a `processed`. No genera una respuesta ficticia del asistente.
- Texto en blanco o de más de 4000 caracteres pasa a `rejected`, con código fijo y sin truncamiento. Los medios permanecen en `unsupported`.
- Mensaje, vínculo, estado y evento se confirman juntos. Un fallo revierte todo y mantiene la entrada pendiente; un reinicio puede reanudarla. Los duplicados de webhook no crean otra conversación ni otro mensaje.
- El evento contiene únicamente ID de entrada, resultado y fecha. No fabrica una identidad de operador ni copia texto, remitente o credenciales al registro de eventos o logs.

Se usa un bloqueo transaccional de consumidor para serializar transacciones cortas entre instancias del mismo backend. El orden es de recepción local (`received_at`, luego ID), no el timestamp de Meta. El historial refleja procesamiento local; la fecha enviada por Meta permanece en la bandeja. No se realizan llamadas externas dentro de la transacción.

El worker consulta cada 2 segundos cuando no hay trabajo y espera 50 ms entre mensajes procesados. Ante un fallo espera 10 segundos y reintenta, sin límite ni dead-letter para errores inesperados en esta etapa. Un error persistente puede bloquear el primer pendiente: se requiere intervención operativa; no se descarta silenciosamente. No es una solución de alto volumen ni una garantía de envío exactamente una vez.

Las pruebas usan un esquema aislado en la base de pruebas para verificar migraciones repetibles, consumidores concurrentes, separación por remitente/número, deduplicación después de reabrir conexiones, rechazo de texto y rollback ante fallo del evento final. El usuario de pruebas necesita permiso para crear esquemas. La activación y parada del worker se verifican con almacenamiento simulado. La salida manual tiene pruebas separadas; la cuenta real de WhatsApp sigue pendiente.

## Fuentes del contrato de recepción

Validación del consumidor: 55 pruebas aprobadas, sin omisiones, incluyendo PostgreSQL real en `comunibot_tests` y el esquema aislado del consumidor. Backend compilado. La migración 004 se aplicó en pruebas; la base del piloto requiere ejecutar `--migrate`. NuGet mantuvo la advertencia NU1900 por la consulta de vulnerabilidades bloqueada; esta ejecución no valida vulnerabilidades ni conexión con Meta.

- [Ejemplo de validación de webhooks publicado por Meta](https://github.com/fbsamples/whatsapp-api-examples/blob/main/signature-validation-with-webhooks-payloads/app.py): handshake y cálculo sobre cuerpo original.
- [Guía de seguridad del ejemplo Business Messaging de Meta](https://github.com/fbsamples/business-messaging-sample-tech-provider-app/blob/main/CONTRIBUTING.md): firma `X-Hub-Signature-256` con App Secret.
- [Colección de webhooks de Meta en Postman](https://www.postman.com/meta/whatsapp-business-platform/folder/lboq68h/webhooks): suscripción de la aplicación y callbacks.

La consulta directa del portal developers.facebook.com devolvió 429 durante esta revisión; se contrastó con los recursos oficiales anteriores. La compatibilidad final debe validarse con los eventos de la cuenta real.
