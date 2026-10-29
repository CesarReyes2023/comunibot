# Comunibot: revisión y plan de arranque

Revisión: 18 de octubre de 2026.

Revisión vigente del 26 de octubre: Queens confirmado, frontend pospuesto. Continuar según `roadmap-backend.md` y respetar `architecture.md` y `AGENTS.md`. Las decisiones pendientes sobre localidad más abajo pertenecen a la revisión histórica inicial y ya están resueltas.

Actualización posterior: el usuario confirmó continuar con el piloto de Queens. Se implementó la base de persistencia PostgreSQL, migración explícita, validación de entradas e historial local. Ver `desarrollo-local.md` para ejecución y límites. La sección de estado observado siguiente describe el punto de partida anterior a esos cambios.

## Documentos revisados

- `AIBOT-CommunitybasedSolutin (1).docx`: propuesta de producto, versión 1.0. Define atención por WhatsApp, conocimiento curado por personas, respuesta ciudadana y solicitud formal, seguimiento y escalamiento humano.
- `Comunibot_Full_Technical_Plan_CSharp_EN (1).docx`: convierte la propuesta en arquitectura, módulos, MVP y fases. Propone un monolito modular con C#, PostgreSQL, RAG y un panel React.

Son documentos complementarios. Las duraciones del plan son estimaciones, no compromisos de entrega.

## Estado observado del código

- Solución con Api, Application, Domain, Infrastructure y pruebas.
- Todos los proyectos apuntan a .NET 8; el plan propone .NET 10. El SDK observado es 8.0.422. La migración requiere revisar SDK y dependencias antes de cambiar los proyectos.
- `POST /chat` devuelve respuestas fijas de `ChatService`, basadas en palabras clave. No utiliza IA ni recupera fuentes.
- El servicio limita el piloto a recolección de basura o reciclaje en Queens. Los documentos no establecen esa localidad: falta confirmar si es una decisión vigente.
- No hay implementación de persistencia, WhatsApp, RAG, casos, autenticación, auditoría ni panel administrativo.
- Domain contiene un registro `ChatMessage`; Infrastructure y otras capas aún contienen clases de plantilla.
- Hay dos pruebas del comportamiento del chat y una prueba vacía de plantilla.
- El archivo HTTP todavía apunta a `/weatherforecast/`, aunque la API expone `/chat`.
- La carpeta no se reconoce como repositorio Git desde la ubicación revisada.

## Primer incremento propuesto

Construir una conversación persistida y verificable desde la API local como base para WhatsApp.

1. Confirmar jurisdicción y primer trámite; conservar provisionalmente el alcance existente sin convertirlo en requisito definitivo.
2. Alinear versión de .NET y preparar repositorio, configuración de desarrollo y PostgreSQL local.
3. Modelar conversaciones y mensajes, con migraciones y contratos de persistencia en Application e implementación en Infrastructure.
4. Validar entradas, registrar identificadores de correlación y agregar `/api/health`.
5. Proteger las consultas de operadores y registrar las acciones sensibles antes de manejar datos reales.
6. Incorporar WhatsApp con verificación, validación de autenticidad y tratamiento idempotente de eventos repetidos.

Criterios de aceptación: una entrada válida queda persistida; una entrada inválida se rechaza de forma controlada; el historial sobrevive al reinicio; un evento externo duplicado no crea otro mensaje; los operadores solo acceden al historial autorizado. Verificarlo mediante pruebas de integración.

## Incrementos posteriores

1. Conocimiento: cargar, revisar, aprobar y versionar fuentes; definir responsables de revisión.
2. RAG: recuperar únicamente contenido aprobado, identificar fuentes y derivar a una persona si la evidencia es insuficiente.
3. Doble salida: explicación ciudadana y borrador formal sobre los mismos hechos, solicitando datos faltantes sin inventarlos.
4. Casos: estados, eventos y aprobación explícita del ciudadano antes de enviar solicitudes en su nombre. La revisión del operador no sustituye ese consentimiento.
5. Plazos: reglas validadas por jurisdicción, hecho que inicia el cómputo, calendario aplicable y recordatorios trazables.
6. Panel mínimo: revisión de fuentes, casos y contactos institucionales; ampliar después del flujo completo.

## Decisiones de producto pendientes

- País, municipio y comunidad inicial; confirmar o reemplazar Queens.
- Primer trámite para validar el recorrido; los 3–5 tipos del MVP pueden incorporarse después del primer flujo.
- Fuentes iniciales y personas autorizadas para aprobarlas.
- Quién recibe los escalamientos y cómo opera la revisión humana.
- Disponibilidad de cuenta WhatsApp Business, proveedor de IA y presupuesto del piloto.

La propuesta exige consentimiento para incorporar datos comunitarios, revisión humana del conocimiento y aprobación explícita de envíos en nombre del ciudadano. Estos requisitos deben reflejarse en el modelo y los flujos. Las reglas legales y las condiciones de proveedores deben validarse al implementar cada integración; esta revisión no verifica su vigencia externa.
