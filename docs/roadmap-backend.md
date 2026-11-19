# Roadmap del backend

Estado al 29 de octubre de 2026. Alcance basado en la propuesta AIBOT y el plan técnico de Comunibot. Piloto: recolección de basura y reciclaje omitida en Queens.

Actualización del 6 de noviembre: el usuario priorizó el frontend actual en React y
TypeScript. Se implementa un panel para los contratos existentes, con acceso local
por JWT, conversaciones, operadores, asignaciones y revisión de acuses. Esta decisión
adelanta la fase visual sin declarar completas identidad externa, RAG, casos ni
envío a Meta. Ver `frontend.md`.

## Estado por módulo

| Orden | Módulo | Implementado | Pendiente para el cierre |
| --- | --- | --- | --- |
| 1 | Fundamentos | Clean Architecture, separación backend/frontend, .NET 10, PostgreSQL, migraciones, salud, pruebas y repositorio local | Configurar remoto y ejecutar CI; actividades pospuestas |
| 2 | Identidad, permisos y auditoría | JWT, roles, registro local de operadores, habilitación y bajas, asignaciones y auditoría transaccional | Integrar proveedor real, gestión de cuentas externas y validación OIDC |
| 3 | WhatsApp | Webhook, firma, inbox, consumidor, outbox, despacho manual y estados de entrega correlacionados | Recuperación de intentos sin identificador, medios y prueba con cuenta real |
| 4 | Clasificación | Reconocimiento determinista de basura/reciclaje y captura guiada persistente | Comprensión robusta de lenguaje informal y extracción libre |
| 5 | Conocimiento y RAG | Fichas inmutables, aprobación, retiro, vigencia y selección determinista por material | Incorporar fuentes reales revisadas; recuperación documental amplia y RAG |
| 6 | Doble salida | Resumen y borrador con hechos declarados, orientación y contacto de fuente aprobada; cita persistente | Revisión legal, fundamentación más amplia y consentimiento explícito para envíos |
| 7 | Casos y plazos | Caso por conversación, reporte original, estados, resultados, historial y revisión interna por fecha | Trámites institucionales, reglas verificadas de plazos y notificaciones |
| 8 | Frontend administrativo | Panel React + TypeScript con fuentes, revisión, cola humana y casos, además de módulos anteriores | Identidad externa y pantallas de capacidades ciudadanas futuras |
| 9 | Piloto y producción | Base de pruebas automatizadas | Pruebas supervisadas, despliegue, monitoreo, backups y recuperación |

## Validación actual

La última ejecución completa registró **207 pruebas aprobadas, sin omisiones**, con compilación Release y PostgreSQL real. Las migraciones 008–016 cubren despacho, entrega, cuentas locales, atención humana, captura guiada, conocimiento curado, revisión del borrador, casos e integración guiada de inbox. El adaptador de Meta se prueba con HTTP simulado, sin envíos reales. Las migraciones están verificadas en pruebas y requieren aplicación explícita en cada entorno.

Esta validación cubre el comportamiento implementado. El recorrido completo con proveedor de identidad, cuenta real de WhatsApp y servicios de generación todavía no está validado.

## Prioridad de ejecución

Incremento 014: revisión local por contenido y versión, con rechazo/revocación e
invalidación al cambiar el borrador o perder vigencia su fuente. Es una prueba del
operador, no consentimiento del ciudadano ni habilitación de envíos. Falta enlazar
la decisión al ciudadano mediante el canal real y resolver consentimiento de datos.
La migración está aplicada en desarrollo y verificada en PostgreSQL junto con la suite de 187 pruebas.
Ver [revisión local](revision-borrador.md).

Prioridad expresa del usuario: cerrar el MVP funcional. El incremento 012 convierte
el chat local en captura guiada persistente con revisión, resumen y borrador no enviado.
El incremento 013 agrega curación por API, evidencia citada y derivación automática
si falta una fuente vigente. Las siguientes capacidades esenciales son consentimiento
verificable y casos; incorporar fuentes reales requiere revisión humana.
Mantener la autenticación local y usar el panel actual para las pruebas.
Ver [recorrido y criterios de cierre](recorrido-mvp.md).

Actualización del 7 de noviembre: se incorpora la derivación **manual** a atención
humana con cola, estados, control de versión, permisos y auditoría (migración 011).
Este incremento dio una base operativa al requisito de escalamiento de AIBOT.
La migración 013 añade el disparador automático al preparar borradores sin evidencia;
faltan contacto humano identificado y comunicación operativa por el canal.
Sigue pendiente consentimiento verificable antes de ingesta comunitaria o solicitudes
formales. No se altera el chat para prometer una atención que aún no se ha comunicado.
Ver [atención humana](atencion-humana.md).

Decisión posterior del usuario (7 de noviembre): posponer proveedor externo y usar
una cuenta local persistente de administrador para todas las pruebas. Implementados
login por usuario/contraseña, hash, bloqueo temporal y formulario del panel mediante
migración 010. No se requiere Gmail ni Google Cloud. Esta decisión no elimina los
requisitos de seguridad del piloto productivo. Ver [acceso local](acceso-local.md).

Al retomar backend después del frontend se implementa **despacho manual de WhatsApp** sin activar envíos reales. La selección del proveedor externo de identidad continúa pendiente y no se declara cerrado ese bloque. Actualización del 7 de noviembre: los callbacks de entrega y la conciliación por identificador están implementados. Falta recuperación de intentos sin identificador y validación real antes de cerrar el canal. Ver [entrega](whatsapp-delivery.md). Ver `whatsapp-dispatch.md`.

El remoto y la CI permanecen pospuestos. El frontend actual se adelantó por instrucción del usuario del 6 de noviembre. La identidad externa continúa como requisito pendiente antes del piloto operativo.

## Dependencias del proyecto

- Definir proveedor de identidad, responsables operativos, curadores y administradores.
- Validar acceso a WhatsApp Business y seleccionar el proveedor de generación.
- Identificar fuentes oficiales del piloto y responsables de aprobar su contenido.
- Establecer consentimiento y anonimización antes de incorporar datos comunitarios.
- Validar procedimientos, contactos y plazos con las fuentes correspondientes.

## Documentación relacionada

- [Arquitectura](architecture.md)
- [Registro de operadores](operadores.md)
- [Asignación de conversaciones](asignacion-conversaciones.md)
- [Recepción de WhatsApp](whatsapp.md)
- [Outbox](whatsapp-outbox.md)
- [Verificación del backend](verificacion-backend.md)

## Corte de presentación — 14/11/2026

Bandeja de conversaciones implementada y validada con permisos y auditoría. Backend: 229 pruebas aprobadas sin omisiones. Panel: 18 pruebas simuladas y cuatro recorridos reales aprobados. Ver [estado actualizado y límites](avance-proyecto.md) y [guion](presentacion-avances-2026-11-14.md). El piloto externo y el consentimiento ciudadano siguen pendientes.

Validación posterior del mismo día: 233 pruebas backend aprobadas, quinto recorrido real aislado aprobado y manejo HTTP de entrada corregido. Consultar el registro de avances para la evidencia final.

Incrementos 018–019: consentimiento versionado y protocolo local de autorización del borrador implementados; 248 pruebas backend aprobadas sin omisiones. Quedan validación del canal real, aviso definitivo y transporte de solicitudes; los registros de prueba no habilitan envío.
