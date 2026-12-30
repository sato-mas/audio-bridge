$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    & .\tests\test-firewall.ps1
    if (Get-Process AudioBridge -ErrorAction SilentlyContinue) { throw 'Close AudioBridge before running tests.' }
    New-Item -ItemType Directory -Force artifacts | Out-Null
    & .\build.ps1
    & .\tests\test-package.ps1 -CompareLocal
    & .\tests\test-settings.ps1
    & .\tests\test-tray.ps1
} finally { Pop-Location }
