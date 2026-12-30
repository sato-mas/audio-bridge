#requires -Version 7.0
param(
    [ValidateSet('x64','arm64')]
    [string]$Architecture = [Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString().ToLowerInvariant(),
    [switch]$CompareLocal
)

$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    $arch = $Architecture.ToLowerInvariant()
    $name = "AudioBridge-$arch.zip"
    $zip = (Resolve-Path "dist\$name").Path
    $expected = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant() + "  $name"
    if ((Get-Content dist\SHA256SUMS.txt) -cnotcontains $expected) { throw "Invalid checksum for $name" }
    $archive = [IO.Compression.ZipFile]::OpenRead($zip)
    try {
        if ($archive.Entries.Count -ne 1 -or $archive.Entries[0].FullName -cne 'AudioBridge.exe') {
            throw "Unexpected contents in $name"
        }
        $dir = New-Item -ItemType Directory -Force "artifacts\packages\$arch"
        $exe = Join-Path $dir.FullName AudioBridge.exe
        [IO.Compression.ZipFileExtensions]::ExtractToFile($archive.Entries[0], $exe, $true)
    } finally { $archive.Dispose() }

    if ($CompareLocal -and (Get-FileHash $exe).Hash -ne (Get-FileHash "dist\$arch\AudioBridge.exe").Hash) {
        throw "$name does not match the local build"
    }
    $bytes = [IO.File]::ReadAllBytes($exe)
    $machine = [BitConverter]::ToUInt16($bytes, [BitConverter]::ToInt32($bytes, 60) + 4)
    if ($machine -ne @{x64=0x8664; arm64=0xAA64}[$arch]) { throw "Wrong architecture in $name" }
    $version = (Get-Content VERSION -Raw).Trim()
    $display = & $exe --version | Out-String
    if ($LASTEXITCODE -or $display.Trim() -cne "AudioBridge $version" -or
        (Get-Item $exe).VersionInfo.ProductVersion -cne $version.Substring(1)) {
        throw "Version mismatch in $name"
    }
    $helpText = & $exe --help | Out-String
    if ($LASTEXITCODE -or !$helpText.StartsWith("AudioBridge $version") -or
        !$helpText.Contains('receive --port 5000,5001,5002') -or
        !$helpText.Contains('--buffer-ms auto') -or !$helpText.Contains('--buffer-ms 20')) {
        throw "Missing streaming help in $name"
    }
    $aliasText = & $exe help | Out-String
    if ($LASTEXITCODE -or $aliasText -cne $helpText) { throw "Inconsistent help in $name" }
    $license = & $exe --license | Out-String
    if ($LASTEXITCODE -or $license.Trim().Replace([string][char]13,'') -cne (Get-Content LICENSE -Raw).Trim().Replace([string][char]13,'')) {
        throw "Embedded license mismatch in $name"
    }
    & $exe test | Out-Host
    if ($LASTEXITCODE) { throw "Audio tests failed for $name" }
    Write-Host "PASS: $name checksum, contents, architecture, license and audio tests"
} finally { Pop-Location }
