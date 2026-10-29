# WhatsApp: revisión de acuses en la bandeja de salida

Este incremento prepara y revisa acuses de recibo. No incluye un despachador, llamadas a Meta ni confirmaciones de entrega. `approved` significa autorizado por el operador para el futuro envío del acuse, no enviado ni entregado.

## Alcance y arquitectura

El texto es fijo y se define en `Application/Messaging/ReviewWhatsAppOutbox`: identifica al bot, confirma recepción y comunica las limitaciones del piloto. No admite texto libre, contenido documental, destinatarios arbitrarios ni solicitudes a instituciones. La aprobación de este acuse no constituye consentimiento del ciudadano para enviar solicitudes en su nombre.

Domain define las transiciones de revisión en `OutboxReview`. Application prepara el acuse y coordina la revisión mediante `IWhatsAppOutbox`. Infrastructure implementa SQL y auditoría transaccional; Api expone los contratos HTTP. El frontend permanece pospuesto.

La migración 005 agrega `whatsapp_outbox` y `whatsapp_outbox_events`, sin editar migraciones anteriores. Readiness exige esta versión y acceso a las nuevas tablas. Aplicar desde la raíz, con la conexión configurada:

```powershell
dotnet run --project backend/src/Comunibot.Api -- --migrate
```

## Contrato HTTP local

Las cuatro rutas se registran únicamente en Development y requieren JWT con rol Operator o Administrator. El token determina la identidad de auditoría; el cuerpo no puede suministrarla. La autorización conserva la limitación del piloto: estos roles pueden revisar todas las conversaciones; la asignación de operadores sigue pendiente.

| Método y ruta | Entrada / resultado |
| --- | --- |
| `POST /api/whatsapp/outbox/` | `{ "inboxId": "UUID de la entrada procesada" }`; crea o recupera el acuse |
| `GET /api/whatsapp/outbox/{id}` | Consulta el texto inmutable y su estado |
| `POST /api/whatsapp/outbox/{id}/approve` | Sin cuerpo; aprueba el acuse |
| `POST /api/whatsapp/outbox/{id}/cancel` | Sin cuerpo; cancela definitivamente |

Respuestas: 200 con `id`, `inboxId`, `conversationId`, `body` y `state`; 400 para identificadores vacíos o contratos inválidos; 401 sin credencial válida; 403 sin rol permitido; 404 si no existe la entrada; 409 si la entrada no está procesada o la transición es incompatible. El resultado no expone el identificador del remitente.

El archivo `backend/src/Comunibot.Api/Comunibot.Api.http` contiene ejemplos. Todavía no hay listado o interfaz de revisión: para pruebas locales se necesita conocer el UUID de una entrada sintética procesada de `whatsapp_inbox`, distinto del ID de mensaje de Meta. No se crean acuses automáticamente al consumir la bandeja.

## Estados, concurrencia y auditoría

- Preparar un acuse crea `pending_review`. Una restricción única por `inbox_id` impide duplicados incluso con solicitudes concurrentes.
- Aprobar cambia `pending_review` a `approved`; repetir la aprobación conserva el estado.
- Cancelar cambia `pending_review` o `approved` a `cancelled`; repetir la cancelación conserva el estado.
- Una entrada cancelada no puede aprobarse ni recrearse usando el mismo mensaje de origen. El contenido no puede editarse; una futura edición requerirá versionado y nueva revisión.
- Cada revisión bloquea la fila en una transacción. Si aprobación y cancelación compiten, el estado final es cancelado.

Las escrituras y su evento se confirman juntas. Un fallo de auditoría revierte la creación o cambio de estado. Las consultas y repeticiones exitosas registran `read` antes de responder; `prepared`, `approved` y `cancelled` solo se registran al crear o cambiar estado. Los eventos guardan ID de outbox, sujeto, emisor, acción y fecha, sin cuerpo, destinatario ni credenciales. No se registran eventos de outbox para 404, conflictos o rechazos de autenticación/autorización.

No se agrega un mensaje `assistant` al historial: todavía no existe un envío. El futuro despachador deberá comprobar configuración, elegibilidad de la respuesta y estado vigente; además necesitará tratar fallos ambiguos de envío, sin asumir que un timeout significa que Meta no recibió el mensaje.

## Verificación y límites

Validación de este incremento: backend compilado y 72 pruebas aprobadas, cero omisiones, con PostgreSQL real en `comunibot_tests`. La migración 005 se aplicó a pruebas; la base del piloto requiere `--migrate`. NuGet mantuvo la advertencia NU1900 porque no pudo consultar vulnerabilidades; esa comprobación no queda validada.

Pruebas de dominio para transiciones, HTTP con JWT real y almacenamiento simulado, y PostgreSQL real en un esquema aislado. La integración comprueba preparación concurrente, deduplicación, auditoría, rollback, cancelación frente a aprobación y persistencia al reabrir la conexión. Las pruebas de consumidor y outbox comparten una colección para no competir accidentalmente por el bloqueo global del consumidor entre esquemas de prueba; las carreras internas se ejercitan explícitamente.

No se ha validado la cuenta real de Meta, políticas de envío ni entrega. Siguen pendientes el despachador, recepción de estados de entrega, medios, revisión paginada, permisos por asignación y consentimiento de solicitudes formales.
