#Requires -Version 5.1

<#
.SYNOPSIS
  Sample one running AudioBridge process and summarize resource trends.
.DESCRIPTION
  Run as the same user as AudioBridge. Each sample is saved immediately.
  The filename includes the initial mode and executable version. Each row
  records Mode, ModeSource and AudioBridgeVersion. CLI arguments take priority.
  Tray mode is inferred from saved settings, not current packet activity.
  With --tray, a settings save after launch supersedes the initial command.
  Earlier CSV files without these fields can still be summarized.
  Ctrl+C stops sampling. Use -Report to summarize a partial or finished CSV.
  Compare equivalent workloads at the start, middle and end of the run.
  PrivateMiB tracks private committed memory. WorkingSetMiB tracks resident
  memory, including shared pages. CpuPercent is averaged over each interval
  across logical processors. GDI and USER count Windows graphics and UI objects.
  For a UI check, repeatedly open and close Settings, then let the app idle.
  Rising counts are a reason to investigate, not proof of a leak.
.PARAMETER ProcessId
  Select an AudioBridge PID when multiple instances are running.
.PARAMETER DurationHours
  Measurement duration in hours (default 8). Fractional hours are allowed.
.PARAMETER IntervalSeconds
  Seconds between samples (default 30).
.PARAMETER WarmupMinutes
  Exclude this many initial minutes from the summary only (default 5).
.PARAMETER OutputDirectory
  Destination for new CSV files. Defaults to LOCALAPPDATA\AudioBridge-Monitor.
.PARAMETER Report
  Summarize an existing measurement CSV without contacting AudioBridge.
.EXAMPLE
  .\Measure-AudioBridge.ps1
.EXAMPLE
  .\Measure-AudioBridge.ps1 -ProcessId 1234 -DurationHours 0.25 -IntervalSeconds 5 -WarmupMinutes 1
.EXAMPLE
  .\Measure-AudioBridge.ps1 -Report .\run.csv -WarmupMinutes 0
#>
[CmdletBinding(DefaultParameterSetName='Measure')]
param(
    [Parameter(ParameterSetName='Measure')][ValidateRange(1,2147483647)][int]$ProcessId,
    [Parameter(ParameterSetName='Measure')][ValidateRange(0.0001,168)][double]$DurationHours=8,
    [Parameter(ParameterSetName='Measure')][ValidateRange(1,3600)][int]$IntervalSeconds=30,
    [Parameter(ParameterSetName='Measure')][string]$OutputDirectory=(Join-Path $env:LOCALAPPDATA 'AudioBridge-Monitor'),
    [Parameter(Mandatory,ParameterSetName='Report')][string]$Report,
    [ValidateRange(0,10080)][double]$WarmupMinutes=5
)
$ErrorActionPreference='Stop'

function Get-BridgeLaunch($Process) {
    try {
        $line=(Get-CimInstance -ClassName Win32_Process -Filter "ProcessId=$($Process.Id)" -Property CommandLine -ErrorAction Stop).CommandLine
    } catch { return 'Unknown' }
    if (!$line -or $line -notmatch '^\s*(?:"[^"]+"|.*?AudioBridge\.exe)(?:\s+(.*))?\s*$') { return 'Unknown' }
    $arguments=$Matches[1]
    if ([string]::IsNullOrWhiteSpace($arguments)) { return 'Tray' }
    if ($arguments -notmatch '^"?(send|receive)"?(?:\s|$)') { return 'Other' }
    $mode=if ($Matches[1] -eq 'send') { 'Sender' } else { 'Receiver' }
    if ($arguments -match '(?:^|\s)"?--tray"?(?:\s|$)') { return "Tray$mode" }
    return $mode
}

function Get-BridgeMode($Launch,$Started,$SettingsPath) {
    if ($Launch -in 'Sender','Receiver') { return $Launch,'CLI' }
    if ($Launch -eq 'Other') { return 'Unknown','Unknown' }
    if ($Launch -in 'TraySender','TrayReceiver') {
        $saved=Get-Item -LiteralPath $SettingsPath -ErrorAction SilentlyContinue
        if (!$saved -or $saved.LastWriteTimeUtc -le $Started) { return $Launch.Substring(4),'CLI' }
    }
    try {
        $sender=(Get-Content -LiteralPath $SettingsPath -Raw -Encoding UTF8 -ErrorAction Stop | ConvertFrom-Json -ErrorAction Stop).Sender
        if ($sender -is [bool]) {
            $mode=if ($sender) { 'Sender' } else { 'Receiver' }
            $source=if ($Launch -eq 'Unknown') { 'SettingsFallback' } else { 'Settings' }
            return $mode,$source
        }
    } catch { }
    return 'Unknown','Unknown'
}

function Get-Median($Values) {
    $sorted=@($Values | Sort-Object)
    $mid=[int][math]::Floor($sorted.Count/2)
    if ($sorted.Count % 2) { return $sorted[$mid] }
    return ($sorted[$mid-1]+$sorted[$mid])/2
}

function Show-ResourceReport([string]$Path) {
    $metrics='PrivateMiB','WorkingSetMiB','Handles','Threads','GDI','USER','CpuPercent'
    $samples=@(Import-Csv -LiteralPath $Path)
    if (!$samples.Count) { throw 'The CSV contains no samples.' }
    foreach ($name in @('ProcessId','Timestamp','ElapsedSec') + $metrics) {
        if ($name -notin $samples[0].PSObject.Properties.Name) { throw "Missing CSV column: $name" }
    }
    $rows=@(foreach ($sample in $samples) {
        if ($sample.ProcessId -ne $samples[0].ProcessId) { throw 'Expected a single process per report.' }
        if ([double]$sample.ElapsedSec -ge 60*$WarmupMinutes) { $sample }
    })
    if (!$rows.Count) {
        Write-Warning 'No samples after warmup. Try -Report with -WarmupMinutes 0.'
        return
    }
    $n=$rows.Count
    $window=[math]::Max(1,[int][math]::Floor($n/10))
    if ('Mode' -in $samples[0].PSObject.Properties.Name) {
        $modes=@($samples | Select-Object -ExpandProperty Mode -Unique)
        Write-Host "AudioBridge $($samples[0].AudioBridgeVersion) | Mode: $($modes -join ', ') | Source: $(($samples.ModeSource | Sort-Object -Unique) -join ', ')"
        if ($modes.Count -gt 1) { Write-Warning 'Mode changed during measurement. Summary combines all modes.' }
    }
    Write-Host "PID $($rows[0].ProcessId) | $n samples after warmup | $($rows[0].Timestamp) to $($rows[-1].Timestamp)"
    Write-Host "Start / Middle / End are medians of $window samples each. Delta = End - Start."
    if ($n -lt 30) { Write-Warning 'Short run. Collect more samples before assessing trends.' }
    foreach ($metric in $metrics) {
        $values=@(foreach ($row in $rows) {
            if ($row.$metric -ne '' -and $null -ne $row.$metric) { [double]$row.$metric }
        })
        # The first sample has no CPU interval. Keep unavailable counters blank.
        $expected=$n
        if ($metric -eq 'CpuPercent' -and [string]::IsNullOrEmpty($rows[0].CpuPercent)) { $expected-- }
        if (!$values.Count -or $values.Count -ne $expected) {
            Write-Warning "$metric unavailable for one or more samples."
            continue
        }
        $middle=[int][math]::Floor(($values.Count-$window)/2)
        $first=Get-Median $values[0..($window-1)]
        $last=Get-Median $values[(-$window)..(-1)]
        [pscustomobject]@{
            Metric=$metric
            Start=$first
            Middle=Get-Median $values[$middle..($middle+$window-1)]
            End=$last
            Delta=[math]::Round($last-$first,3)
            Peak=($values | Measure-Object -Maximum).Maximum
        }
    }
}

if ($Report) { Show-ResourceReport $Report; return }
if ($WarmupMinutes -ge $DurationHours*60) { throw 'Warmup must be shorter than the run. Use -WarmupMinutes 0 for a short test.' }
$session=[Diagnostics.Process]::GetCurrentProcess().SessionId
$targets=@(Get-Process -Name AudioBridge -ErrorAction SilentlyContinue |
    Where-Object { $_.SessionId -eq $session -and (!$ProcessId -or $_.Id -eq $ProcessId) })
if (!$targets.Count) { throw 'No matching AudioBridge process in this session. Start AudioBridge first.' }
if ($targets.Count -ne 1) { throw "Specify -ProcessId. Available PIDs: $($targets.Id -join ', ')" }
$target=$targets[0]

if (!('AudioBridgeMonitor.Gui' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
namespace AudioBridgeMonitor {
    public static class Gui {
        [DllImport("user32.dll", SetLastError=true)]
        static extern uint GetGuiResources(IntPtr process, uint flags);
        [DllImport("kernel32.dll")]
        static extern void SetLastError(uint error);
        public static uint? Read(IntPtr process, uint flags) {
            SetLastError(0);
            uint value = GetGuiResources(process, flags);
            if (value == 0 && Marshal.GetLastWin32Error() != 0) return null;
            return value;
        }
    }
}
'@
}

try {
    # Hold the original process handle. Never splice a restarted process into this run.
    $handle=$target.Handle
    $started=$target.StartTime.ToUniversalTime()
    $version='Unknown'
    try {
        $info=$target.MainModule.FileVersionInfo
        if ($info.ProductVersion -cmatch '^\d+\.\d+\.\d+-(dev|rc)\.\d+$') {
            $version='v'+$info.ProductVersion
        } elseif ($info.FileVersion) {
            $version='v{0}.{1}.{2}' -f $info.FileMajorPart,$info.FileMinorPart,$info.FileBuildPart
            if ($info.FilePrivatePart) { $version+=".$($info.FilePrivatePart)" }
        }
    } catch { Write-Warning 'Cannot read executable version.' }
    $launch=Get-BridgeLaunch $target
    $settingsPath=Join-Path $env:LOCALAPPDATA 'AudioBridge\settings.json'
    $mode,$source=Get-BridgeMode $launch $started $settingsPath
    if ($launch -eq 'Unknown') { Write-Warning 'Command line unavailable. Saved settings may differ from CLI mode.' }
    $folder=[IO.Directory]::CreateDirectory($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory))
    $file=Join-Path $folder.FullName ("AudioBridge-{0}-{1}-{2:yyyyMMdd-HHmmss-fff}-{3}.csv" -f $mode,$version,(Get-Date),$target.Id)
    Write-Host "AudioBridge $version | Mode: $mode | Source: $source"
    Write-Host "Monitoring PID $($target.Id) for $DurationHours h every $IntervalSeconds s. Ctrl+C to stop."
    Write-Host "CSV: $file"
    $clock=[Diagnostics.Stopwatch]::StartNew()
    $end=$DurationHours*3600
    $previousTime=$null
    $cores=[Environment]::ProcessorCount
    # PowerShell 6+ omits the #TYPE header by default.
    $csvOptions=@{ LiteralPath=$file; Encoding='UTF8' }
    if ($PSVersionTable.PSVersion.Major -lt 6) { $csvOptions.NoTypeInformation=$true }
    while (!$target.HasExited) {
        try {
            if ($null -ne $previousTime -and $launch -notin 'Sender','Receiver','Other') {
                $mode,$source=Get-BridgeMode $launch $started $settingsPath
            }
            $target.Refresh()
            $now=$clock.Elapsed.TotalSeconds
            $cpu=$target.TotalProcessorTime.TotalSeconds
            $percent=$null
            if ($null -ne $previousTime -and $now -gt $previousTime) {
                $percent=(100*($cpu-$previousCpu)/($now-$previousTime)/$cores).ToString('F3',[cultureinfo]::InvariantCulture)
            }
            $sample=[pscustomobject]@{
                Timestamp=[DateTimeOffset]::Now.ToString('o')
                ProcessId=$target.Id
                Mode=$mode
                ModeSource=$source
                AudioBridgeVersion=$version
                ElapsedSec=$now.ToString('F3',[cultureinfo]::InvariantCulture)
                PrivateMiB=($target.PrivateMemorySize64/1MB).ToString('F3',[cultureinfo]::InvariantCulture)
                WorkingSetMiB=($target.WorkingSet64/1MB).ToString('F3',[cultureinfo]::InvariantCulture)
                Handles=$target.HandleCount
                Threads=$target.Threads.Count
                GDI=[AudioBridgeMonitor.Gui]::Read($handle,0)
                USER=[AudioBridgeMonitor.Gui]::Read($handle,1)
                CpuPercent=$percent
            }
        } catch {
            if ($target.HasExited) { break }
            throw
        }
        if ($target.HasExited) { break }
        if ($null -eq $previousTime) {
            $sample | Export-Csv @csvOptions -NoClobber
        } else {
            $sample | Export-Csv @csvOptions -Append
        }
        $previousTime=$now
        $previousCpu=$cpu
        if ($now -ge $end) { break }
        $next=[math]::Min($end,$now+$IntervalSeconds)
        # Keep Ctrl+C responsive and notice process exit between long intervals.
        while (!$target.HasExited) {
            $delay=$next-$clock.Elapsed.TotalSeconds
            if ($delay -le 0) { break }
            Start-Sleep -Milliseconds ([int][math]::Ceiling([math]::Min(1000,$delay*1000)))
        }
    }
    if ($target.HasExited) { Write-Warning 'AudioBridge exited. Measurement stopped.' }
    if ($null -ne $previousTime) { Show-ResourceReport $file }
} finally {
    $target.Dispose()
}
