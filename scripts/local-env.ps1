$ErrorActionPreference = 'Stop'
$workspace = Split-Path $PSScriptRoot -Parent
$localSdk = Join-Path $workspace '.local/dotnet'
if (Test-Path (Join-Path $localSdk 'dotnet.exe')) {
    $env:DOTNET_ROOT = $localSdk
    $env:PATH = "$localSdk;$env:PATH"
}
$env:DOTNET_CLI_HOME = Join-Path $workspace '.local/cli'
$env:NUGET_PACKAGES = Join-Path $workspace '.local/nuget'
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$secretFile = Join-Path $workspace '.local/demo-secrets.json'
if (!(Test-Path $secretFile)) {
    New-Item -ItemType Directory -Force (Join-Path $workspace '.local') | Out-Null
    @{
        SigningKey = [Guid]::NewGuid().ToString('N') + [Guid]::NewGuid().ToString('N')
        DemoPassword = [Guid]::NewGuid().ToString('N')
    } | ConvertTo-Json | Set-Content -Encoding UTF8 $secretFile
}
$secrets = Get-Content -Raw $secretFile | ConvertFrom-Json
$env:Jwt__SigningKey = $secrets.SigningKey
$env:Demo__Password = $secrets.DemoPassword
$passwordFile = Join-Path $workspace '.local/postgres-password'
if (!(Test-Path $passwordFile)) {
    [Guid]::NewGuid().ToString('N') | Set-Content $passwordFile
}
$env:POSTGRES_PASSWORD = (Get-Content -Raw $passwordFile).Trim()
$env:ConnectionStrings__DefaultConnection = "Host=localhost;Port=55432;Database=student_labor_demo;Username=student_labor;Password=$env:POSTGRES_PASSWORD"
$aiFile = Join-Path $workspace '.local/ai-provider.json'
if (Test-Path $aiFile) {
    $aiConfig = (Get-Content -Raw $aiFile | ConvertFrom-Json).OpenAI
    foreach ($property in $aiConfig.PSObject.Properties) {
        [Environment]::SetEnvironmentVariable('OpenAI__' + $property.Name, [string]$property.Value, 'Process')
    }
}
$directKeyFile = Join-Path $workspace '.local/openai-direct-key.txt'
if (Test-Path $directKeyFile) {
    $directKey = [IO.File]::ReadAllText($directKeyFile).Trim()
    if ($directKey) {
        if (!$env:OpenAI__EmbeddingApiKey) { $env:OpenAI__EmbeddingApiKey = $directKey }
        if (!$env:OpenAI__ModerationApiKey) { $env:OpenAI__ModerationApiKey = $directKey }
    }
}
