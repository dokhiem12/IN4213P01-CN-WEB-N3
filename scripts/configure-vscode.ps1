$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot -Parent
$localDotnet = Join-Path $repoRoot '.local/dotnet/dotnet.exe'
$dotnetExe = if (Test-Path -LiteralPath $localDotnet) { $localDotnet } else { (Get-Command dotnet -ErrorAction Stop).Source }
Push-Location $repoRoot
try {
    $version = & $dotnetExe --version
    if ($LASTEXITCODE -ne 0 -or $version -notmatch '^10\.') {
        throw 'A compatible .NET 10 SDK is required. Install it or place it in .local/dotnet.'
    }
    $settingsDirectory = Join-Path $repoRoot '.vscode'
    $settingsPath = Join-Path $settingsDirectory 'settings.json'
    # Refuse invalid/JSONC input rather than overwrite existing user settings.
    $settings = if (Test-Path -LiteralPath $settingsPath) {
        Get-Content -LiteralPath $settingsPath -Raw | ConvertFrom-Json
    } else { [pscustomobject]@{} }
    if ($null -eq $settings -or $settings -isnot [pscustomobject]) { throw 'Expected a JSON object in .vscode/settings.json.' }
    $extensionIds = @('ms-dotnettools.csdevkit', 'ms-dotnettools.csharp')
    $paths = @($settings.'dotnetAcquisitionExtension.existingDotnetPath' | Where-Object { $_ -and $_.extensionId -notin $extensionIds })
    foreach ($extensionId in $extensionIds) {
        $paths += [pscustomobject]@{ extensionId = $extensionId; path = $dotnetExe }
    }
    $settings | Add-Member -Force NoteProperty 'dotnetAcquisitionExtension.existingDotnetPath' $paths
    # Dev Kit discovers project SDKs independently from its extension runtime.
    # Both overrides are required by Dev Kit; it asks "Use Overrides" on startup.
    $settings | Add-Member -Force NoteProperty 'dotnet.projectRuntimePath' $dotnetExe
    $settings | Add-Member -Force NoteProperty 'dotnet.projectSdkPath' $dotnetExe
    $settings | Add-Member -Force NoteProperty 'dotnet.defaultSolution' 'backend/StudentLaborManagement.slnx'
    $terminalEnvironment = $settings.'terminal.integrated.env.windows'
    if ($null -eq $terminalEnvironment) { $terminalEnvironment = [pscustomobject]@{} }
    $terminalEnvironment | Add-Member -Force NoteProperty 'DOTNET_ROOT' (Split-Path $dotnetExe -Parent)
    $terminalEnvironment | Add-Member -Force NoteProperty 'PATH' ((Split-Path $dotnetExe -Parent) + ';${env:PATH}')
    $terminalEnvironment | Add-Member -Force NoteProperty 'DOTNET_CLI_HOME' '${workspaceFolder}\.local\cli'
    $terminalEnvironment | Add-Member -Force NoteProperty 'NUGET_PACKAGES' '${workspaceFolder}\.local\nuget'
    $settings | Add-Member -Force NoteProperty 'terminal.integrated.env.windows' $terminalEnvironment
    New-Item -ItemType Directory -Path $settingsDirectory -Force | Out-Null
    [IO.File]::WriteAllText($settingsPath, ($settings | ConvertTo-Json -Depth 20), [Text.UTF8Encoding]::new($false))
    Write-Host "Configured workspace for SDK $version. Reload VS Code and select 'Use Overrides' in the C# Dev Kit prompt."
} finally { Pop-Location }
