& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /define:TRAY_TEST /win32icon:assets\AudioBridge.ico /out:artifacts\TrayTest.exe src\*.cs artifacts\Version.cs /reference:System.Web.Extensions.dll
$ErrorActionPreference="Stop"
if($LASTEXITCODE){throw "compile"}
$children=foreach($line in 'receive --port 49184 --tray','send --tray --host 127.0.0.1 --port 49185'){
 Start-Process -FilePath .\artifacts\TrayTest.exe -ArgumentList $line -PassThru -WindowStyle Hidden
}
foreach($proc in $children){$null=$proc.Handle}
for($attempt=0;$attempt -lt 40;$attempt++){
 Start-Sleep -Milliseconds 100
 if(49184 -in [Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveUdpListeners().Port){break}
}
$children | Select-Object Id,HasExited,MainWindowHandle | Format-Table | Out-Host
if(49184 -notin [Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveUdpListeners().Port){throw "No listener"}
foreach($proc in $children){
 if(!$proc.WaitForExit(5000) -or $proc.ExitCode -ne 0){throw "Tray exit failed code=$($proc.ExitCode)"}
}
"PASS: tray startup, UDP and exit"
