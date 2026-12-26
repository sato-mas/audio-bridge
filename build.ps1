$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    New-Item -ItemType Directory -Force dist | Out-Null
    $compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    $sources = (Get-ChildItem src -Filter *.cs -File).FullName
    & $compiler /nologo /target:winexe /optimize+ /platform:anycpu /win32icon:assets\AudioBridge.ico /out:dist\AudioBridge.exe /reference:System.Web.Extensions.dll @sources
    if ($LASTEXITCODE) { throw 'Compilation failed' }
    $version = [Reflection.AssemblyName]::GetAssemblyName((Resolve-Path dist\AudioBridge.exe).Path).Version.ToString(3)
    Compress-Archive -Path dist\AudioBridge.exe,README.md -DestinationPath "dist\AudioBridge-v$version.zip" -Force
    Write-Output "Built AudioBridge v$version"
} finally { Pop-Location }
