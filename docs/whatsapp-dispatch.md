# WhatsApp: despacho manual de acuses aprobados

Incremento del 6 de noviembre de 2026. Implementa el transporte HTTP hacia Meta y
la persistencia de intentos, con envío desactivado por defecto. No valida una
cuenta real. Las notificaciones de entrega se incorporan en un incremento separado,
documentado en [estados de entrega](whatsapp-delivery.md).

## Alcance y arquitectura

- Domain: `WhatsAppDispatch` define elegibilidad temporal y formato del destinatario.
- Application: `DispatchWhatsAppOutbox`, `IWhatsAppDispatchStore` e `IWhatsAppSender`
  coordinan reserva, transporte y registro del resultado.
- Infrastructure: `PostgresWhatsAppDispatchStore` implementa bloqueos, transacciones
  y auditoría. La migración 008 conserva las versiones 001–007.
- WhatsApp: `MetaWhatsAppSender` implementa el protocolo de Meta mediante HttpClient.
- Api: registra configuración/HTTP y expone el despacho administrativo en Development.

Se conserva el monolito modular. No hay un worker de envío ni despacho automático
al aprobar. El frontend muestra los nuevos estados, sin agregar un botón de envío.
La identidad externa continúa pendiente; se avanza este bloque mientras se define
ese proveedor, sin declarar cerrado el bloque de identidad.

## Contrato HTTP

`POST /api/whatsapp/outbox/{id}/dispatch`, sin cuerpo, requiere JWT Administrator.
Un operador no puede despachar aunque tenga acceso a la conversación. Solo se
registra en Development. No permite indicar texto, destinatario ni número de negocio.

| Respuesta | Significado |
| --- | --- |
| 200 | Resultado registrado, o intento existente; consultar `state` |
| 400 | UUID vacío |
| 401 / 403 | Credencial inválida / rol no permitido |
| 404 | Acuse no disponible |
| 409 | Falta aprobación, cancelado, texto incompatible o envío no elegible |
| 503 | Envío desactivado o configuración incompleta |

El resultado contiene `outboxId`, `state` y `providerMessageId` cuando se conoce.
Un 200 no significa que el mensaje fue entregado. La consulta habitual de outbox
también muestra `state`, pero mantiene su contrato sin incorporar el identificador
del destinatario. Repetir el POST con el mismo ID no realiza otro envío.

## Elegibilidad

Solo se reserva un acuse `approved`, de tipo acknowledgement y con el texto fijo
vigente de `ReviewWhatsAppOutbox`. El número de negocio debe coincidir con la
configuración. El destinatario proviene de la entrada persistida y debe ser numérico.
No se generan solicitudes a instituciones ni textos de IA desde este endpoint.

Se toma la fecha de proveedor más reciente de la misma combinación de número de
negocio y remitente. Se rechazan fechas futuras y mensajes fuera de una ventana
local de 23 horas y 50 minutos. El margen de diez minutos evita acercarse al límite
de respuesta libre de 24 horas del proveedor. La aplicación vuelve a comprobar el
vencimiento antes de llamar al transporte. No se implementan plantillas para
conversaciones fuera de ventana.

## Estados y concurrencia

| Estado | Interpretación |
| --- | --- |
| `pending_review` | Falta revisión |
| `approved` | Aprobado; todavía cancelable y no reservado |
| `cancelled` | Cancelación definitiva anterior al despacho |
| `dispatching` | Intento persistido; resultado todavía no registrado |
| `accepted` | Meta devolvió un ID; entrega aún no confirmada |
| `rejected` | Rechazo HTTP 4xx distinto de 408, o vencimiento antes del transporte |
| `unknown` | Timeout, error de transporte, 408/5xx, redirección o respuesta no interpretable |

La reserva bloquea conversación y después outbox, inserta un único intento por
acuse y registra `dispatching` de forma atómica. Una cancelación que se confirme
primero impide reservar; una reserva que gane impide cancelar. Esto amplía la regla
anterior de cancelación: no se promete detener un envío ya iniciado.

La llamada externa se realiza fuera de la transacción. No sigue redirecciones,
no reintenta y limita el tiempo y tamaño de respuesta. Solo se llama al host fijo
`graph.facebook.com`; la versión se valida sintácticamente y no permite alterar
la ruta o el destino. El token se coloca en Authorization, nunca en la URL.

Tras la reserva, desconectar el cliente HTTP no cancela el registro del resultado:
el transporte y la finalización tienen tiempos máximos propios. El resultado y su
evento de auditoría se confirman juntos, usando la identidad que inició el intento.
Los eventos no incluyen texto, destinatarios, tokens ni respuestas crudas de Meta.

Un fallo del proceso después de reservar puede dejar `dispatching`; un fallo al
persistir después de enviar también. Repetir la petición devuelve ese estado sin
reenviar. No existe todavía reconciliación automática, recuperación administrativa
ni reintento manual de esos intentos. Requieren investigación operativa. Esta
decisión evita duplicar envíos, pero puede dejar acuses sin enviar; no garantiza
entrega exactamente una vez.

No se agrega un mensaje assistant al historial solo por aceptación HTTP. Los
estados `sent`, `delivered`, `read` y `failed` se registran por callback y se consultan
en `GET /api/whatsapp/outbox/{id}/delivery`, separados del resultado del despacho.

## Configuración y activación futura

Aplicar explícitamente `dotnet run --project backend/src/Comunibot.Api -- --migrate`
con la conexión configurada. Readiness exige versión 010 y acceso a intentos y eventos de entrega.

Para una prueba futura con cuenta autorizada, configurar únicamente en el entorno:

| Variable | Uso |
| --- | --- |
| `WhatsApp__SendingEnabled` | `true` activa el transporte; por defecto false |
| `WhatsApp__PhoneNumberId` | Número de negocio permitido, igual al de recepción |
| `WhatsApp__ApiVersion` | Versión habilitada en la aplicación Meta, formato vN.N |
| `WhatsApp__AccessToken` | Credencial de Meta para ese número, fuera del repositorio |

No se fija una versión supuestamente vigente ni se proporciona una credencial de
ejemplo utilizable. Sin configuración, la ruta devuelve 503 y no reserva intentos.
La cuenta, permisos, ventana y condiciones de uso deben verificarse al conectar
el proveedor. El administrador debe estar autorizado a responder al remitente;
este acuse no sustituye el consentimiento ciudadano para trámites formales.

## Evidencia y próximos pasos

Validación original del despacho: 130 pruebas de backend aprobadas sin omisiones, con compilación Release
y PostgreSQL real; 9 pruebas de interfaz aprobadas y build TypeScript/Vite correcto.
El reporte backend es `TestResults/ddb92410b01f489aa877841a2dc0f5f1/backend.trx`.
La migración 008 se aplicó explícitamente también a la base de desarrollo local
`comunibot`; la API reiniciada pasó readiness y el endpoint de despacho respondió
503 con `SendingEnabled=false`. No se activó una cuenta externa ni se enviaron mensajes.

Las pruebas de transporte interceptan HTTP con un handler sintético; verifican
payload, autenticación, destino, aceptación, rechazos y resultados ambiguos. Las
pruebas PostgreSQL ejercitan migración repetible, concurrencia, deduplicación,
cancelación contra reserva, autorización, elegibilidad, rollback y reapertura de
conexiones. Ninguna de ellas envía mensajes a Meta.

La validación posterior de callbacks registra 143 pruebas aprobadas; ver [evidencia](whatsapp-delivery.md).

Pendientes: cuenta real, recuperación de intentos sin identificador de proveedor,
operación productiva y medios. Identidad externa sigue sin cerrar.

Referencias oficiales consultadas:
- [Colección de Meta: enviar texto](https://www.postman.com/meta/whatsapp-business-platform/request/8gvd47s/send-text-message).
- [WhatsApp Business Messaging Policy, ventana de atención](https://business.whatsapp.com/policy).
