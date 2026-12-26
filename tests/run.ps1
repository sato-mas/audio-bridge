$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    if (Get-Process AudioBridge -ErrorAction SilentlyContinue) { throw 'Close AudioBridge before running tests.' }
    New-Item -ItemType Directory -Force artifacts | Out-Null
    & .\build.ps1
    & .\dist\AudioBridge.exe test | Out-Host
    if ($LASTEXITCODE) { throw 'Audio tests failed' }
    & .\tests\test-settings.ps1
    & .\tests\test-tray.ps1
    & .\tests\test-quit.ps1
} finally { Pop-Location }
