# Bandeja de conversaciones

14 de noviembre de 2026. El panel permite recuperar historiales sin copiar UUID:
Conversaciones → Actualizar conversaciones → abrir una fila. Conserva también la
consulta directa por ID. Las páginas contienen 20 conversaciones; el botón Actualizar
vuelve a la primera y Siguientes recorre el conjunto por UUID ascendente.
No es un orden por actividad reciente ni una captura inmutable del conjunto: nuevas
conversaciones o cambios de asignación pueden requerir actualizar desde el inicio.

## Contrato y permisos

GET /api/conversations?limit=20&after={uuid}, disponible con la política de conversaciones
en Development. limit admite 1–100; after es opcional y debe ser UUID no vacío.
Devuelve una lista de id, createdAt, lastMessageAt (puede ser null) y messageCount.
No devuelve extractos del mensaje ni datos del ciudadano. Cada fila leída registra
conversation.read en la auditoría existente. Sin filas no se generan eventos por fila.

Application declara el contrato; Infrastructure implementa SQL parametrizado en
PostgresConversationStore.List.cs; Api valida y autoriza; React presenta la página.
No requiere migraciones adicionales: usa tablas e índices existentes.

El administrador puede consultar todas las conversaciones. Un operador habilitado
solo ve las asignadas a su pareja exacta issuer/subject. Un operador deshabilitado o
no registrado no recibe filas. El bloqueo de registro precede al de conversación;
la lectura y su auditoría se confirman juntas. La reasignación espera a que termine
la lectura ya autorizada. Abrir el historial vuelve a comprobar permisos.

El panel limpia la lista tras un fallo al cargar y el historial al cambiar de
conversación. Si deja de poder abrir una fila, la retira de la página visible y muestra
el error, evitando conservar contenido anterior como si fuera el solicitado.
