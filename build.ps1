param([string]$Tag)

$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    if (!$Tag) {
        $Tag = (Get-Content VERSION -Raw).Trim()
    }
    if ($Tag -cnotmatch '^v(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$') {
        throw "Expected vMAJOR.MINOR.PATCH, got '$Tag'"
    }
    $version = $Tag.Substring(1)
    New-Item -ItemType Directory -Force dist,artifacts | Out-Null
    '[assembly: System.Reflection.AssemblyVersion("{0}.0")]' -f $version |
        Set-Content artifacts\Version.cs -Encoding ascii
    $compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    $sources = (Get-ChildItem src -Filter *.cs -File).FullName
    & $compiler /nologo /target:winexe /resource:LICENSE,AudioBridge.LICENSE /optimize+ /platform:anycpu /win32icon:assets\AudioBridge.ico /out:dist\AudioBridge.exe /reference:System.Web.Extensions.dll /reference:System.Security.dll artifacts\Version.cs @sources
    if ($LASTEXITCODE) { throw 'Compilation failed' }
    $actual = [Reflection.AssemblyName]::GetAssemblyName((Resolve-Path dist\AudioBridge.exe).Path).Version
    if ($actual.ToString() -ne "$version.0") { throw "Unexpected assembly version: $actual" }
    Write-Output "Built AudioBridge $Tag"
} finally { Pop-Location }
