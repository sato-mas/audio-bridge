$ErrorActionPreference='Stop'
$source=Get-Content "$PSScriptRoot/../tools/AudioBridge-Firewall.ps1" -Raw
# Run only argument binding, port validation, saved setting checks and
# receiver rule creation/verification. No elevation, files or NetSecurity calls.
function Get-Section([string]$Start,[string]$End) {
    $a=$source.IndexOf($Start)
    $b=$source.IndexOf($End,$a)
    if ($a -lt 0 -or $b -le $a) { throw "Missing test section $Start" }
    $source.Substring($a,$b-$a)
}
$scriptText=Get-Section '[CmdletBinding(' '$principal ='
$scriptText+='if ($cfg) {' + (Get-Section '$savedPorts=@' '$running=@')
$scriptText+=Get-Section 'if (!$Role)' 'if ($profiles.NetworkCategory'
$scriptText+='}' + [Environment]::NewLine
$scriptText+=Get-Section 'if ($change.Created) {' 'foreach ($item in $old)'
$scriptText+='if ($change.Created) {' + (Get-Section '$added=@' 'if ($after |')
$check=[scriptblock]::Create($scriptText)
$exe=@{FullName='C:\Apps\AudioBridge.exe'}
$change=@{Created='mock'}
$cfg=$null
function New-NetFirewallRule($Name,$DisplayName,$Profile,$Direction,$Action,$Program,$Protocol,[string[]]$LocalPort,$RemoteAddress,$EdgeTraversalPolicy) {
    if ($LocalPort.Count -ne $expected.Count -or ($LocalPort -join ',') -ne ($expected -join ',') -or
        $DisplayName -ne "AudioBridge Private UDP $($expected -join ',')" -or
        $Direction -ne 'Inbound' -or $Action -ne 'Allow' -or $EdgeTraversalPolicy -ne 'Block' -or
        ($RemoteAddress -join ',') -ne '192.168.1.10,192.168.1.11') { throw 'Unexpected rule' }
    $after.Add(@{Name=$Name;Profile=$Profile;Protocol=$Protocol;Program=$Program;Port=$reported;From=$RemoteAddress -join ','})
}
function Invoke-Check($Expected,$Reported,$Values,$Failure='') {
    $after=[Collections.ArrayList]::new()
    $params=@{Role='Receiver';SenderIP='192.168.1.10','192.168.1.11';Apply=$true}
    if ($null -ne $Values) { $params.Port=$Values }
    try { & $check @params }
    catch { if ($Failure -and $_.Exception.Message -like "$Failure*") { return }; throw }
    if ($Failure -or $after.Count -ne 1) { throw "Unexpected result for $Values ($Failure)" }
}
Invoke-Check 5000 '5000' $null
Invoke-Check @(1,65535) '65535,1' @(65535,1)
$cfg=@{Sender=$false;Port=5001}
Invoke-Check 5001 '5001' $null
Invoke-Check @(5000,5001,5002) '5000-5002' @(5002,5001,5000)
Invoke-Check @(5000,5001,5010) '5010,5000-5001' '5000, 5001,5010'
Invoke-Check @(5000,5001) '5000-5002' @(5000,5001) 'Receiver rule verification failed'
Invoke-Check @(5000,5001) '5000' @(5000,5001) 'Receiver rule verification failed'
Invoke-Check 0 '' 5000 'Match the saved role'
Invoke-Check 0 '' '5001,5001' 'Duplicate'
Invoke-Check 0 '' '1,2,3,4' 'Specify one to three'
foreach ($bad in '0','65536','-1','5001,','Any','5000-5002','1.5') { Invoke-Check 0 '' $bad 'Invalid UDP' }
$cfg.Sender=$true
Invoke-Check 0 '' 5001 'Match the saved role'
$cfg=@{Sender=$false;Port=5002;Port2=5000;Port3=5001}
Invoke-Check @(5000,5001,5002) '5000-5002' $null
Invoke-Check @(5000,5001,5002) '5000-5002' @(5001,5002,5000)
Invoke-Check 0 '' @(5000,5002) 'Match the saved role'
Invoke-Check 0 '' @(5001,5002) 'Match the saved role'
$cfg.Port3=0
Invoke-Check @(5000,5002) '5000,5002' $null
Invoke-Check @(5000,5001,5002) '5000-5002' @(5000,5001,5002)
"PASS: Firewall UDP port lists and rule verification (PowerShell $($PSVersionTable.PSVersion))"
