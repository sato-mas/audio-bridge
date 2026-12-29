$ErrorActionPreference="Stop"
$testDir=Join-Path $PWD ("artifacts\tray\"+[guid]::NewGuid().ToString())
New-Item -ItemType Directory -Force $testDir | Out-Null
$testExe=Join-Path $testDir 'TrayTest.exe'
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /define:TRAY_TEST,TEST_PROFILE /reference:System.Security.dll /win32icon:assets\AudioBridge.ico /out:"$testExe" src\*.cs artifacts\Version.cs /reference:System.Web.Extensions.dll
if($LASTEXITCODE){throw "compile"}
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
& "$PSScriptRoot\test-quit.ps1" -TestExe $testExe
