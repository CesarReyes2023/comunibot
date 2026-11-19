# Revisión de alineación con AIBOT

Fecha: 6 de noviembre de 2026. Fuente: `AIBOT-CommunitybasedSolutin (1).docx`, propuesta v1.0, septiembre de 2026, borrador para revisión. Se revisaron el texto, las tablas y los cuatro diagramas incrustados; algunos rótulos de los diagramas están recortados en el propio documento.

## Resultado

La implementación mantiene la dirección del producto, pero todavía no cumple el conjunto funcional de AIBOT ni completa su MVP. Existe una base técnica y un panel de operación para pruebas. Las capacidades que distinguen la propuesta —conocimiento comunitario curado, comprensión del lenguaje, doble salida y seguimiento— siguen pendientes.

Esta es una revisión de trazabilidad de requisitos contra código y documentación local. No certifica cumplimiento legal, operación con proveedores reales ni fechas de entrega. No se ejecutaron nuevamente pruebas durante esta revisión ni se modificó código de aplicación.

## Matriz de requisitos

| Requisito de la propuesta | Estado observado | Evidencia y brecha |
| --- | --- | --- |
| Atención mediante WhatsApp Business Cloud API | Parcial | Webhooks, firma, inbox, procesamiento, outbox y adaptador de despacho manual. Falta validación con cuenta real, estados de entrega y conciliación. [Canal](whatsapp.md), [despacho](whatsapp-dispatch.md). |
| Sesiones, voz y fotografías | Parcial | Se vinculan mensajes a conversaciones; no hay ciclo completo de sesiones ni procesamiento de medios. El canal actual procesa texto. |
| Comprender escritura informal, errores, intención y entidades | Pendiente | [ChatService](../backend/src/Comunibot.Application/Conversations/ChatService.cs) compara palabras y devuelve textos fijos. No implementa NLU ni generación mediante IA. |
| Recoger conocimiento de grupos y trabajo de campo con consentimiento | Pendiente | No hay flujo de recolección consentida, avisos a miembros ni registro de procedencia comunitaria. La inbox de WhatsApp no constituye una base de conocimiento curada. |
| Anonimización antes de incorporar datos al conocimiento | Pendiente | No hay pipeline de anonimización. La inbox almacena identificador del remitente y texto; [WhatsApp](whatsapp.md) reconoce datos personales y controles pendientes. |
| Revisión humana obligatoria, etiquetado y aprobación del conocimiento | Pendiente | No hay entidades, estados ni panel de curación. Aprobar un acuse en outbox no aprueba una fuente documental. |
| RAG restringido a fuentes aprobadas, legislación y citas | Pendiente | No hay recuperación documental, índice vectorial ni validación de evidencia. La limitación está declarada en [arquitectura](architecture.md). |
| Respuesta sencilla con derechos y estrategia de movilización | Pendiente | Los textos actuales orientan sobre el alcance, pero no producen explicación fundamentada, acciones colectivas, peticiones ni referencias comunitarias. |
| Carta formal sincronizada con la respuesta ciudadana y el mismo caso | Pendiente | No hay generador de cartas, modelo de caso ni vínculo entre ambas salidas. El acuse fijo no es una solicitud formal. |
| Directorio de contactos gubernamentales y enrutamiento correcto | Pendiente | No existe directorio POC ni integración de presentación de solicitudes a instituciones. |
| Aprobación explícita del ciudadano antes de actuar en su nombre | Pendiente; sin envío formal actual | La revisión del operador no sustituye este consentimiento. El despacho solo admite un acuse fijo; no se observó un flujo de solicitudes formales que omita consentimiento. [Outbox](whatsapp-outbox.md). |
| Casos, plazos legales, recordatorios y seguimiento hasta resolución | Pendiente | Historial de conversación y auditoría técnica no equivalen al ciclo de vida de un caso ciudadano. Faltan reglas de plazo con fuente validada y gestión de respuestas institucionales. |
| Identificación del bot y límites de asesoramiento | Parcial | El [acuse](../backend/src/Comunibot.Application/Messaging/ReviewWhatsAppOutbox.cs) identifica expresamente al asistente automatizado. El chat advierte que no presenta reportes ni confirma plazos. Falta una política uniforme de identificación y aviso de no asesoría legal para el recorrido futuro. |
| Escalamiento humano ante falta de evidencia y contacto humano identificado | Pendiente | No hay transferencia operativa, cola de escalamiento ni contacto humano presentado al ciudadano. Asignar conversaciones a operadores no implementa por sí solo este flujo. |
| Evaluación de impacto de privacidad en fase 1 y retención mínima | Sin evidencia de cierre | No se encontró una DPIA ni política implementada de retención/eliminación. Evitar datos personales en el texto de bienvenida no controla lo que se recibe y almacena. |
| Revisión legal humana, responsables y operación comunitaria | Pendiente de evidencia operativa | No hay flujo de revisión legal del contenido, responsables documentados ni evidencia de trabajo de campo o incorporación supervisada de comunidades. |
| Costos/volumen del canal y alternativa SMS/fallback | Pendiente | El uso del adaptador oficial cubre parte de la mitigación; no se encontró previsión de costos ni canal alternativo implementado. |
| Piloto en una comunidad y posterior expansión | Pendiente | Queens y recolección omitida delimitan el piloto autorizado; todavía no hay evidencia de un piloto ciudadano operativo ni expansión validada. |

## Arquitectura y decisiones de alcance

El monolito modular, PostgreSQL y React/TypeScript son coherentes con el plan técnico complementario. La propuesta AIBOT define componentes funcionales; sus diagramas no obligan a desplegarlos como microservicios. Las capas actuales y `Program.cs` mantienen la separación documentada. Esto acredita organización de la base, no implementación de los módulos futuros.

El piloto Queens/basura y reciclaje es una concreción autorizada del alcance. Adelantar el frontend fue una instrucción explícita del usuario: no constituye una desviación no autorizada, pero el panel actual no reemplaza el dashboard de curadores de AIBOT.

El roadmap local reconoce que se avanzó WhatsApp con identidad externa aún pendiente. Ese bloque debe cerrarse antes de operación real. La propuesta exige consentimiento, curación y evaluación de privacidad tempranos; conservarlos indefinidamente como dependencias futuras sí pondría en riesgo la alineación.

## Fases y validación

El gráfico de AIBOT distribuye 18 meses en MVP (1–4), núcleo (5–9), piloto (10–12) y expansión (13–18). El MVP incluye recolección consentida, curación y WhatsApp con RAG; esas condiciones todavía no están completas. No es posible determinar atraso contractual únicamente con este gráfico: falta una línea base de inicio y entregas acordadas. La adaptación de estilo mediante fine-tuning es opcional en el texto y aparece después del piloto en el gráfico; su ausencia actual no es un bloqueo del MVP.

La documentación de validación registra 130 pruebas de backend aprobadas con PostgreSQL real y transporte Meta simulado. Eso respalda funcionalidades existentes; no demuestra entrega real por WhatsApp ni cumplimiento de requisitos pendientes. No se asigna porcentaje de cumplimiento porque la propuesta no establece ponderaciones ni criterios de aceptación verificables por requisito.

## Prioridad recomendada

1. Cerrar identidad y completar callbacks/conciliación del canal. Definir desde ahora responsables de privacidad, curación y atención humana; antes de incorporar ciudadanos reales, cerrar consentimiento, retención, evaluación de impacto y escalamiento operativo.
2. Implementar fuentes versionadas y curación humana para el piloto, incluyendo procedencia, aprobación y contactos oficiales validados. No alimentar conocimiento desde conversaciones sin el flujo de consentimiento y anonimización.
3. Implementar clasificación y RAG con citas, exclusión de fuentes no aprobadas y derivación efectiva cuando falte evidencia.
4. Incorporar las dos salidas asociadas al mismo caso, revisión legal y consentimiento ciudadano comprobable antes de cualquier presentación formal.
5. Incorporar seguimiento, plazos validados y recordatorios; validar el recorrido completo con responsables humanos antes del piloto y la expansión.

La prioridad inmediata es cerrar las condiciones de operación y construir conocimiento curado; ampliar el panel visual no resuelve las brechas centrales de AIBOT.
