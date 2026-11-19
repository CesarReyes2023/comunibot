[CmdletBinding()]
param([Parameter(Mandatory = $true)][string]$Username)

$ErrorActionPreference = 'Stop'
if ($env:ASPNETCORE_ENVIRONMENT -ne 'Development') { throw 'Configura ASPNETCORE_ENVIRONMENT=Development.' }
if (-not $env:ConnectionStrings__Comunibot) { throw 'Configura la conexión local antes de crear la cuenta.' }
$securePassword = Read-Host 'Contraseña independiente para Comunibot' -AsSecureString
try {
    $env:COMUNIBOT_LOCAL_USERNAME = $Username
    $env:COMUNIBOT_LOCAL_PASSWORD = [Net.NetworkCredential]::new('', $securePassword).Password
    $project = Join-Path $PSScriptRoot '../src/Comunibot.Api'
    & dotnet run --project $project -- --create-local-admin
    if ($LASTEXITCODE -ne 0) { throw 'No se pudo crear la cuenta. Comprueba migraciones y que el usuario no exista.' }
    Write-Output 'Cuenta local creada con rol Administrator.'
}
finally {
    Remove-Item Env:COMUNIBOT_LOCAL_PASSWORD -ErrorAction SilentlyContinue
    Remove-Item Env:COMUNIBOT_LOCAL_USERNAME -ErrorAction SilentlyContinue
    $securePassword.Dispose()
}
