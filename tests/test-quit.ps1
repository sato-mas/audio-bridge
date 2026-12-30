param([Parameter(Mandatory)][string]$TestExe)
$ErrorActionPreference='Stop'
$eventName=& $TestExe test-event | Out-String
if($eventName.Trim() -notlike 'Local\AudioBridge.Test.Quit.*'){throw 'Expected an isolated TEST_PROFILE build.'}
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
function Assert-BridgeRejected($arguments,$message) {
 $p=Start-BridgeTest $arguments
 try {
    if(!$p.WaitForExit(3500) -or $p.ExitCode -ne 1 -or $p.StandardError.ReadToEnd() -notmatch $message){
       throw "Expected rejection: $arguments"
    }
 } finally { if(!$p.HasExited){$p.Kill()} }
}
Assert-BridgeRejected 'receive --port 49179,49179' 'Duplicate'
Assert-BridgeRejected 'receive --port 49179,49180,49181,49182' 'up to three'
Assert-BridgeRejected 'receive --port 49179,65536' '65535'
Assert-BridgeRejected 'receive --port 49179,' '65535'
Assert-BridgeRejected 'send --host 127.0.0.1 --port 49179,49180' 'one sender port'
$busy=[Net.Sockets.UdpClient]::new(49180)
try { Assert-BridgeRejected 'receive --port 49179,49180' '49180.*Cannot bind' }
finally { $busy.Dispose() }
foreach($count in 2,3){
 $list=@(49181,49179,49180)[0..($count-1)]
 $p=Start-BridgeTest "receive --port $($list -join ',') --stats"
 try {
    $ready=0
    $startup=''
    $timer=[Diagnostics.Stopwatch]::StartNew()
    while($ready -lt $count){
       $line=$p.StandardOutput.ReadLineAsync()
       if(!$line.Wait(5000) -or $null -eq $line.Result -or $timer.ElapsedMilliseconds -gt 8000){
          throw "Receiver startup failed: $startup"
       }
       $startup+=$line.Result+"`n"
       if($line.Result -match '\] Render '){$ready++}
    }
    $output=$p.StandardOutput.ReadToEndAsync()
    foreach($port in $list){
       & $TestExe test-packet $port | Out-Host
       if($LASTEXITCODE){throw "No handshake for port $port"}
    }
    Start-Sleep -Milliseconds 1300
    $p.StandardInput.Write('q')
    $p.StandardInput.Flush()
    Assert-BridgeExit $p
    $log=$startup+$output.Result
    $groups=@()
    for($i=0;$i -lt $count;$i++){
       $n=$i+1
       $prefix=[regex]::Escape("[RX $n UDP $($list[$i])] ")
       if($log -notmatch "${prefix}RX packets=[1-9]" -or
          $log -notmatch "${prefix}Mixer: AudioBridge $n .*group=([0-9a-f-]+), icon=$n"){
          throw "Unexpected multi-port output: $log"
       }
       $groups+=$Matches[1]
    }
    if(@($groups | Sort-Object -Unique).Count -ne $count){throw 'Shared mixer group'}
    "PASS: $count receiver ports, encrypted packets, mixer groups, names, icon paths and Q"
 } finally { if(!$p.HasExited){$p.Kill()} }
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
