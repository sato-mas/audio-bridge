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
foreach($key in 'q','Q'){
 $p=Start-BridgeTest 'receive --port 49179'
 $line=$p.StandardOutput.ReadLine()
 if($line -notmatch 'Press Q'){throw "Unexpected: $line"}
 $p.StandardInput.Write("x$key")
 $p.StandardInput.Flush()
 Assert-BridgeExit $p
 "PASS: $key without Enter"
}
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
