# Autorización ciudadana del borrador — incremento 019

Implementa el protocolo de decisión en el consumidor guiado de WhatsApp, con alcance **local_channel_test**. No es el permiso del operador: la decisión proviene del inbox del remitente de la conversación. Aún no hay entrega real de la vista previa ni envío de solicitudes. Un registro approved conserva una decisión histórica de prueba, nunca habilita por sí solo transporte.

## Recorrido

1. Aceptar el aviso de datos mediante el flujo 018.
2. Completar la captura y generar un borrador con fuente aprobada y vigente.
3. El operador revisa el borrador exacto en Revisión de borradores. La revisión conserva su alcance local_operator_test.
4. El remitente escribe AUTORIZAR BORRADOR. Solo se prepara una oferta si el borrador revisado sigue siendo el último mensaje y su fuente sigue vigente.
5. La respuesta preparada incluye el texto íntegro, destinatario y contacto ya contenidos en el borrador, y una referencia UUID. El remitente confirma con AUTORIZO ENVIO seguida de esa referencia exacta; puede responder RECHAZO ENVIO o, tras aprobar, REVOCO ENVIO con la misma referencia.

Los comandos no se ejecutan desde el chat del operador: se consumen por el adaptador guiado de inbox. El historial del panel permite revisar las respuestas preparadas, pero no acredita su recepción en el teléfono. Las pruebas usan entradas sintéticas con API/persistencia de procesamiento real; no llaman a Meta.

## Garantías técnicas

La oferta conserva conversación, inbox de origen, secuencia del borrador, hash SHA-256, revisión documental y evento de consentimiento. El texto y su destinatario no se copian a un registro editable: se referencian mediante el mensaje y hash. No se permite aportar un destinatario diferente al aprobar.

Para aprobar se vuelve a comprobar fuente vigente bajo bloqueo del tema, hash y secuencia exactos, revisión local vigente y mismo evento de consentimiento. La vista previa debe seguir siendo el último mensaje: cualquier turno intermedio obliga a regenerar y revisar el borrador. Un UUID de otra conversación no concede acceso. Repetir la misma entrada no duplica eventos; repetir una aprobación con otra entrada no produce otra decisión. La revocación conserva la aprobación histórica.

La oferta, respuesta, decisión y cierre del inbox se confirman en la misma transacción. Un fallo revierte todo el turno. Orden de bloqueos: consumidor, conversación, tema documental. No se realizan llamadas de red dentro de la transacción.

## Capas

Domain/SubmissionAuthorization analiza comandos explícitos y transiciones. Infrastructure/WhatsAppSubmissionAuthorization adapta las decisiones al consumidor existente y aplica persistencia/bloqueos; el contenido del borrador procede del flujo de Application. Migración 019 agrega citizen_submission_offers y citizen_submission_decisions. Readiness exige ambas tablas y la versión 019.

## Condiciones de cierre con ciudadanos

Este protocolo no cambia la limitación de Development con envíos guiados desactivados. Hay que conectar la vista previa a un transporte verificado, comprobar entrega y decisión real, sustituir los alcances de prueba por reglas de producción y revalidar todas las condiciones inmediatamente antes de cualquier envío. Las tablas no deben usarse directamente como una cola de despacho.

No se han implementado envío a instituciones, retención ni eliminación automática. El consentimiento de datos revocado bloquea el procesamiento de nuevos comandos; los registros históricos de autorización permanecen y no equivalen a autorización efectiva de envío. Es necesario definir el aviso definitivo y los responsables antes de habilitar datos reales.
