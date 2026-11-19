[CmdletBinding()]
param([switch]$NoRestore, [switch]$Sequential)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($env:COMUNIBOT_TEST_DATABASE)) {
    throw 'Define COMUNIBOT_TEST_DATABASE con una base dedicada antes de validar el backend completo.'
}

$workspaceRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$resultsDirectory = Join-Path $workspaceRoot ('TestResults/' + [Guid]::NewGuid().ToString('N'))
Push-Location $workspaceRoot
try {
    if (-not $NoRestore) {
        & dotnet restore backend/Comunibot.sln
        if ($LASTEXITCODE -ne 0) { throw 'Fallo la restauracion de dependencias.' }
    }
    $testOptions = @()
    if ($Sequential) { $testOptions = @('--', 'xUnit.MaxParallelThreads=1', 'xUnit.ParallelizeTestCollections=false') }
    & dotnet test backend/Comunibot.sln --no-restore --configuration Release --logger 'trx;LogFileName=backend.trx' --results-directory $resultsDirectory @testOptions
    if ($LASTEXITCODE -ne 0) { throw 'Fallo la compilacion o las pruebas del backend.' }

    $reportPath = Join-Path $resultsDirectory 'backend.trx'
    if (-not (Test-Path -LiteralPath $reportPath)) { throw 'No se genero el informe de pruebas.' }
    [xml]$report = Get-Content -LiteralPath $reportPath -Raw
    $counters = $report.SelectSingleNode("//*[local-name()='ResultSummary']/*[local-name()='Counters']")
    if ($null -eq $counters -or [int]$counters.total -le 0 -or [int]$counters.passed -ne [int]$counters.total) {
        throw 'Validacion incompleta: hay pruebas omitidas, fallidas o sin ejecutar.'
    }
    Write-Output "Backend validado: $($counters.passed) pruebas aprobadas, sin omisiones. Informe: $reportPath"
}
finally { Pop-Location }
