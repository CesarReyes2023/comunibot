# Conocimiento curado del piloto

Incremento 013, 7 de noviembre de 2026. Ámbito fijo: recolección omitida en Queens,
con fuentes separadas para `basura` y `reciclaje`. No incorpora mensajes ciudadanos
como conocimiento ni descarga documentos. Es recuperación determinista de una ficha
aprobada por material; no es IA, búsqueda semántica ni RAG completo.

## Flujo de revisión

El administrador registra una ficha inmutable en estado `draft`, revisa la fuente,
su orientación, el destinatario y el canal de contacto, y aprueba expresamente esa
revisión. Una corrección requiere crear otra ficha con otro ID. La aprobación de
la nueva retira la anterior del mismo material en una transacción. El historial y
las citas anteriores permanecen disponibles. Una ficha retirada no se reactiva.

`reviewBy` es la última fecha UTC en que puede usarse la revisión. Después de esa
fecha se excluye de respuestas nuevas aunque su estado almacenado sea `approved`.
Se rechaza aprobar una ficha ya vencida. La validación técnica de HTTPS no demuestra
que un contacto sea oficial: comprobar autoridad, aplicabilidad, actualidad y
fidelidad de la orientación es responsabilidad del revisor humano.

La aprobación documental no sustituye consentimiento de tratamiento de datos,
revisión legal ni autorización del ciudadano para presentar una solicitud.
No hay fuentes reales aprobadas automáticamente ni envíos institucionales.

## API local

Rutas disponibles solo en Development, con JWT de `Administrator`. El rol `Curator`
todavía no administra este módulo. El acceso local existente permite obtener el JWT
mediante `/api/auth/local/login`; no guardar credenciales ni tokens en archivos.

| Método y ruta | Uso |
| --- | --- |
| `POST /api/knowledge` | Crear ficha pendiente; devuelve 201 y su ID |
| `GET /api/knowledge?limit=50&after={id}` | Lista por UUID ascendente; `after` opcional, límite 1–100 |
| `GET /api/knowledge/{id}` | Consultar contenido, estado y versión |
| `PATCH /api/knowledge/{id}` | Aprobar o retirar con versión esperada y confirmación explícita |

Ejemplo exclusivamente sintético para crear un borrador de prueba:

```json
{
  "material": "basura",
  "title": "Fuente sintética para pruebas",
  "sourceUrl": "https://example.org/source",
  "guidance": "Orientación sintética; no utilizar para ciudadanos.",
  "recipient": "Destinatario sintético",
  "contactUrl": "https://example.org/contact",
  "reviewBy": "2026-12-31"
}
```

Los límites son 120 caracteres para título y destinatario, 600 para orientación,
400 por URL. No se aceptan controles, espacios exteriores ni credenciales en URLs.
No colocar datos personales en estas fichas. Revisar la fecha del ejemplo antes de usarlo.

Solo después de revisar realmente el contenido, su fuente y el destinatario:

```json
{ "state": "approved", "version": 1, "confirmedReview": true }
```

Para retirar, usar `state: "withdrawn"` y la versión actual. Falta de confirmación
o entradas inválidas devuelve 400; versión obsoleta, transición no permitida o
aprobación vencida devuelve 409; un ID inexistente devuelve 404. Ante un resultado
incierto, consultar el ID antes de repetir una revisión. Crear una ficha no tiene
clave de idempotencia; no repetir automáticamente un POST incierto.

## Uso en la conversación

Completar el [recorrido guiado](recorrido-mvp.md). Al preparar o volver a solicitar
el borrador, el backend consulta la ficha aprobada y vigente del material.
La salida incluye orientación, destinatario, canal, título, URL e ID de revisión.
La fuente respalda orientación y contacto, no prueba los hechos declarados por el
ciudadano ni establece automáticamente elegibilidad o plazos.

Sin evidencia vigente, el destinatario queda pendiente y se crea una derivación
`missing_evidence` en la misma transacción. Una derivación abierta se conserva; una
cerrada se reabre ante un nuevo borrador sin evidencia. La aprobación posterior de
una fuente no cierra automáticamente la atención humana. No se notifica a un humano
fuera de la cola ni se promete un plazo de atención. Ver [cola](atencion-humana.md).

El panel de conversación muestra la respuesta mediante el contrato existente. La
gestión también está disponible en **Fuentes**, con confirmación humana explícita.

## Persistencia y concurrencia

Domain valida campos y transiciones; Application define el contrato y compone el
borrador; Infrastructure persiste revisiones, eventos y vínculos `message_knowledge`;
Api valida y autoriza HTTP. No se cambia ninguna migración anterior.

La migración 013 agrega `knowledge_topics`, `knowledge_revisions`, `knowledge_events`
y `message_knowledge`. Readiness exige esta migración y acceso a sus tablas.
Cada cambio documental registra actor, acción y versión sin texto ciudadano.

El chat bloquea primero la conversación y después comparte el bloqueo del material;
la revisión toma el bloqueo exclusivo del material. La fuente se vuelve a leer
después de adquirirlo. Un retiro no puede intercalarse entre la selección y el commit
del borrador. Si el borrador confirma primero, conserva su cita histórica; mensajes
posteriores excluyen la fuente retirada. Estado, mensajes, cita, derivación y auditoría
se confirman o revierten juntos. Los contenidos son inmutables por la API; el acceso
SQL administrativo sigue siendo una capacidad privilegiada.

## Pendiente para el MVP

Incorporar fuentes reales mediante revisión humana, consentimiento de ingesta
comunitaria y anonimización; recuperación documental más amplia, revisión legal,
consentimiento ciudadano vinculado al envío, casos y plazos respaldados por evidencia,
y conexión del recorrido al canal WhatsApp real.

## Ampliación 017

Por solicitud del usuario se agregan 50 preguntas de diez áreas comunitarias de Queens. Cada pregunta tiene su propio tema y revisión independiente; basura y reciclaje conservan sus fuentes del reporte guiado. Ya no se limita todo el conocimiento a dos materiales. Ver [catálogo, importación y límites](preguntas-comunitarias.md).
