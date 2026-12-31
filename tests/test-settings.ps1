$ErrorActionPreference="Stop"
$dir=Join-Path $PWD "artifacts\settings"
$dir=Join-Path $dir ([guid]::NewGuid().ToString())
New-Item -Force -ItemType Directory -Path $dir | Out-Null
try {
  $sample=(Get-Content src\Settings.cs -Raw).Replace('Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)','AppDomain.CurrentDomain.BaseDirectory').Replace('using(var key=Registry.CurrentUser.CreateSubKey(RunKey))','using(RegistryKey key=null)').Replace('string old=key.GetValue("AudioBridge") as string;', 'string old=null;')
  $sample=$sample.Replace("Registry.CurrentUser.OpenSubKey(RunKey,true)","(RegistryKey)null")
  if($sample.Contains("Registry.CurrentUser") -or $sample.Contains("Environment.SpecialFolder.LocalApplicationData")){throw "Test isolation failed"}
  $sample | Set-Content "$dir\Settings.cs"
  (Get-Content src\Program.cs -Raw).Replace('static int Main(string[] args)', 'static int Original(string[] args)') | Set-Content "$dir\Program.cs"
  (Get-Content tests/TestSettings.cs -Raw).Replace('static int TestSettings()', 'static int Main()') | Set-Content "$dir\Test.cs"
  (Get-Content src\Tray.cs -Raw).Replace('ExtractIconEx(Application.ExecutablePath,','ExtractIconEx(System.IO.Path.GetFullPath(@"dist\x64\AudioBridge.exe"),') | Set-Content "$dir\Tray.cs"
  & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /define:SETTINGS_TEST /out:"$dir\Test.exe" src\Wasapi.cs src\Receivers.cs src\SecureAudio.cs src\Discovery.cs src\ReceiverSearch.cs src\BridgeKey.cs /reference:System.Security.dll "$dir\Program.cs" "$dir\Tray.cs" src\Sharing.cs src\Statistics.cs src\NetworkDiagnostics.cs src\Theme.cs "$dir\Settings.cs" "$dir\Test.cs" artifacts\Version.cs /reference:System.Web.Extensions.dll
  if($LASTEXITCODE){throw "compile"}
  & "$dir\Test.exe"
  if($LASTEXITCODE){throw "test failed"}
} finally { Write-Output $dir }
