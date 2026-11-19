# Captura guiada desde la inbox de WhatsApp

Incremento 016. Modo de integración local para mensajes sintéticos: el consumidor
ejecuta la misma captura que `/chat`, conserva su estado, prepara respuestas con
evidencia aprobada y deriva a atención humana si falta. Las respuestas quedan en
el historial; **no se envían al teléfono**.

## Activación explícita

Aplicar migraciones hasta 016 mediante `--migrate`. Solo en Development:

```powershell
$env:WhatsApp__GuidedIntakeEnabled = 'true'
$env:WhatsApp__ProcessingEnabled = 'true'
$env:WhatsApp__SendingEnabled = 'false'
```

Se conservan firma, número empresarial permitido y configuración del webhook.
Usar únicamente mensajes y remitentes sintéticos. Sin la nueva opción, el consumidor
mantiene su comportamiento anterior. El adaptador rechaza resolverse fuera de
Development o con envío activo. No se activa automáticamente en la API local.

## Transacción y límites

El consumidor bloquea la conversación antes de escribir. `WhatsAppGuidedIntake`
reutiliza `CollectionIntakeFlow`, consulta evidencia vigente bajo bloqueo del material
y guarda estado, respuesta, cita, derivación y auditoría dentro de la transacción
de consumo. Las reglas permanecen en Application/Domain.

`whatsapp_guided_replies` vincula cada inbox con su respuesta. Una entrada procesada
no genera otro turno; un fallo de auditoría revierte también los mensajes y el avance.
Cada número empresarial/remitente mantiene su conversación separada. Los operadores
no administradores necesitan la asignación correspondiente para consultar el historial.

No se crea una outbox de respuesta ni se altera el acuse fijo. El historial no acredita
entrega por WhatsApp. La auditoría identifica al procesador del sistema, no a un
ciudadano que haya autorizado una solicitud institucional.

La prueba PostgreSQL comprueba el recorrido, citas, retiro, derivación, separación,
duplicados y rollback. Inserta mensajes normalizados sintéticos; las pruebas existentes
del webhook verifican la firma HTTP por separado.

Faltan aviso y consentimiento de datos, entrega de estas respuestas, autorización
ciudadana y validación con una cuenta real. La inbox ya almacena lo recibido; este
incremento no implementa retención o borrado ni demuestra cumplimiento de privacidad.


### Solicitudes de envío sin autorización verificable

La captura reconoce los comandos exactos `enviar`, `enviar solicitud`, `autorizo`, `autorizo el envío`, `autorizo el envio` y `aprobar`, sin distinguir mayúsculas ni espacios exteriores. Domain conserva el estado; Application explica que no se registra autorización ni se envía una solicitud. El adaptador persiste la respuesta informativa en la misma transacción del turno, sin cita documental nueva, aprobación ni outbox. No es comprensión general del lenguaje ni implementación del consentimiento ciudadano. No requiere una migración adicional.
