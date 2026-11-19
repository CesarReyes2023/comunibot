# Comunibot — Informe de avance

**Fecha de corte:** 7 de noviembre de 2026  
**Piloto:** recolección de basura y reciclaje omitida en Queens

## Resultado actual

Existe un recorrido local funcional: iniciar sesión como administrador, conversar,
recopilar los datos de una recolección omitida, revisarlos y obtener un resumen y un
borrador sin enviar. El estado persiste para continuar después de recuperar el historial.
La prioridad acordada es cerrar el MVP, conservando la cuenta local y evitando ampliar
infraestructura que no contribuya al recorrido ciudadano.

El borrador ya puede usar una ficha aprobada y vigente con orientación, destinatario,
contacto y cita. Sin evidencia, deriva a la cola humana. Esto todavía no completa
el MVP AIBOT: faltan fuentes reales revisadas, consentimiento verificable, plazos fundamentados
y validación real del canal. Las respuestas son reglas y plantillas, no IA ni RAG completo.

## Implementado

| Área | Resultado |
| --- | --- |
| Arquitectura | Monolito modular .NET 10 y capas; frontend React/TypeScript independiente |
| Persistencia | PostgreSQL, migraciones explícitas, transacciones e historial; migraciones 001–016 aplicadas localmente |
| Acceso | Cuenta local persistente Administrator, contraseña con hash, JWT, roles y asignaciones |
| WhatsApp | Firma, inbox, procesamiento, outbox, despacho manual desactivado y registro de estados de entrega |
| Atención humana | Derivación manual y automática al preparar un borrador sin evidencia; cola, permisos, estados, versión y auditoría |
| Conocimiento | Fichas inmutables por material, aprobación administrativa, retiro, vencimiento, auditoría y citas históricas |
| Captura del reporte | Material, confirmación de Queens, barrio, intersección y fecha; revisión y reinicio |
| Resultado visible | Resumen y borrador con datos declarados; orientación, contacto y cita si existe evidencia aprobada; sin envío |
| Revisión del borrador | Aprobación, rechazo y revocación local por mensaje, hash y versión; pierde vigencia ante cambios o fuente retirada/vencida; nunca autoriza envíos |
| Casos | Captura original inmutable, estados, resultado, historial versionado y fechas de revisión interna |
| Panel | Acceso, conversaciones, operadores, asignaciones, outbox, fuentes, revisión, atención humana y casos |
| Inbox guiada | Integración local opcional para preparar respuestas en el historial; sin entrega al teléfono |

## Prueba del recorrido

En el panel local, iniciar sesión y abrir una conversación nueva. Enviar por turnos:
`No recogieron la basura`, `Queens`, `Astoria`, `31st Ave y 35th St`, `2026-01-15`,
`confirmar`. Se puede recargar y recuperar el ID para continuar. Para corregir, enviar
`reiniciar`. Usar únicamente datos sintéticos.

Ver [recorrido local del MVP](recorrido-mvp.md), [conocimiento curado](conocimiento-curado.md)
y [acceso local](acceso-local.md). La curación se gestiona desde **Fuentes** o por API.
No se han aprobado fuentes reales automáticamente.
El [flujo de revisión del borrador](revision-borrador.md) se prueba desde el panel o API con
el operador local. Es una preparación técnica: no acredita consentimiento ciudadano
ni consentimiento de tratamiento de datos. `canSend` permanece siempre en `false`.
La confirmación prepara el borrador: no constituye autorización de envío ni prueba
consentimiento de un ciudadano real. No se ha enviado nada a NYC 311.

## Validación

La validación del incremento 016 registró 195 pruebas aprobadas, sin fallos ni omisiones, con
PostgreSQL real. Informe: `TestResults/5cfbb9e747c44a719698018861872409/backend.trx`.
Incluye permisos, aprobación concurrente, exclusión de fuentes vencidas o sin aprobar,
citas históricas, retiro y rollback. El adaptador Meta usa HTTP simulado; eso no valida una cuenta
real de WhatsApp. La cola humana también se verificó contra la API y base locales.

El incremento 014 añade pruebas con PostgreSQL de decisiones concurrentes, vínculo
al texto exacto, revocación, rechazo de versiones obsoletas, exclusión de otros
operadores e invalidación por nuevos mensajes o fuentes vencidas/retiradas.
La migración 014 está aplicada en desarrollo y la API está funcionando. Se verificaron
por HTTP real el acceso local, el rechazo de revisión sin evidencia y la exigencia
de confirmación de prueba. El ciclo positivo de revisión se validó en la suite con
fuentes sintéticas y PostgreSQL; no se aprobaron fuentes reales ni se realizaron envíos.

En la validación anterior, el panel compiló y aprobó 10 pruebas con HTTP simulado. Adicionalmente,
se verificó en Chrome el recorrido con la API y PostgreSQL reales: acceso, captura,
recarga, recuperación de la conversación y generación del borrador. La migración
013 está aplicada en desarrollo. El incremento conserva el contrato del chat y el frontend.
Se comprobó contra la API real: acceso, creación/consulta de una ficha pendiente,
rechazo de aprobación sin confirmación, exclusión de esa ficha y derivación humana
persistente al completar el reporte. Conversación sintética:
`ef780f97-2a33-4f6d-a7fe-05d7cb7390bc`. No se aprobaron fuentes ni se hicieron envíos externos.

El panel compiló y pasó 13 pruebas de interfaz, incluyendo aprobación explícita,
versiones y conservación exacta de fechas de seguimiento. Además, Chrome verificó
contra API y PostgreSQL reales: captura, creación de caso, atención, resolución,
cierre, historial, cola humana y fuente pendiente. Conversación sintética:
`806df070-5838-42ab-8731-3149233cd3be`. Ver [casos](casos-seguimiento.md).

La integración opcional de la inbox se describe en [captura WhatsApp local](whatsapp-captura-guiada.md).
La repetición terminó con 195 pruebas aprobadas y ninguna omitida tras restablecer PostgreSQL. La migración 016 está aplicada y readiness responde correctamente. Esto no es una prueba del canal real.

## Validación del 8 de noviembre: comandos de envío

Compilación Release y 201 pruebas aprobadas, sin fallos ni omisiones, con PostgreSQL real. Informe: `TestResults/b41cc34b45384c60bb87e39e10fbc2c4/backend.trx`.

Los comandos explícitos de envío o autorización conservan la captura y reciben una explicación de que no se registra autorización ni se envía una solicitud. Las pruebas recorren los siete estados de captura y verifican en la inbox que no se crea una cita, aprobación ni outbox adicional. Se conserva la migración 016. Este cambio no implementa consentimiento ciudadano: faltan entrega del borrador exacto, identidad vinculada, alcance/destinatario, vigencia y revocación antes de habilitar envíos formales.

## Solicitud humana desde chat e inbox

Implementada la petición explícita mediante `persona`, `operador` y las variantes documentadas en [atención humana](atencion-humana.md). Conserva la captura, evita duplicar atención abierta y reabre una atención cerrada. No promete atención inmediata ni entrega respuestas al teléfono. No requiere nueva migración.

Validación: 207 pruebas aprobadas, sin fallos ni omisiones, con compilación Release y PostgreSQL real. Incluye peticiones concurrentes, persistencia atómica, rollback por fallo de auditoría y deduplicación de inbox. Informe: `TestResults/00d5bfa735b34f8cbc0a168374525d25/backend.trx`.

## Prioridad actual: estabilizar lo existente

Por instrucción del usuario, se prioriza cerrar el funcionamiento actual antes de ampliar alcance. Se corrigió Casos para ofrecer únicamente transiciones válidas y se actualizó la integración del panel al chat vigente y acceso local. Compilación correcta y 17 pruebas de interfaz aprobadas; además pasaron los recorridos reales de operadores/asignaciones y de captura/atención/casos con recuperación tras recarga. Backend sin cambios: permanece la validación de 207 pruebas. Ver [matriz y comandos de estabilización](estabilizacion-local.md) para distinguir cobertura real, simulada y límites.

## Identidad del producto y validación del panel

Se verificó el nombre **Comunibot** dentro de ambos documentos originales. El panel diferencia la plataforma comunitaria del piloto de Queens. Ver [producto y piloto](producto-y-piloto.md).

Pasó la integración real aislada de Fuentes, Revisión de borradores y Bandeja de salida: fuente sintética aprobada y retirada, borrador vinculado y revocado, acuse aprobado/cancelado. Se conservó el entorno habitual sin aprobar sus fuentes. Esto completa recorridos representativos de las secciones actuales; no completa el MVP ni valida transporte externo. Ver [alcance y reproducción](estabilizacion-local.md).

## Trabajo esencial pendiente

1. Incorporar fuentes oficiales reales y contactos revisados; la gestión versionada ya existe.
2. Ampliar recuperación documental y fundamentación; la selección actual es determinista por material.
3. Consentimiento de ingesta/tratamiento y aprobación ciudadana vinculada a cada envío formal.
4. Conectar los casos internos con trámites y plazos respaldados; no confundir recordatorios internos con plazos legales.
5. Completar entrega y consentimiento del recorrido por WhatsApp y validarlo con una cuenta real y responsables humanos.
6. Completar privacidad, operación y preparación necesarias antes del piloto con ciudadanos.

La identidad externa permanece pospuesta por decisión del usuario; se usa el
administrador local para las pruebas. Las tareas anteriores son criterios de cierre,
no funcionalidades que ya deban presentarse como terminadas.

## Arranque para presentación

Disponible `Abrir-Comunibot.cmd` en la raíz y `backend/scripts/Start-LocalPanel.ps1`. Verificado el inicio de API y frontend desde procesos detenidos, su reutilización sin duplicados, readiness a través del proxy y acceso con la cuenta persistente. PostgreSQL permaneció encendido durante esta prueba; el camino de inicio de PostgreSQL detenido no se volvió a ejecutar. El arranque normal no aplica migraciones ni crea cuentas; las nuevas API se inician sin envío ni procesamiento de WhatsApp. Manual actualizado y validado con 14 páginas.

## 9 de noviembre de 2026 — Orientación comunitaria ampliada

- 50 preguntas y respuestas distribuidas en diez temas de Queens, con fuentes oficiales.
- Menú **temas**, selección por nombre/número/código y variantes de preguntas sin distinguir acentos ni mayúsculas.
- Migración 017 aplicada explícitamente a la base local; 50 fichas importadas y aprobadas mediante la API administrativa por instrucción del usuario de incorporar el contenido presentado. Segunda importación: cero duplicados y cero cambios.
- La recuperación exige aprobación y vigencia; retiro o vencimiento deriva a atención humana. Las FAQ conservan la captura en curso y quedan excluidas de revisión de borradores formales.
- Backend: 217 pruebas aprobadas, cero fallidas u omitidas, con PostgreSQL real. Informe: TestResults/92c4003ff1694bf79db43e9a78efe73a/backend.trx. Compilación API sin advertencias ni errores; frontend compilado y 17 pruebas de interfaz aprobadas.
- La ejecución inicial paralela agotó esperas de migración/disponibilidad; se validó con la opción reproducible **-Sequential**, sin cambiar bloqueos ni tiempos de producción.
- Sigue siendo recuperación determinista, no RAG semántico. Las respuestas de inbox se validaron localmente; no se afirma entrega real por WhatsApp.

Ver [funcionamiento y mantenimiento del catálogo](preguntas-comunitarias.md).

Verificación adicional en navegador real aprobada el 9 de noviembre: acceso administrativo, menú de diez temas, vivienda con fuente Homebase, empleo con fuente Workforce1, recarga del historial y 52 opciones de curación (50 preguntas más los dos materiales del piloto). Conversación de prueba: 2588f64b-c87b-4e50-b2ce-c0944e71f005. La prueba usa API y PostgreSQL locales, sin interceptar HTTP. Se corrigió el selector del botón con flecha y se alineó la espera de las expectativas de integración real con los 20 segundos del cliente; las pruebas simuladas conservan cinco segundos.

## Cierre de validación local — 14 de noviembre de 2026

- Nueva bandeja paginada de conversaciones: abre historiales sin copiar identificadores, respeta asignaciones por usuario y emisor, y registra lecturas en auditoría. Paginación por UUID, no por fecha. Ver [contrato y límites](bandeja-conversaciones.md).
- El lanzador espera a que PostgreSQL acepte conexiones tras una recuperación. Se observó una recuperación real del servidor y después arrancó correctamente el panel actualizado. No se borraron datos ni se desactivó durabilidad; no se repitió un apagado forzado para probar el lanzador.
- Backend: **229 pruebas aprobadas, cero fallidas y cero omitidas**, con PostgreSQL real. Informe: TestResults/c01718ecb65d4392a6d862bbb182a92f/backend.trx. La primera ejecución detectó un 500 ante un cursor mal formado; se corrigió la validación HTTP y la ejecución completa posterior pasó.
- Frontend: compilación de producción correcta y **18 pruebas de interfaz** con HTTP simulado.
- Integración: **4 recorridos aprobados** contra API y PostgreSQL locales: administración/asignaciones; captura, atención humana y casos; catálogo con fuentes; recuperación paginada del historial tras recarga. Sin envío externo por WhatsApp.
- Entrega: [informe PDF](../entregables/Comunibot-Avances-2026-11-14.pdf) y [guion de presentación](presentacion-avances-2026-11-14.md).
- Este corte actualiza los conteos históricos anteriores. No declara completo el MVP con ciudadanos: faltan consentimiento, autorización de solicitudes, canal externo validado y preparación operativa; la recuperación documental continúa siendo determinista.

### Estabilización adicional del mismo día

- Revalidación aislada aprobada de Fuentes, revisión exacta del borrador y outbox: son cinco recorridos reales en total en este corte (cuatro habituales y uno aislado), sin transporte externo.
- Corregida la composición HTTP para conservar los códigos de errores de entrada: JSON inválido y cuerpo nulo devuelven 400; tipo de contenido incompatible devuelve 415. Los fallos internos mantienen 500. Cuatro pruebas nuevas comprueban códigos y ausencia de contenido recibido/trazas en las respuestas.
- Suite completa: **233 pruebas aprobadas, cero fallidas y cero omitidas**. Informe: TestResults/e9cf96bf14764a09b35f7147c23ff64e/backend.trx. La compilación inicial encontró la DLL en uso por la API local; se detuvo únicamente ese proceso, se recompiló y se restableció el panel.
- Comprobación adicional contra la API actualizada: acceso local y POST de JSON mal formado a outbox devolvió 400. API y panel disponibles. Sin cambios de frontend ni migraciones.
- Consentimiento y autorización ciudadana siguen pendientes: esta entrega cierra estabilidad y evidencia de las capacidades existentes.

## Consentimiento de prueba — incremento 018

Implementado aviso versionado, aceptación explícita posterior al aviso, rechazo y revocación en el consumidor guiado. La captura queda detenida sin aceptación vigente. Las decisiones se vinculan al inbox y su remitente/número de negocio, versión y hash del aviso. La bandeja técnica conserva el mensaje original incluso cuando no se incorpora a la captura.

Validación: 241 pruebas backend aprobadas, cero fallos y omisiones, con PostgreSQL real. Informe: TestResults/2a94e7a29d044cbbb94af5c4268e72d5/backend.trx. Migración 018 aplicada explícitamente en desarrollo; API y panel restablecidos.

No acredita entrega del aviso por WhatsApp ni consentimiento de producción. Faltan responsable/contacto, política de conservación y aviso definitivo, autorización ciudadana del borrador exacto y validación del canal real. Ver [contrato y límites](consentimiento-ciudadano.md).

## Autorización del borrador — incremento 019

- Implementado protocolo local del remitente: AUTORIZAR BORRADOR prepara una referencia al texto exacto y destinatario; AUTORIZO ENVIO, RECHAZO ENVIO y REVOCO ENVIO registran decisiones explícitas con esa referencia. Requiere consentimiento de datos y revisión local previa.
- Verifica remitente/conversación, hash, secuencia, fuente vigente, última decisión del revisor y mismo consentimiento. Un turno intermedio invalida la confirmación. Los eventos son transaccionales e idempotentes por inbox; no crean outbox.
- Validación final: **248 pruebas aprobadas, cero fallos y cero omisiones**, con PostgreSQL real. Informe: TestResults/f6fc2ce5976d4948b008a6c016123877/backend.trx. Incluye rechazo, revocación, otro remitente, referencia repetida, contexto cambiado, fuente retirada y rollback.
- Migraciones 018 y 019 aplicadas explícitamente en desarrollo; API y panel disponibles. Sin cambios de frontend.
- Alcance local_channel_test: no acredita entrega de aviso o vista previa por WhatsApp ni envío institucional. Falta validar cuenta/número de Meta, transporte guiado real, responsables y aviso definitivo. Las preguntas al usuario sobre cuenta y responsable permanecen sin respuesta en este corte.

Ver [consentimiento](consentimiento-ciudadano.md) y [autorización](autorizacion-ciudadana.md).

## English across the application — 2026-11-19

Translated the UI and all newly generated bot content: menus, guidance, collection intake, summaries, draft requests, acknowledgements, consent notices, authorization previews and validation messages. English commands are supported end to end; legacy aliases and storage keys remain compatible. Added EnglishExperienceTests and exercised the persisted consent/authorization workflows with English commands.

The 50 FAQ translations were imported and approved locally as new audited revisions; prior revisions remain historical. The two collection source translations remain draft because neither had a previously approved source. No initial approval was inferred from a language change. The consent notice version is local-test-en-2026-11-19, requiring new acceptance when the hash changes.

Validation: TypeScript/Vite build and 18 mocked UI tests passed; four live browser journeys passed against the local API and PostgreSQL using English prompts. Backend: 259 passed, zero failed or skipped, report TestResults/8561c2015a8c44e896f869e306b13763/backend.trx. An earlier run failed on six old Spanish-text expectations; these were updated and the full suite passed. Remaining diagnostic strings were translated afterward and rebuilt. No remote deployment or remote database import was performed.

See [English experience](english-experience.md).
