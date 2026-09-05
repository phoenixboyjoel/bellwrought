# Tools\capture_boss.ps1 - deterministic boss scenario captures in the QACapture build (spec 9.2/26.4, A6 section 2, SHARED_CONTRACTS 10/14).
#   -Boss <bossid> -Scenario <name>[,<name>...] [-Golden]  -> <captureRoot>\bosses\<bossid>\<date>_<build7>_qacapture\ and Captures\Bosses\<BossId>\
#   (-Golden: goldenboss\ and Captures\GoldenBoss\). Same pipeline as capture_combat_lab.ps1 (ffmpeg, analyzer, record, index).
#   -EdgeMatrix and -Live are reserved: the edge-matrix scenario names (spec 15.10) are defined with the boss data (B5/B6);
#   live human-play footage goes through run_build.ps1 -Capture.
# Windows PowerShell 5.1 compatible. Exit 0 pass, 1 flags/failure, 2 usage/config, 3 build or tool missing, 4 timeout.
# pfs: patterns/release-windows-powershell @ 2026-07-26  (preamble adapted for 5.1)
[CmdletBinding()]
param(
    [string] $Boss = 'morrowfang',
    [string] $Scenario = 'morrowfang-phase1-all-attacks',
    [uint32] $Seed = 1234,
    [string] $Cameras = 'gameplay,side,front34,hitbox,root',
    [string] $Exe = '',
    [switch] $Golden,
    [string] $Purpose = 'contact-evidence',
    [int] $TimeoutSeconds = 900,
    [switch] $KeepFrames,
    [switch] $ContinueOnFailure,
    [string] $IndexPath = '',
    [string] $ConfigPath = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) '_common.ps1')
. (Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) '_capture_common.ps1')
$ToolsDir = Get-BellwroughtScriptDir -Invocation $MyInvocation
$RepoRoot = Get-BellwroughtRepoRoot -ToolsDir $ToolsDir
$null = Start-BellwroughtLog -RepoRoot $RepoRoot -Name ('capture_boss_' + $Boss)
$Usage = 'usage: capture_boss.ps1 -Boss <bossid> -Scenario <name>[,<name>] [-Seed <uint>] [-Cameras <csv>] [-Exe <path>] [-Golden] [-Purpose <tag>] [-TimeoutSeconds n] [-KeepFrames] [-ContinueOnFailure] [-ConfigPath <json>]'

$cfg = $null
try {
    $cfg = Read-BellwroughtConfigAt -ToolsDir $ToolsDir -ConfigPath $ConfigPath
    $null = Get-BellwroughtConfigValue -Config $cfg -Key 'captureRoot' -Required
    $null = Get-BellwroughtConfigValue -Config $cfg -Key 'localBuildRoot' -Required
} catch {
    Write-BellwroughtLine $Usage
    Exit-Bellwrought -Code 2 -Message $_.Exception.Message
}

try {
    if ($Boss -notmatch '^[a-z][a-z0-9_]*$') { Write-BellwroughtLine $Usage; Exit-Bellwrought -Code 2 -Message ('boss id must be lowercase snake_case: "' + $Boss + '"') }
    $scenarios = @($Scenario -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_.Length -gt 0 })
    if ($scenarios.Count -eq 0) { Write-BellwroughtLine $Usage; Exit-Bellwrought -Code 2 -Message 'no scenario given' }
    foreach ($s in $scenarios) { if ($s -notmatch '^[a-z0-9]+(-[a-z0-9]+)*$') { Write-BellwroughtLine $Usage; Exit-Bellwrought -Code 2 -Message ('scenario names are lowercase kebab-case (spec 26.4): "' + $s + '"') } }
    $bossPascal = ($Boss -split '_' | ForEach-Object { if ($_.Length -gt 0) { $_.Substring(0, 1).ToUpperInvariant() + $_.Substring(1) } }) -join ''
    $qCategory = 'bosses\' + $Boss
    $repoCategory = 'Bosses\' + $bossPascal
    if ($Golden) { $qCategory = 'goldenboss'; $repoCategory = 'GoldenBoss' }
    $worst = 0
    $results = @()
    foreach ($s in $scenarios) {
        Write-BellwroughtLine ('---- scenario ' + $s + ' ----')
        $code = Invoke-BellwroughtScenarioCapture -Config $cfg -RepoRoot $RepoRoot -ToolsDir $ToolsDir -Scenario $s -QCategory $qCategory -RepoCategory $repoCategory `
            -Exe $Exe -Profile 'QACapture' -Seed $Seed -Cameras $Cameras -Purpose $Purpose -TimeoutSeconds $TimeoutSeconds -KeepFrames:$KeepFrames -IndexPath $IndexPath
        $results += ($s + ' -> exit ' + $code)
        if ($code -ne 0) {
            if ($code -eq 3 -or $code -eq 4 -or -not $ContinueOnFailure) { Exit-Bellwrought -Code $code -Message ('capture ' + $s + ' failed; ' + ($results -join '; ')) }
            if ($code -gt $worst) { $worst = $code }
        }
    }
    if ($worst -ne 0) { Exit-Bellwrought -Code $worst -Message ('one or more captures failed: ' + ($results -join '; ')) }
    Exit-Bellwrought -Code 0 -Message ('captures complete: ' + ($results -join '; '))
} catch {
    Exit-Bellwrought -Code 1 -Message ('unexpected error: ' + $_.Exception.Message + ' ' + $_.InvocationInfo.PositionMessage)
}
