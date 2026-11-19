# Preguntas comunitarias de Queens

Ampliación solicitada por el usuario el 8 de noviembre de 2026, después de revisar
la propuesta de 10 temas y 50 respuestas con fuentes oficiales. Amplía la orientación
del bot; los reportes formales y casos siguen limitados al piloto de recolección.
No se presenta la selección como un ranking estadístico de todo Queens.

## Uso

En Conversaciones escribe **temas** o **hola**. Elige un número de 1 a 10 y después
un código completo como **1.1**, **6.4** u **8.1**. También reconoce las preguntas
publicadas y variantes explícitas, ignorando mayúsculas, signos y acentos.
Ejemplos: **no tengo calefacción**, **hay un bache**, **busco trabajo**.
**basura** y **reciclaje** conservan la entrada al reporte guiado.
Las consultas conservan los datos del reporte en curso. **persona** mantiene la
solicitud de atención humana y **enviar** no registra consentimiento ni realiza envíos.

El catálogo está en
[community-questions.json](../backend/src/Comunibot.Application/Knowledge/community-questions.json).
Incluye las preguntas, variantes, fuente pública, organismo, canal y revisión hasta
2027-02-08. Es una fecha editorial de próxima revisión, no un plazo legal.
No se descargan ni actualizan páginas automáticamente.

## Persistencia, aprobación y operación

La migración **017** añade 50 temas faq-01-01 a faq-10-05 sin modificar las migraciones
anteriores ni crear fuentes aprobadas. Las revisiones usan las tablas de conocimiento
existentes: una aprobación vigente por pregunta, auditoría, bloqueo compartido durante
la respuesta y cita histórica por mensaje. El contenido incrustado sirve para enrutar;
la respuesta documental procede exclusivamente de una revisión aprobada en PostgreSQL.
Fichas pendientes, retiradas o vencidas no producen respuestas documentales: se crea
una derivación missing_evidence. Las FAQ no son borradores elegibles para revisión de envío.

El panel Fuentes permite crear revisiones para cada pregunta y aprobarlas o retirarlas.
GET /api/knowledge/questions entrega identificador, tema y pregunta al administrador.
Mantiene la misma política y disponibilidad en Development que el resto de curación.

Importación local, desde la raíz y con un token administrativo en la variable de
entorno COMUNIBOT_OPERATOR_TOKEN (nunca guardarlo en archivos):

~~~powershell
# Crea fichas pendientes; no aprueba por defecto.
./backend/scripts/Import-CommunityQuestions.ps1
# Tras revisar el contenido exacto, aplica la aprobación explícita del administrador.
./backend/scripts/Import-CommunityQuestions.ps1 -ApproveReviewedContent
~~~

El importador reutiliza fichas idénticas, no reactiva revisiones retiradas, rechaza el
catálogo vencido y no reintenta automáticamente solicitudes inciertas. Cada ficha se
confirma individualmente por la API: una interrupción puede dejar una importación
parcial, recuperable volviendo a consultar e importar. No ejecutarlo concurrentemente.
La aprobación deja actor y versión en la auditoría existente.

## Alcance real

Es recuperación determinista con menú y variantes conocidas, no comprensión general
de lenguaje ni búsqueda semántica. Las consultas amplias pueden ofrecer un tema o
pedir precisión. Los servicios referenciados corresponden a Queens/NYC; no confirman
beneficios, decisiones médicas, derechos individuales ni tiempos de atención.
El procesamiento guiado de inbox reutiliza el mismo flujo cuando se activa; genera
respuesta local en historial y no demuestra entrega real por WhatsApp.

## Verificación

En equipos con recursos limitados, usa `backend/scripts/Test-Backend.ps1 -NoRestore -Sequential` con COMUNIBOT_TEST_DATABASE apuntando a la base dedicada. La ejecución paralela inicial agotó el tiempo de espera del bloqueo de migraciones; la suite de 216 pruebas pasó sin omisiones al serializar las colecciones. Se conserva el bloqueo de producción y sus tiempos; no se ocultan fallos con reintentos.

Validación final del 9 de noviembre: 217 pruebas de backend aprobadas, sin omisiones, en TestResults/92c4003ff1694bf79db43e9a78efe73a/backend.trx. Catálogo activado en la base local con 50 revisiones aprobadas y reimportación sin duplicados. Las pruebas incluyen las 50 respuestas, citas, conservación de captura, vencimiento/retiro, exclusión de revisión formal y procesamiento deduplicado de inbox sin outbox.

Verificación adicional en navegador real aprobada el 9 de noviembre: acceso administrativo, menú de diez temas, vivienda con fuente Homebase, empleo con fuente Workforce1, recarga del historial y 52 opciones de curación (50 preguntas más los dos materiales del piloto). Conversación de prueba: 2588f64b-c87b-4e50-b2ce-c0944e71f005. La prueba usa API y PostgreSQL locales, sin interceptar HTTP. Se corrigió el selector del botón con flecha y se alineó la espera de las expectativas de integración real con los 20 segundos del cliente; las pruebas simuladas conservan cinco segundos.
