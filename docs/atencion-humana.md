# Derivación manual a atención humana

Incremento del 7 de noviembre de 2026. Implementa la base operativa de escalamiento
prevista por AIBOT: una conversación puede quedar pendiente de revisión humana y un
operador autorizado puede registrar su atención. Es una capacidad de backend local,
no una declaración de que el escalamiento ciudadano completo esté terminado.

## Modelo y responsabilidad

La migración explícita 011 agrega `human_handoffs` y `human_handoff_events`, sin
modificar migraciones anteriores. Hay una derivación por conversación, con motivo,
estado, versión e instante de actualización. Las asignaciones siguen siendo las de
la conversación; iniciar atención no reasigna la conversación ni reclama exclusividad
frente a un administrador.

Motivos admitidos: `missing_evidence` (falta evidencia), `citizen_request` (solicitud
de atención humana registrada por el operador) y `out_of_scope` (fuera de alcance).
No se guardan notas libres ni se copian mensajes ciudadanos a la auditoría.

Transiciones: `pending → in_progress → closed`. Reabrir exige un cambio explícito
`closed → pending` con la versión vigente. No se permite cerrar directamente desde
pendiente. Cerrar registra el fin de esta atención operativa; no prueba que una
institución resolvió el problema ni cierra un caso ciudadano, módulo aún pendiente.

Crear nuevamente una derivación existente devuelve su estado actual, sin cambiar
el motivo ni reabrirla. Cada transición real aumenta la versión. La versión recibida
debe coincidir con la vigente; un cambio concurrente o desactualizado devuelve 409.
Repetir el estado actual con la versión vigente no modifica la versión y se audita
como lectura.

## Contrato HTTP

Todas las rutas requieren JWT Operator/Administrator y solo se registran en
Development. Se pueden probar desde Swagger con el acceso local actual.

| Método y ruta | Datos | Resultado |
| --- | --- | --- |
| POST `/api/conversations/{id}/handoff` | `{"reason":"missing_evidence"}` | Crea o devuelve la derivación existente |
| GET `/api/conversations/{id}/handoff` | Sin cuerpo | Consulta la derivación accesible |
| PATCH `/api/conversations/{id}/handoff` | `{"state":"in_progress","version":1}` | Cambia estado si la versión y transición son válidas |
| GET `/api/handoffs?limit=50` | `after` opcional: UUID de la última conversación de la página anterior | Lista pendientes/en atención accesibles |

Una entrada contiene `conversationId`, `reason`, `state`, `version` y `updatedAt`.
La cola se ordena por UUID de conversación, no por prioridad ni antigüedad; el límite
predeterminado es 50 y el máximo 100. La lista no es una fotografía inmutable entre
páginas: al cambiar estados o reabrir conversaciones puede ser necesario actualizar
desde la primera página. Una página puede acortarse si una atención se cierra mientras
la consulta espera su bloqueo. No se incluyen cuerpos de conversación ni remitentes.

Códigos: 400 para contrato inválido; 401 sin sesión válida; 403 para rol insuficiente;
404 para conversación/derivación inexistente o inaccesible; 409 para versión antigua
o transición no permitida. Un operador deshabilitado no obtiene entradas en la cola.

## Arquitectura y garantías

- Domain: `HumanHandoff` define motivos, estados y transiciones.
- Application: `IHumanHandoffs` define persistencia y `ManageHumanHandoffs` valida las operaciones.
- Infrastructure: `PostgresHumanHandoffs` aplica autorización, bloqueos, SQL parametrizado y auditoría transaccional.
- Api: `HumanHandoffEndpoints` valida HTTP y traduce resultados. `Program.cs` únicamente registra endpoints.

Cada operación verifica habilitación/asignación por emisor y sujeto exactos y bloquea
la conversación durante la transacción. Administradores conservan su alcance global.
Las lecturas autorizadas de derivaciones y entradas de cola quedan auditadas. Un fallo
de auditoría revierte la creación o transición correspondiente. Dos cambios con la
misma versión no pueden sobrescribirse: uno debe volver a consultar.

## Desarrollo local

Aplicar explícitamente las migraciones antes de iniciar la API:

```powershell
dotnet run --project backend/src/Comunibot.Api -- --migrate
```

Readiness exige la migración 011 y acceso a ambas tablas. Para pruebas completas,
configurar `COMUNIBOT_TEST_DATABASE` y ejecutar `./backend/scripts/Test-Backend.ps1`.
La cuenta local de administrador se conserva; no hay que volver a crearla.

## Pendiente para el recorrido ciudadano

La migración 011 se aplicó en desarrollo. Se verificaron solicitud, cola, inicio,
rechazo de versión antigua y cierre mediante la API local con datos sintéticos.
El backend actual requiere migración 013 por el [conocimiento curado](conocimiento-curado.md).

Desde el incremento 013, preparar un borrador sin evidencia aprobada vigente crea
una derivación `missing_evidence` en la transacción del chat. Si hay una abierta, se
conserva; si estaba cerrada, se reabre con versión nueva. Esta regla automática es
distinta del POST manual, que sigue siendo idempotente sin reabrir. No se cierra la
derivación automáticamente al aprobar una fuente.

Faltan contacto humano identificado, respuesta humana por el canal y pantalla de
cola. No se envían notificaciones externas. La creación manual o automática no
representa una solicitud autenticada del ciudadano ni evidencia de consentimiento.

El consentimiento de tratamiento/ingesta, anonimización, retención y aprobación
explícita de cada solicitud formal siguen pendientes. Se abordarán con sus propios
contratos y evidencia; ningún estado de atención habilita envíos en nombre del ciudadano.

## Solicitud desde la conversación

El ciudadano puede escribir `persona`, `operador`, `atención humana`, `atencion humana` o `hablar con una persona`. Son comandos exactos, sin distinguir mayúsculas ni espacios exteriores; no se afirma comprensión general del lenguaje. Se conserva la captura y se registra `citizen_request` si no había atención abierta. Si estaba pendiente o en curso, se mantienen estado, motivo y versión. Si estaba cerrada, se reabre como pendiente con el nuevo motivo y versión incrementada.

Mensajes, captura, derivación y auditoría se guardan en una transacción. Un fallo revierte el turno. Los duplicados del proveedor no se reprocesan. La petición no genera aprobación, cita documental ni envío institucional. Se mantienen los permisos de consulta existentes. En WhatsApp local, la respuesta queda en el historial, sin entrega al teléfono. Pedir atención no pausa la captura ni promete conversación en vivo o tiempo de respuesta.
