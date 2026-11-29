$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'local-env.ps1')
$bundleRoot = Join-Path $repoRoot 'frontend/.next/static'
if (!(Test-Path -LiteralPath $bundleRoot)) { throw 'Run the frontend production build first.' }
$secrets = @($env:OpenAI__ApiKey, $env:OpenAI__EmbeddingApiKey, $env:OpenAI__ModerationApiKey,
    $env:Jwt__SigningKey, $env:ConnectionStrings__DefaultConnection, $env:POSTGRES_PASSWORD,
    $env:Demo__Password) | Where-Object { $_ -and $_.Length -ge 16 }
foreach ($bundle in Get-ChildItem -LiteralPath $bundleRoot -File -Recurse) {
    $content = [IO.File]::ReadAllText($bundle.FullName)
    foreach ($secret in $secrets) {
        if ($content.Contains($secret)) { throw ('Backend secret detected in client bundle: ' + $bundle.Name) }
    }
}
Write-Output 'PASS backend secrets absent from frontend production static assets.'
