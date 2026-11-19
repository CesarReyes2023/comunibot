# Casos y seguimiento interno

Migración 015. Un caso conserva los datos confirmados de un reporte de Queens y
su evolución operativa. No registra una presentación a NYC311 ni verifica por sí
solo que la recolección ocurrió. El resultado lo declara el operador responsable.

## Recorrido en el panel

1. Completar la captura guiada hasta `confirmar` y copiar el ID de conversación.
2. Abrir **Casos**, introducir ese ID y pulsar **Crear caso del reporte confirmado**.
3. Pasar de **Abierto** a **En atención**. Si corresponde, programar una próxima
   revisión interna en hora local; el backend la guarda como instante UTC.
4. Al resolver, elegir **Resuelto** y registrar uno de estos resultados: recolección
   completada, derivación a otra atención o imposibilidad de confirmar.
5. Pasar de **Resuelto** a **Cerrado**, o reabrir en **En atención** si hace falta.
6. Consultar **Ver historial del caso** y la cola de revisiones pendientes por fecha.

Las fechas son recordatorios internos elegidos por el operador. No son plazos
legales ni compromisos de la institución. No se envían recordatorios externos.

## Contrato

Solo Development, con permisos de conversación: Administrator o el operador
habilitado y asignado. Un recurso inaccesible se responde como inexistente.

| Ruta | Método | Resultado |
| --- | --- | --- |
| `/api/conversations/{id}/case` | POST | Crear desde la captura confirmada; repetir devuelve el mismo caso |
| `/api/conversations/{id}/case` | GET | Datos originales, estado, resultado, fecha interna y versión |
| `/api/conversations/{id}/case` | PATCH | Cambiar estado, resultado y fecha con versión esperada |
| `/api/conversations/{id}/case/history?after=0&limit=50` | GET | Eventos ordenados por ID; cursor numérico y límite 1–100 |
| `/api/cases?dueOnly=false&limit=50` | GET | Cola filtrada por permisos; cursor `after` es el ID de conversación |

Ejemplo de cambio:

```json
{
  "state": "in_progress",
  "outcome": null,
  "followUpAt": null,
  "version": 1
}
```

`followUpAt` acepta un instante ISO con zona horaria; una fecha nueva debe estar en
el futuro. En estados `resolved` y `closed` se exige un resultado y fecha nula.
Resultados: `collection_completed`, `redirected`, `unable_to_confirm`.
En estados abiertos, el resultado debe ser nulo.

Las transiciones permitidas son `open → in_progress → resolved → closed` y
`resolved/closed → in_progress`. Una actualización sin cambios no crea otra versión.
Una versión obsoleta, transición imposible o captura incompleta devuelve 409;
un cuerpo inválido devuelve 400. Tras un error incierto, consultar antes de repetir.

## Integridad

El caso guarda una copia inmutable del reporte confirmado. Reiniciar la conversación
no altera esa copia ni crea un caso adicional; otro incidente requiere otra
conversación. No se exige una fuente aprobada para abrir seguimiento humano.

El bloqueo de conversación serializa creación, cambios y reasignación. Caso y evento
se guardan en una transacción; si falla la auditoría, no se aplica el cambio. La cola
vuelve a leer los estados después de adquirir los bloqueos y solo expone IDs, estado,
fecha y versión. Los detalles y el historial se consultan con autorización y auditoría.
Una página puede ser corta si un caso deja de cumplir el filtro mientras se espera
el bloqueo; no es una instantánea global de todos los casos.

Domain define estados y resultados; Application contratos; Infrastructure PostgreSQL;
Api HTTP. `community_case_events` conserva actor, estado, resultado, fecha y versión
sin copiar mensajes ciudadanos. La migración 015 es explícita y readiness la exige.

## Límites

No hay sincronización con trámites institucionales, notificaciones externas ni
cálculo de plazos jurídicos. Faltan retención/eliminación y operación con ciudadanos
reales. Usar datos sintéticos hasta cerrar privacidad y el canal del piloto.
