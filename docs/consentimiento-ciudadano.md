# Consentimiento de datos: incremento 018

El consumidor guiado de WhatsApp incorpora un mecanismo transaccional de consentimiento. Su aviso actual es **de prueba local con datos ficticios**, no un aviso definitivo aprobado para ciudadanos. No acredita entrega ni lectura en WhatsApp: las respuestas se preparan en el historial y el transporte guiado sigue deshabilitado.

## Flujo verificable

1. El primer mensaje prepara el aviso versionado. Incluso si contiene ACEPTO DATOS, no se registra aceptación anticipada.
2. ACEPTO DATOS, después del aviso, registra la aceptación. La consulta original no se reprocesa; se pide enviarla nuevamente.
3. RECHAZO DATOS detiene la captura. REVOCO DATOS detiene captura futura después de aceptar.
4. PRIVACIDAD prepara otra vez el aviso y suspende la aceptación hasta una nueva decisión. Tras rechazo o revocación no se puede aceptar sin revisar el aviso nuevamente.
5. Mientras no existe aceptación vigente, no se avanza collection_intakes ni se incorporan preguntas al flujo de conocimiento. El historial contiene un marcador de turno y la respuesta; el texto original continúa en la bandeja técnica.

La aceptación está vinculada a la combinación de número de negocio/remitente de whatsapp_conversations, al inbox deduplicado, a la conversación, a la versión y al SHA-256 del aviso exacto. Si cambia el aviso, la aceptación anterior no habilita nueva captura. El reloj es del servidor. Un fallo al cerrar el inbox revierte también la decisión y su respuesta.

## Capas y persistencia

- Domain: CitizenConsent define comandos y transiciones.
- Application: CitizenConsentNotice contiene el aviso de prueba versionado y su hash.
- Infrastructure: WhatsAppCitizenConsent verifica y registra bajo el bloqueo de conversación; la migración 018 crea citizen_consent_events. No se alteran migraciones anteriores.
- Api: el consumidor guiado existente utiliza la comprobación por defecto. No se añade un endpoint que permita al operador aceptar en nombre del ciudadano.

La opción de constructor requireConsent=false se utiliza en pruebas aisladas del flujo anterior a esta barrera; no se expone como configuración del servidor. La ruta de procesamiento sin captura guiada conserva su comportamiento técnico anterior. Este incremento no es una barrera de ingesta para todos los modos.

## Límites que deben cerrarse antes de usar datos reales

El webhook ya persiste la entrada técnica antes de preguntar; no debe afirmarse que no existe almacenamiento previo al consentimiento. Falta una política aprobada de minimización, retención y eliminación. Revocar no borra datos existentes. El aviso debe identificar responsable, contacto y condiciones definitivas; esos datos los proporciona la organización, no el código.

La aceptación no autoriza solicitudes, no equivale a revisión de borrador ni habilita outbox. La autorización ciudadana ligada al borrador y destinatario exactos continúa siendo un flujo separado por implementar y validar. Tampoco autoriza ingesta de grupos ni uso para entrenamiento o conocimiento curado.

La identidad externa se basa en la autenticidad del webhook y en los identificadores del canal, no en verificar la identidad legal de una persona. Para validar con un ciudadano es necesario entregar el aviso por el canal real y comprobar su decisión; el entorno local no acredita esa entrega.

## Reproducción

Aplicar explícitamente la migración 018 mediante --migrate con la API detenida, o backend/scripts/Start-LocalPanel.ps1 -ApplyMigrations. Readiness exige la migración y acceso a la tabla. Test-Backend.ps1 -NoRestore -Sequential ejecuta las pruebas PostgreSQL con COMUNIBOT_TEST_DATABASE configurada en el entorno.

WhatsAppCitizenConsentTests cubre aceptación posterior al aviso, comandos inequívocos, rechazo, revocación, aislamiento de remitentes y números de negocio, deduplicación y rollback. Las pruebas previas de captura se mantienen detrás de la barrera para aislar sus reglas de conocimiento.

Actualización 019: ya existe el protocolo local separado de autorización del borrador. La validación con ciudadanos y transporte real sigue pendiente. Ver [autorización del borrador](autorizacion-ciudadana.md); las referencias anteriores a su implementación pendiente describen el corte 018. Readiness actual exige la migración 019.
