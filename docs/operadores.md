# Registro local de operadores

Validación del incremento: compilación Release en .NET 10 y 98 pruebas aprobadas, sin omisiones, incluyendo PostgreSQL real. Migración 007 aplicada en pruebas; requiere aplicación explícita al piloto antes de ejecutar esta versión. Las pruebas HTTP usan JWT real y persistencia simulada; los controles de registro, acceso, bajas y rollback se verifican además con PostgreSQL en esquemas aislados.

El registro controla qué identidades con rol `Operator` están habilitadas para operar en Comunibot. No crea usuarios en un proveedor, no almacena contraseñas, no emite tokens ni concede roles. La identidad sigue viniendo de un JWT válido y se identifica por el par exacto `iss` + `sub`.

## Reglas

- Un operador debe estar registrado y habilitado para crear conversaciones, acceder a las asignadas o trabajar con su outbox.
- Estar habilitado no concede acceso a conversaciones ajenas. Se siguen verificando emisor, sujeto y asignación.
- Las asignaciones requieren un destinatario registrado y habilitado; se devuelve 409 en caso contrario. Retirar una asignación no requiere que el antiguo operador continúe habilitado.
- Deshabilitar no borra conversaciones ni asignaciones. Las nuevas operaciones se rechazan con el mismo 404 utilizado para recursos no disponibles. Al rehabilitar, vuelve a aplicarse la asignación conservada; si se quiere retirarla definitivamente, usar el endpoint de asignación.
- `Administrator` conserva acceso global y gestiona el registro sin necesitar una inscripción local. Deshabilitar una entrada **no revoca un rol Administrator**: ese rol debe retirarse en el proveedor de identidad. El registro es de operadores, no un sistema completo de gestión de administradores.

No se inscriben automáticamente identidades existentes al aplicar la migración 007. Un administrador debe habilitar explícitamente a los operadores antes de que vuelvan a trabajar.

## API local

Solo en Development y con JWT que incluya rol Administrator:

```http
PUT /api/operators/registration
Content-Type: application/json
Authorization: Bearer <token administrador>

{"subject":"local-operator","issuer":"comunibot-local","enabled":true}
```

Se puede registrar o actualizar la identidad; `enabled: false` la deshabilita. `enabled` es obligatorio. Sujeto y emisor no pueden ser blancos ni superar 256 caracteres. No se normalizan mayúsculas ni se recortan identidades.

Para consultar:

```http
POST /api/operators/lookup
Content-Type: application/json
Authorization: Bearer <token administrador>

{"subject":"local-operator","issuer":"comunibot-local"}
```

Ambas operaciones devuelven 200 con `subject`, `issuer`, `enabled`. La consulta devuelve 404 si no existe. Entrada inválida: 400; sin credencial: 401; rol insuficiente: 403. El panel React + TypeScript permite estas operaciones por identidad; no hay listado paginado. Ver `frontend.md`.

## Preparación local

Aplicar `dotnet run --project backend/src/Comunibot.Api -- --migrate` con el SDK .NET 10 y la conexión configurados. La migración 007 agrega `operators` y `operator_events`; readiness exige esta versión. Se conservan las migraciones anteriores.

Para probar con datos sintéticos, generar un JWT Administrator con `backend/scripts/New-LocalOperatorToken.ps1 -Role Administrator -Subject local-admin`, guardando su salida en una variable. Arrancar la API en esa misma terminal para compartir la clave. Usar ese JWT para registrar `local-operator` / `comunibot-local`; después generar el token Operator con la misma clave. Nunca guardar tokens o la clave en archivos versionados.

## Capas y transacciones

Domain define la validez de la identidad. `ManageOperators` en Application expone los casos de uso administrativos mediante `IOperatorDirectory`. Api valida el transporte y aplica la política administrativa. Infrastructure registra, consulta y verifica la habilitación dentro de las transacciones de acceso.

Los cambios y sus eventos (`enabled`, `disabled`) se confirman juntos. Consultar registra `read` o `not_found` antes de responder. Se registran identidades, acción y fecha, sin contraseñas, tokens ni mensajes ciudadanos. Repetir un PUT conserva el estado y añade un evento de la operación administrativa.

Las operaciones protegidas toman un bloqueo compartido en el registro antes de bloquear conversación y outbox. Deshabilitar espera a que terminen las operaciones ya autorizadas; las siguientes vuelven a comprobar el estado. No hay caché de habilitación. Las respuestas ya entregadas no pueden retirarse.

La inscripción local no verifica la existencia o estado de una cuenta en el proveedor. Falta seleccionar/configurar el proveedor real, probar OIDC y definir la gestión de roles administrativos, revocación de tokens y altas/bajas allí. No se declara cerrado el bloque de identidad.
