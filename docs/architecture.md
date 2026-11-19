# Arquitectura de Comunibot

## Decisión

Actualización del 6 de noviembre de 2026: por instrucción explícita del usuario se
adelanta el frontend. `frontend/comunibot-test` pasa a ser el panel React + TypeScript
para las capacidades actuales de la API. Se organiza en `src/api` (cliente y contratos),
`src/features` (autenticación, conversaciones, operadores/asignaciones y outbox),
`src/components` (estado de operaciones) y `App.tsx` (composición y navegación).
No modifica las dependencias del backend ni agrega SQL o reglas de negocio al frontend.
La autorización sigue en la API; los roles del JWT solo orientan la interfaz.
Tokens e información consultada permanecen en memoria y se eliminan al salir o
recargar. La sesión caducada vuelve al acceso. Ver `frontend.md` para comandos,
pruebas y límites. Las menciones históricas a frontend pospuesto se sustituyen por
esta decisión; RAG, casos y validación real del despacho externo siguen pendientes.

Para completar fundamentos en orden se inicializó Git local, se fijó el SDK actual en `global.json` y se agregó `backend/scripts/Test-Backend.ps1` con rechazo de pruebas omitidas. El workflow de GitHub Actions está preparado, sin ejecución remota validada. Las capas se mantienen; la migración a .NET 10 se validó el 28 de octubre de 2026. Ver `verificacion-backend.md`.

Monolito modular en C#, basado en las secciones 3, 6, 7 y 22 del plan técnico. Los seis proyectos usan .NET 10, como propone el plan técnico. El SDK 10.0.403 está fijado en global.json; JWT Bearer y MVC Testing usan 10.0.14. La instalación del SDK en este equipo es local al workspace, sin reemplazar el SDK global. Ver [migración](migracion-dotnet10.md). El piloto confirmado es Queens, recolección de basura y reciclaje.

## Separación física y Clean Architecture

Desde el 27 de octubre de 2026, la solución, `src`, `tests`, `scripts` e `infra` residen en `backend/`. `frontend/comunibot-test/` contiene el panel React + TypeScript con instalación y compilación independientes. `docs/` permanece en la raíz. Los comandos documentados se ejecutan desde la raíz del workspace.

Las dependencias apuntan hacia el núcleo: `Application → Domain`; `Infrastructure → Application`; `WhatsApp → Application`. Api referencia Application y los adaptadores para componer el proceso. WhatsApp es un adaptador externo, no una capa de negocio. El frontend solo se comunica mediante HTTP.

`Domain/Conversations/ChatMessage` valida y normaliza el mensaje; Application lo utiliza al ejecutar el caso de uso. `CollectionIntakeFlow` pertenece a `Application/Conversations`, sin carpeta genérica de servicios. Las pruebas de arquitectura verifican las referencias permitidas y que el núcleo no incorpore paquetes externos ni frameworks web. Se conservan los contratos HTTP y las migraciones existentes.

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
| frontend | Panel React + TypeScript por funcionalidad; autenticación local y operación actual | API HTTP |

Las referencias permitidas no son obligatorias: no agregar una dependencia si el módulo no la utiliza. Api puede conocer Infrastructure para registrar implementaciones y ejecutar migraciones; los endpoints usan contratos de Application.

## Organización actual

Las migraciones 015–016 incorporan casos internos y captura desde la inbox.
`Domain/Cases/CaseLifecycle`, `Application/Cases/ICommunityCases`,
`Infrastructure/Persistence/PostgresCommunityCases` y `Api/Cases/CaseEndpoints`
mantienen separación por capas. `WhatsAppGuidedIntake` reutiliza el flujo de Application
dentro de la transacción del consumidor sin transporte externo.
Ver [casos](casos-seguimiento.md) y [captura WhatsApp local](whatsapp-captura-guiada.md).

El panel incorpora `features/knowledge`, `features/reviews`, `features/handoffs`
y `features/cases`. La autorización permanece en la API; las actualizaciones usan
la versión consultada y limpian resultados obsoletos ante errores o cambio de recurso.

La migración 014 agrega revisión local del borrador: `Domain/Conversations/DraftReview`,
`Application/Conversations/ILocalDraftReviews`, `Infrastructure/Persistence/PostgresLocalDraftReviews`
y `Api/Conversations/LocalDraftReviewEndpoints`. Cada decisión queda vinculada al
mensaje, hash y versión, con actor y auditoría. La vigencia depende del último mensaje
y de su fuente; la aprobación es exclusivamente una prueba del operador y nunca
habilita envíos. Ver [revisión local](revision-borrador.md).

La migración 013 agrega `Domain/Knowledge/KnowledgeRules`, el contrato
`Application/Knowledge/ICuratedKnowledge`, `Infrastructure/Persistence/PostgresCuratedKnowledge`
y `Api/Knowledge/KnowledgeEndpoints`. El borrador consume una revisión aprobada y
vigente bajo bloqueo del material, registra la cita junto con los mensajes y deriva
a atención humana cuando falta evidencia. Curación administrativa por API, sin
descargas automáticas ni IA. Ver [contrato y concurrencia](conocimiento-curado.md).

La migración 012 incorpora captura conversacional para el piloto. Domain define
`CollectionIntake`; Application `CollectionIntakeFlow`; Infrastructure ejecuta
`AppendGuidedExchangeAsync` bajo el bloqueo de conversación, guardando estado,
mensajes y auditoría en una transacción. Se conserva `/chat` y el panel actual.
Se reemplaza el antiguo `ChatService` por preguntas y borradores deterministas;
no se declara implementado RAG, envío formal ni consentimiento. Ver [recorrido](recorrido-mvp.md).

La migración 011 agrega derivaciones manuales a atención humana y eventos auditados.
`Domain/Conversations/HumanHandoff` define transiciones;
`Application/Conversations/ManageHumanHandoffs` e `IHumanHandoffs` los casos de uso y contrato;
`Infrastructure/Persistence/PostgresHumanHandoffs` la persistencia con permisos y control de versión;
`Api/Conversations/HumanHandoffEndpoints` las rutas de consulta, cola y gestión.
Se mantiene la asignación por conversación. Ver [atención humana](atencion-humana.md).

La migración 010 incorpora cuentas persistentes exclusivas de Development por petición
del usuario. `Application/Security/ILocalAccounts` define el contrato;
`Infrastructure/Persistence/PostgresLocalAccounts` implementa hash, acceso y auditoría;
`Api/Security/LocalAccountEndpoints` emite JWT y compone la creación por CLI.
El panel admite usuario y contraseña sin pegar tokens. Se pospone identidad externa;
este acceso local no certifica preparación para producción. Ver [acceso local](acceso-local.md).

La migración 009 agrega un registro deduplicado de callbacks de entrega. Domain define
la consolidación de evidencia; Application los contratos; el adaptador WhatsApp
normaliza estados; Infrastructure persiste y correlaciona por mensaje, número y
destinatario. Api incorpora la consulta protegida `GET /api/whatsapp/outbox/{id}/delivery`.
La conciliación al consultar admite callbacks anteriores a la respuesta HTTP sin
reenvíos ni cambios en el estado de despacho. Ver [entrega](whatsapp-delivery.md).

La migración 008 incorpora intentos únicos de despacho de WhatsApp y amplía estados
y auditoría de la outbox. `Domain/Messaging/WhatsAppDispatch` define elegibilidad;
`Application/Messaging/DispatchWhatsAppOutbox` coordina reserva, transporte y resultado;
`Infrastructure/Persistence/PostgresWhatsAppDispatchStore` persiste transacciones;
`WhatsApp/Sending/MetaWhatsAppSender` implementa HTTP. Api compone HttpClient sin
redirecciones ni logs del transporte y expone despacho manual solo para administradores
en Development. Está desactivado por defecto. Ver [despacho](whatsapp-dispatch.md).

La migración 007 agrega registro local de operadores y eventos administrativos. `Domain/Security/OperatorIdentity` valida identidades; `Application/Security/ManageOperators` e `IOperatorDirectory` definen los casos de uso; Api expone registro/consulta solo a administradores en Development; Infrastructure comprueba habilitación con bloqueo compartido antes de autorizar operaciones. Ver [operadores](operadores.md). Los roles administrativos continúan bajo control del emisor del JWT.

La migración 006 incorpora asignación por identidad exacta (emisor y sujeto). Domain define `ConversationAccess`; Application expone `AssignConversation` e `IConversationAssignments`; Api proporciona el rol administrativo desde JWT y el endpoint de asignación; Infrastructure verifica el acceso dentro de las transacciones de conversación y outbox. Ver [asignación](asignacion-conversaciones.md).

La salida local incorpora `Domain/Messaging/OutboxReview`, el caso de uso `Application/Messaging/ReviewWhatsAppOutbox`, `Infrastructure/Persistence/PostgresWhatsAppOutbox` y `Api/WhatsApp/WhatsAppOutboxEndpoints`. La migración 005 almacena acuses y eventos de revisión; el contenido es fijo e inmutable. La 008 agrega despacho manual opcional, sin confirmar entrega. Ver [contrato de outbox](whatsapp-outbox.md).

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

## Validación y límites

La validación del backend y captura guiada registró 207 pruebas aprobadas sin omisiones, con compilación Release en .NET 10 y PostgreSQL real. Las migraciones 001–016 están verificadas en el entorno de pruebas; su aplicación a cada base se realiza explícitamente. Las pruebas HTTP utilizan JWT y firmas reales con credenciales sintéticas; el transporte a Meta usa HTTP simulado. Las de persistencia comprueban transacciones y recuperación en PostgreSQL. El panel cuenta con pruebas de interfaz con HTTP simulado; el recorrido local se verifica también contra la API real.

El registro local controla la habilitación de operadores y las asignaciones restringen su acceso a conversaciones y outbox. Los administradores conservan el alcance definido por su rol JWT. Falta conectar y validar un proveedor externo de identidad y gestionar cuentas y roles en ese proveedor.

El chat utiliza captura guiada y clasificación determinista de material, con resumen y borrador no enviado. Comprensión robusta del lenguaje, fuentes reales revisadas, RAG completo, solicitudes formales fundamentadas, consentimiento de envíos y plazos fundamentados permanecen pendientes. Los casos internos, estados, resultados e historial ya están implementados. WhatsApp incorpora recepción, procesamiento, despacho manual y registro/consulta de estados de entrega; faltan recuperación de intentos sin identificador de proveedor, medios y validación con una cuenta real. Los envíos permanecen desactivados por defecto.

Los endpoints de operación y administración están limitados a Development. Readiness verifica conexión, migración 016 y acceso al esquema; no certifica backups, permisos de escritura ni preparación para producción. El consumidor de WhatsApp se activa explícitamente; sus límites y reintentos se describen en `whatsapp.md`.

Git local está inicializado. El remoto y la ejecución de CI permanecen pendientes. El frontend se adelanta por decisión del usuario y cubre las operaciones existentes; los módulos futuros requieren sus contratos de backend.


### Solicitudes de envío sin autorización verificable

La captura reconoce los comandos exactos `enviar`, `enviar solicitud`, `autorizo`, `autorizo el envío`, `autorizo el envio` y `aprobar`, sin distinguir mayúsculas ni espacios exteriores. Domain conserva el estado; Application explica que no se registra autorización ni se envía una solicitud. El adaptador persiste la respuesta informativa en la misma transacción del turno, sin cita documental nueva, aprobación ni outbox. No es comprensión general del lenguaje ni implementación del consentimiento ciudadano. No requiere una migración adicional.

La solicitud humana explícita se reconoce en `Domain/Conversations/HumanHandoff`; `CollectionIntakeFlow` comunica el motivo en `CollectionTurn.HandoffReason`. Los adaptadores de chat e inbox usan `PostgresHumanHandoffs.EnsureRequestedAsync` bajo bloqueo de conversación para persistir la derivación en la misma transacción. La falta de evidencia conserva un motivo independiente. Se reutiliza el esquema existente sin migraciones nuevas.

El panel identifica Comunibot como plataforma comunitaria y Queens como piloto activo. Las pruebas integradas de curación, revisión y outbox usan una API temporal en 5106 y un esquema aislado de comunibot_tests; no cambian los límites funcionales del piloto. Ver [producto y piloto](producto-y-piloto.md) y [estabilización](estabilizacion-local.md).

## Orientación comunitaria (017)

CommunityQuestions en Application enruta el catálogo de 50 preguntas y menús. Domain valida los identificadores permitidos; Infrastructure resuelve revisiones aprobadas bajo el bloqueo del tema y persiste citas. Api expone el catálogo administrativo en GET /api/knowledge/questions. El panel utiliza ese catálogo para curar nuevas revisiones. Readiness exige la migración 017 y los 50 temas. Las FAQ quedan excluidas de revisión de borradores formales. Ver [preguntas comunitarias](preguntas-comunitarias.md).

## Bandeja de conversaciones (14 de noviembre)

GET /api/conversations incorpora metadatos paginados, permisos por asignación exacta y auditoría transaccional. El panel abre historiales desde la bandeja. No requiere migración nueva. Ver [contrato y límites](bandeja-conversaciones.md).

## Errores de entrada HTTP

La configuración de ExceptionHandlerOptions conserva el código de BadHttpRequestException (por ejemplo, 400 para JSON inválido y 415 para un tipo de contenido incompatible). Las demás excepciones siguen produciendo 500. El manejador existente genera Problem Details sin devolver detalles de excepción. Esto pertenece a la composición HTTP de Api y no modifica reglas de negocio ni persistencia.

## Consentimiento de datos (018)

CitizenConsent define transiciones; CitizenConsentNotice contiene el aviso local; WhatsAppCitizenConsent persiste decisiones versionadas en la transacción del consumidor guiado. Readiness exige 018. Se mantiene la distinción entre almacenamiento técnico, captura consentida, revisión del operador y autorización de envío. Ver [alcance y límites](consentimiento-ciudadano.md).

## Autorización del borrador (019)

SubmissionAuthorization define comandos y transiciones; WhatsAppSubmissionAuthorization registra ofertas y decisiones ligadas a contenido, fuente y consentimiento bajo la transacción del inbox. Readiness exige 019. El alcance permanece local_channel_test y no habilita transporte. Ver [contrato](autorizacion-ciudadana.md).

## Preparación de alojamiento (18 de noviembre de 2026)

La API se empaqueta con Dockerfile en la raíz para Railway y el panel conserva su cliente HTTP mediante rewrites de Vercel. Las migraciones se ejecutan como paso previo explícito. No cambia la separación de capas. La autenticación de producción y el despliegue remoto siguen pendientes. Ver [despliegue](despliegue-railway-vercel.md).

## Cuentas alojadas (continuación del despliegue)

Por instrucción del usuario se reutiliza usuario/contraseña en Production. Api/Security/AccountAuthentication valida la configuración independiente de cuentas; Program compone las rutas protegidas cuando se habilita explícitamente ese modo. Domain, Application, persistencia y migraciones no cambian. Los JWT requieren identidad de cuenta persistente y habilitación vigente. Api/Configuration/PrivateResponseCaching impide caché de API y chat. Swagger y despacho manual siguen limitados a Development. El frontend conserva opciones de prueba solo con Vite DEV. Esta decisión sustituye la restricción histórica del panel a Development, sin habilitar el envío ni la captura guiada de WhatsApp en producción. Ver configuración, límites y estado remoto en [despliegue](despliegue-railway-vercel.md).

## Idioma de la experiencia

Inglés para todas las salidas nuevas. Application define respuestas, catálogo y aviso; Domain reconoce comandos ingleses conservando alias antiguos para conversaciones existentes. Infrastructure conserva textos originales y eventos inmutables. La traducción del aviso incrementa su versión a local-test-en-2026-11-19 y cambia el hash, por lo que una aceptación del aviso anterior no habilita nueva captura. La traducción del catálogo requiere revisiones auditadas nuevas; no modifica migraciones aplicadas ni mensajes citados. Los acuses históricos no se alteran; el despacho mantiene su comprobación exacta contra el nuevo texto autorizado.
