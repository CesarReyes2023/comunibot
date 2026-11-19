[CmdletBinding()]
param([switch]$ApproveReviewedContent)
$ErrorActionPreference = 'Stop'
# Explicit local import. Approval uses the authenticated administrator and is audited by the API.
if ([string]::IsNullOrWhiteSpace($env:COMUNIBOT_OPERATOR_TOKEN)) { throw 'Define COMUNIBOT_OPERATOR_TOKEN en esta terminal; no lo guardes en archivos.' }
$api = 'http://127.0.0.1:5105/api/knowledge'
$headers = @{ Authorization = 'Bearer ' + $env:COMUNIBOT_OPERATOR_TOKEN }
$path = Join-Path $PSScriptRoot '../src/Comunibot.Application/Knowledge/community-questions.json'
$questions = Get-Content -LiteralPath $path -Raw -Encoding UTF8 | ConvertFrom-Json
$entries = @()
$after = ''
do {
    $page = Invoke-RestMethod ($api + '?limit=100' + $after) -Headers $headers
    $entries += $page
    if ($page.Count -eq 100) { $after = '&after=' + $page[-1].id }
} while ($page.Count -eq 100)
$created = 0; $approved = 0; $existing = 0
foreach ($question in $questions) {
    $doc = $question.document
    if ([DateTime]::ParseExact($doc.reviewBy, 'yyyy-MM-dd', [Globalization.CultureInfo]::InvariantCulture).Date -lt [DateTime]::UtcNow.Date) { throw 'El catálogo venció; revisa sus fuentes antes de importarlo.' }
    $matches = @($entries | Where-Object {
        $d = $_.document
        $d.material -eq $doc.material -and $d.title -ceq $doc.title -and $d.guidance -ceq $doc.guidance -and
        $d.sourceUrl -ceq $doc.sourceUrl -and $d.recipient -ceq $doc.recipient -and $d.contactUrl -ceq $doc.contactUrl -and $d.reviewBy -eq $doc.reviewBy
    })
    $entry = $matches | Where-Object { $_.state -eq 'approved' } | Select-Object -First 1
    if ($entry) { $existing++; continue }
    $entry = $matches | Where-Object { $_.state -eq 'draft' } | Select-Object -First 1
    if (!$entry -and $matches.Count -gt 0) { throw ('La ficha ' + $doc.material + ' fue retirada; no se reactiva automáticamente.') }
    if (!$entry) {
        $body = [Text.Encoding]::UTF8.GetBytes(($doc | ConvertTo-Json -Compress))
        $entry = Invoke-RestMethod $api -Headers $headers -Method Post -ContentType 'application/json; charset=utf-8' -Body $body
        $created++
    }
    if ($ApproveReviewedContent) {
        $body = @{state='approved';version=$entry.version;confirmedReview=$true} | ConvertTo-Json -Compress
        $null = Invoke-RestMethod ($api + '/' + $entry.id) -Headers $headers -Method Patch -ContentType 'application/json' -Body $body
        $approved++
    }
}
Write-Output "Catálogo procesado. Creadas: $created; aprobadas: $approved; ya aprobadas: $existing."
