#Requires -Version 5.1


<#
.SYNOPSIS
  Audit and manage Windows Firewall inbound allow rules for AudioBridge.
.DESCRIPTION
  Run as administrator on each PC except when viewing help.
  With no arguments, report network and firewall settings without changes.
  Role changes affect matching local rules across all AudioBridge.exe paths.
  Check the audit first. Match the saved role and include all active saved ports.
.PARAMETER Help
  Show this help without reading or changing firewall settings.
.PARAMETER Role
  Sender disables matching inbound allows. Receiver also creates a Private
  UDP allow rule limited to the receiver executable, ports and sender addresses.
.PARAMETER SenderIP
  One or more private LAN IPv4 addresses. Required when applying Receiver.
  Supply the full list each time. The new list replaces the previous one.
.PARAMETER Port
  One to three distinct receiver UDP ports (1-65535), separated by commas.
  Every listed sender can reach every listed port. Supply the full list each time.
  Defaults to all active saved ports or 5000. Sender accepts just one port.
.PARAMETER ExePath
  Receiver executable path. Defaults to the running AudioBridge.exe or
  AudioBridge.exe next to this script.
.PARAMETER Apply
  Apply a role change or permanently delete rules selected by -Remove.
  Role changes save a restore JSON file under LOCALAPPDATA and print its path.
.PARAMETER Restore
  Immediately undo a role change using its JSON file on the same PC.
  Does not require -Apply and cannot recover permanently deleted rules.
.PARAMETER Remove
  Preview local inbound allows for all AudioBridge.exe paths and legacy
  AudioBridge UDP port rules, including disabled rules. Add -Apply to delete
  them permanently. The executable and settings are not required.
.EXAMPLE
  .\AudioBridge-Firewall.ps1
  Audit only.
.EXAMPLE
  .\AudioBridge-Firewall.ps1 -Role Sender -Apply
  Disable matching inbound allows on the sender.
.EXAMPLE
  .\AudioBridge-Firewall.ps1 -Role Receiver -SenderIP 192.168.1.10 -Port 5000 -Apply
  Allow the sender on a Private network.
.EXAMPLE
  .\AudioBridge-Firewall.ps1 -Role Receiver -SenderIP 192.168.1.10,192.168.1.11,192.168.1.12 -Port 5000 -Apply
  Allow multiple senders in a single Private UDP rule. Use one sender at a time.
.EXAMPLE
  .\AudioBridge-Firewall.ps1 -Role Receiver -SenderIP 192.168.1.10,192.168.1.11 -Port 5000,5001,5002 -Apply
  Allow either sender on any of three ports. Run one receiver per port.
.EXAMPLE
  .\AudioBridge-Firewall.ps1 -Restore 'path-to-backup.json'
  Undo a previous role change using the printed restore path.
.EXAMPLE
  .\AudioBridge-Firewall.ps1 -Remove
  Preview uninstall cleanup.
.EXAMPLE
  .\AudioBridge-Firewall.ps1 -Remove -Apply
  Permanently delete the matching rules without another prompt.
#>
[CmdletBinding(DefaultParameterSetName='Review')]
param(
    [Parameter(Mandatory,ParameterSetName='Help')][switch]$Help,
    [Parameter(ParameterSetName='Review')][ValidateSet('Sender','Receiver')][string]$Role,
    [Parameter(ParameterSetName='Review')][string[]]$SenderIP,
    [Parameter(ParameterSetName='Review')][string[]]$Port='5000',
    [Parameter(ParameterSetName='Review')][string]$ExePath,
    [Parameter(ParameterSetName='Review')][Parameter(ParameterSetName='Remove')][switch]$Apply,
    [Parameter(Mandatory,ParameterSetName='Remove')][switch]$Remove,
    [Parameter(Mandatory,ParameterSetName='Restore')][string]$Restore
)
$ErrorActionPreference='Stop'
if ($PSCmdlet.ParameterSetName -eq 'Help') {
    Get-Help -Name $PSCommandPath -Detailed
    return
}
function Get-BridgePorts([string[]]$Values) {
    $parts=@($Values -split ',')
    if (!$parts.Count -or $parts.Count -gt 3) { throw 'Specify one to three UDP ports.' }
    $numbers=foreach ($part in $parts) {
        if ($part.Trim() -notmatch '^[0-9]{1,5}$' -or [int]$part -lt 1 -or [int]$part -gt 65535) {
            throw "Invalid UDP port '$part'. Use 1-65535."
        }
        [int]$part
    }
    $unique=@($numbers | Sort-Object -Unique)
    if ($unique.Count -ne $parts.Count) { throw 'Duplicate UDP port.' }
    if ($Role -eq 'Sender' -and $unique.Count -ne 1) { throw 'Sender requires one port.' }
    $unique
}
function Test-BridgePorts([string]$Actual,[int[]]$Expected) {
    # Windows can return adjacent ports as a range, in any order.
    $seen=@()
    foreach ($entry in ($Actual -split ',')) {
        if ($entry -notmatch '^([0-9]{1,5})(?:-([0-9]{1,5}))?$') { return $false }
        $first=[int]$Matches[1]
        $last=if ($Matches[2]) { [int]$Matches[2] } else { $first }
        if ($last -lt $first -or $last-$first -ge $Expected.Count) { return $false }
        $seen+=$first..$last
    }
    return (($seen | Sort-Object -Unique) -join ',') -eq ($Expected -join ',')
}
$principal = [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent())
if (!$principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Run PowerShell as administrator to audit or manage firewall rules. Use -Help for usage.'
}
$prefix='AudioBridge.PrivateReceiver.'
function Get-BridgeAllows {
    param([string]$Store)
    # Include custom display names for application rules and the old port-only rule.
    $rules = Get-NetFirewallRule -PolicyStore $Store -Direction Inbound -Action Allow
    $paths = @{}
    Get-NetFirewallApplicationFilter -PolicyStore $Store | Where-Object Program -Like '*\AudioBridge.exe' |
        Get-NetFirewallRule | ForEach-Object { $paths[$_.InstanceID]=$true }
    foreach ($r in $rules) {
        if (!$paths[$r.InstanceID] -and $r.DisplayName -notlike '*AudioBridge*') { continue }
        $pf=$r | Get-NetFirewallPortFilter
        $app=($r | Get-NetFirewallApplicationFilter).Program
        $legacy=($app -eq 'Any' -and $pf.Protocol -eq 'UDP' -and
            $r.DisplayName -eq "AudioBridge UDP $($pf.LocalPort)" -and "$($pf.LocalPort)" -match '^\d+$')
        [pscustomobject]@{
            Name=$r.Name; Label=$r.DisplayName; Enabled="$($r.Enabled)"; Profile="$($r.Profile)"
            Program=$app; Protocol=$pf.Protocol; Port=$pf.LocalPort -join ','
            From=($r | Get-NetFirewallAddressFilter).RemoteAddress -join ','
            Managed=($app -like '*\AudioBridge.exe' -or $legacy)
        }
    }
}
function Undo-BridgeChange($Backup) {
    if ($Backup.Computer -ne $env:COMPUTERNAME) { throw 'This backup belongs to another computer.' }
    $local=@(Get-BridgeAllows PersistentStore | Where-Object Managed)
    foreach ($item in $local) {
        if ($item.Name -in $Backup.Disabled) {
            Get-NetFirewallRule -Name $item.Name -PolicyStore PersistentStore | Where-Object Name -EQ $item.Name | Enable-NetFirewallRule
        }
        if ($item.Name -eq $Backup.Created -and $item.Name -like "$prefix*") {
            Get-NetFirewallRule -Name $item.Name -PolicyStore PersistentStore | Where-Object Name -EQ $item.Name | Remove-NetFirewallRule
        }
    }
}
if ($PSCmdlet.ParameterSetName -eq 'Remove') {
    if (!$Remove) { throw 'Specify -Remove to select uninstall cleanup.' }
    $targets=@(Get-BridgeAllows PersistentStore | Where-Object Managed)
    if (!$targets.Count) { Write-Output 'No local AudioBridge inbound allow rules found.'; return }
    $targets | Format-List Name,Label,Enabled,Profile,Program,Protocol,Port,From
    if (!$Apply) {
        Write-Output "Preview only. Run with -Remove -Apply to permanently delete $($targets.Count) rule(s)."
        return
    }
    foreach ($item in $targets) {
        Get-NetFirewallRule -PolicyStore PersistentStore -Name $item.Name |
            Where-Object { $_.Name -eq $item.Name -and $_.Direction -eq 'Inbound' -and $_.Action -eq 'Allow' } |
            Remove-NetFirewallRule -Confirm:$false
    }
    $remaining=@(Get-BridgeAllows PersistentStore | Where-Object Managed)
    if ($remaining.Count) {
        $remaining | Format-List
        throw 'Some local AudioBridge inbound allow rules remain. Review and retry cleanup.'
    }
    Write-Output "Removed $($targets.Count) local AudioBridge inbound allow rule(s)."
    return
}
if ($Restore) {
    Undo-BridgeChange (Get-Content -LiteralPath $Restore -Raw | ConvertFrom-Json)
    Get-BridgeAllows ActiveStore | Format-List
    return
}
$profiles=@(Get-NetConnectionProfile)
$profiles | Format-Table InterfaceAlias,NetworkCategory,IPv4Connectivity
Get-NetIPAddress -AddressFamily IPv4 | Where-Object InterfaceIndex -In $profiles.InterfaceIndex |
    Format-Table InterfaceAlias,IPAddress,PrefixLength
Get-NetFirewallProfile -PolicyStore ActiveStore | Format-Table Name,Enabled,DefaultInboundAction,DefaultOutboundAction
$cfg=$null
$settings=Join-Path $env:LOCALAPPDATA 'AudioBridge\settings.json'
if (Test-Path -LiteralPath $settings) {
    $cfg=Get-Content -LiteralPath $settings -Raw -Encoding UTF8 | ConvertFrom-Json
    $cfg | Format-List Sender,Host,Port,Port2,Port3
    $savedPorts=@($cfg.Port)
    if (!$cfg.Sender) {
        foreach ($extra in $cfg.Port2,$cfg.Port3) {
            if ($null -ne $extra -and $extra -ne 0) { $savedPorts+=$extra }
        }
    }
    $savedRole=if ($cfg.Sender) { 'Sender' } else { 'Receiver' }
    if ($Apply -and $Role -and $Role -ne $savedRole) {
        throw @"
Firewall role mismatch.

Saved role     : $savedRole
Specified role : $Role

Use -Role $savedRole or change the mode in AudioBridge Settings first.
No firewall rules were changed.
"@
    }
    if (!$PSBoundParameters.ContainsKey('Port')) { $Port=$savedPorts }
}
$ports=@(Get-BridgePorts $Port)
$running=@(Get-Process -Name AudioBridge -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Path -Unique)
$running
$current=@(Get-BridgeAllows ActiveStore)
$current | Format-List
if (!$Apply) { Write-Output 'Audit only. No changes made.'; return }
if (!$Role) { throw 'Specify -Role Sender or -Role Receiver.' }
if ($cfg) {
    $missingPorts=@($savedPorts | Where-Object { $_ -notin $ports })
    if ($missingPorts.Count) {
        $hint=if ($cfg.Sender) {
            'Omit -Port to use the saved destination port, or change it in AudioBridge Settings first.'
        } else {
            'Change the receiver ports in AudioBridge Settings first, or include all saved receiver ports.'
        }
        throw @"
Firewall port mismatch.

Saved $($savedRole.ToLowerInvariant()) ports : $($savedPorts -join ',')
Specified ports      : $($ports -join ',')
Missing ports        : $($missingPorts -join ',')

$hint
No firewall rules were changed.
"@
    }
}
if ($Role -eq 'Receiver') {
    if ($profiles.NetworkCategory -notcontains 'Private') { throw 'No active Private network.' }
    if (!$SenderIP.Count) { throw 'Specify at least one sender LAN IPv4 address with -SenderIP.' }
    $localIPs=(Get-NetIPAddress -AddressFamily IPv4).IPAddress
    foreach ($ip in $SenderIP) {
        $parsed=$null
        if ($ip -notmatch '^(10\.|192\.168\.|172\.(1[6-9]|2[0-9]|3[01])\.)' -or
            ![ipaddress]::TryParse($ip,[ref]$parsed) -or $parsed.IPAddressToString -ne $ip -or
            $ip -in $localIPs) {
            throw "Invalid sender address '$ip'. Use another PC's private LAN IPv4 address."
        }
    }
    $SenderIP=@($SenderIP | Sort-Object -Unique)
    if (!$ExePath) {
        if ($running.Count -eq 1) { $ExePath=$running[0] }
        else { $ExePath=Join-Path $PSScriptRoot 'AudioBridge.exe' }
    }
    $exe=Get-Item -LiteralPath $ExePath
    if ($exe.Name -ne 'AudioBridge.exe' -or $exe.PSIsContainer -or $running.Count -gt 1 -or
        ($running.Count -eq 1 -and $running[0] -ne $exe.FullName)) { throw 'Check the receiver EXE path.' }
}
$old=@(Get-BridgeAllows PersistentStore | Where-Object { $_.Managed -and $_.Enabled -eq 'True' })
$change=[pscustomobject]@{Computer=$env:COMPUTERNAME;Disabled=@($old | ForEach-Object Name);Created=$null}
if ($Role -eq 'Receiver') { $change.Created=$prefix+[guid]::NewGuid().ToString() }
$backupPath=Join-Path $env:LOCALAPPDATA ("AudioBridge-Firewall-"+[guid]::NewGuid()+'.json')
$change | ConvertTo-Json | Set-Content -LiteralPath $backupPath -Encoding UTF8
Write-Output "Restore file: $backupPath"
try {
    if ($change.Created) {
        New-NetFirewallRule -Name $change.Created -DisplayName "AudioBridge Private UDP $($ports -join ',')" -Profile Private -Direction Inbound -Action Allow -Program $exe.FullName -Protocol UDP -LocalPort ([string[]]$ports) -RemoteAddress $SenderIP -EdgeTraversalPolicy Block | Out-Null
    }
    foreach ($item in $old) {
        Get-NetFirewallRule -Name $item.Name -PolicyStore PersistentStore | Where-Object Name -EQ $item.Name | Disable-NetFirewallRule
    }
    $after=@(Get-BridgeAllows ActiveStore | Where-Object Enabled -EQ 'True')
    $after | Format-List
    if ($change.Created) {
        $added=@($after | Where-Object Name -EQ $change.Created)
        if ($added.Count -ne 1 -or $added[0].Profile -ne 'Private' -or $added[0].Protocol -ne 'UDP' -or
            !(Test-BridgePorts $added[0].Port $ports) -or $added[0].Program -ne $exe.FullName -or
            (($added[0].From -split ',' | Sort-Object -Unique) -join ',') -ne ($SenderIP -join ',')) {
            throw 'Receiver rule verification failed.'
        }
    }
    if ($after | Where-Object { $_.Name -in $change.Disabled }) { throw 'Old rules still active.' }
    if ($after | Where-Object { $_.Name -ne $change.Created }) { Write-Warning 'Review additional rules listed above.' }
    Write-Output 'Verified AudioBridge inbound rule changes.'
} catch {
    Undo-BridgeChange $change
    throw
}
