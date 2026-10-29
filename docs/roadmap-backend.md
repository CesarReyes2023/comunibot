# Continuación del backend

Revisión de ambos DOCX: 26 de octubre de 2026. Frontend pospuesto por instrucción del usuario.

La propuesta AIBOT define el producto. El plan técnico, especialmente las secciones 14, 15 y 22, establece el orden de ejecución. No se considera completo un módulo solo porque exista su carpeta o contrato.

| Orden | Entregable | Estado / criterio de cierre |
| --- | --- | --- |
| 1 | Fundamentos | Capas, persistencia y composición implementadas. Migración a .NET 10 validada con 73 pruebas sin omisiones, SDK fijado, Git local y script de verificación completa; workflow de CI preparado. Pendientes remoto y ejecución real de CI. Ver migracion-dotnet10.md. |
| 2 | Identidad, autorización y auditoría | Base implementada: JWT, roles Operator/Administrator, historial protegido y auditoría transaccional sin contenido ciudadano. Pruebas HTTP de 401/403 y credenciales inválidas. Pendiente integrar proveedor real, administración de identidades, asignación de casos y auditoría de futuros módulos. Ver security.md. |
| 3 | WhatsApp | Recepción implementada: verificación GET, firma, bandeja PostgreSQL y deduplicación. Consumidor transaccional y vinculación de conversaciones implementados. Outbox local con acuses fijos, aprobación y cancelación implementada. Pendientes despachador, entrega, medios y prueba con cuenta real. Ver whatsapp.md. |
| 4 | Clasificación | Pendiente. Intención, extracción de datos y preguntas por información faltante. Las palabras clave actuales no cumplen este módulo. |
| 5 | Conocimiento y RAG | Pendiente. Fuentes versionadas, aprobación humana, recuperación con evidencia y derivación cuando falten fuentes. |
| 6 | Doble salida | Pendiente. Respuesta ciudadana y borrador formal coherentes; aprobación explícita antes de envío. |
| 7 | Casos y plazos | Pendiente. Estados y eventos, contactos validados, reglas de cómputo revisadas por jurisdicción y recordatorios. |
| 8 | Frontend | Última etapa de desarrollo funcional por decisión del usuario. Prototipo preservado. |
| 9 | Piloto y producción | Pruebas supervisadas, seguridad, observabilidad, recuperación y backups. |

## Organización aplicada el 27 de octubre de 2026

Backend concentrado en `backend/` con solución, código, pruebas, scripts e infraestructura. Frontend independiente en `frontend/`, conservado sin ampliar funciones. Clean Architecture con reglas de mensajes en Domain, casos de uso en Application y adaptadores externos separados; pruebas de dependencias entre capas. Ver `architecture.md` y los comandos actualizados en `desarrollo-local.md`. Esta reorganización no completa los módulos funcionales pendientes.

## Decisiones y dependencias pendientes

Prioridad vigente por instrucción del usuario: cerrar los bloques uno por uno. El bloque activo vuelve a ser **Fundamentos**; no ampliar WhatsApp ni iniciar clasificación hasta cerrar sus pendientes verificables. El despachador sigue siendo el siguiente trabajo dentro de WhatsApp, cuando corresponda retomar ese bloque. Ver [verificación del backend](verificacion-backend.md).

Validación más reciente: outbox local y revisión verificadas con 72 pruebas aprobadas, sin omisiones, incluyendo PostgreSQL real. Migración 005 aplicada solo en pruebas. Aprobar un acuse aún no lo envía; el despachador será el siguiente incremento.

Último incremento: consumidor de WhatsApp validado con 55 pruebas aprobadas y cero omisiones, incluyendo PostgreSQL real. Activación optativa mediante `WhatsApp__ProcessingEnabled` después de aplicar la migración 004. Incremento posterior: outbox con revisión local implementada (migración 005); ver whatsapp-outbox.md. Próximo paso: despachador y estados de entrega; el módulo WhatsApp continúa abierto.

- Confirmado: Queens y recolección omitida; no volver a solicitar esa definición.
- Definir responsables operativos, curadores y administradores, junto con el proveedor de identidad para el flujo de operadores.
- Identificar fuentes oficiales del piloto y quién aprueba su contenido; no inventar procedimientos, contactos o plazos.
- Validar acceso a WhatsApp Business y seleccionar proveedor de IA antes de integrar servicios reales.
- La propuesta requiere consentimiento y anonimización para incorporar datos comunitarios; no importar conversaciones de grupos automáticamente.

Este orden reemplaza cualquier propuesta anterior de desarrollar el frontend antes del backend principal. Los tiempos de los DOCX son estimaciones, no compromisos.
