$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot -Parent
$previousOptIn = $env:RUN_LIVE_AI_E2E
Push-Location $repoRoot
try {
    . (Join-Path $PSScriptRoot 'local-env.ps1')
    & (Join-Path $PSScriptRoot 'warm-embeddings.ps1')
    $env:RUN_LIVE_AI_E2E = '1'
    dotnet test backend/StudentLaborManagement.slnx --no-restore --filter 'FullyQualifiedName~LiveAiBrowserTests' --logger 'console;verbosity=normal'
    if ($LASTEXITCODE -ne 0) { throw 'Live AI browser verification failed. See the test output.' }
} finally {
    $env:RUN_LIVE_AI_E2E = $previousOptIn
    Pop-Location
}
