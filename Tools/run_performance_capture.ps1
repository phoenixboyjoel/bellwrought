# Tools\run_performance_capture.ps1 - standalone performance measurement in the QACapture build (spec 27.1, A6 6.1/6.2, SHARED_CONTRACTS 10).
#   Player: -bw-scenario <name> -bw-capture perf -bw-perf-json <session>\perf.json -window-mode exclusive -screen-quality High.
#   1080p thresholds: frame median < 12 ms, P95 < 16.7 ms, main thread median < 9 ms, GPU median < 11 ms; GC median 0 B (warn).
#   1440p is recorded honestly without pass/fail. perf.json summary keys (PerfRecorder, B6): frameMedianMs, frameP95Ms,
#   mainThreadMedianMs, gpuMedianMs, gcBytesPerFrameMedian, frames.
# Windows PowerShell 5.1 compatible. Exit 0 pass, 1 threshold/log failure, 2 usage/config, 3 build missing, 4 timeout.
# pfs: patterns/release-windows-powershell @ 2026-07-26  (preamble adapted for 5.1)
[CmdletBinding()]
param(
    [string] $Scenario = 'morrowfang-phase2-all-attacks',
    [ValidateSet('1080p', '1440p')] [string] $Resolution = '1080p',
    [uint32] $Seed = 1234,
    [int] $Seconds = 180,
    [string] $Exe = '',
    [switch] $ProfileRaw,
    [string] $ConfigPath = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) '_common.ps1')
$ToolsDir = Get-BellwroughtScriptDir -Invocation $MyInvocation
$RepoRoot = Get-BellwroughtRepoRoot -ToolsDir $ToolsDir
$null = Start-BellwroughtLog -RepoRoot $RepoRoot -Name 'run_performance_capture'
$Usage = 'usage: run_performance_capture.ps1 [-Scenario <name>] [-Resolution 1080p|1440p] [-Seed <uint>] [-Seconds n] [-Exe <path>] [-ProfileRaw] [-ConfigPath <json>]'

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
    if ($Exe.Length -eq 0) { $Exe = Get-BellwroughtBuildExe -Config $cfg -Profile 'QACapture' }
    if (-not (Test-Path -LiteralPath $Exe)) { Exit-Bellwrought -Code 3 -Message ('QACapture build not found: ' + $Exe + ' (run build_windows.ps1 -Profile QACapture)') }
    if (-not (Test-Path -LiteralPath (Split-Path -Parent $captureRoot))) { Exit-Bellwrought -Code 3 -Message ('captureRoot not reachable: ' + $captureRoot) }
    $w = 1920; $h = 1080
    if ($Resolution -eq '1440p') { $w = 2560; $h = 1440 }
    $exeSha = Get-BellwroughtFileSha256 -Path $Exe
    $build7 = 'nogit'
    $reportPath = Join-Path (Split-Path -Parent $Exe) 'build-report.json'
    if (Test-Path -LiteralPath $reportPath) { $c = Get-BellwroughtConfigValue -Config (Read-BellwroughtJson -Path $reportPath) -Key 'commit'; if ($c -match '^[0-9a-f]{7}') { $build7 = $c.Substring(0, 7) } }
    $date = Get-Date -Format 'yyyy-MM-dd'
    $stamp = Get-BellwroughtStamp
    $sessionDir = Join-Path (Join-Path $captureRoot 'performance') ($date + '_' + $build7 + '_qacapture')
    New-Item -ItemType Directory -Path $sessionDir -Force | Out-Null
    $captureId = $date + '_' + $build7 + '_' + $Scenario + '_' + $Resolution + '_' + $stamp
    $perfJson = Join-Path $sessionDir ($captureId + '.perf.json')
    $playerLog = Join-Path $sessionDir ($captureId + '.player.log')
    $qaSave = Join-Path $qaSaveRoot ('perf_' + $stamp)
    New-Item -ItemType Directory -Path $qaSave -Force | Out-Null
    $args = @('-bw-scenario', $Scenario, '-bw-seed', "$Seed", '-bw-capture', 'perf', '-bw-perf-json', $perfJson, '-bw-out', $sessionDir,
              '-bw-qa-save', $qaSave, '-bw-exit-after-seconds', "$Seconds", '-logFile', $playerLog,
              '-screen-width', "$w", '-screen-height', "$h", '-screen-fullscreen', '1', '-window-mode', 'exclusive', '-screen-quality', 'High')
    if ($ProfileRaw) { $args += @('-bw-profile-raw', (Join-Path $sessionDir ($captureId + '.raw'))) }
    Write-BellwroughtLine ('RUN   "' + $Exe + '" ' + (ConvertTo-BellwroughtArgumentString -ArgumentList $args))
    $r = Invoke-BellwroughtNative -FilePath $Exe -ArgumentList $args -TimeoutSeconds ($Seconds + 180)
    Write-BellwroughtLine ('EXIT  player ' + $r.ExitCode + ' after ' + $r.Seconds + ' s')
    if (Test-Path -LiteralPath $playerLog) { Write-BellwroughtArtifact $playerLog }
    if ($r.TimedOut) { Exit-Bellwrought -Code 4 -Message 'player did not exit; killed' }
    $hits = @(Test-PlayerLogClean -LogPath $playerLog)
    if ($hits.Count -gt 0) { Write-BellwroughtBlock -Title ('Player.log failure signatures (' + $hits.Count + ')') -Text ($hits -join "`r`n") }
    if (-not (Test-Path -LiteralPath $perfJson)) { Exit-Bellwrought -Code 1 -Message ('no perf.json written at ' + $perfJson + ' (player exit ' + $r.ExitCode + ')') }
    $p = Read-BellwroughtJson -Path $perfJson
    Write-BellwroughtArtifact $perfJson

    function Get-Metric([string] $Key) { $v = Get-BellwroughtConfigValue -Config $p -Key $Key; if ($v.Length -eq 0) { return [double]::NaN }; return [double]::Parse($v, [System.Globalization.CultureInfo]::InvariantCulture) }
    $metrics = [ordered] @{ frameMedianMs = (Get-Metric 'frameMedianMs'); frameP95Ms = (Get-Metric 'frameP95Ms'); mainThreadMedianMs = (Get-Metric 'mainThreadMedianMs'); gpuMedianMs = (Get-Metric 'gpuMedianMs'); gcBytesPerFrameMedian = (Get-Metric 'gcBytesPerFrameMedian') }
    $limits = [ordered] @{ frameMedianMs = 12.0; frameP95Ms = 16.7; mainThreadMedianMs = 9.0; gpuMedianMs = 11.0 }
    $bad = @(); $rows = @()
    foreach ($k in $limits.Keys) {
        $v = $metrics[$k]
        $verdict = 'record'
        if ($Resolution -eq '1080p') {
            if ([double]::IsNaN($v)) { $verdict = 'MISSING'; $bad += ($k + ' missing') }
            elseif ($v -ge $limits[$k]) { $verdict = 'FAIL'; $bad += ($k + ' ' + $v + ' >= ' + $limits[$k]) }
            else { $verdict = 'pass' }
        }
        $rows += ('| ' + $k + ' | ' + $v + ' | < ' + $limits[$k] + ' | ' + $verdict + ' |')
        Write-BellwroughtLine (('OK    ', 'FAIL  ')[$verdict -eq 'FAIL' -or $verdict -eq 'MISSING'] + $k + ' = ' + $v + ' ms (limit ' + $limits[$k] + ', ' + $verdict + ')')
    }
    $gc = $metrics['gcBytesPerFrameMedian']
    $gcVerdict = 'pass'
    if ([double]::IsNaN($gc)) { $gcVerdict = 'missing' } elseif ($gc -gt 0) { $gcVerdict = 'WARN'; Write-BellwroughtLine ('WARN  GC ' + $gc + ' B/frame median (target 0 where practical)') }
    $rows += ('| gcBytesPerFrameMedian | ' + $gc + ' | 0 | ' + $gcVerdict + ' |')

    $mdDir = Join-Path $RepoRoot 'TestResults\Performance'
    New-Item -ItemType Directory -Path $mdDir -Force | Out-Null
    $md = Join-Path $mdDir ($captureId + '.md')
    $verdictLine = 'PASS'
    if ($bad.Count -gt 0 -or $hits.Count -gt 0 -or $r.ExitCode -ne 0) { $verdictLine = 'FAIL' }
    if ($Resolution -eq '1440p') { $verdictLine = 'RECORDED (1440p has no pass/fail)' }
    $lines = @(
        ('## Run ' + $captureId + ' - ' + $build7 + ' - QACapture - ' + $date),
        ('Config: ' + $w + 'x' + $h + ' exclusive, High, VSync/cap disabled by ScenarioRunner. Scenario: ' + $Scenario + ', seed ' + $Seed + ', duration ' + $Seconds + ' s. Exe sha256 ' + $exeSha),
        ('Verdict: ' + $verdictLine + ' (player exit ' + $r.ExitCode + ', log hits ' + $hits.Count + ')'),
        '', '| metric | value | target | verdict |', '|---|---|---|---|'
    ) + $rows + @('', ('perf.json: `' + $perfJson + '`'), ('player.log: `' + $playerLog + '`'))
    Write-Utf8NoBom -Path $md -Content (($lines -join "`r`n") + "`r`n")
    Write-BellwroughtArtifact $md
    if ($hits.Count -gt 0) { Exit-Bellwrought -Code 1 -Message ($hits.Count.ToString() + ' Player.log failure signature(s)') }
    if ($r.ExitCode -ne 0) { Exit-Bellwrought -Code 1 -Message ('player exited ' + $r.ExitCode) }
    if ($bad.Count -gt 0) { Exit-Bellwrought -Code 1 -Message ($bad.Count.ToString() + ' performance threshold(s) failed: ' + ($bad -join '; ')) }
    Exit-Bellwrought -Code 0 -Message ('performance ' + $verdictLine + ' -> ' + $md)
} catch {
    Exit-Bellwrought -Code 1 -Message ('unexpected error: ' + $_.Exception.Message + ' ' + $_.InvocationInfo.PositionMessage)
}
