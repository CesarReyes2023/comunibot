# Fuentes del piloto para revisión humana

Preparadas el 7 de noviembre de 2026. Estado: **pendiente de revisión humana**.

Se consultaron [NYC311, recolección omitida](https://portal.311.nyc.gov/article/?kanumber=KA-01788)
y [DSNY, contacto oficial](https://www.nyc.gov/site/dsny/about/contact.page).
Estas páginas respaldan el canal y la orientación resumida en las fichas:

- [Basura](knowledge/queens-basura.json)
- [Reciclaje](knowledge/queens-reciclaje.json)

Antes de aprobar, revisar las páginas completas, excepciones, actualidad y aplicación
al piloto Queens. La fecha propuesta de revisión es un control editorial interno,
no un plazo legal. No se calculan plazos de respuesta institucional automáticamente.

Los JSON son cuerpos para `POST /api/knowledge`: siempre se crean como `draft`.
La consulta de estas páginas por el agente no equivale a revisión humana. Aprobar
después mediante el [contrato de curación](conocimiento-curado.md), registrando al
revisor autenticado. Si vence la fecha propuesta, revisar y crear fichas actualizadas.
No se enviaron formularios ni mensajes a las instituciones.
