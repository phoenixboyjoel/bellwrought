# Tools\run_all_gates.ps1 - ordered gate chain for the active fencepost (spec 9.2/7.5, SHARED_CONTRACTS 11, A6 section 10).
#   Each gate is a sibling wrapper run as its own process (powershell -NoProfile -ExecutionPolicy Bypass -File, scalar args).
#   Stops at the first failure unless -ContinueOnFailure; exit 198 (license) always stops the chain with the Hub instruction.
#   Summary: Logs\gates_<stamp>\gates.md + gates.json + one stdout capture per gate.
# Windows PowerShell 5.1 compatible. Exit 0 all gates passed, otherwise the first (or worst) failing gate's code.
# pfs: patterns/release-windows-powershell @ 2026-07-26  (preamble adapted for 5.1)
[CmdletBinding()]
param(
    [ValidateRange(1, 5)] [int] $Fencepost = 1,
    [switch] $ContinueOnFailure,
    [switch] $SkipArt,
    [switch] $SkipPerf,
    [switch] $SkipMemory,
    [switch] $ClearStaleLock,
    [string] $ConfigPath = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) '_common.ps1')
$ToolsDir = Get-BellwroughtScriptDir -Invocation $MyInvocation
$RepoRoot = Get-BellwroughtRepoRoot -ToolsDir $ToolsDir
$null = Start-BellwroughtLog -RepoRoot $RepoRoot -Name 'run_all_gates'

$cfg = $null
try {
    $cfg = Read-BellwroughtConfigAt -ToolsDir $ToolsDir -ConfigPath $ConfigPath
} catch {
    Write-BellwroughtLine 'usage: run_all_gates.ps1 [-Fencepost 1..5] [-ContinueOnFailure] [-SkipArt] [-SkipPerf] [-SkipMemory] [-ClearStaleLock] [-ConfigPath <json>]'
    Exit-Bellwrought -Code 2 -Message $_.Exception.Message
}

try {
    $stamp = Get-BellwroughtStamp
    $gatesDir = Join-Path (Join-Path $RepoRoot 'Logs') ('gates_' + $stamp)
    New-Item -ItemType Directory -Path $gatesDir -Force | Out-Null
    $common = @()
    if ($ConfigPath.Length -gt 0) { $common += @('-ConfigPath', $ConfigPath) }
    $unityCommon = @()
    if ($ClearStaleLock) { $unityCommon += '-ClearStaleLock' }

    # Ordered chain per fencepost (A6 section 10 order; later fenceposts extend earlier ones).
    $chain = New-Object System.Collections.Generic.List[object]
    function Gate([string] $Name, [string] $Script, [string[]] $Arguments, [int] $TimeoutSeconds) { $chain.Add(@{ Name = $Name; Script = $Script; Args = $Arguments; Timeout = $TimeoutSeconds }) }
    Gate 'verify_environment' 'verify_environment.ps1' $common 600
    if (-not $SkipArt) {
        Gate 'rebuild_art' 'rebuild_art.ps1' $common 7200
        Gate 'validate_art' 'validate_art.ps1' ($common + @(('-Strict', '')[$Fencepost -lt 5])) 3600
    }
    Gate 'regenerate_unity_content' 'regenerate_unity_content.ps1' ($common + $unityCommon) 2400
    # R-034. EditorBuildSettings.asset drifted to Bootstrap-only for two weeks and no gate noticed, because the only
    # thing that checked the scene list was the generator that maintains it - and Unity 6 hands that generator the
    # ACTIVE BUILD PROFILE'S list while the .asset file serializes globalScenes, so it compared the profile against
    # itself and reported "already matches". This gate is Unity-free and reads the YAML and the filesystem directly,
    # so it can disagree with the generator. It runs immediately AFTER regenerate, which is the moment the file is
    # supposed to be correct; put anywhere later and a failure would be reported against the wrong cause.
    Gate 'verify_scene_list' 'verify_scene_list.ps1' $common 300
    Gate 'run_editmode_tests' 'run_editmode_tests.ps1' ($common + $unityCommon) 4200
    Gate 'run_playmode_tests' 'run_playmode_tests.ps1' ($common + $unityCommon) 6000
    Gate 'build_windows_Development' 'build_windows.ps1' ($common + $unityCommon + @('-Profile', 'Development')) 4200
    Gate 'build_windows_QACapture' 'build_windows.ps1' ($common + $unityCommon + @('-Profile', 'QACapture')) 4200
    Gate 'capture_combat_lab_vigil' 'capture_combat_lab.ps1' ($common + @('-Scenario', 'player-vigil-full-kit')) 1800
    if ($Fencepost -ge 2) {
        Gate 'capture_combat_lab_maul' 'capture_combat_lab.ps1' ($common + @('-Scenario', 'player-maul-full-kit')) 1800
        Gate 'capture_combat_lab_glaive' 'capture_combat_lab.ps1' ($common + @('-Scenario', 'player-glaive-full-kit')) 1800
        Gate 'capture_boss_morrowfang' 'capture_boss.ps1' ($common + @('-Boss', 'morrowfang', '-Scenario', 'morrowfang-phase1-all-attacks,morrowfang-phase2-all-attacks,retry-50-cycle', '-Golden')) 5400
    }
    if ($Fencepost -ge 3) {
        Gate 'capture_boss_avel' 'capture_boss.ps1' ($common + @('-Boss', 'dame_avel', '-Scenario', 'avel-combo-branches,avel-input-reading-audit')) 5400
        Gate 'capture_boss_behemoth' 'capture_boss.ps1' ($common + @('-Boss', 'root_crowned_behemoth', '-Scenario', 'behemoth-edge-charge,behemoth-crown-break')) 5400
        Gate 'capture_boss_pair' 'capture_boss.ps1' ($common + @('-Boss', 'mourning_pair', '-Scenario', 'pair-token-stress,pair-orra-survivor,pair-pell-survivor')) 5400
        Gate 'capture_boss_veyr' 'capture_boss.ps1' ($common + @('-Boss', 'cardinal_veyr', '-Scenario', 'veyr-projectile-peak,veyr-true-mirror')) 5400
        Gate 'capture_boss_odran' 'capture_boss.ps1' ($common + @('-Boss', 'odran', '-Scenario', 'odran-phase1,odran-chain-edge,odran-phase3-final-toll')) 5400
        if (-not $SkipPerf) { Gate 'run_performance_capture' 'run_performance_capture.ps1' $common 1200 }
    }
    if ($Fencepost -ge 4) {
        Gate 'capture_ui_720p' 'capture_combat_lab.ps1' ($common + @('-Scenario', 'ui-720p', '-Category', 'ui', '-Purpose', 'ui')) 1800
        Gate 'capture_ui_ultrawide' 'capture_combat_lab.ps1' ($common + @('-Scenario', 'ui-ultrawide', '-Category', 'ui', '-Purpose', 'ui')) 1800
        Gate 'capture_controller_full_path' 'capture_combat_lab.ps1' ($common + @('-Scenario', 'controller-full-path', '-Category', 'accessibility', '-Purpose', 'accessibility')) 3600
    }
    if ($Fencepost -ge 5) {
        Gate 'build_windows_ReleaseWin64' 'build_windows.ps1' ($common + $unityCommon + @('-Profile', 'ReleaseWin64')) 5400
        Gate 'run_build_release_smoke' 'run_build.ps1' ($common + @('-Profile', 'ReleaseWin64', '-Smoke', '-Capture')) 2400
        if (-not $SkipMemory) { Gate 'run_memory_capture' 'run_memory_capture.ps1' $common 2700 }
        Gate 'verify_release' 'verify_release.ps1' $common 1200
    }

    $rows = @()
    $results = @()
    $stop = $false
    $firstFailure = 0
    $worst = 0
    $index = 0
    foreach ($g in $chain) {
        $index++
        $nn = $index.ToString('00')
        if ($stop) {
            $rows += ('| ' + $nn + ' | ' + $g.Name + ' | skipped | | |')
            $results += @{ gate = $g.Name; script = $g.Script; exit = $null; status = 'skipped'; seconds = 0; artifacts = @() }
            continue
        }
        Write-BellwroughtLine ('GATE  ' + $nn + ' ' + $g.Name)
        $r = Invoke-BellwroughtWrapper -ToolsDir $ToolsDir -Name $g.Script -Arguments ($g.Args | Where-Object { $_.Length -gt 0 }) -TimeoutSeconds $g.Timeout
        $code = $r.ExitCode
        if ($r.TimedOut) { $code = 4 }
        $capture = Join-Path $gatesDir ($nn + '_' + $g.Name + '.txt')
        Write-Utf8NoBom -Path $capture -Content ($r.StdOut + "`r`n")
        $status = 'pass'
        if ($code -ne 0) { $status = 'FAIL(' + $code + ')' }
        Write-BellwroughtLine (('OK    ', 'FAIL  ')[$code -ne 0] + $g.Name + ' exit ' + $code + ' in ' + $r.Seconds + ' s; ' + $r.Artifacts.Count + ' artifact(s)')
        $rows += ('| ' + $nn + ' | ' + $g.Name + ' | ' + $status + ' | ' + $r.Seconds + ' | ' + (($r.Artifacts | ForEach-Object { '`' + $_ + '`' }) -join '<br>') + ' |')
        $results += @{ gate = $g.Name; script = $g.Script; exit = $code; status = $status; seconds = $r.Seconds; artifacts = $r.Artifacts; stdout = $capture }
        if ($code -ne 0) {
            if ($firstFailure -eq 0) { $firstFailure = $code }
            if ($code -gt $worst) { $worst = $code }
            if ($code -eq 198) { Write-BellwroughtLine ('STOP  ' + $script:BwHubInstruction); $stop = $true }
            elseif (-not $ContinueOnFailure) { $stop = $true }
        }
        # Persist after every gate so a killed chain still leaves a summary.
        $summaryMd = Join-Path $gatesDir 'gates.md'
        $lines = @(('# Gate chain - Fencepost ' + $Fencepost + ' - ' + $stamp), '', ('Repo: `' + $RepoRoot + '`  ContinueOnFailure: ' + [bool] $ContinueOnFailure + '  SkipArt: ' + [bool] $SkipArt), '',
                   '| # | gate | status | seconds | artifacts |', '|---|---|---|---|---|') + $rows
        Write-Utf8NoBom -Path $summaryMd -Content (($lines -join "`r`n") + "`r`n")
        Write-BellwroughtJson -Path (Join-Path $gatesDir 'gates.json') -Object @{ schema = 'bellwrought.gates/1'; fencepost = $Fencepost; stamp = $stamp; results = $results }
    }
    $summaryMd = Join-Path $gatesDir 'gates.md'
    Write-BellwroughtArtifact $summaryMd
    Write-BellwroughtArtifact (Join-Path $gatesDir 'gates.json')
    if ($firstFailure -ne 0) {
        $code = $firstFailure
        if ($ContinueOnFailure -and $worst -gt 0) { $code = $worst }
        Exit-Bellwrought -Code $code -Message ('gate chain failed (first failing code ' + $firstFailure + '); summary ' + $summaryMd)
    }
    Exit-Bellwrought -Code 0 -Message ('all ' + $chain.Count + ' gate(s) passed for Fencepost ' + $Fencepost + '; summary ' + $summaryMd)
} catch {
    Exit-Bellwrought -Code 1 -Message ('unexpected error: ' + $_.Exception.Message + ' ' + $_.InvocationInfo.PositionMessage)
}
