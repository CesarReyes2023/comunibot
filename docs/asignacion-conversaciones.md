# Asignación y acceso a conversaciones

Incremento del 29 de octubre de 2026. Git, remoto y CI quedan pospuestos según la planificación vigente; el bloque activo es identidad, autorización y auditoría.

## Reglas

- `Operator` puede leer y agregar mensajes únicamente en conversaciones asignadas a su par exacto `iss` + `sub`. Coincidir solo en `sub` no concede acceso.
- `Administrator` puede acceder a todas las conversaciones y cambiar o retirar asignaciones.
- Las conversaciones creadas mediante el chat local se asignan al operador que las crea, dentro de la misma transacción. El evento `conversation.created` conserva la identidad del creador.
- Las conversaciones existentes antes de la migración 006 y las creadas por WhatsApp quedan sin asignación. Solo un administrador puede acceder hasta asignarlas. La migración no intenta inferir propietarios a partir del historial.
- Los mismos controles protegen preparación, consulta, aprobación y cancelación de la outbox. La aprobación previa del acuse no otorga acceso al antiguo operador después de una reasignación.
- Una conversación u outbox inaccesible devuelve 404, igual que un identificador inexistente; el rol por sí solo no da acceso al contenido. Sin token válido se devuelve 401 y sin rol admitido 403.

## Contrato HTTP

Solo en Development, igual que el chat local:

```http
PUT /api/conversations/{conversationId}/assignment
Authorization: Bearer <JWT con rol Administrator>
Content-Type: application/json

{"subject":"identificador-del-operador","issuer":"emisor-del-token"}
```

Para retirar la asignación: `{"subject":null,"issuer":null}`. Ambos valores deben estar presentes juntos o ser nulos; se rechazan valores vacíos y longitudes mayores de 256 caracteres. Se conserva la identidad exacta, sin normalizar mayúsculas ni espacios. Respuestas: 204 al aplicar, 400 por entrada inválida, 401/403 por autenticación/rol y 404 si no existe la conversación.

La identidad del administrador procede del JWT, nunca del cuerpo. La identidad destino debe obtenerse del proveedor de identidad. La migración 007 agrega el registro local: el destinatario debe estar registrado y habilitado o se devuelve 409. Una identidad asignada sigue necesitando un JWT válido con rol admitido para acceder; no se verifica aún su existencia o estado en el proveedor externo. Ver operadores.md. No se introduce multitenencia: el administrador tiene alcance global dentro del piloto.

## Arquitectura y atomicidad

`Domain/Conversations/ConversationAccess` define la regla de acceso. `Application/Conversations/AssignConversation` valida la operación administrativa y usa `IConversationAssignments`. Api adapta roles y claims a `ICurrentOperator`, que ahora incluye `IsAdministrator`. Infrastructure implementa los bloqueos, persistencia y auditoría.

La migración 006 añade `assigned_subject` y `assigned_issuer` a conversaciones y crea `conversation_assignment_events`. No modifica las migraciones anteriores. Las reasignaciones y retiros de asignación se confirman junto con su evento; un fallo en auditoría revierte la modificación. Los eventos incluyen administrador, identidad destino, conversación y fecha, sin mensajes ni credenciales. Repetir un PUT mantiene el mismo estado y registra otro evento administrativo.

El acceso bloquea la fila de conversación hasta confirmar la operación y su auditoría. Las operaciones de outbox bloquean conversación antes de outbox para mantener un orden consistente. Una reasignación espera a que termine una operación ya autorizada; las operaciones posteriores verifican la nueva asignación. Una respuesta ya entregada no se puede retirar.

Los accesos a conversaciones no disponibles se auditan como `conversation.not_found`, tanto por ausencia como por falta de asignación. La outbox conserva su política de no registrar eventos cuando devuelve 404. Falta auditoría central de todos los rechazos de acceso.

## Ejecución y límites

Validación: compilación Release en .NET 10 y 86 pruebas aprobadas, sin omisiones, con PostgreSQL real. La migración 006 se aplicó a la base de pruebas y a esquemas aislados; aún debe aplicarse explícitamente a la base del piloto antes de ejecutar esta versión.

Con el SDK .NET 10 y la conexión configurados, aplicar desde la raíz:

```powershell
dotnet run --project backend/src/Comunibot.Api -- --migrate
```

Readiness exige ahora migración 007 y acceso a las nuevas columnas y tabla. Las pruebas cubren separación entre emisores, asignación al crear, acceso administrativo, reasignación, revocación, outbox y rollback de auditoría. Las pruebas HTTP usan JWT real y persistencia simulada; la integración utiliza PostgreSQL real en un esquema aislado.

Continúan pendientes proveedor de identidad real, gestión de cuentas externas, listado administrativo de conversaciones sin asignar y permisos de futuros módulos. Este incremento no cierra por sí solo el bloque de identidad ni habilita producción.
