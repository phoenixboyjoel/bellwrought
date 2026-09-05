# Tools\regenerate_unity_content.ps1 - regenerate data assets through Bellwrought.Editor.ContentCommands.Regenerate (spec 9.2, SHARED_CONTRACTS 9).
# Windows PowerShell 5.1 compatible. Exit 0 pass, 1 content errors, 2 usage/config/lockfile, 3 tool missing, 4 timeout, 5 Unity nonzero (unparsed), 198 license.
# pfs: patterns/release-windows-powershell @ 2026-07-26  (preamble adapted for 5.1)
[CmdletBinding()]
param(
    [int] $TimeoutSeconds = 1800,
    [switch] $NoGraphics,
    [switch] $ClearStaleLock,
    [string] $ConfigPath = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) '_common.ps1')
$ToolsDir = Get-BellwroughtScriptDir -Invocation $MyInvocation
$RepoRoot = Get-BellwroughtRepoRoot -ToolsDir $ToolsDir
$null = Start-BellwroughtLog -RepoRoot $RepoRoot -Name 'regenerate_unity_content'

$cfg = $null
try {
    $cfg = Read-BellwroughtConfigAt -ToolsDir $ToolsDir -ConfigPath $ConfigPath
    $null = Get-BellwroughtConfigValue -Config $cfg -Key 'unityEditor' -Required
} catch {
    Write-BellwroughtLine 'usage: regenerate_unity_content.ps1 [-TimeoutSeconds <n>] [-NoGraphics] [-ClearStaleLock] [-ConfigPath <json>]'
    Exit-Bellwrought -Code 2 -Message $_.Exception.Message
}

try {
    $stamp = Get-BellwroughtStamp
    $logDir = Join-Path $RepoRoot 'Logs'
    $report = Join-Path $logDir ('content-report_' + $stamp + '.json')
    $unityLog = Join-Path $logDir ('regenerate_unity_content_unity_' + $stamp + '.log')
    # The method calls EditorApplication.Exit itself, so -quit is not passed.
    $args = @('-executeMethod', 'Bellwrought.Editor.ContentCommands.Regenerate', '-bwReport', $report)
    $u = Invoke-Unity -Config $cfg -RepoRoot $RepoRoot -UnityArgs $args -UnityLogPath $unityLog -TimeoutSeconds $TimeoutSeconds -ClearStaleLock:$ClearStaleLock -NoGraphics:$NoGraphics
    if (Test-Path -LiteralPath $unityLog) { Write-BellwroughtArtifact $unityLog }
    if ($u.WrapperCode -ne 0) { Exit-Bellwrought -Code $u.WrapperCode -Message $u.Reason }
    if (-not (Test-Path -LiteralPath $report)) { Exit-Bellwrought -Code 5 -Message ('Unity exited 0 but wrote no content report at ' + $report) }
    $r = Read-BellwroughtJson -Path $report
    $errors = [int] (Get-BellwroughtConfigValue -Config $r -Key 'errors' -Default '0')
    $generated = [int] (Get-BellwroughtConfigValue -Config $r -Key 'generated' -Default '0')
    $warnings = [int] (Get-BellwroughtConfigValue -Config $r -Key 'warnings' -Default '0')
    Write-BellwroughtArtifact $report
    if ($errors -gt 0) { Exit-Bellwrought -Code 1 -Message ($errors.ToString() + ' content validation error(s); see ' + $report) }
    Exit-Bellwrought -Code 0 -Message ('regenerated ' + $generated + ' asset(s), ' + $warnings + ' warning(s)')
} catch {
    Exit-Bellwrought -Code 1 -Message ('unexpected error: ' + $_.Exception.Message + ' ' + $_.InvocationInfo.PositionMessage)
}
