# Tools\run_playmode_tests.ps1 - Unity Test Framework PlayMode via CLI (spec 9.2, SHARED_CONTRACTS 11/14, A6 1.3).
# Runs WITH a graphics device by default (A6: glyph/HUD/camera assertions need one); -NoGraphics adds -nographics.
# Pass/fail comes from the NUnit XML, never from the Editor exit code. Never passes -quit with -runTests.
# Windows PowerShell 5.1 compatible. Exit 0 pass, 1 tests failed, 2 usage/config/lockfile, 3 tool missing, 4 timeout, 5 no results without parsed cause, 198 license.
# pfs: patterns/release-windows-powershell @ 2026-07-26  (preamble adapted for 5.1)
[CmdletBinding()]
param(
    [string] $Filter = '',
    [string] $Category = '',
    [string] $Assembly = '',      # one or more test assembly names, ';'-separated (-> -assemblyNames), e.g. Bellwrought.Tests.PlayMode.Combat
    [int] $TimeoutSeconds = 5400,
    [switch] $NoGraphics,
    [switch] $ClearStaleLock,
    [string] $ConfigPath = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) '_common.ps1')
$ToolsDir = Get-BellwroughtScriptDir -Invocation $MyInvocation
$RepoRoot = Get-BellwroughtRepoRoot -ToolsDir $ToolsDir
$null = Start-BellwroughtLog -RepoRoot $RepoRoot -Name 'run_playmode_tests'

$cfg = $null
try {
    $cfg = Read-BellwroughtConfigAt -ToolsDir $ToolsDir -ConfigPath $ConfigPath
    $null = Get-BellwroughtConfigValue -Config $cfg -Key 'unityEditor' -Required
} catch {
    Write-BellwroughtLine 'usage: run_playmode_tests.ps1 [-Filter <regex>] [-Category <list>] [-Assembly <name[;name]>] [-TimeoutSeconds <n>] [-NoGraphics] [-ClearStaleLock] [-ConfigPath <json>]'
    Exit-Bellwrought -Code 2 -Message $_.Exception.Message
}

try {
    $stamp = Get-BellwroughtStamp
    $outDir = Join-Path $RepoRoot 'TestResults\PlayMode'
    if (-not (Test-Path -LiteralPath $outDir)) { New-Item -ItemType Directory -Path $outDir -Force | Out-Null }
    $xml = Join-Path $outDir ($stamp + '.xml')
    $md = Join-Path $outDir ($stamp + '.md')
    $unityLog = Join-Path (Join-Path $RepoRoot 'Logs') ('run_playmode_tests_unity_' + $stamp + '.log')
    $args = @('-runTests', '-testPlatform', 'PlayMode', '-testResults', $xml)
    if ($Filter.Length -gt 0) { $args += @('-testFilter', $Filter) }
    if ($Category.Length -gt 0) { $args += @('-testCategory', $Category) }
    if ($Assembly.Length -gt 0) { $args += @('-assemblyNames', $Assembly); Write-BellwroughtLine ('INFO  test assemblies: ' + $Assembly + ' (per-domain PlayMode assemblies, D-017)') }
    if ($NoGraphics) { Write-BellwroughtLine 'WARN  PlayMode with -nographics: rendering-dependent tests may not run (A6 1.3)' } else { Write-BellwroughtLine 'INFO  PlayMode runs with a graphics device (default)' }
    $u = Invoke-Unity -Config $cfg -RepoRoot $RepoRoot -UnityArgs $args -UnityLogPath $unityLog -TimeoutSeconds $TimeoutSeconds -ClearStaleLock:$ClearStaleLock -NoGraphics:$NoGraphics
    if (Test-Path -LiteralPath $unityLog) { Write-BellwroughtArtifact $unityLog }
    if ($u.WrapperCode -eq 198 -or $u.WrapperCode -eq 2 -or $u.WrapperCode -eq 3 -or $u.WrapperCode -eq 4) { Exit-Bellwrought -Code $u.WrapperCode -Message $u.Reason }

    $t = Read-TestResults -XmlPath $xml
    if (-not $t.Exists) {
        if ($u.WrapperCode -eq 1) { Exit-Bellwrought -Code 1 -Message ('no results XML and the editor log has failure signatures: ' + $u.Reason) }
        Exit-Bellwrought -Code 5 -Message ('no results XML at ' + $xml + ' (Unity exit ' + $u.ExitCode + '); read ' + $unityLog)
    }
    Write-TestSummaryMarkdown -Results $t -XmlPath $xml -MdPath $md -Platform 'PlayMode' -EditorExit $u.ExitCode
    Write-BellwroughtLine ('TESTS result=' + $t.Result + ' total=' + $t.Total + ' passed=' + $t.PassedCount + ' failed=' + $t.Failed + ' inconclusive=' + $t.Inconclusive + ' skipped=' + $t.Skipped + ' duration=' + $t.Duration + ' s')
    foreach ($f in $t.FailedTests) { Write-BellwroughtLine ('FAILED ' + $f) }
    Write-BellwroughtArtifact $xml
    Write-BellwroughtArtifact $md
    if ($u.WrapperCode -eq 1) { Write-BellwroughtLine ('WARN  editor log carried failure signatures: ' + $u.Reason) }
    if (-not $t.Passed) { Exit-Bellwrought -Code 1 -Message ('PlayMode tests not passed (' + $t.Result + ', failed ' + $t.Failed + ', inconclusive ' + $t.Inconclusive + ', total ' + $t.Total + ')') }
    if ($u.WrapperCode -eq 1) { Exit-Bellwrought -Code 1 -Message 'tests passed but the editor log has failure signatures (see above)' }
    Exit-Bellwrought -Code 0 -Message ('PlayMode ' + $t.PassedCount + '/' + $t.Total + ' passed')
} catch {
    Exit-Bellwrought -Code 1 -Message ('unexpected error: ' + $_.Exception.Message + ' ' + $_.InvocationInfo.PositionMessage)
}
