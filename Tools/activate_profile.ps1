# Tools\activate_profile.ps1 - make one of the three build profiles the Editor's active profile (D-019 integration note).
# The active profile's scripting defines drive Editor compilation, so the BELLWROUGHT_DEV / BELLWROUGHT_QA-gated editor
# assemblies (scene generators, capture tooling) exist only while Development or QACapture is active. Activation schedules
# a recompilation that completes on the next Editor launch, so run this as its own step before regenerate/test/build.
# Windows PowerShell 5.1 compatible. Exit 0 activated, 1 failed, 2 usage/config/lockfile, 3 tool missing, 4 timeout,
# 5 Unity nonzero (unparsed), 198 license.
# pfs: patterns/release-windows-powershell @ 2026-07-26  (preamble adapted for 5.1)
[CmdletBinding()]
param(
    [ValidateSet('Development', 'QACapture', 'ReleaseWin64')] [string] $Profile = 'Development',
    [int] $TimeoutSeconds = 900,
    [switch] $NoGraphics,
    [switch] $ClearStaleLock,
    [string] $ConfigPath = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) '_common.ps1')
$ToolsDir = Get-BellwroughtScriptDir -Invocation $MyInvocation
$RepoRoot = Get-BellwroughtRepoRoot -ToolsDir $ToolsDir
$null = Start-BellwroughtLog -RepoRoot $RepoRoot -Name ('activate_profile_' + $Profile)

$cfg = $null
try {
    $cfg = Read-BellwroughtConfigAt -ToolsDir $ToolsDir -ConfigPath $ConfigPath
    $null = Get-BellwroughtConfigValue -Config $cfg -Key 'unityEditor' -Required
} catch {
    Write-BellwroughtLine 'usage: activate_profile.ps1 [-Profile Development|QACapture|ReleaseWin64] [-TimeoutSeconds <n>] [-NoGraphics] [-ClearStaleLock] [-ConfigPath <json>]'
    Exit-Bellwrought -Code 2 -Message $_.Exception.Message
}

try {
    $stamp = Get-BellwroughtStamp
    $unityLog = Join-Path (Join-Path $RepoRoot 'Logs') ('activate_profile_unity_' + $stamp + '.log')
    # The method calls EditorApplication.Exit itself, so -quit is not passed.
    $args = @('-executeMethod', 'Bellwrought.Editor.BuildCommands.ActivateProfile', '-bwProfile', $Profile)
    $u = Invoke-Unity -Config $cfg -RepoRoot $RepoRoot -UnityArgs $args -UnityLogPath $unityLog -TimeoutSeconds $TimeoutSeconds -ClearStaleLock:$ClearStaleLock -NoGraphics:$NoGraphics
    if (Test-Path -LiteralPath $unityLog) { Write-BellwroughtArtifact $unityLog }
    if ($u.WrapperCode -ne 0) { Exit-Bellwrought -Code $u.WrapperCode -Message $u.Reason }
    $activated = @()
    if (Test-Path -LiteralPath $unityLog) { $activated = @(Select-String -LiteralPath $unityLog -Pattern '\[Profile\] activated ' -SimpleMatch:$false | ForEach-Object { $_.Line }) }
    if ($activated.Count -eq 0) { Exit-Bellwrought -Code 5 -Message ('Unity exited 0 but no "[Profile] activated" line in ' + $unityLog) }
    Write-BellwroughtLine ('INFO  ' + $activated[0].Trim())
    Exit-Bellwrought -Code 0 -Message ('active build profile: ' + $Profile + ' (Editor recompiles with its defines on the next launch)')
} catch {
    Exit-Bellwrought -Code 1 -Message ('unexpected error: ' + $_.Exception.Message + ' ' + $_.InvocationInfo.PositionMessage)
}
