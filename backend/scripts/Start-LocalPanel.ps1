[CmdletBinding()]
param([switch]$OpenBrowser, [switch]$ApplyMigrations)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$local = Join-Path $root '.local'
$pgBin = 'C:/Program Files/PostgreSQL/18/bin'
$dotnet = Join-Path $local 'dotnet10/dotnet.exe'
$dll = Join-Path $root 'backend/src/Comunibot.Api/bin/Release/net10.0/Comunibot.Api.dll'
$front = Join-Path $root 'frontend/comunibot-test'
function Ready([string]$url) {
    try { return (Invoke-RestMethod $url -TimeoutSec 3).status -eq 'ready' } catch { return $false }
}
function WaitReady([string]$url) {
    for($i=0; $i -lt 30; $i++) { if(Ready $url) { return }; Start-Sleep -Seconds 1 }
    throw 'La API no está lista. Revisa PostgreSQL, migraciones y los logs en .local.'
}
$mutex = New-Object Threading.Mutex($false, 'Local\ComunibotLocalLauncher')
$locked = $false
$names = @('ConnectionStrings__Comunibot','ASPNETCORE_ENVIRONMENT','ASPNETCORE_URLS','Authentication__DevelopmentSigningKey','WhatsApp__SendingEnabled','WhatsApp__ProcessingEnabled','WhatsApp__GuidedIntakeEnabled','COMUNIBOT_TEST_API_URL')
$previous = @{}
foreach($name in $names) { $previous[$name] = [Environment]::GetEnvironmentVariable($name) }
try {
    $locked = $mutex.WaitOne(0)
    if(!$locked) { throw 'Ya hay un arranque de Comunibot en curso.' }
    foreach($required in @((Join-Path $pgBin 'pg_ctl.exe'), (Join-Path $local 'pgdata'), (Join-Path $front 'node_modules/vite/bin/vite.js'))) {
        if(!(Test-Path -LiteralPath $required)) { throw 'Faltan requisitos locales. Consulta docs/desarrollo-local.md.' }
    }
    $null = & (Join-Path $pgBin 'pg_ctl.exe') status -D (Join-Path $local 'pgdata')
    if($LASTEXITCODE -eq 3) {
        & (Join-Path $pgBin 'pg_ctl.exe') start -D (Join-Path $local 'pgdata') -l (Join-Path $local 'postgres.log') -o '-h 127.0.0.1 -p 5433' -W
        if($LASTEXITCODE -ne 0) { throw 'No se pudo iniciar PostgreSQL local.' }
    } elseif($LASTEXITCODE -ne 0) { throw 'No se pudo comprobar PostgreSQL local.' }
    $databaseReady = $false
    for($attempt=0; $attempt -lt 180; $attempt++) {
        $null = & (Join-Path $pgBin 'pg_isready.exe') -h 127.0.0.1 -p 5433 -t 1
        if($LASTEXITCODE -eq 0) { $databaseReady = $true; break }
        if($attempt % 15 -eq 0) { Write-Output 'Esperando disponibilidad o recuperación de PostgreSQL local...' }
        Start-Sleep -Seconds 1
    }
    if(!$databaseReady) { throw 'PostgreSQL aún no acepta conexiones. Revisa .local/postgres.log; no elimines archivos de datos ni interrumpas su recuperación.' }
    $apiReady = Ready 'http://127.0.0.1:5105/api/health/ready'
    if($ApplyMigrations -and $apiReady) { throw 'Para aplicar migraciones detén primero la API local. El arranque normal no las aplica.' }
    if(!$apiReady) {
        if(Get-NetTCPConnection -LocalPort 5105 -State Listen -ErrorAction SilentlyContinue) { throw 'El puerto 5105 está ocupado por una API no disponible. No se reemplazará su proceso.' }
        if(!(Test-Path $dll) -or !(Test-Path $dotnet)) { throw 'Compila el backend Release con el SDK local antes de iniciar.' }
        $secretPath = Join-Path $local 'postgres-password.dpapi'
        if(!(Test-Path $secretPath)) { throw 'Falta la credencial PostgreSQL protegida. Consulta docs/desarrollo-local.md.' }
        $secure = Get-Content -LiteralPath $secretPath | ConvertTo-SecureString
        $password = [Net.NetworkCredential]::new('', $secure).Password.Replace('"','""')
        $env:ConnectionStrings__Comunibot = 'Host=127.0.0.1;Port=5433;Database=comunibot;Username=comunibot;Password="' + $password + '"'
        $env:ASPNETCORE_ENVIRONMENT = 'Development'
        $env:ASPNETCORE_URLS = 'http://127.0.0.1:5105'
        $env:Authentication__DevelopmentSigningKey = [Guid]::NewGuid().ToString('N') + [Guid]::NewGuid().ToString('N')
        $env:WhatsApp__SendingEnabled = 'false'
        $env:WhatsApp__ProcessingEnabled = 'false'
        $env:WhatsApp__GuidedIntakeEnabled = 'false'
        if($ApplyMigrations) { & $dotnet $dll --migrate; if($LASTEXITCODE -ne 0) { throw 'Falló la migración explícita.' } }
        $quotedDll = '"' + $dll + '"'
        $null = Start-Process -FilePath $dotnet -ArgumentList @($quotedDll) -WorkingDirectory (Join-Path $root 'backend/src/Comunibot.Api') -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $local 'panel-api.stdout.log') -RedirectStandardError (Join-Path $local 'panel-api.stderr.log')
        WaitReady 'http://127.0.0.1:5105/api/health/ready'
    }
    $panelReady = $false
    try { $panelReady = (Invoke-WebRequest 'http://127.0.0.1:5180' -UseBasicParsing -TimeoutSec 3).Content.Contains('Comunibot') } catch {}
    if(!$panelReady) {
        if(Get-NetTCPConnection -LocalPort 5180 -State Listen -ErrorAction SilentlyContinue) { throw 'El puerto 5180 está ocupado; no se reemplazará su proceso.' }
        $env:COMUNIBOT_TEST_API_URL = 'http://127.0.0.1:5105'
        $vite = Join-Path $front 'node_modules/vite/bin/vite.js'
        $quotedVite = '"' + $vite + '"'
        $null = Start-Process -FilePath 'node' -ArgumentList @($quotedVite,'--host','127.0.0.1','--port','5180','--strictPort','--configLoader','native') -WorkingDirectory $front -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $local 'panel-vite.stdout.log') -RedirectStandardError (Join-Path $local 'panel-vite.stderr.log')
        for($i=0;$i -lt 30;$i++) {
            try { $panelReady=(Invoke-WebRequest 'http://127.0.0.1:5180' -UseBasicParsing -TimeoutSec 2).Content.Contains('Comunibot') } catch {}
            if($panelReady) { break }; Start-Sleep -Seconds 1
        }
        if(!$panelReady) { throw 'El frontend no inició. Revisa .local/panel-vite.stderr.log.' }
    }
    WaitReady 'http://127.0.0.1:5180/api/health/ready'
    Write-Output 'Comunibot disponible: http://127.0.0.1:5180'
    Write-Output 'API y PostgreSQL verificados. No se crean cuentas ni se modifican fuentes.'
    if($OpenBrowser) { Start-Process 'http://127.0.0.1:5180' }
} finally {
    foreach($name in $names) { [Environment]::SetEnvironmentVariable($name, $previous[$name]) }
    if($locked) { $mutex.ReleaseMutex() }
    $mutex.Dispose()
}
