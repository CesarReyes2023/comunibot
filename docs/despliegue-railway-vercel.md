# Despliegue en Railway y Vercel

Preparación iniciada el 18 de noviembre de 2026 por solicitud del usuario para operar con datos reales. Proyectos remotos y verificación pública pendientes.

## Estructura

Railway ejecuta la API .NET y PostgreSQL. Vercel publica frontend/comunibot-test y redirige /api/* y /chat a la API por HTTPS. Se conserva el monolito modular y el cliente HTTP existente.

Dockerfile en la raíz publica únicamente backend/src, usa usuario sin privilegios y escucha el PORT de Railway. .dockerignore excluye archivos locales, credenciales, entregables y dependencias compiladas. railway.json ejecuta las migraciones versionadas mediante --migrate antes del arranque y exige /api/health/ready. Configurar Railway con la raíz del repositorio como directorio de construcción.

## Configuración de Railway

Crear una base PostgreSQL vacía para producción; no copiar datos ni credenciales locales. Definir ConnectionStrings__Comunibot usando formato Npgsql: Host, Port, Database, Username y Password. DATABASE_URL de Railway no sustituye automáticamente esta configuración. Usar referencias a las variables del servicio PostgreSQL, sin guardar valores en Git.

ASPNETCORE_ENVIRONMENT debe ser Production. WhatsApp__SendingEnabled y WhatsApp__ProcessingEnabled permanecen false hasta validar el canal. WhatsApp__GuidedIntakeEnabled permanece false porque la implementación actual lo restringe a Development.

El panel permite cuentas persistentes en Production mediante activación explícita. Ver configuración y límites más abajo; no habilitar Development como atajo.

## Configuración de Vercel

Desde frontend/comunibot-test, establecer COMUNIBOT_API_ORIGIN al origen HTTPS real de Railway, sin ruta, credenciales ni parámetros; ejecutar:

```powershell
node scripts/configure-vercel.mjs
npx vercel --prod
```

El script genera vercel.json ANTES del despliegue; no debe ejecutarse como buildCommand porque Vercel necesita leer sus reglas al comenzar. La variable solo genera configuración pública de enrutamiento, no contiene secretos. El archivo generado puede versionarse cuando exista el dominio definitivo. La construcción usa npm run build y publica dist. Las rutas de API y chat llevan Cache-Control: no-store.

## Validación pendiente del entorno remoto

Comprobar readiness, acceso autenticado, rechazo sin credenciales, persistencia tras reiniciar, ausencia de caché en respuestas privadas y recorrido del panel mediante Vercel. Configurar y verificar recuperación de backups antes de ingresar datos reales. Una compilación local no acredita Docker ni integración en Railway/Vercel.

Referencias oficiales: [migraciones previas de Railway](https://docs.railway.com/deployments/pre-deploy-command), [despliegue Vercel CLI](https://vercel.com/docs/projects/deploy-from-cli), [proxy mediante rewrites](https://vercel.com/docs/routing/rewrites).
## Verificación local de esta preparación

Publicación Release de la API y compilación TypeScript/Vite aprobadas. Las 18 pruebas Playwright del panel pasaron con HTTP simulado. El generador Vercel produjo las rutas HTTPS esperadas y rechazó un origen HTTP. No se ejecutó Docker (no está instalado), ni integración PostgreSQL remota, ni despliegue público. La validación inicial no modificó código de aplicación. La continuación incorpora autenticación de cuentas en Production: 254 pruebas del backend aprobadas sin omisiones con PostgreSQL real, y 18 pruebas de interfaz aprobadas con HTTP simulado. El primer intento de suite completa falló porque PostgreSQL estaba detenido; tras iniciar el servicio, la repetición completa pasó.

## Acceso con cuentas en producción

Por decisión del usuario, se reutiliza el acceso de usuario y contraseña existente. No se reutiliza la clave JWT de desarrollo ni se copian credenciales locales al servidor. Configurar en Railway:

| Variable | Valor |
| --- | --- |
| ASPNETCORE_ENVIRONMENT | Production |
| Authentication__Accounts__Enabled | true |
| Authentication__Accounts__SigningKey | Secreto aleatorio independiente de al menos 64 bytes |
| Authentication__Accounts__Issuer | Origen HTTPS definitivo de la API |
| Authentication__Accounts__Audience | comunibot-api |
| WhatsApp__SendingEnabled | false |
| WhatsApp__ProcessingEnabled | false |
| WhatsApp__GuidedIntakeEnabled | false |

Eliminar Authentication__DevelopmentSigningKey y Authentication__Authority del entorno de este modo. La configuración inválida impide el arranque. El panel conserva las políticas de roles y asignación; cada JWT de cuentas requiere local_account=true y comprueba en PostgreSQL que la cuenta siga habilitada. Las respuestas /api y /chat llevan no-store también en la API. Swagger y el despacho manual siguen exclusivos de Development.

Crear un administrador mediante el comando existente dotnet Comunibot.Api.dll --create-local-admin dentro del contenedor con COMUNIBOT_LOCAL_USERNAME y COMUNIBOT_LOCAL_PASSWORD temporales. En el modo alojado, la contraseña requiere al menos 16 caracteres. Retirar ambas variables después de crear la cuenta; no hacer de esta creación un comando de arranque ni de migración. Los hashes, bloqueo por intentos y auditoría usan el esquema existente; no cambia ninguna migración.

El formulario publicado muestra solo usuario/contraseña; las opciones de tokens y Swagger se conservan exclusivamente en el servidor Vite de desarrollo. Este acceso no incorpora MFA ni recuperación de contraseñas por correo. No se ha validado aún operación remota con datos reales.

## GitHub privado

El repositorio debe crearse privado por instrucción explícita del usuario. Verificar private=true antes del primer push y antes de conectar despliegues automáticos. No publicar .local, .env, claves, cachés ni credenciales. Repositorio creado y verificado privado: https://github.com/CesarReyes2023/comunibot. Se utilizó la sesión existente de Git Credential Manager.

## Estado del proveedor

Railway autenticado. La creación de comunibot fue rechazada por el límite de recursos del plan gratuito; no se creó el proyecto. Se encontraron dos proyectos ajenos llamados casatic-backend y no se modificaron. Falta resolver la capacidad disponible antes del despliegue.
