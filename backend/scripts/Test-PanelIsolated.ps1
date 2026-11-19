[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
if ([string]::IsNullOrEmpty($env:COMUNIBOT_TEST_PG_PASSWORD)) { throw 'Define COMUNIBOT_TEST_PG_PASSWORD en el entorno.' }
$pg = 'C:/Program Files/PostgreSQL/18/bin/psql.exe'
$dotnet = Join-Path $root '.local/dotnet10/dotnet.exe'
$dll = Join-Path $root 'backend/src/Comunibot.Api/bin/Release/net10.0/Comunibot.Api.dll'
if (!(Test-Path $dll)) { throw 'Compila el backend Release antes de esta prueba.' }
if (Get-NetTCPConnection -LocalPort 5106 -State Listen -ErrorAction SilentlyContinue) { throw 'El puerto 5106 está ocupado.' }
$schema = 'panel_' + [Guid]::NewGuid().ToString('N')
$api = $null
$created = $false
$names = @('PGPASSWORD','PGOPTIONS','ConnectionStrings__Comunibot','ASPNETCORE_ENVIRONMENT','ASPNETCORE_URLS','Authentication__DevelopmentSigningKey','WhatsApp__SendingEnabled','WhatsApp__ProcessingEnabled','WhatsApp__GuidedIntakeEnabled','COMUNIBOT_LOCAL_USERNAME','COMUNIBOT_LOCAL_PASSWORD','COMUNIBOT_TEST_INBOX_ID','COMUNIBOT_ISOLATED_LIVE_TESTS','COMUNIBOT_TEST_API_URL')
$previous = @{}
foreach($name in $names) { $previous[$name] = [Environment]::GetEnvironmentVariable($name) }
function Sql([string]$query) {
    $result = & $pg -X -h 127.0.0.1 -p 5433 -U comunibot -d comunibot_tests -v ON_ERROR_STOP=1 -t -A -c $query
    if($LASTEXITCODE -ne 0) { throw 'Falló PostgreSQL del entorno aislado.' }
    return $result
}
Push-Location $root
try {
    $env:PGPASSWORD = $env:COMUNIBOT_TEST_PG_PASSWORD
    $env:PGOPTIONS = ''
    $null = Sql "CREATE SCHEMA $schema"
    $created = $true
    $env:PGOPTIONS = "-c search_path=$schema"
    $escaped = $env:COMUNIBOT_TEST_PG_PASSWORD.Replace('"','""')
    $env:ConnectionStrings__Comunibot = 'Host=127.0.0.1;Port=5433;Database=comunibot_tests;Username=comunibot;Search Path=' + $schema + ';Password="' + $escaped + '"'
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    $env:ASPNETCORE_URLS = 'http://127.0.0.1:5106'
    $env:Authentication__DevelopmentSigningKey = [Guid]::NewGuid().ToString('N') + [Guid]::NewGuid().ToString('N')
    $env:WhatsApp__SendingEnabled = 'false'
    $env:WhatsApp__ProcessingEnabled = 'true'
    $env:WhatsApp__GuidedIntakeEnabled = 'false'
    $env:COMUNIBOT_LOCAL_USERNAME = 'panel-test'
    $env:COMUNIBOT_LOCAL_PASSWORD = [Guid]::NewGuid().ToString('N') + 'Aa1!'
    & $dotnet $dll --migrate
    if($LASTEXITCODE -ne 0) { throw 'Falló migración aislada.' }
    & $dotnet $dll --create-local-admin
    if($LASTEXITCODE -ne 0) { throw 'Falló cuenta aislada.' }
    $env:COMUNIBOT_TEST_INBOX_ID = [Guid]::NewGuid().ToString()
    $id = $env:COMUNIBOT_TEST_INBOX_ID
    $null = Sql "INSERT INTO whatsapp_inbox(id,phone_number_id,provider_message_id,sender_id,sent_at,message_type,body,state) VALUES ('$id','synthetic-phone','synthetic-message','synthetic-sender',clock_timestamp(),'text','Synthetic isolated message','pending')"
    $api = Start-Process -FilePath $dotnet -ArgumentList @($dll) -WorkingDirectory (Join-Path $root 'backend/src/Comunibot.Api') -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $root '.local/panel-isolated-api.stdout.log') -RedirectStandardError (Join-Path $root '.local/panel-isolated-api.stderr.log')
    $ready = $false
    for($i=0;$i -lt 30;$i++) {
        try { $null=Invoke-WebRequest 'http://127.0.0.1:5106/api/health/ready' -UseBasicParsing -TimeoutSec 2; if ((Sql "SELECT state FROM whatsapp_inbox WHERE id='$id'").Trim() -eq 'processed') {$ready=$true;break} } catch {}
        Start-Sleep -Seconds 1
    }
    if(!$ready) { throw 'API aislada o entrada procesada no disponible.' }
    $env:COMUNIBOT_ISOLATED_LIVE_TESTS = '1'
    $env:COMUNIBOT_TEST_API_URL = 'http://127.0.0.1:5106'
    Set-Location (Join-Path $root 'frontend/comunibot-test')
    & npm.cmd test
    if ($LASTEXITCODE -ne 0) { throw 'Falló la integración aislada del panel.' }
    Write-Output 'Fuentes, revisión y outbox verificadas con API y PostgreSQL reales; sin transporte externo.'
} finally {
    try {
        if ($api -and !$api.HasExited) { Stop-Process -Id $api.Id; Wait-Process -Id $api.Id -Timeout 10 -ErrorAction SilentlyContinue }
        if ($created -and $schema -match '^panel_[a-f0-9]{32}$') { $null = Sql "DROP SCHEMA $schema CASCADE" }
    } finally {
        foreach($name in $names) { [Environment]::SetEnvironmentVariable($name, $previous[$name]) }
        Pop-Location
    }
}
