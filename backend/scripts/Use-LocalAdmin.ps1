# Run in the same PowerShell terminal used to start the API.
# Credentials remain in that process environment, never in a file.
$ErrorActionPreference = 'Stop'
$env:COMUNIBOT_OPERATOR_TOKEN = & (Join-Path $PSScriptRoot 'New-LocalOperatorToken.ps1') `
    -Role Administrator -Subject 'local-admin'

Write-Host 'Administrador de pruebas preparado: local-admin (Administrator).'
Write-Host 'Token disponible en $env:COMUNIBOT_OPERATOR_TOKEN durante 30 minutos.'
Write-Host 'Inicia la API en esta misma terminal con el perfil http (Development).'
Write-Host 'Para renovar el token, vuelve a ejecutar este script en la misma terminal.'
