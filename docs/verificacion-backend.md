# Verificación del backend

Actualización del 28 de octubre de 2026: SDK local .NET 10.0.403, restauración desde NuGet completada y 73 pruebas aprobadas en Release, sin omisiones, con PostgreSQL real. La consulta de vulnerabilidades de NuGet completó sin paquetes reportados. Las referencias a 72 pruebas y NU1900 más abajo corresponden a la validación anterior con .NET 8. La CI remota sigue sin ejecutar.

El repositorio local se inicia en la raíz, compartido por backend y frontend. No hay publicación ni remoto configurado. `.local`, cachés, resultados, binarios y archivos `.env` quedan excluidos.

`global.json` fija el SDK base 10.0.403 y permite parches de esa banda. Ver [migración a .NET 10](migracion-dotnet10.md) para preparar el SDK local y el entorno de la terminal.

Con `COMUNIBOT_TEST_DATABASE` apuntando a una base PostgreSQL dedicada, ejecutar desde la raíz:

```powershell
./backend/scripts/Test-Backend.ps1
```

Si Windows bloquea scripts locales, usar `Set-ExecutionPolicy -Scope Process Bypass` solo en esa terminal antes de ejecutar el script.

El script restaura dependencias, compila en Release, ejecuta las pruebas y comprueba el informe TRX. Falla si falta la conexión, falla un comando, no hay resultados o alguna prueba queda omitida. `-NoRestore` permite reutilizar dependencias ya restauradas. Cada ejecución utiliza un directorio distinto en `TestResults/` para evitar aceptar informes antiguos. La base necesita permitir las migraciones y la creación de esquemas aislados de integración.

Se incluye una propuesta de CI en `.github/workflows/backend.yml` para GitHub Actions, con PostgreSQL 16 efímero y el mismo script. Su contraseña es exclusiva del servicio desechable del job, no una credencial del piloto. No se conecta a la base local ni publica la aplicación. La ejecución remota queda pendiente hasta elegir/configurar el remoto y ejecutar el workflow; disponer del YAML no significa tener CI validada.

Referencias: [configuración del SDK en Actions](https://github.com/actions/setup-dotnet) y [servicio PostgreSQL en GitHub Actions](https://docs.github.com/en/actions/tutorials/use-containerized-services/create-postgresql-service-containers).

Validación local: `Test-Backend.ps1 -NoRestore` compiló en Release y verificó 72 pruebas aprobadas sin omisiones con PostgreSQL real. Se comprobó también el rechazo cuando falta `COMUNIBOT_TEST_DATABASE`. Persiste NU1900 por la consulta de vulnerabilidades no disponible. La ruta de restauración en un entorno limpio y el workflow remoto aún no se han validado.
