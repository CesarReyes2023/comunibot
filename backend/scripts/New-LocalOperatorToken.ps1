param(
    [ValidateSet('Operator', 'Administrator', 'Curator')]
    [string]$Role = 'Operator',
    [ValidateNotNullOrEmpty()]
    [string]$Subject = 'local-operator'
)

# Local test helper only. Invoke in the same terminal that will run the API.
# Assign output to a variable; do not paste credentials into tracked files.
$ErrorActionPreference = 'Stop'
if ($Subject.Length -gt 256) { throw 'Subject must be at most 256 characters.' }
if (-not $env:Authentication__DevelopmentSigningKey) {
    $randomBytes = New-Object byte[] 48
    $generator = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try { $generator.GetBytes($randomBytes) } finally { $generator.Dispose() }
    $env:Authentication__DevelopmentSigningKey = [Convert]::ToBase64String($randomBytes)
}

function ConvertTo-Base64Url([byte[]]$Bytes) {
    return [Convert]::ToBase64String($Bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_')
}

$encoding = [System.Text.Encoding]::UTF8
$keyBytes = $encoding.GetBytes($env:Authentication__DevelopmentSigningKey)
if ($keyBytes.Length -lt 32) { throw 'DevelopmentSigningKey must contain at least 32 bytes.' }
$now = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
$header = ConvertTo-Base64Url $encoding.GetBytes('{"alg":"HS256","typ":"JWT"}')
$payload = @{
    iss = 'comunibot-local'; aud = 'comunibot-api'; sub = $Subject; role = $Role
    iat = $now; nbf = $now; exp = $now + 1800
} | ConvertTo-Json -Compress
$encodedPayload = ConvertTo-Base64Url $encoding.GetBytes($payload)
$unsigned = "$header.$encodedPayload"
$hmac = [System.Security.Cryptography.HMACSHA256]::new($keyBytes)
try { $signature = ConvertTo-Base64Url $hmac.ComputeHash($encoding.GetBytes($unsigned)) }
finally { $hmac.Dispose() }
return "$unsigned.$signature"
