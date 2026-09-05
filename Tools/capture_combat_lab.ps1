# Tools\capture_combat_lab.ps1 - deterministic Combat Lab scenario capture in the QACapture build (spec 9.2/26.3, A6 section 2, SHARED_CONTRACTS 10/14).
#   Runs BELLWROUGHT.exe -bw-scenario <name> -bw-seed <n> -bw-capture contact -bw-cameras <csv> -bw-out <session>, then ffmpeg
#   (mp4 libx264 crf 14, 0.25x review, 12-frame strip), Tools\analyze\contact_analyzer.py, record/analysis mirror into
#   Captures\CombatLab\ and a regenerated Docs\CAPTURE_INDEX.md row. Session folder: <captureRoot>\combatlab\<date>_<build7>_qacapture\.
# Windows PowerShell 5.1 compatible. Exit 0 pass, 1 flags/failure, 2 usage/config, 3 build or tool missing, 4 timeout.
# pfs: patterns/release-windows-powershell @ 2026-07-26  (preamble adapted for 5.1)
[CmdletBinding()]
param(
    [string] $Scenario = 'player-vigil-full-kit',
    [uint32] $Seed = 1,
    [string] $Cameras = 'gameplay,side,front34,hitbox,root',
    [string] $Exe = '',
    [string] $Category = 'combatlab',
    [string] $Purpose = 'contact-evidence',
    [int] $TimeoutSeconds = 600,
    [switch] $KeepFrames,
    [string] $IndexPath = '',
    [string] $ConfigPath = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) '_common.ps1')
. (Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) '_capture_common.ps1')
$ToolsDir = Get-BellwroughtScriptDir -Invocation $MyInvocation
$RepoRoot = Get-BellwroughtRepoRoot -ToolsDir $ToolsDir
$null = Start-BellwroughtLog -RepoRoot $RepoRoot -Name ('capture_combat_lab_' + $Scenario)
$Usage = 'usage: capture_combat_lab.ps1 [-Scenario <name>] [-Seed <uint>] [-Cameras <csv>] [-Exe <path>] [-Category combatlab|ui|baseline] [-Purpose <tag>] [-TimeoutSeconds n] [-KeepFrames] [-ConfigPath <json>]'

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
    if ($Scenario -notmatch '^[a-z0-9]+(-[a-z0-9]+)*$') { Write-BellwroughtLine $Usage; Exit-Bellwrought -Code 2 -Message ('scenario names are lowercase kebab-case (spec 26.4): "' + $Scenario + '"') }
    $repoCategory = 'CombatLab'
    switch ($Category.ToLowerInvariant()) {
        'combatlab' { $repoCategory = 'CombatLab' }
        'ui' { $repoCategory = 'UI' }
        'baseline' { $repoCategory = 'Baseline' }
        'accessibility' { $repoCategory = 'Accessibility' }
        default { Write-BellwroughtLine $Usage; Exit-Bellwrought -Code 2 -Message ('unsupported category for this wrapper: ' + $Category + ' (bosses go through capture_boss.ps1)') }
    }
    $code = Invoke-BellwroughtScenarioCapture -Config $cfg -RepoRoot $RepoRoot -ToolsDir $ToolsDir -Scenario $Scenario -QCategory $Category.ToLowerInvariant() -RepoCategory $repoCategory `
        -Exe $Exe -Profile 'QACapture' -Seed $Seed -Cameras $Cameras -Purpose $Purpose -TimeoutSeconds $TimeoutSeconds -KeepFrames:$KeepFrames -IndexPath $IndexPath
    if ($code -eq 0) { Exit-Bellwrought -Code 0 -Message ('capture complete: ' + $Scenario) }
    Exit-Bellwrought -Code $code -Message ('capture ' + $Scenario + ' failed (see log)')
} catch {
    Exit-Bellwrought -Code 1 -Message ('unexpected error: ' + $_.Exception.Message + ' ' + $_.InvocationInfo.PositionMessage)
}
