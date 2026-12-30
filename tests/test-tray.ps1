$ErrorActionPreference="Stop"
$testDir=Join-Path $PWD ("artifacts\tray\"+[guid]::NewGuid().ToString())
New-Item -ItemType Directory -Force $testDir | Out-Null
$testExe=Join-Path $testDir 'TrayTest.exe'
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /define:TRAY_TEST,TEST_PROFILE /reference:System.Security.dll /win32icon:assets\AudioBridge.ico /out:"$testExe" src\*.cs tests\TrayRestart.cs artifacts\Version.cs /reference:System.Web.Extensions.dll
if($LASTEXITCODE){throw "compile"}
$eventName=& $testExe test-event | Out-String
if($eventName.Trim() -notlike 'Local\AudioBridge.Test.Quit.*'){throw 'Tray events are not isolated'}
$profileFile=Join-Path $testDir "AudioBridge\settings.json"
New-Item -ItemType Directory -Force (Split-Path $profileFile) | Out-Null
'{"Port":49184,"BufferMs":20,"Sender":false}' | Set-Content $profileFile -Encoding ascii
& $testExe key status | Out-Host
if($LASTEXITCODE){throw 'key status'}
& $testExe receive --port 49184 2>&1 | Out-Host
if(!$LASTEXITCODE){throw 'unconfigured receiver started'}
& $testExe key generate | Out-Host
if($LASTEXITCODE){throw 'key generate'}
$cfg=Get-Content $profileFile -Raw | ConvertFrom-Json
if(!$cfg.ProtectedKey -or $cfg.Port -ne 49184){throw 'Migration failed'}
$invalid=@('YES','invalid') | & $testExe key set 2>&1 | Out-String
if($LASTEXITCODE -ne 1 -or $invalid -notmatch 'Base64'){throw "Invalid key check failed: $LASTEXITCODE $invalid"}
if((Get-Content $profileFile -Raw | ConvertFrom-Json).ProtectedKey -ne $cfg.ProtectedKey){throw 'Invalid key replaced settings'}
$sample=[byte[]]::new(32)
$rng=[Security.Cryptography.RandomNumberGenerator]::Create()
$rng.GetBytes($sample)
$rng.Dispose()
$encoded=[Convert]::ToBase64String($sample)
$result=@('YES',$encoded) | & $testExe key set 2>&1 | Out-String
if($result.Contains($encoded)){throw 'key set echoed a key'}
if($LASTEXITCODE){throw "key set failed with exit code $LASTEXITCODE - $result"}
$stored=Get-Content $profileFile -Raw | ConvertFrom-Json
if(!$stored.ProtectedKey -or $stored.ProtectedKey -eq $cfg.ProtectedKey){throw 'Key not replaced'}
$status=& $testExe key status | Out-String
if(($status -join '') -notmatch 'Security key: Configured'){throw 'key status failed'}
'PASS: CLI key validation, replacement and status'
$log=Join-Path $testDir 'TrayTest.log'
[IO.File]::WriteAllText($log,'')
function Wait-TrayText([string]$expected) {
 for($i=0;$i -lt 40;$i++){
    if(([IO.File]::ReadAllText($log)).Contains($expected)){return}
    Start-Sleep -Milliseconds 100
 }
 throw "Missing $expected in $([IO.File]::ReadAllText($log))"
}
$proc=Start-Process $testExe -ArgumentList 'receive --port 49184 --tray' -PassThru -WindowStyle Hidden
$null=$proc.Handle
$udp=[Net.Sockets.UdpClient]::new()
try {
 Wait-TrayText 'UDP 49184 (Waiting for audio)'
 Wait-TrayText 'Left click opened statistics without tray menu or taskbar button'
 $udp.Connect('127.0.0.1',49184)
 $packet=[byte[]]::new(972)
 $null=$udp.Send($packet,$packet.Length)
 Start-Sleep -Milliseconds 500
 if([IO.File]::ReadAllText($log).Contains('(Receiving, Encrypted)')){throw 'Invalid packet accepted'}
 $packet[0]=65; $packet[1]=66; $packet[2]=49
 $null=$udp.Send($packet,$packet.Length)
 Start-Sleep -Milliseconds 400
 if([IO.File]::ReadAllText($log).Contains('(Receiving')){throw 'Plaintext accepted'}
 & $testExe test-packet | Out-Host
 Wait-TrayText 'UDP 49184 (Receiving, Encrypted)'
 $second=Start-Process $testExe -PassThru -WindowStyle Hidden
 $null=$second.Handle
 if(!$second.WaitForExit(2500) -or $second.ExitCode -ne 0){throw 'Duplicate launch did not exit'}
 Wait-TrayText 'Settings shown'
 Wait-TrayText 'UDP 49184 (No recent packets)'
 & $testExe test-packet | Out-Host
 Wait-TrayText "(No recent packets)`r`nAudioBridge  RX UDP 49184 (Receiving, Encrypted)"
 if(!$proc.WaitForExit(11000) -or $proc.ExitCode -ne 0){throw 'Tray exit failed'}
} finally {
 $udp.Dispose()
 if(!$proc.HasExited){$proc.Kill()}
}
'PASS: receiver status, packet validation, duplicate launch, settings, recovery and exit'
$multi=Start-Process $testExe -ArgumentList 'receive --port 49184,49185,49186 --tray' -PassThru -WindowStyle Hidden
try {
 Wait-TrayText 'Multi-port tray cycle and direct selection passed'
 Wait-TrayText '0/3 Receiving'
 & $testExe test-packet 49186 | Out-Host
 Wait-TrayText '1/3 Receiving'
 & $testExe test-packet 49184 | Out-Host
 Wait-TrayText '2/3 Receiving'
 & $testExe quit | Out-Host
 if(!$multi.WaitForExit(4500) -or $multi.ExitCode -ne 0){throw 'Multi-port tray quit failed'}
 'PASS: multi-port tray, left-click cycle, direct diagnostics, independent status and quit'
} finally {
 if(!$multi.HasExited){$multi.Kill()}
}
& "$PSScriptRoot\test-quit.ps1" -TestExe $testExe

# Exercise real process replacement without using the user's settings or registry.
New-Item -ItemType File (Join-Path $testDir 'restart.test') | Out-Null
$restart=Start-Process $testExe -ArgumentList 'receive --port 49184,49185,49186 --tray' -PassThru -WindowStyle Hidden
try {
 Wait-TrayText 'Restart dialog Apply 3'
 Wait-TrayText 'Restart dialog OK 2'
 Wait-TrayText 'Restart ready 1'
 if(!$restart.WaitForExit(5000) -or $restart.ExitCode -ne 0){throw 'Original process did not exit cleanly'}
 Start-Sleep -Milliseconds 750
 $lines=Get-Content $log
 $ids=@($lines | Where-Object { $_ -like 'Restart PID *' } | ForEach-Object { [int]($_.Split(' ')[2]) })
 if($ids.Count -ne 3 -or ($ids | Sort-Object -Unique).Count -ne 3 -or $ids[0] -ne $restart.Id -or
    $lines -contains 'Unexpected settings after OK'){throw "Wrong restart sequence: $lines"}
 $saved=Get-Content $profileFile -Raw | ConvertFrom-Json
 if($saved.Port -ne 49184 -or $saved.Port2 -or $saved.Port3){throw 'Deleted port restored'}
 $live=@(Get-Process TrayTest -ErrorAction SilentlyContinue | Where-Object Path -EQ $testExe)
 if($live.Count -ne 1 -or $live[0].Id -ne $ids[2]){throw 'Wrong number of replacement processes'}
 & $testExe test-packet 49184 | Out-Host
 if($LASTEXITCODE){throw 'Replacement receiver unavailable'}
 'PASS: 3 -> 2 Apply reopens settings, 2 -> 1 OK returns to tray, saved ports, new PIDs, encrypted reception'
} finally {
 & $testExe quit | Out-Host
 foreach($p in @(Get-Process TrayTest -ErrorAction SilentlyContinue | Where-Object Path -EQ $testExe)){
    if(!$p.WaitForExit(4000)){ $p.Kill(); throw 'Restart test failed to stop' }
 }
}
