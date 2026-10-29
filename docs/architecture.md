# Arquitectura de Comunibot

## Decisión

Para completar fundamentos en orden se inicializó Git local, se fijó el SDK actual en `global.json` y se agregó `backend/scripts/Test-Backend.ps1` con rechazo de pruebas omitidas. El workflow de GitHub Actions está preparado, sin ejecución remota validada. Las capas se mantienen; la migración a .NET 10 se validó el 28 de octubre de 2026. Ver `verificacion-backend.md`.

Monolito modular en C#, basado en las secciones 3, 6, 7 y 22 del plan técnico. Los seis proyectos usan .NET 10, como propone el plan técnico. El SDK 10.0.403 está fijado en global.json; JWT Bearer y MVC Testing usan 10.0.14. La instalación del SDK en este equipo es local al workspace, sin reemplazar el SDK global. Ver [migración](migracion-dotnet10.md). El piloto confirmado es Queens, recolección de basura y reciclaje.

## Separación física y Clean Architecture

Desde el 27 de octubre de 2026, la solución, `src`, `tests`, `scripts` e `infra` residen en `backend/`. `frontend/comunibot-test/` conserva el prototipo React con instalación y compilación independientes. `docs/` permanece en la raíz. Los comandos documentados se ejecutan desde la raíz del workspace.

Las dependencias apuntan hacia el núcleo: `Application → Domain`; `Infrastructure → Application`; `WhatsApp → Application`. Api referencia Application y los adaptadores para componer el proceso. WhatsApp es un adaptador externo, no una capa de negocio. El frontend solo se comunica mediante HTTP.

`Domain/Conversations/ChatMessage` valida y normaliza el mensaje; Application lo utiliza al ejecutar el caso de uso. `ChatService` pertenece a `Application/Conversations`, sin carpeta genérica de servicios. Las pruebas de arquitectura verifican las referencias permitidas y que el núcleo no incorpore paquetes externos ni frameworks web. Se conservan los contratos HTTP y las migraciones existentes.

## Responsabilidades y dependencias

| Ubicación | Responsabilidad | Dependencias permitidas |
| --- | --- | --- |
| Domain | Modelos y reglas de negocio | Biblioteca estándar |
| Application | Casos de uso y contratos de servicios externos | Domain |
| Infrastructure | PostgreSQL, migraciones y adaptadores externos | Application, Domain |
| WhatsApp | Firma y normalización del protocolo de Meta | Application |
| Api | HTTP, validación del transporte, configuración y composición | Application; Infrastructure en composición; adaptador WhatsApp |
| tests | Pruebas de comportamiento y de integración | Capas bajo prueba |
| infra | Recursos para desarrollo y despliegue | Sin lógica de negocio |
| docs | Arquitectura, contratos, ejecución y decisiones | No aplica |
| frontend | Prototipo conservado; desarrollo pospuesto por el usuario | API HTTP |

Las referencias permitidas no son obligatorias: no agregar una dependencia si el módulo no la utiliza. Api puede conocer Infrastructure para registrar implementaciones y ejecutar migraciones; los endpoints usan contratos de Application.

## Organización actual

La salida local incorpora `Domain/Messaging/OutboxReview`, el caso de uso `Application/Messaging/ReviewWhatsAppOutbox`, `Infrastructure/Persistence/PostgresWhatsAppOutbox` y `Api/WhatsApp/WhatsAppOutboxEndpoints`. La migración 005 almacena acuses y eventos de revisión; el contenido es fijo e inmutable. Aún no hay despachador externo. Ver [contrato de outbox](whatsapp-outbox.md).

- `Api/Configuration`: registro de servicios.
- `Api/Conversations`: endpoints y contrato HTTP del chat.
- `Api/Health`: liveness y readiness.
- `Api/Security`: JWT, roles y adaptación de identidad HTTP.
- `Application/Security`: contrato de identidad del operador, independiente de HTTP.
- `Application/Conversations`: caso de uso y contrato de almacenamiento.
- `Application/Health`: contrato para disponibilidad de persistencia.
- `Application/Messaging`: contratos de recepción normalizada y bandeja.
- `Application/Messaging/ProcessWhatsAppInbox`: caso de uso de consumo y validación de texto mediante Domain.
- `Api/WhatsApp/WhatsAppInboxWorker`: planificación del consumidor dentro del proceso API, activación explícita y parada por cancelación.
- `Api/WhatsApp`: recepción HTTP y configuración del webhook.
- `WhatsApp/Webhooks`: firma y normalización de eventos del proveedor.
- `Infrastructure/Persistence`: consultas PostgreSQL y migración versionada.
- `Infrastructure/Persistence/PostgresWhatsAppProcessingStore`: consumo transaccional, vínculos de conversaciones y eventos; migración 004.

`Program.cs` compone el proceso. Las reglas de conversación no dependen de ASP.NET ni Npgsql. El SQL queda encapsulado en Infrastructure. La migración 001 se conserva sin cambios. Los módulos AI y Workers se crearán al implementar sus respectivas funcionalidades, no como proyectos vacíos.

## Límites actuales

Última validación, outbox local: backend compilado, 72 pruebas aprobadas y cero omisiones con PostgreSQL real. Migración 005 aplicada en pruebas, pendiente de aplicación explícita en la base del piloto. Los endpoints de preparación, consulta, aprobación y cancelación solo existen en Development; no hay envío a Meta. Se conserva la advertencia NU1900 sobre consulta de vulnerabilidades.

Actualización posterior al consumidor de WhatsApp: 55 pruebas aprobadas, cero omisiones, incluyendo PostgreSQL real. La migración 004 se verificó en la base de pruebas; aún debe aplicarse explícitamente a la base del piloto. El servicio alojado vive en Api porque solo planifica un caso de uso dentro del monolito; no se crea un proyecto Workers independiente para una sola tarea. Procesamiento desactivado por defecto; ver `whatsapp.md` para activación y límites de reintentos.

Validación de la reorganización del 27 de octubre de 2026: backend compilado con `dotnet test backend/Comunibot.sln --no-restore`; 47 pruebas aprobadas y 2 de PostgreSQL omitidas. La instancia local en el puerto 5433 no respondió y el intento de arranque en el entorno restringido falló; no se declara integración PostgreSQL validada en esta revisión. NuGet informó que no pudo consultar vulnerabilidades por restricciones de red. Frontend compilado con `npm.cmd run build`, sin cambios funcionales. Se eliminó el lockfile vacío de la raíz; el lockfile del frontend permanece en su aplicación.

El chat es determinista, sin memoria semántica ni RAG. Guardar el historial no implica que el generador lo interprete. Los endpoints de conversación continúan restringidos a Development; requieren JWT con rol Operator o Administrator. Falta integrar proveedor real y asignación de conversaciones. Readiness comprueba conexión, migración 005 y acceso a tablas; no certifica permisos de escritura, backups ni preparación para producción.

La migración 002 agrega auditoría. DatabaseMigrator ejecuta migraciones explícitas, separado del almacén de conversaciones. Escrituras y eventos se confirman en una sola transacción; las lecturas registran auditoría antes de responder. ICurrentOperator entrega identidad validada a Infrastructure sin depender de ASP.NET. Ver security.md para contratos y límites. La aprobación del operador nunca sustituye el consentimiento del ciudadano.
