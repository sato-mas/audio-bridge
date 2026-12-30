# Run on an unlocked Windows 11 desktop after build.ps1.
$ErrorActionPreference='Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    $dir=New-Item -ItemType Directory -Force artifacts\screenshots
    $exe=(Resolve-Path dist\x64\AudioBridge.exe).Path
    if ((Get-Item $exe).VersionInfo.ProductVersion -ne (Get-Content VERSION -Raw).Trim().Substring(1)) {
        throw 'Build AudioBridge before capturing settings.'
    }
    $tray=(Get-Content src\Tray.cs -Raw).Replace('ExtractIconEx(Application.ExecutablePath,','ExtractIconEx(System.IO.Path.GetFullPath(@"dist\x64\AudioBridge.exe"),')
    $tray | Set-Content "$dir\Tray.cs" -Encoding UTF8
    $sources=(Get-ChildItem src\*.cs -Exclude Tray.cs).FullName
    & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /define:TEST_PROFILE /main:CaptureSettings /out:"$dir\Preview.exe" /reference:System.Security.dll /reference:System.Web.Extensions.dll $sources "$dir\Tray.cs" tests\CaptureSettings.cs artifacts\Version.cs
    if($LASTEXITCODE){throw 'Preview compilation failed'}
    & "$dir\Preview.exe"
    if($LASTEXITCODE){throw 'Settings capture failed'}
} finally { Pop-Location }
