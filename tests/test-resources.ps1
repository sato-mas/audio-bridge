# Run from the repository with PowerShell 7. Uses an isolated profile and loopback only.
$ErrorActionPreference='Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    $dir=Join-Path $PWD ('artifacts\stress\'+(Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
    New-Item -ItemType Directory -Path $dir -Force | Out-Null
    Write-Host $dir
    $version=(Get-Content VERSION -Raw).Trim()
    if($version -notmatch '^v[0-9.]+(-[a-z]+\.\d+)?$'){throw 'Invalid version'}
    ('static class BuildInfo { public const string Version="'+$version+'"; }') | Set-Content "$dir\Version.cs"
    $settings=Get-Content src/Settings.cs -Raw
    $settings=$settings.Replace('using(var key=Registry.CurrentUser.CreateSubKey(RunKey))','using(RegistryKey key=null)').Replace('string old=key.GetValue("AudioBridge") as string;','string old=null;')
    $settings=$settings.Replace('Registry.CurrentUser.OpenSubKey(RunKey,true)','(RegistryKey)null').Replace('return Registry.GetValue(@"HKEY_CURRENT_USER\"+RunKey,"AudioBridge",null)!=null;', 'return false;')
    if($settings.Contains('Registry.CurrentUser') -or $settings.Contains('Registry.GetValue') -or !$settings.Contains('#if TEST_PROFILE')){throw 'Profile isolation failed'}
    $settings | Set-Content "$dir\Settings.cs"
    $tray=(Get-Content src/Tray.cs -Raw).Replace('new UdpClient(config.Sender?0:config.Port)','new UdpClient(new System.Net.IPEndPoint(System.Net.IPAddress.Loopback,config.Sender?0:config.Port))')
    if(!$tray.Contains('IPAddress.Loopback')){throw 'Loopback isolation failed'}
    $tray | Set-Content "$dir\Tray.cs"
    (Get-Content src/Statistics.cs -Raw).Replace('sealed class StatisticsPopup:BridgePopup {','sealed class StatisticsPopup:BridgePopup { protected override bool ShowWithoutActivation { get { return true; } }') | Set-Content "$dir\Statistics.cs"
    $sources=(Get-ChildItem src/*.cs -Exclude Settings.cs,Tray.cs,Statistics.cs).FullName
    $compiler="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    & $compiler /nologo /optimize+ /define:TEST_PROFILE /main:ResourceTest /out:"$dir\Stress.exe" /reference:System.Security.dll /reference:System.Web.Extensions.dll $sources "$dir\*.cs" tests\ResourceTest.cs
    if($LASTEXITCODE){throw 'Compilation failed'}
    & "$dir\Stress.exe"
    if($LASTEXITCODE){throw 'Resource test failed'}
} finally { Pop-Location }
