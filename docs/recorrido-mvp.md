# Recorrido local hacia el MVP

Prioridad del usuario: completar un recorrido funcional antes de ampliar la infraestructura.
El chat local permite ahora recopilar datos de una recolección omitida y producir un
resumen ciudadano y un borrador para revisión. Esto es un recorrido demostrable,
no el MVP completo de AIBOT ni una integración ciudadana real de WhatsApp.

## Probar desde el panel

Iniciar sesión con la cuenta local existente, abrir Conversaciones y crear una nueva.
Usar datos sintéticos y enviar, uno por uno:

1. `No recogieron la basura`
2. `Queens`
3. `Astoria`
4. `31st Ave y 35th St`
5. `2026-01-15`
6. `confirmar`

El resultado contiene resumen, hechos declarados y borrador con destinatario pendiente
de validación. No envía solicitudes, afirma derechos ni calcula plazos. `confirmar`
solo revisa los datos para el borrador: no registra consentimiento ciudadano de envío.
`reiniciar` comienza de nuevo la captura; los mensajes anteriores permanecen en el historial.

Se puede recargar el navegador, iniciar sesión y cargar el ID de conversación para
continuar la captura desde el paso guardado. Las conversaciones anteriores sin estado
de captura comienzan este flujo al recibir su siguiente mensaje, conservando su historial;
no se reinterpretan sus respuestas anteriores como datos del reporte.

## Contratos y arquitectura

Se mantiene `POST /chat` con `message` y `conversationId` opcional, y respuesta
`conversationId`/`response`. La pantalla existente consume el mismo contrato.
Domain contiene `CollectionIntake`: estados, reconocimiento por palabras completas,
material, distrito, campos acotados y fecha ISO válida no futura según el día UTC del
servidor. Application usa `CollectionIntakeFlow` para preguntas, resumen y borrador.
Se sustituye el antiguo `ChatService` de respuestas aisladas.

La migración explícita 012 incorpora `collection_intakes`. Infrastructure bloquea la
conversación y lee/actualiza su estado dentro de la misma transacción que guarda
ambos mensajes y auditoría. No hay lectura previa fuera del bloqueo para decidir
la siguiente pregunta. Se conservan permisos, asignaciones y habilitación de operadores.
Readiness exige ahora la versión 016. Las migraciones anteriores no se alteran.
La [revisión local del borrador](revision-borrador.md) permite probar decisiones
vinculadas al contenido exacto sin habilitar envíos ni acreditar consentimiento ciudadano.
El [conocimiento curado](conocimiento-curado.md) permite usar orientación y destinatario
de una revisión aprobada vigente, guardar su cita y derivar automáticamente a la cola
humana si falta evidencia. No se aprobaron fuentes reales automáticamente.

La clasificación es determinista y limitada a basura/reciclaje; no es NLU ni IA.
No extrae todos los datos de una frase libre. Ambigüedad, ubicación inválida o fecha
inválida mantienen el paso y vuelven a solicitar un dato válido. Los campos de barrio
e intersección son declarados por quien prueba; no se geocodifican ni verifican.

No hay idempotencia de mensajes ni reintentos automáticos: tras un timeout se debe
consultar el historial antes de volver a enviar, porque el turno pudo confirmarse.
No se incorpora anonimización ni borrado de datos; usar únicamente datos ficticios.

## Qué falta para cerrar el MVP AIBOT

Validación del incremento: 169 pruebas de backend aprobadas sin omisiones con
PostgreSQL real; compilación Release final con cero errores y cero advertencias;
panel compilado y 10 pruebas de interfaz aprobadas. El recorrido también se verificó
en Chrome contra la API local, con recarga, nuevo login, recuperación del historial
y generación del borrador. Conversación sintética de esa comprobación:
`5dad08bc-2983-4dac-92e7-e767a5a93c86`. Migración 012 aplicada explícitamente en desarrollo.

| Capacidad necesaria | Estado y siguiente trabajo |
| --- | --- |
| Entrada y captura local | Recorrido guiado persistente disponible; falta comprensión robusta de mensajes informales |
| Conocimiento y contactos | Falta incorporar fuentes verificadas, versionadas y aprobadas por un curador; no inventar destinatarios ni referencias legales |
| Respuestas fundamentadas | Selección de ficha aprobada vigente por material con cita; faltan fuentes reales y fundamentación documental más amplia |
| Atención humana | Cola manual y disparador automático al generar un borrador sin evidencia; faltan contacto identificado y respuesta por el canal |
| Consentimiento | Faltan tratamiento/ingesta y autorización explícita vinculada al contenido de cada envío formal |
| Seguimiento ciudadano | Casos internos, estados, historial y revisión por fecha disponibles; faltan trámites externos y plazos respaldados |
| Canal real | Captura opcional desde inbox para pruebas locales; faltan entrega de respuestas, consentimiento y validación con cuenta real |

Mantener la cuenta local y el panel actual para pruebas. El siguiente incremento debe
aportar consentimiento verificable y casos, junto con incorporación humana de fuentes reales.

Para probar atención humana, escribe **persona** durante la captura y abre **Atención humana** en el panel. La solicitud aparece sin perder los datos; puedes continuar con el dato que faltaba. Ver [reglas de atención](atencion-humana.md).
