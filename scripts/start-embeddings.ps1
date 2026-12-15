$ErrorActionPreference = 'Stop'
$workspace = Split-Path $PSScriptRoot -Parent
$binary = Join-Path $workspace '.local/ollama/ollama.exe'
if (!(Test-Path $binary)) { throw 'Install the Ollama Windows portable archive under .local/ollama first.' }
$env:OLLAMA_HOST = '127.0.0.1:11434'
$env:OLLAMA_MODELS = Join-Path $workspace '.local/ollama-models'
$env:OLLAMA_KEEP_ALIVE = '30m'
try {
    Invoke-RestMethod 'http://127.0.0.1:11434/api/version' -TimeoutSec 2 | Out-Null
    Write-Output 'Ollama is already running on loopback port 11434.'
    return
} catch { }
$process = Start-Process -FilePath $binary -ArgumentList 'serve' -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $workspace '.local/ollama-server.log') -RedirectStandardError (Join-Path $workspace '.local/ollama-server.err.log')
$deadline = [DateTime]::UtcNow.AddSeconds(30)
while ([DateTime]::UtcNow -lt $deadline) {
    if ($process.HasExited) { throw 'Ollama exited. Check .local/ollama-server.err.log.' }
    try {
        $version = Invoke-RestMethod 'http://127.0.0.1:11434/api/version' -TimeoutSec 2
        Write-Output "Ollama $($version.version) ready on loopback port 11434, PID $($process.Id)."
        return
    } catch { Start-Sleep -Milliseconds 400 }
}
throw 'Ollama did not become ready within 30 seconds.'
