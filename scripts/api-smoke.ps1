$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'local-env.ps1')
$base = 'http://localhost:5080/api'
function Login($username) {
    Invoke-RestMethod "$base/auth/login" -Method Post -ContentType 'application/json' -Body (@{
        username = $username
        password = $env:Demo__Password
    } | ConvertTo-Json)
}
function ExpectStatus($path, $status, $headers = @{}) {
    try {
        Invoke-RestMethod "$base/$path" -Headers $headers | Out-Null
        throw "Expected HTTP $status for $path"
    } catch {
        if ($_.Exception.Response.StatusCode.value__ -ne $status) { throw }
    }
}
function Base64Url([byte[]] $bytes) {
    [Convert]::ToBase64String($bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_')
}
function ExpiredToken([string] $token) {
    # Re-sign an actual DEMO token and verify the signing key before changing expiry.
    # Never output the original token, signing key or decoded personal claims.
    $parts = $token.Split('.')
    $hmac = [Security.Cryptography.HMACSHA256]::new([Text.Encoding]::UTF8.GetBytes($env:Jwt__SigningKey))
    try {
        $signature = Base64Url ($hmac.ComputeHash([Text.Encoding]::UTF8.GetBytes($parts[0] + '.' + $parts[1])))
        if ($signature -cne $parts[2]) { throw 'Smoke JWT signing key does not match the running API.' }
        $encoded = $parts[1].Replace('-', '+').Replace('_', '/')
        $encoded = $encoded.PadRight([int]([Math]::Ceiling($encoded.Length / 4.0) * 4), '=')
        $claims = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($encoded)) | ConvertFrom-Json
        $now = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
        $claims | Add-Member -Force NoteProperty 'nbf' ($now - 600)
        $claims | Add-Member -Force NoteProperty 'iat' ($now - 600)
        $claims | Add-Member -Force NoteProperty 'exp' ($now - 120)
        $payload = Base64Url ([Text.Encoding]::UTF8.GetBytes(($claims | ConvertTo-Json -Compress)))
        $content = $parts[0] + '.' + $payload
        $content + '.' + (Base64Url ($hmac.ComputeHash([Text.Encoding]::UTF8.GetBytes($content))))
    } finally { $hmac.Dispose() }
}
$student = Login 'demo.student.a'
$admin = Login 'demo.admin'
$studentHeaders = @{ Authorization = "Bearer $($student.accessToken)" }
$adminHeaders = @{ Authorization = "Bearer $($admin.accessToken)" }
ExpectStatus 'auth/me' 401
ExpectStatus 'auth/me' 401 @{ Authorization = 'Bearer ' + (ExpiredToken $student.accessToken) }
ExpectStatus 'admin/students' 403 $studentHeaders
ExpectStatus '__tests/clock' 404 $adminHeaders
$me = Invoke-RestMethod "$base/auth/me" -Headers $studentHeaders
if ($me.role -ne 'Student') { throw 'Incorrect Student role' }
$students = Invoke-RestMethod "$base/admin/students" -Headers $adminHeaders
if ($students.items.Count -lt 2) { throw 'Seed students missing' }
$activities = Invoke-RestMethod "$base/activities" -Headers $studentHeaders
if ($activities.items.status -contains 'Draft') { throw 'Draft exposed' }
$dashboard = Invoke-RestMethod "$base/students/me/dashboard" -Headers $studentHeaders
if (-not (($dashboard.totalRecognizedSessions -eq 3 -and $dashboard.totalRecognizedHours -eq 0) -or
          ($dashboard.totalRecognizedSessions -eq 0 -and $dashboard.totalRecognizedHours -eq 3))) {
    throw 'Expected fresh DEMO baseline of 3 sessions or legacy DEMO baseline of 3 hours'
}
$adminDashboard = Invoke-RestMethod "$base/admin/dashboard" -Headers $adminHeaders
if ($adminDashboard.activityCount -ne 8) { throw 'Expected baseline 8 activities' }
$conversation = Invoke-RestMethod "$base/ai/conversations" -Method Post -Headers $studentHeaders
$second = Login 'demo.student.b'
ExpectStatus "ai/conversations/$($conversation.id)/messages" 404 @{Authorization="Bearer $($second.accessToken)"}
$status = Invoke-RestMethod "$base/ai/status" -Headers $studentHeaders
Write-Output "PASS HTTP login, JWT signature/expiry, 401/403, ownership, Student/Admin dashboards, published activities. AI configured=$($status.configured)"
