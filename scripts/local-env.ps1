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

$aiProvider = $env:STUDENT_LABOR_AI_PROVIDER
if ($aiProvider -in 'gemini', 'cloudflare') {
    $env:OpenAI__RequireInitialToolCall = 'true'
    $env:OpenAI__UseJsonResponseFormat = 'true'
    $env:OpenAI__EmbeddingEndpoint = 'http://127.0.0.1:11434/v1'
    $env:OpenAI__EmbeddingApiKey = 'ollama'
    $env:OpenAI__EmbeddingModel = 'embeddinggemma:300m'
    $env:OpenAI__EmbeddingDimensions = '768'
}

if ($aiProvider -eq 'gemini') {
    $geminiKeyFile = Join-Path $workspace '.local/gemini-api-key.txt'
    $geminiKey = if (Test-Path -LiteralPath $geminiKeyFile) {
        [IO.File]::ReadAllText($geminiKeyFile).Trim()
    } else {
        $env:GEMINI_API_KEY
    }
    $env:OpenAI__Endpoint = 'https://generativelanguage.googleapis.com/v1beta/openai'
    $env:OpenAI__ApiKey = $geminiKey
    $env:OpenAI__ChatModel = 'gemini-3.1-flash-lite'
    $env:OpenAI__ModerationEndpoint = 'https://generativelanguage.googleapis.com/v1beta/decisions'
    $env:OpenAI__ModerationApiKey = $geminiKey
    $env:OpenAI__ModerationModel = 'gemini-decision-1'
    return
}

if ($aiProvider -eq 'cloudflare') {
    $cloudflareIdFile = Join-Path $workspace '.local/cloudflare-account-id.txt'
    $cloudflareTokenFile = Join-Path $workspace '.local/cloudflare-workers-ai-token.txt'
    $cloudflareId = if (Test-Path -LiteralPath $cloudflareIdFile) {
        [IO.File]::ReadAllText($cloudflareIdFile).Trim()
    } else {
        $env:CLOUDFLARE_ACCOUNT_ID
    }
    $cloudflareToken = if (Test-Path -LiteralPath $cloudflareTokenFile) {
        [IO.File]::ReadAllText($cloudflareTokenFile).Trim()
    } else {
        $env:CLOUDFLARE_API_TOKEN
    }
    if ($cloudflareId -notmatch '^[0-9a-fA-F]{32}$' -or [string]::IsNullOrWhiteSpace($cloudflareToken)) {
        $env:OpenAI__ApiKey = ' '
        $env:OpenAI__ModerationApiKey = ' '
        Write-Warning 'Cloudflare Workers AI needs an account ID and API token. AI is unconfigured.'
        return
    }

    $workersAiUrl = "https://api.cloudflare.com/client/v4/accounts/$cloudflareId/ai"
    $env:OpenAI__Endpoint = "$workersAiUrl/v1"
    $env:OpenAI__ApiKey = $cloudflareToken
    $env:OpenAI__ChatModel = '@cf/google/gemma-4-26b-a4b-it'
    $env:OpenAI__ModerationEndpoint = "$workersAiUrl/run"
    $env:OpenAI__ModerationApiKey = $cloudflareToken
    $env:OpenAI__ModerationModel = '@cf/meta/llama-guard-3-8b'
    $env:OpenAI__CloudflareTranslationModel = '@cf/meta/m2m100-1.2b'
    $env:OpenAI__CloudflareDisableThinking = 'true'
    return
}

$directKeyFile = Join-Path $workspace '.local/openai-direct-key.txt'
if (Test-Path $directKeyFile) {
    $directKey = [IO.File]::ReadAllText($directKeyFile).Trim()
    if ($directKey) {
        if (!$env:OpenAI__EmbeddingApiKey) { $env:OpenAI__EmbeddingApiKey = $directKey }
        if (!$env:OpenAI__ModerationApiKey) { $env:OpenAI__ModerationApiKey = $directKey }
    }
}
