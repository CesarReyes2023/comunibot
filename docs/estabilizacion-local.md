# Estabilización de funciones existentes

Alcance acordado el 8 de noviembre de 2026: hacer funcionar y verificar lo implementado antes de ampliar el MVP. Mantener el monolito modular y las reglas actuales. No habilitar envíos externos ni aprobar fuentes como efecto de las pruebas del panel.

## Cobertura y límites

| Función | Evidencia disponible | Límite |
| --- | --- | --- |
| Acceso, sesión y permisos | Backend con PostgreSQL y pruebas de interfaz | La identidad externa está pospuesta |
| Operadores y asignaciones | Backend, interfaz y recorrido de integración real | El directorio no crea cuentas |
| Captura, historial y atención humana | Backend transaccional y recorrido de navegador real | WhatsApp guiado conserva respuestas en historial sin entregarlas |
| Casos, transiciones e historial | Backend, interfaz y recorrido de navegador real | Resultado declarado por operador; no trámite institucional |
| Fuentes | Persistencia, interfaz e integración real aislada de aprobación/retiro | No se aprueban las fuentes oficiales pendientes automáticamente |
| Revisión de borradores | Persistencia, interfaz e integración real aislada de aprobación, invalidación y revocación | Aprobación del operador, no consentimiento ciudadano |
| Outbox | Backend, interfaz e integración real aislada de preparación/aprobación/cancelación | Transporte Meta simulado; no validación de envío real |

No confundir esta matriz con cierre del MVP ni con una prueba completa del canal externo. La suite de backend registrada tiene 207 pruebas aprobadas. Las pruebas de interfaz usan respuestas HTTP simuladas; las de integración no interceptan HTTP y se ejecutan contra API y PostgreSQL locales.

## Correcciones de esta revisión

- El selector de Casos solo presenta el estado actual y los siguientes estados admitidos. El backend sigue siendo la autoridad y conserva su control de versión.
- La integración del panel deja de esperar textos obsoletos y admite usuario/contraseña por variables de entorno, además del token alternativo.
- El recorrido de integración comprueba captura con petición humana intermedia, estados de atención, ciclo del caso, historial, recarga, nuevo acceso y reapertura de atención.

## Cómo repetir las comprobaciones

Desde `frontend/comunibot-test`:

```powershell
npm.cmd run build
npm.cmd test
```

Para integración, primero iniciar PostgreSQL y la API local en el puerto 5105. El ejecutor levanta un frontend exclusivo en 5184; no debe haber otro servicio ocupando ese puerto.

```powershell
$credential = Get-Credential -Message 'Cuenta local de pruebas de Comunibot'
$env:COMUNIBOT_LOCAL_USERNAME = $credential.UserName
$env:COMUNIBOT_LOCAL_PASSWORD = $credential.GetNetworkCredential().Password
$env:COMUNIBOT_LIVE_TESTS = '1'
try {
    npm.cmd test
    if ($LASTEXITCODE -ne 0) { throw 'Falló la integración real del panel.' }
} finally {
    Remove-Item Env:COMUNIBOT_LOCAL_USERNAME
    Remove-Item Env:COMUNIBOT_LOCAL_PASSWORD
    Remove-Item Env:COMUNIBOT_LIVE_TESTS
}
```

Alternativa: definir `COMUNIBOT_OPERATOR_TOKEN` vigente y `COMUNIBOT_LIVE_TESTS=1`. No guardar credenciales en archivos. Las pruebas reales dejan conversaciones sintéticas para auditoría; al completar el recorrido deshabilitan el operador creado y cierran el caso y la atención. Si una prueba falla a mitad, revisar esos registros antes de reutilizar el entorno. No ejecutarlas en producción.

## Resultado de la revisión del 8 de noviembre

- Compilación TypeScript/Vite correcta.
- 17 pruebas de interfaz aprobadas con HTTP simulado.
- Recorrido real de acceso, operadores, asignación y cierre de sesión aprobado.
- Recorrido real de captura, atención humana, caso, cierre, recarga y recuperación aprobado. Se corrigió un selector ambiguo de la prueba y se repitió ese recorrido satisfactoriamente.
- Backend sin cambios en esta revisión: se conserva la evidencia de 207 pruebas aprobadas de la última validación.
- No se aprobaron fuentes ni se enviaron mensajes externos. El PDF del panel se actualizó para describir las transiciones válidas de Casos.

La revisión inicial cubrió esos recorridos concretos. La sección siguiente registra la integración aislada posterior de Fuentes, revisión del borrador y outbox. Ninguna de las dos valida el transporte real de WhatsApp.

## Integración real aislada de las secciones restantes

Se aprobó el recorrido `isolated.spec.ts`: alta/aprobación de una fuente sintética, captura con evidencia, aprobación del borrador exacto, retiro de la fuente, pérdida de vigencia y revocación de la aprobación local; preparación, aprobación, cancelación y recuperación de un acuse. Se usan navegador, API y PostgreSQL reales. La entrada de inbox es un dato sintético insertado para el consumidor, no un mensaje recibido de Meta.

`backend/scripts/Test-PanelIsolated.ps1` crea un esquema aleatorio en `comunibot_tests`, aplica migraciones, crea una cuenta temporal e inicia una API en 5106. El frontend de pruebas usa 5184. Al terminar detiene esa API y elimina únicamente el esquema generado. No sustituye la API de presentación ni aprueba fuentes en `comunibot`.

Requisitos: PostgreSQL local en 5433, base `comunibot_tests`, usuario `comunibot`, SDK local, backend compilado en Release y dependencias del frontend instaladas. Definir `COMUNIBOT_TEST_PG_PASSWORD` solo en el entorno y ejecutar:

```powershell
./backend/scripts/Test-PanelIsolated.ps1
```

El proxy admite solo las API locales 5105 (normal) y 5106 (prueba). No hay llamadas a Meta ni envío institucional; aprobar un acuse permanece distinto de enviarlo. Las fuentes oficiales del entorno habitual continúan requiriendo revisión humana.

## Revalidación del 14 de noviembre

Se volvió a ejecutar Test-PanelIsolated.ps1: pasó el recorrido de fuentes, revisión exacta y outbox con API y PostgreSQL reales. El esquema temporal se eliminó al terminar; no se enviaron mensajes externos. Esto complementa los cuatro recorridos reales del entorno habitual y las 18 pruebas simuladas de interfaz del mismo día.
