# Revisión local del borrador

Incremento 014. Permite probar aprobación, rechazo y revocación del borrador exacto
desde la cuenta local. **No acredita consentimiento de un ciudadano real**: el actor
autenticado sigue siendo el operador. `approvalScope` siempre es `local_operator_test`
y `canSend` siempre es `false`, incluso cuando la aprobación local está vigente.
No se añadieron envíos ni se habilitó el despacho existente de WhatsApp.

## Recorrido

1. Preparar una conversación con un borrador que cite una fuente aprobada y vigente.
   Ver [conocimiento curado](conocimiento-curado.md). Sin una cita no hay borrador
   elegible para este flujo; se conserva la derivación humana del chat.
2. Consultar `GET /api/conversations/{id}/draft-review` con el JWT local.
3. Revisar `content`, que contiene el texto completo mostrado, incluyendo destinatario,
   contacto e ID de fuente. Conservar `messageSequence`, `contentHash` y `version`.
4. Registrar una decisión mediante `POST` a la misma ruta:

```json
{
  "messageSequence": 123,
  "contentHash": "REEMPLAZAR_POR_EL_HASH_DEVUELTO_EN_GET",
  "version": 0,
  "decision": "approved",
  "confirmedLocalTest": true
}
```

El hash es SHA-256 hexadecimal del contenido UTF-8; debe enviarse exactamente como
se recibió. La versión inicial es cero. Después de aprobar, usar la nueva versión y
`decision: "revoked"` para revocar. También se puede rechazar un borrador pendiente
con `decision: "rejected"`. No se permite reaprobar uno rechazado o revocado: generar
y revisar un nuevo borrador. Una repetición con versión antigua devuelve 409; ante
un timeout, consultar el estado antes de repetir.

Las rutas son exclusivas de Development y respetan los permisos y asignaciones de
conversaciones. Las respuestas incluyen `Cache-Control: no-store`. Un ID inaccesible
o una conversación sin borrador con cita devuelve 404. Un cuerpo inválido o sin
confirmación explícita de prueba local devuelve 400. Contenido, secuencia o versión
obsoletos, fuente no vigente o transición inválida devuelven 409.

## Validez y auditoría

`state` conserva la última decisión registrada. `approvalEffective` solo es verdadero
si esa decisión es `approved`, el mensaje sigue siendo el último de la conversación
y su fuente sigue aprobada y vigente. Una intervención posterior, incluso con el
mismo texto, no hereda la aprobación. `isCurrent` y `evidenceAvailable` permiten
distinguir por qué una aprobación histórica ya no está vigente.

La consulta devuelve el último mensaje con cita de la conversación. Si después se
reinicia la captura o se genera una respuesta sin evidencia, puede devolver el
borrador anterior con `isCurrent: false`. No se puede aprobar ese borrador obsoleto;
sí se puede revocar su aprobación mientras siga siendo el último con cita. Cuando
existe un nuevo borrador con cita, este reemplaza al anterior en este endpoint.
Los eventos anteriores se conservan en la base, sin heredar su autorización.

Domain define transiciones; Application define contratos y validación; Infrastructure
verifica permisos, contenido y evidencia bajo transacción; Api adapta HTTP. Se
respeta el orden de bloqueos operador → conversación → material usado por el chat.
La revisión vuelve a leer la fuente tras adquirir el bloqueo, evitando aprobar
con evidencia retirada concurrentemente antes de la decisión.

La migración 014 agrega `local_draft_review_events`: secuencia del mensaje, hash,
decisión, versión, actor y fecha del servidor. El texto ya persistido no se duplica
en la auditoría ni se registra en logs. Cada nueva decisión conserva el evento anterior.
Readiness exige la migración 014. Aplicar con el comando `--migrate` existente.

## Pendiente

Falta identificar al ciudadano mediante el canal real, presentar el aviso de
tratamiento de datos, registrar su decisión autenticada y vincularla al contenido
formal que vaya a enviarse. También faltan consentimiento de ingesta comunitaria,
retención, casos y presentación institucional. La revisión local no resuelve esos
requisitos y no debe reutilizarse como autorización de producción.

Actualización 019: el consumidor guiado ya incorpora un protocolo separado de decisión del remitente, con alcance local_channel_test. La revisión del operador mantiene local_operator_test. Ver [autorización ciudadana](autorizacion-ciudadana.md); no se habilita envío ni se declara consentido el piloto real.
