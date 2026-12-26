& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /define:TRAY_TEST /win32icon:assets\AudioBridge.ico /out:artifacts\TrayTest.exe src\*.cs artifacts\Version.cs /reference:System.Web.Extensions.dll
$ErrorActionPreference="Stop"
if($LASTEXITCODE){throw "compile"}
$log=Join-Path $PWD 'artifacts\TrayTest.log'
[IO.File]::WriteAllText($log,'')
function Wait-TrayText([string]$expected) {
 for($i=0;$i -lt 40;$i++){
    if(([IO.File]::ReadAllText($log)).Contains($expected)){return}
    Start-Sleep -Milliseconds 100
 }
 throw "Missing $expected in $([IO.File]::ReadAllText($log))"
}
$proc=Start-Process .\artifacts\TrayTest.exe -ArgumentList 'receive --port 49184 --tray' -PassThru -WindowStyle Hidden
$null=$proc.Handle
$udp=[Net.Sockets.UdpClient]::new()
try {
 Wait-TrayText 'UDP 49184 (Waiting for audio)'
 $udp.Connect('127.0.0.1',49184)
 $packet=[byte[]]::new(972)
 $null=$udp.Send($packet,$packet.Length)
 Start-Sleep -Milliseconds 500
 if([IO.File]::ReadAllText($log).Contains('(Receiving)')){throw 'Invalid packet accepted'}
 $packet[0]=65; $packet[1]=66; $packet[2]=49
 $null=$udp.Send($packet,$packet.Length)
 Wait-TrayText 'UDP 49184 (Receiving)'
 $second=Start-Process .\artifacts\TrayTest.exe -PassThru -WindowStyle Hidden
 $null=$second.Handle
 if(!$second.WaitForExit(2500) -or $second.ExitCode -ne 0){throw 'Duplicate launch did not exit'}
 Wait-TrayText 'Settings shown'
 Wait-TrayText 'UDP 49184 (No recent packets)'
 $packet[8]=1
 $null=$udp.Send($packet,$packet.Length)
 Wait-TrayText "(No recent packets)`r`nAudioBridge  Receive on UDP 49184 (Receiving)"
 if(!$proc.WaitForExit(11000) -or $proc.ExitCode -ne 0){throw 'Tray exit failed'}
} finally {
 $udp.Dispose()
 if(!$proc.HasExited){$proc.Kill()}
}
'PASS: receiver status, packet validation, duplicate launch, settings, recovery and exit'
