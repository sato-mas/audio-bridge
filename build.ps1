#requires -Version 7.0
param([string]$Tag)

$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    if (!$Tag) { $Tag = (Get-Content VERSION -Raw).Trim() }
    if ($Tag -cnotmatch '^v(?<base>(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*))(?:-(?:dev|rc)\.(?<build>[1-9][0-9]*))?$') {
        throw "Expected vMAJOR.MINOR.PATCH with optional -dev.N or -rc.N, got '$Tag'"
    }
    $numeric = '{0}.{1}' -f $Matches['base'],[int]$Matches['build']
    $version = $Tag.Substring(1)
    New-Item -ItemType Directory -Force dist,artifacts | Out-Null
    @(
        '[assembly: System.Reflection.AssemblyVersion("{0}")]' -f $numeric
        '[assembly: System.Reflection.AssemblyInformationalVersion("{0}")]' -f $version
        'static class BuildInfo {{ public const string Version = "{0}"; }}' -f $Tag
    ) | Set-Content artifacts\Version.cs -Encoding ascii

    # Use PowerShell 7's Roslyn compiler with .NET Framework references.
    # The Windows inbox csc.exe does not support /platform:arm64.
    $framework = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
    $references = [Microsoft.CodeAnalysis.MetadataReference[]]@(
        foreach ($name in 'mscorlib','System','System.Core','System.Drawing','System.Windows.Forms','System.Security','System.Web.Extensions') {
            [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$framework\$name.dll")
        }
    )
    $sources = [Microsoft.CodeAnalysis.SyntaxTree[]]@(
        foreach ($file in Get-ChildItem src\*.cs,artifacts\Version.cs -File) {
            [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText(
                [IO.File]::ReadAllText($file.FullName), $null, $file.Name)
        }
    )
    $licensePath = Join-Path $PSScriptRoot LICENSE
    $resources = [Microsoft.CodeAnalysis.ResourceDescription[]]@(
        [Microsoft.CodeAnalysis.ResourceDescription]::new('AudioBridge.LICENSE',
            [Func[IO.Stream]]{ [IO.File]::OpenRead($licensePath) }, $true)
    )
    $options = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new(
        [Microsoft.CodeAnalysis.OutputKind]::WindowsApplication)
    $options = $options.WithOptimizationLevel([Microsoft.CodeAnalysis.OptimizationLevel]::Release).WithDeterministic($true)

    $checksums = foreach ($arch in 'x64','arm64') {
        $dir = New-Item -ItemType Directory -Force "dist\$arch"
        $exe = Join-Path $dir.FullName AudioBridge.exe
        $platform = [Microsoft.CodeAnalysis.Platform]$arch
        $compilation = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create(
            'AudioBridge', $sources, $references, $options.WithPlatform($platform))
        $icon = [IO.File]::OpenRead((Join-Path $PSScriptRoot assets\AudioBridge.ico))
        $win32 = $null
        $output = [IO.MemoryStream]::new()
        try {
            $win32 = $compilation.CreateDefaultWin32Resources($true, $false, $null, $icon)
            $result = $compilation.Emit($output, $null, $null, $win32, $resources)
            if (!$result.Success) { throw ($result.Diagnostics -join [Environment]::NewLine) }
            $bytes = $output.ToArray()
        } finally {
            $output.Dispose()
            if ($win32) { $win32.Dispose() }
            $icon.Dispose()
        }
        $machine = [BitConverter]::ToUInt16($bytes, [BitConverter]::ToInt32($bytes, 60) + 4)
        if ($machine -ne @{x64=0x8664; arm64=0xAA64}[$arch]) { throw "Wrong PE architecture for $arch" }
        [IO.File]::WriteAllBytes($exe, $bytes)
        $actual = [Reflection.AssemblyName]::GetAssemblyName($exe).Version
        if ($actual.ToString() -ne $numeric -or (Get-Item $exe).VersionInfo.ProductVersion -cne $version) {
            throw "Unexpected assembly or product version for $arch"
        }

        $name = "AudioBridge-$arch.zip"
        $zip = Join-Path $PSScriptRoot "dist\$name"
        $stream = [IO.File]::Create($zip)
        try {
            $archive = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Create)
            try {
                $entry = $archive.CreateEntry('AudioBridge.exe')
                $content = $entry.Open()
                try { $content.Write($bytes, 0, $bytes.Length) } finally { $content.Dispose() }
            } finally { $archive.Dispose() }
        } finally { $stream.Dispose() }
        Write-Host "Built AudioBridge $Tag ($arch) -> $exe"
        (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant() + "  $name"
    }
    [IO.File]::WriteAllText((Join-Path $PSScriptRoot 'dist\SHA256SUMS.txt'),
        ($checksums -join [char]10) + [char]10, [Text.Encoding]::ASCII)
} finally { Pop-Location }
