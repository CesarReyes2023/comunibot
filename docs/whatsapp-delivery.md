# Estados de entrega de WhatsApp

Incremento del 7 de noviembre de 2026. Conserva el despacho manual desactivado por defecto; no envía mensajes adicionales.

## Recepción y persistencia

El webhook existente valida firma HMAC, límite de cuerpo, contrato y `phone_number_id` antes de guardar `statuses`. Cada evento conserva número de negocio, identificador del mensaje, destinatario, estado, timestamp del proveedor e instante de recepción. No conserva el JSON original, contenido del mensaje, precios, perfiles ni descripciones de errores.

La migración explícita `009_whatsapp_delivery.sql` crea un registro de eventos independiente de los intentos de envío. La clave compuesta deduplica el mismo evento por número, mensaje, destinatario, estado y timestamp. El lote de estados se guarda en una transacción con orden estable de inserción. Si falla, el webhook devuelve 5xx para permitir reintento.

Una petición que mezcle mensajes y estados se valida completa antes de persistir. Los mensajes y los estados utilizan transacciones independientes: si falla la segunda, la primera puede haber quedado confirmada. El reintento deduplica ambos registros; no se confirma HTTP 200 hasta que ambos se hayan guardado. No se promete atomicidad conjunta de los dos flujos.

Se admiten hasta 1000 estados por petición, además del límite existente de 1000 mensajes y 1 MiB total. Los estados futuros desconocidos se conservan, pero no se interpretan como entrega.

## Consulta y conciliación

`GET /api/whatsapp/outbox/{id}/delivery` requiere JWT Operator/Administrator y acceso a la conversación. Está disponible solamente en Development, igual que las operaciones actuales de outbox. Un operador debe estar habilitado y asignado por emisor y sujeto exactos. Cada consulta autorizada registra un evento de lectura en la auditoría de outbox; un identificador inexistente o inaccesible devuelve 404.

La respuesta contiene `outboxId`, `dispatchState`, `deliveryState` y `events`. El estado del despacho conserva el resultado HTTP (`accepted`, `unknown`, etc.). La entrega se calcula a partir de callbacks correlacionados por identificador de proveedor, número de negocio y destinatario exactos.

La regla local de consolidación da prioridad a evidencia de lectura, después entrega, después fallo y finalmente envío: `read > delivered > failed > sent`. Es una decisión de presentación de evidencia, no una secuencia obligatoria del proveedor. Los eventos originales permanecen disponibles para revisar contradicciones. Un `failed` tardío no borra una entrega o lectura ya observada; un `sent` tardío no borra un fallo. Sin evidencia reconocida, `deliveryState` es null: no significa entrega fallida.

La conciliación se realiza al consultar, sin actualizar el estado del despacho. Los callbacks recibidos antes de persistir la respuesta de Meta quedan almacenados y se vinculan cuando existe el identificador del proveedor. No requieren un nuevo callback ni generan reenvíos. No se añaden mensajes ficticios al historial ciudadano.

## Arquitectura

- Domain: `WhatsAppDelivery` define la regla de consolidación.
- Application: `IWhatsAppDeliveryStore` y contratos de eventos/consulta.
- WhatsApp: `WhatsAppPayloadParser.ParseStatuses` normaliza el contrato externo.
- Infrastructure: `PostgresWhatsAppDeliveryStore` implementa deduplicación, autorización, auditoría y lectura correlacionada.
- Api: integra la recepción y expone la consulta; `Program.cs` permanece como composición.

## Ejecutar y verificar

Desde la raíz, con SDK y conexión local configurados según [desarrollo local](desarrollo-local.md):

```powershell
dotnet run --project backend/src/Comunibot.Api -- --migrate
./backend/scripts/Test-Backend.ps1 -NoRestore
```

Las migraciones 001–008 no se modifican. Readiness exige la 010 y acceso al registro de entrega. Las pruebas usan callbacks sintéticos firmados y PostgreSQL real; no prueban entrega real por Meta.

Validación del incremento: 143 pruebas aprobadas, cero fallos y cero omisiones, compilación Release en .NET 10. Informe local: `TestResults/7dafee3c3cec4ed0ab8da7709e8c5728/backend.trx`. Incluye duplicados concurrentes, rollback del lote, callbacks previos al resultado del despacho, reapertura de conexión, eventos fuera de orden y aislamiento por número, destinatario e identidad del operador. La migración 009 se aplicó explícitamente a la base local de desarrollo; readiness devolvió 200 y el despacho desactivado devolvió 503.

## Límites pendientes

No se puede atribuir automáticamente un callback a un intento `unknown` o `dispatching` que perdió el identificador de proveedor: el evento se conserva sin asociación y no provoca reenvío. No hay recuperación manual de esos intentos, listado de eventos huérfanos, paginación, visualización en el panel ni diagnósticos por código de error en este incremento. Faltan política de retención para los identificadores personales, cuenta real, medios y validación completa del canal.

La documentación oficial de referencia es [Meta: status webhook](https://developers.facebook.com/documentation/business-messaging/whatsapp/webhooks/reference/messages/status/). Su consulta automatizada durante este incremento devolvió HTTP 429; el contrato implementado debe contrastarse con los callbacks de la cuenta real antes de cerrar la integración.
