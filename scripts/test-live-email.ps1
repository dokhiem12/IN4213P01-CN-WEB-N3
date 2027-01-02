# Sends one real OTP email to prove that the configured SMTP account works. DEMO data only.
# The first run asks for the mailbox and its app password, then stores them in .local/smtp.json (not committed).
param([string]$To, [switch]$Reconfigure, [string]$SmtpHost = 'smtp.gmail.com', [int]$Port = 587)
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot -Parent
$smtpFile = Join-Path $repoRoot '.local/smtp.json'
if ($Reconfigure -or !(Test-Path $smtpFile)) {
    $address = (Read-Host 'Sending mailbox (for example a spare Gmail address)').Trim()
    if ($address -notmatch '^[^@\s]+@[^@\s]+\.[^@\s]+$') { throw 'Enter a valid email address.' }
    $typed = (New-Object PSCredential 'smtp', (Read-Host 'App password (hidden)' -AsSecureString)).GetNetworkCredential().Password
    # Google shows the app password in groups of four; the spaces are not part of it.
    $protected = ConvertTo-SecureString ($typed -replace '\s', '') -AsPlainText -Force | ConvertFrom-SecureString
    New-Item -ItemType Directory -Force (Split-Path $smtpFile) | Out-Null
    @{ Host = $SmtpHost; Port = $Port; Address = $address; Password = $protected } |
        ConvertTo-Json | Set-Content -Encoding UTF8 $smtpFile
}
Push-Location $repoRoot
try {
    . (Join-Path $PSScriptRoot 'local-env.ps1')
    $env:LIVE_EMAIL_TO = if ($To) { $To } else { $env:Smtp__FromAddress }
    $env:RUN_LIVE_EMAIL = '1'
    dotnet test backend/StudentLaborManagement.slnx --filter 'Suite=LiveEmail' --logger 'console;verbosity=normal'
    if ($LASTEXITCODE -ne 0) { throw 'The email was not sent. Check the address, the app password and the network, then run again with -Reconfigure.' }
    Write-Host 'The SMTP server accepted the OTP email. Open the inbox (and Spam) to see it.'
} finally {
    Remove-Item Env:RUN_LIVE_EMAIL, Env:LIVE_EMAIL_TO -ErrorAction SilentlyContinue
    Pop-Location
}
