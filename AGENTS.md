# Reglas de trabajo de Comunibot

## Arquitectura y orden (requisito permanente del usuario)

- Respetar siempre la estructura existente y mantener una arquitectura clara, consistente y de buen nivel. Antes de modificar código, identificar la capa y el módulo responsables.
- Seguir `docs/architecture.md`. Mantener un monolito modular; agregar módulos cuando exista una necesidad real, sin crear microservicios ni abstracciones especulativas.
- Domain contiene reglas y modelos de negocio sin dependencias externas. Application contiene casos de uso y contratos. Infrastructure implementa persistencia e integraciones. Api contiene contratos HTTP, endpoints y composición.
- Las dependencias apuntan hacia el núcleo: Application puede depender de Domain; Infrastructure de Application/Domain; Api compone las implementaciones. El núcleo nunca depende de Api o Infrastructure.
- `Program.cs` solo configura y arranca la aplicación. No colocar allí consultas SQL, reglas de negocio ni implementaciones de endpoints.
- Organizar por funcionalidad dentro de cada capa; nombres explícitos, archivos pequeños con responsabilidad coherente. No dejar clases de plantilla, carpetas genéricas de utilidades ni código duplicado.
- Aplicar migraciones explícitas y versionadas, consultas parametrizadas y transacciones para cambios que deban ser atómicos. No modificar silenciosamente una migración ya aplicada.
- Mantener secretos fuera del código, configuración versionada, logs y documentación. No registrar mensajes ciudadanos ni credenciales.
- Probar el comportamiento afectado, compilar y documentar las limitaciones reales. No presentar pruebas omitidas o simulaciones como integración validada.
- Actualizar la documentación de arquitectura y desarrollo cuando cambien estructura, contratos o comandos. Documentar decisiones y desviaciones del plan.

## Prioridad de producto

- Revisar la propuesta AIBOT y el plan técnico de Comunibot antes de ampliar alcance.
- Piloto confirmado: recolección de basura y reciclaje omitida en Queens.
- El usuario indicó dejar el frontend para el final. Conservar el prototipo existente sin seguir desarrollándolo salvo nueva instrucción.
- Orden: fundamentos y persistencia verificable; autenticación, autorización y auditoría; WhatsApp; clasificación; conocimiento curado y RAG; doble salida y aprobación; casos y plazos; frontend; piloto y preparación de producción.
- Solo conocimiento aprobado para respuestas documentales; derivar a personas cuando falte evidencia. Enviar solicitudes en nombre del ciudadano requiere su aprobación explícita.

## Idioma del producto

- El idioma principal de la interfaz web es inglés, por instrucción del usuario. Mantener en inglés navegación, controles, mensajes y metadatos nuevos. No traducir silenciosamente mensajes ciudadanos, borradores ni fuentes revisadas; su idioma forma parte del contenido original.

- El requisito de inglés cubre toda salida nueva de la app: respuestas del bot, comandos mostrados, avisos de consentimiento, autorizaciones, borradores, acuses y catálogo. Conservar claves de persistencia y entradas originales; traducir conocimiento mediante revisiones nuevas auditadas, nunca reescribir mensajes o aprobaciones históricas.
