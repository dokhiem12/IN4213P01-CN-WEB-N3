$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot -Parent
$previousOptIn = $env:RUN_BROWSER_E2E
Push-Location $repoRoot
try {
    . (Join-Path $PSScriptRoot 'local-env.ps1')
    $env:RUN_BROWSER_E2E = '1'
    dotnet test backend/StudentLaborManagement.slnx --no-restore --filter 'FullyQualifiedName~BrowserWorkflowTests' --logger 'console;verbosity=normal'
    if ($LASTEXITCODE -ne 0) { throw 'Isolated browser workflow failed. See the test output.' }
} finally {
    $env:RUN_BROWSER_E2E = $previousOptIn
    Pop-Location
}
