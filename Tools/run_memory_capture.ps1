# Tools\run_memory_capture.ps1 - 30-minute memory loop in the QACapture build (spec 27.3, A6 6.3-6.5, SHARED_CONTRACTS 10).
#   Player: -bw-scenario memory-30-minute -bw-capture memory -bw-memory-snapshot-dir <session>\snapshots -bw-perf-json <session>\memory.json.
#   Plateau criteria (A6 6.4) over memory.json.checkpoints[] rows {id, gcUsedMB, totalUsedMB, totalReservedMB}:
#   hub checkpoints CP6/CP8/CP9/CP10 vs CP2: gcUsed each <= +2 %, total <= +5 %; totalUsed each <= +3 %; totalReserved non-increasing after CP6.
# Windows PowerShell 5.1 compatible. Exit 0 pass, 1 plateau/log failure, 2 usage/config, 3 build missing, 4 timeout (Minutes + 10).
# pfs: patterns/release-windows-powershell @ 2026-07-26  (preamble adapted for 5.1)
[CmdletBinding()]
param(
    [int] $Minutes = 30,
    [string] $Scenario = 'memory-30-minute',
    [uint32] $Seed = 1,
    [string] $Exe = '',
    [string] $ConfigPath = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) '_common.ps1')
$ToolsDir = Get-BellwroughtScriptDir -Invocation $MyInvocation
$RepoRoot = Get-BellwroughtRepoRoot -ToolsDir $ToolsDir
$null = Start-BellwroughtLog -RepoRoot $RepoRoot -Name 'run_memory_capture'
$Usage = 'usage: run_memory_capture.ps1 [-Minutes 30] [-Scenario memory-30-minute] [-Seed <uint>] [-Exe <path>] [-ConfigPath <json>]'

$cfg = $null
try {
    $cfg = Read-BellwroughtConfigAt -ToolsDir $ToolsDir -ConfigPath $ConfigPath
    $captureRoot = Get-BellwroughtConfigValue -Config $cfg -Key 'captureRoot' -Required
    $qaSaveRoot = Get-BellwroughtConfigValue -Config $cfg -Key 'qaSaveRoot' -Required
    $null = Get-BellwroughtConfigValue -Config $cfg -Key 'localBuildRoot' -Required
} catch {
    Write-BellwroughtLine $Usage
    Exit-Bellwrought -Code 2 -Message $_.Exception.Message
}

try {
    if ($Minutes -le 0) { Write-BellwroughtLine $Usage; Exit-Bellwrought -Code 2 -Message 'Minutes must be positive' }
    if ($Exe.Length -eq 0) { $Exe = Get-BellwroughtBuildExe -Config $cfg -Profile 'QACapture' }
    if (-not (Test-Path -LiteralPath $Exe)) { Exit-Bellwrought -Code 3 -Message ('QACapture build not found: ' + $Exe + ' (run build_windows.ps1 -Profile QACapture)') }
    if (-not (Test-Path -LiteralPath (Split-Path -Parent $captureRoot))) { Exit-Bellwrought -Code 3 -Message ('captureRoot not reachable: ' + $captureRoot) }
    $build7 = 'nogit'
    $reportPath = Join-Path (Split-Path -Parent $Exe) 'build-report.json'
    if (Test-Path -LiteralPath $reportPath) { $c = Get-BellwroughtConfigValue -Config (Read-BellwroughtJson -Path $reportPath) -Key 'commit'; if ($c -match '^[0-9a-f]{7}') { $build7 = $c.Substring(0, 7) } }
    $date = Get-Date -Format 'yyyy-MM-dd'
    $stamp = Get-BellwroughtStamp
    $sessionDir = Join-Path (Join-Path $captureRoot 'performance') ($date + '_' + $build7 + '_qacapture')
    $captureId = $date + '_' + $build7 + '_' + $Scenario + '_' + $stamp
    $snapDir = Join-Path $sessionDir ('snapshots_' + $stamp)
    New-Item -ItemType Directory -Path $snapDir -Force | Out-Null
    $memJson = Join-Path $sessionDir ($captureId + '.memory.json')
    $playerLog = Join-Path $sessionDir ($captureId + '.player.log')
    $qaSave = Join-Path $qaSaveRoot ('memory_' + $stamp)
    New-Item -ItemType Directory -Path $qaSave -Force | Out-Null
    $runSeconds = $Minutes * 60 + 120
    $timeout = $Minutes * 60 + 600   # 40 min for the 30-minute loop (A6 section 10)
    $args = @('-bw-scenario', $Scenario, '-bw-seed', "$Seed", '-bw-capture', 'memory', '-bw-memory-snapshot-dir', $snapDir, '-bw-perf-json', $memJson, '-bw-out', $sessionDir,
              '-bw-qa-save', $qaSave, '-bw-exit-after-seconds', "$runSeconds", '-logFile', $playerLog,
              '-screen-width', '1920', '-screen-height', '1080', '-screen-fullscreen', '0')
    Write-BellwroughtLine ('RUN   "' + $Exe + '" ' + (ConvertTo-BellwroughtArgumentString -ArgumentList $args))
    $r = Invoke-BellwroughtNative -FilePath $Exe -ArgumentList $args -TimeoutSeconds $timeout
    Write-BellwroughtLine ('EXIT  player ' + $r.ExitCode + ' after ' + $r.Seconds + ' s')
    if (Test-Path -LiteralPath $playerLog) { Write-BellwroughtArtifact $playerLog }
    if ($r.TimedOut) { Exit-Bellwrought -Code 4 -Message ('memory loop exceeded ' + $timeout + ' s; killed') }
    $hits = @(Test-PlayerLogClean -LogPath $playerLog)
    if ($hits.Count -gt 0) { Write-BellwroughtBlock -Title ('Player.log failure signatures (' + $hits.Count + ')') -Text ($hits -join "`r`n") }
    $snaps = @(Get-ChildItem -LiteralPath $snapDir -File -Filter '*.snap')
    Write-BellwroughtLine ('SNAPS ' + $snaps.Count + ' .snap file(s) in ' + $snapDir)
    Write-BellwroughtArtifact $snapDir
    $failures = @()
    if ($snaps.Count -lt 2) { $failures += ('expected >= 2 .snap files (post-warmup, end), found ' + $snaps.Count) }
    if (-not (Test-Path -LiteralPath $memJson)) { Exit-Bellwrought -Code 1 -Message ('no memory.json at ' + $memJson + ' (player exit ' + $r.ExitCode + '); ' + ($failures -join '; ')) }
    $m = Read-BellwroughtJson -Path $memJson
    Write-BellwroughtArtifact $memJson

    $cps = @{}
    $cpProp = $m.PSObject.Properties['checkpoints']
    if ($null -ne $cpProp -and $null -ne $cpProp.Value) { foreach ($cp in @($cpProp.Value)) { $id = Get-BellwroughtConfigValue -Config $cp -Key 'id'; if ($id.Length -gt 0) { $cps[$id] = $cp } } }
    function Get-Cp([string] $Id, [string] $Key) {
        if (-not $cps.ContainsKey($Id)) { return [double]::NaN }
        $v = Get-BellwroughtConfigValue -Config $cps[$Id] -Key $Key
        if ($v.Length -eq 0) { return [double]::NaN }
        return [double]::Parse($v, [System.Globalization.CultureInfo]::InvariantCulture)
    }
    $rows = @()
    $hub = @('CP6', 'CP8', 'CP9', 'CP10')
    $baseGc = Get-Cp 'CP2' 'gcUsedMB'; $baseTotal = Get-Cp 'CP2' 'totalUsedMB'
    if ([double]::IsNaN($baseGc) -or [double]::IsNaN($baseTotal)) { $failures += 'CP2 baseline (gcUsedMB/totalUsedMB) missing from memory.json' }
    else {
        $prevReserved = Get-Cp 'CP6' 'totalReservedMB'
        foreach ($id in $hub) {
            $gc = Get-Cp $id 'gcUsedMB'; $tot = Get-Cp $id 'totalUsedMB'; $res = Get-Cp $id 'totalReservedMB'
            if ([double]::IsNaN($gc) -or [double]::IsNaN($tot)) { $failures += ($id + ' missing'); $rows += ('| ' + $id + ' | missing | | | FAIL |'); continue }
            $gcPct = ($gc - $baseGc) / [math]::Max($baseGc, 0.001) * 100.0
            $totPct = ($tot - $baseTotal) / [math]::Max($baseTotal, 0.001) * 100.0
            $verdict = 'pass'
            if ($gcPct -gt 2.0) { $verdict = 'FAIL'; $failures += ($id + ' GC used +' + [math]::Round($gcPct, 2) + ' % over CP2 (limit 2 %)') }
            if ($totPct -gt 3.0) { $verdict = 'FAIL'; $failures += ($id + ' total used +' + [math]::Round($totPct, 2) + ' % over CP2 (limit 3 %)') }
            if ($id -ne 'CP6' -and -not [double]::IsNaN($res) -and -not [double]::IsNaN($prevReserved) -and $res -gt $prevReserved + 0.01) { $verdict = 'FAIL'; $failures += ($id + ' total reserved increased ' + $prevReserved + ' -> ' + $res + ' MB after CP6') }
            if (-not [double]::IsNaN($res)) { $prevReserved = $res }
            $rows += ('| ' + $id + ' | ' + $gc + ' (' + [math]::Round($gcPct, 2) + ' %) | ' + $tot + ' (' + [math]::Round($totPct, 2) + ' %) | ' + $res + ' | ' + $verdict + ' |')
        }
        $lastGc = Get-Cp 'CP10' 'gcUsedMB'
        if (-not [double]::IsNaN($lastGc)) { $totalPct = ($lastGc - $baseGc) / [math]::Max($baseGc, 0.001) * 100.0; if ($totalPct -gt 5.0) { $failures += ('GC used total growth +' + [math]::Round($totalPct, 2) + ' % CP2 -> CP10 (limit 5 %)') } }
    }
    if ($hits.Count -gt 0) { $failures += ($hits.Count.ToString() + ' Player.log failure signature(s) (incl. Skipping profile frame)') }
    if ($r.ExitCode -ne 0) { $failures += ('player exited ' + $r.ExitCode) }

    $mdDir = Join-Path $RepoRoot 'TestResults\Performance'
    New-Item -ItemType Directory -Path $mdDir -Force | Out-Null
    $md = Join-Path $mdDir ($captureId + '.md')
    $verdictLine = 'PASS'
    if ($failures.Count -gt 0) { $verdictLine = 'FAIL' }
    $lines = @(
        ('## Memory loop ' + $captureId + ' - ' + $build7 + ' - QACapture - ' + $date),
        ('Scenario: ' + $Scenario + ', ' + $Minutes + ' min, seed ' + $Seed + '. Snapshots: ' + $snaps.Count + ' in `' + $snapDir + '`. Verdict: ' + $verdictLine),
        '', '| checkpoint | GC used MB (vs CP2) | total used MB (vs CP2) | reserved MB | verdict |', '|---|---|---|---|---|'
    ) + $rows
    if ($failures.Count -gt 0) { $lines += @('', '### Failures') + ($failures | ForEach-Object { '- ' + $_ }) }
    $lines += @('', ('memory.json: `' + $memJson + '`'), ('player.log: `' + $playerLog + '`'))
    Write-Utf8NoBom -Path $md -Content (($lines -join "`r`n") + "`r`n")
    Write-BellwroughtArtifact $md
    if ($failures.Count -gt 0) { Exit-Bellwrought -Code 1 -Message ($failures.Count.ToString() + ' memory criteria failed: ' + ($failures -join '; ')) }
    Exit-Bellwrought -Code 0 -Message ('memory plateau criteria met -> ' + $md)
} catch {
    Exit-Bellwrought -Code 1 -Message ('unexpected error: ' + $_.Exception.Message + ' ' + $_.InvocationInfo.PositionMessage)
}
