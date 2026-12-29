param([Parameter(Mandatory)][string]$TestExe)
$ErrorActionPreference='Stop'
if(Get-Process AudioBridge -ErrorAction SilentlyContinue){throw 'Close existing instances before testing.'}
function Start-BridgeTest([string]$arguments) {
 $p=[Diagnostics.Process]::new()
 $p.StartInfo.FileName=$TestExe
 $p.StartInfo.Arguments=$arguments
 $p.StartInfo.UseShellExecute=$false
 $p.StartInfo.CreateNoWindow=$true
 $p.StartInfo.RedirectStandardInput=$true
 $p.StartInfo.RedirectStandardOutput=$true
 $p.StartInfo.RedirectStandardError=$true
 $null=$p.Start()
 $p
}
function Assert-BridgeExit($p){
 if(!$p.WaitForExit(4500)){throw "Timeout: $($p.Id)"}
 if($p.ExitCode){throw $p.StandardError.ReadToEnd()}
}
foreach($buffer in '','--buffer-ms auto','--buffer-ms 20'){
 $key=if($buffer){'Q'}else{'q'}
 $arguments="receive --port 49179 $buffer --stats"
 $p=Start-BridgeTest $arguments
 $line=$p.StandardOutput.ReadLine()
 if($line -notmatch 'Press Q'){throw "Unexpected: $line"}
 $read=$p.StandardOutput.ReadToEndAsync()
 Start-Sleep -Milliseconds 1600
 $p.StandardInput.Write("x$key")
 $p.StandardInput.Flush()
 Assert-BridgeExit $p
 if($read.Result -notmatch 'RX packets=' -or ($read.Result -match 'auto=20ms') -ne ($buffer -ne '--buffer-ms 20')){
   throw "Unexpected receiver mode for $arguments"
 }
 "PASS: $arguments, $key without Enter"
}
$peer=[Net.Sockets.UdpClient]::new([Net.IPEndPoint]::new([Net.IPAddress]::Loopback,0))
try {
 $sender=Start-BridgeTest "send --host 127.0.0.1 --port $($peer.Client.LocalEndPoint.Port)"
 try {
    if(!$peer.Client.Poll(4000000,[Net.Sockets.SelectMode]::SelectRead)){throw 'Sender did not start'}
    $sender.StandardInput.Write('q')
    $sender.StandardInput.Flush()
    Assert-BridgeExit $sender
    'PASS: CLI sender exits while waiting for receiver'
 } finally { if(!$sender.HasExited){$sender.Kill()} }
} finally { $peer.Dispose() }
$a=Start-BridgeTest 'receive --port 49179 --tray'
$b=Start-BridgeTest 'receive --port 49180'
for($i=0;$i -lt 50;$i++){
 $ports=[Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveUdpListeners().Port
 if(49179 -in $ports -and 49180 -in $ports){break}
 Start-Sleep -Milliseconds 100
}
$c=Start-BridgeTest 'quit'
Assert-BridgeExit $c
Assert-BridgeExit $a
Assert-BridgeExit $b
if($i -eq 50){throw 'Missing UDP listeners'}
"PASS: CLI and tray quit"
$d=Start-BridgeTest 'quit'
Assert-BridgeExit $d
$d.StandardOutput.ReadToEnd()
