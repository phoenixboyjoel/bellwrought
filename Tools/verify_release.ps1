# Tools\verify_release.ps1 - Release build verification gates (spec 27.4/27.6, A6 7.2-7.5 and 8.3 rule 5, SHARED_CONTRACTS 9/12/14).
#   String-scan of the shipped code (GameAssembly.dll, global-metadata.dat, Managed\*.dll, globalgamemanagers.assets) for
#   dev/QA assemblies and types; scene list from build-report.json; profile facts (no defines, Development Build off);
#   SHA-256 + package size -> Builds\release\<build7>.json; Player.log scan of the latest Release smoke.
#   -FinalGate adds: clean git tree, latest critic cycle build7 + exe sha12 match this build, no commits after the scored commit,
#   full Release scene list present.
# Windows PowerShell 5.1 compatible. Exit 0 pass, 1 any check failed, 2 usage/config, 3 build missing.
# pfs: patterns/release-windows-powershell @ 2026-07-26  (preamble adapted for 5.1)
[CmdletBinding()]
param(
    [string] $BuildDir = '',
    [switch] $FinalGate,
    [switch] $SkipSmokeLog,
    [string] $ConfigPath = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) '_common.ps1')
$ToolsDir = Get-BellwroughtScriptDir -Invocation $MyInvocation
$RepoRoot = Get-BellwroughtRepoRoot -ToolsDir $ToolsDir
$null = Start-BellwroughtLog -RepoRoot $RepoRoot -Name 'verify_release'
$Usage = 'usage: verify_release.ps1 [-BuildDir <dir>] [-FinalGate] [-SkipSmokeLog] [-ConfigPath <json>]'

$cfg = $null
try {
    $cfg = Read-BellwroughtConfigAt -ToolsDir $ToolsDir -ConfigPath $ConfigPath
    $localBuildRoot = Get-BellwroughtConfigValue -Config $cfg -Key 'localBuildRoot' -Required
} catch {
    Write-BellwroughtLine $Usage
    Exit-Bellwrought -Code 2 -Message $_.Exception.Message
}

$script:Failures = New-Object System.Collections.Generic.List[string]
$script:Warnings = New-Object System.Collections.Generic.List[string]
$script:Checks = [ordered] @{}
function Check([string] $Name, [bool] $Ok, [string] $Detail) {
    $script:Checks[$Name] = @{ ok = $Ok; detail = $Detail }
    if ($Ok) { Write-BellwroughtLine ('OK    ' + $Name + ': ' + $Detail) } else { $script:Failures.Add($Name + ': ' + $Detail); Write-BellwroughtLine ('FAIL  ' + $Name + ': ' + $Detail) }
}
function Warn([string] $Name, [string] $Detail) { $script:Warnings.Add($Name + ': ' + $Detail); Write-BellwroughtLine ('WARN  ' + $Name + ': ' + $Detail) }

function Get-Latin1Text([string] $Path) {
    $bytes = [System.IO.File]::ReadAllBytes($Path)
    return [System.Text.Encoding]::GetEncoding(28591).GetString($bytes)
}
function Test-ContainsSymbol([string] $Haystack, [string] $Needle) {
    # ASCII and UTF-16LE forms (IL2CPP metadata is UTF-8; Mono user strings are UTF-16LE).
    if ($Haystack.IndexOf($Needle, [System.StringComparison]::Ordinal) -ge 0) { return $true }
    $sb = New-Object System.Text.StringBuilder
    foreach ($ch in $Needle.ToCharArray()) { [void] $sb.Append($ch); [void] $sb.Append([char] 0) }
    return ($Haystack.IndexOf($sb.ToString(), [System.StringComparison]::Ordinal) -ge 0)
}

try {
    if ($BuildDir.Length -eq 0) { $BuildDir = Join-Path $localBuildRoot 'ReleaseWin64' }
    $exe = Join-Path $BuildDir $script:BwExeName
    if (-not (Test-Path -LiteralPath $exe)) { Exit-Bellwrought -Code 3 -Message ('Release build not found: ' + $exe + ' (run build_windows.ps1 -Profile ReleaseWin64)') }
    $dataDir = Join-Path $BuildDir $script:BwDataDirName
    $reportPath = Join-Path $BuildDir 'build-report.json'
    $report = $null
    if (Test-Path -LiteralPath $reportPath) { $report = Read-BellwroughtJson -Path $reportPath } else { Check 'build-report' $false ('missing ' + $reportPath) }

    # ---- profile facts from build-report.json ----
    $build7 = 'nogit'; $commit = ''
    if ($null -ne $report) {
        $commit = Get-BellwroughtConfigValue -Config $report -Key 'commit'
        if ($commit -match '^[0-9a-f]{7}') { $build7 = $commit.Substring(0, 7) }
        Check 'build-report' $true ('result ' + (Get-BellwroughtConfigValue -Config $report -Key 'result') + ', commit ' + $commit)
        $profile = Get-BellwroughtConfigValue -Config $report -Key 'profile'
        Check 'profile' ($profile -eq 'ReleaseWin64') ('profile ' + $profile)
        $defines = Get-BellwroughtConfigValue -Config $report -Key 'defines'
        Check 'no-profile-defines' ($defines.Length -eq 0) ('defines "' + $defines + '"')
        $dev = Get-BellwroughtConfigValue -Config $report -Key 'developmentBuild' -Default 'True'
        Check 'development-build-off' ($dev -eq 'False') ('developmentBuild ' + $dev)
        $dirty = Get-BellwroughtConfigValue -Config $report -Key 'dirty' -Default 'True'
        if ($FinalGate) { Check 'built-from-clean-tree' ($dirty -eq 'False') ('dirty ' + $dirty) } elseif ($dirty -ne 'False') { Warn 'built-from-clean-tree' ('dirty ' + $dirty + ' (hard fail under -FinalGate)') }
        # ---- scene list (A6 7.2, E23) ----
        $releaseScenes = @('Assets/Bellwrought/Scenes/Bootstrap.unity', 'Assets/Bellwrought/Scenes/Title.unity', 'Assets/Bellwrought/Scenes/UnrungCloister.unity',
            'Assets/Bellwrought/Scenes/Bosses/Morrowfang.unity', 'Assets/Bellwrought/Scenes/Bosses/DameAvel.unity', 'Assets/Bellwrought/Scenes/Bosses/RootCrownedBehemoth.unity',
            'Assets/Bellwrought/Scenes/Bosses/MourningPair.unity', 'Assets/Bellwrought/Scenes/Bosses/CardinalVeyr.unity', 'Assets/Bellwrought/Scenes/Bosses/Odran.unity',
            'Assets/Bellwrought/Scenes/Ending.unity')
        $scenes = @()
        $sp = $report.PSObject.Properties['scenes']
        if ($null -ne $sp -and $null -ne $sp.Value) { $scenes = @($sp.Value | ForEach-Object { ([string] $_).Replace('\', '/') }) }
        $forbidden = @($scenes | Where-Object { $_ -match '(CombatLab|CaptureStage|SampleScene)\.unity$' })
        Check 'no-dev-scenes' ($forbidden.Count -eq 0) ('forbidden scenes: ' + ($forbidden -join ', '))
        $unknown = @($scenes | Where-Object { $releaseScenes -notcontains $_ -and $_ -notmatch '(CombatLab|CaptureStage|SampleScene)\.unity$' })
        Check 'scenes-in-release-list' ($unknown.Count -eq 0) ('outside the Release list: ' + ($unknown -join ', ') + ' (' + $scenes.Count + ' scene(s) built)')
        if ($FinalGate) {
            $missing = @($releaseScenes | Where-Object { $scenes -notcontains $_ })
            Check 'full-release-scene-list' ($missing.Count -eq 0) ('missing: ' + ($missing -join ', '))
        }
    }

    # ---- string scans of shipped code (A6 7.2) ----
    $targets = @()
    foreach ($p in @((Join-Path $BuildDir 'GameAssembly.dll'), (Join-Path $dataDir 'il2cpp_data\Metadata\global-metadata.dat'), (Join-Path $dataDir 'globalgamemanagers.assets'), (Join-Path $dataDir 'globalgamemanagers'))) {
        if (Test-Path -LiteralPath $p) { $targets += $p }
    }
    $managedDir = Join-Path $dataDir 'Managed'
    if (Test-Path -LiteralPath $managedDir) { $targets += @(Get-ChildItem -LiteralPath $managedDir -File -Filter '*.dll' | ForEach-Object { $_.FullName }) }
    Check 'scan-targets-present' ($targets.Count -gt 0) ($targets.Count.ToString() + ' file(s): ' + (($targets | ForEach-Object { Split-Path -Leaf $_ }) -join ', '))
    $hardSymbols = @('Bellwrought.Diagnostics', 'Bellwrought.Capture', 'Bellwrought.Tests', 'nunit.framework', 'ScenarioRunner', 'CombatFrameLab', 'Unity.InputSystem.TestFramework', 'UnityEngine.TestRunner')
    # BELLWROUGHT_DEV/QA/CAPTURE are const strings in Bellwrought.Contracts.Defines, so a literal hit is expected in every build;
    # the enforceable gate for defines is build-report.defines (above). Hits here are reported for investigation.
    $softSymbols = @('BELLWROUGHT_DEV', 'BELLWROUGHT_QA', 'BELLWROUGHT_CAPTURE', 'ProfilerRecorder', '-bw-qa-save', 'qaSaveRoot')
    $hardHits = @(); $softHits = @()
    foreach ($t in $targets) {
        $text = Get-Latin1Text $t
        foreach ($s in $hardSymbols) { if (Test-ContainsSymbol $text $s) { $hardHits += ((Split-Path -Leaf $t) + ' contains "' + $s + '"') } }
        foreach ($s in $softSymbols) { if (Test-ContainsSymbol $text $s) { $softHits += ((Split-Path -Leaf $t) + ' contains "' + $s + '"') } }
    }
    Check 'no-dev-qa-symbols' ($hardHits.Count -eq 0) ($hardHits -join '; ')
    foreach ($h in $softHits) { Warn 'investigate-symbol' $h }
    foreach ($dll in @('Bellwrought.Diagnostics.dll', 'Bellwrought.Capture.dll', 'Bellwrought.Tests.EditMode.dll', 'Bellwrought.Tests.PlayMode.dll', 'nunit.framework.dll')) {
        if (Test-Path -LiteralPath (Join-Path $managedDir $dll)) { Check ('absent-' + $dll) $false ('shipped in ' + $managedDir) }
    }

    # ---- hashes and size (A6 7.5) ----
    $exeSha = Get-BellwroughtFileSha256 -Path $exe
    $size = Get-BellwroughtDirectorySize -Path $BuildDir
    Write-BellwroughtLine ('SHA   ' + $exe + ' sha256 ' + $exeSha + '; package ' + $size + ' B (' + [math]::Round($size / 1MB, 1) + ' MB)')
    $zip = ''; $zipSha = ''; $zipBytes = 0
    $buildRecord = Join-Path (Join-Path (Join-Path $RepoRoot 'Builds') 'ReleaseWin64') ($build7 + '.json')
    if (Test-Path -LiteralPath $buildRecord) {
        $br = Read-BellwroughtJson -Path $buildRecord
        $zip = Get-BellwroughtConfigValue -Config $br -Key 'zip'
        if ($zip.Length -gt 0 -and (Test-Path -LiteralPath $zip)) { $zipSha = Get-BellwroughtFileSha256 -Path $zip; $zipBytes = (Get-Item -LiteralPath $zip).Length; Write-BellwroughtLine ('ZIP   ' + $zip + ' sha256 ' + $zipSha + ' ' + $zipBytes + ' B') }
        else { Warn 'archive' ('no archive zip recorded/found for ' + $build7 + ' (build_windows.ps1 -Profile ReleaseWin64 writes it)') }
        $recordedSha = Get-BellwroughtConfigValue -Config $br -Key 'exeSha256'
        if ($recordedSha.Length -gt 0) { Check 'exe-sha-matches-build-record' ($recordedSha -eq $exeSha) ('build record ' + $recordedSha.Substring(0, 12) + ' vs exe ' + $exeSha.Substring(0, 12)) }
    } else { Warn 'build-record' ('no Builds\ReleaseWin64\' + $build7 + '.json') }

    # ---- Player.log of the latest Release smoke (A6 7.4) ----
    $smokeLog = ''
    $smokeDirs = @(Get-ChildItem -LiteralPath (Join-Path $RepoRoot 'Logs') -Directory -Filter 'run_build_ReleaseWin64_*' -ErrorAction SilentlyContinue | Sort-Object Name -Descending)
    foreach ($d in $smokeDirs) { $cand = Join-Path $d.FullName 'player.log'; if (Test-Path -LiteralPath $cand) { $smokeLog = $cand; break } }
    if ($smokeLog.Length -gt 0) {
        $hits = @(Test-PlayerLogClean -LogPath $smokeLog)
        if ($hits.Count -gt 0) { Write-BellwroughtBlock -Title ('Player.log failure signatures (' + $hits.Count + ')') -Text ($hits -join "`r`n") }
        Check 'smoke-player-log-clean' ($hits.Count -eq 0) ($smokeLog + ' (' + $hits.Count + ' hit(s))')
        $infoLines = @(Get-Content -LiteralPath $smokeLog | Where-Object { $_ -match '^\[(\w+)\]' -and $_ -notmatch '^\[(Boot|Save|Scene)\]' })
        if ($infoLines.Count -gt 0) { Warn 'release-info-log-whitelist' ($infoLines.Count.ToString() + ' tagged line(s) outside [Boot]/[Save]/[Scene], first: ' + $infoLines[0]) }
        Write-BellwroughtArtifact $smokeLog
    } elseif ($SkipSmokeLog -and -not $FinalGate) { Warn 'smoke-player-log' 'skipped (-SkipSmokeLog)' }
    else { Check 'smoke-player-log' $false 'no Release smoke Player.log under Logs\run_build_ReleaseWin64_*\ (run run_build.ps1 -Profile ReleaseWin64 -Smoke)' }

    # ---- final gate: tree, critic cycle hash, commit (A6 8.3 rule 5; SHARED_CONTRACTS 14) ----
    if ($FinalGate) {
        $git = Get-BellwroughtGitInfo -RepoRoot $RepoRoot -IgnoreDirtyPrefixes @()
        Check 'git-available' $git.Available ('HEAD ' + $git.Short)
        Check 'git-clean-tree' (-not $git.Dirty) (($git.DirtyLines.Count).ToString() + ' change(s)')
        Check 'head-matches-build' ($git.Available -and $git.Short -eq $build7) ('HEAD ' + $git.Short + ' vs build ' + $build7)
        $cycleFiles = @()
        $cc = Join-Path $RepoRoot 'Docs\CRITIC_CYCLES.md'
        if (Test-Path -LiteralPath $cc) { $cycleFiles += $cc }
        $ccDir = Join-Path $RepoRoot 'Reports\CriticCycles'
        if (Test-Path -LiteralPath $ccDir) { $cycleFiles += @(Get-ChildItem -LiteralPath $ccDir -File -Filter 'cycle-*.md' | ForEach-Object { $_.FullName }) }
        $best = $null
        foreach ($f in $cycleFiles) {
            foreach ($line in (Get-Content -LiteralPath $f)) {
                if ($line -match '^##\s*Cycle\s+(\d+)\s+\S+\s+(\S+)\s+\S+\s+build\s+([0-9a-f]{7})\s+\S+\s+exe sha256\s+([0-9a-f]{6,64})') {
                    $n = [int] $Matches[1]
                    if ($null -eq $best -or $n -gt $best.N) { $best = @{ N = $n; Date = $Matches[2]; Build7 = $Matches[3]; Sha = $Matches[4]; File = $f } }
                }
            }
        }
        if ($null -eq $best) { Check 'critic-cycle-present' $false 'no "## Cycle <n> - <date> - build <git7> - exe sha256 <sha12>" header in Docs\CRITIC_CYCLES.md or Reports\CriticCycles\cycle-*.md' }
        else {
            Check 'critic-cycle-present' $true ('cycle ' + $best.N + ' (' + $best.Date + ') in ' + (Split-Path -Leaf $best.File))
            Check 'critic-cycle-build-matches' ($best.Build7 -eq $build7) ('scored build ' + $best.Build7 + ' vs this build ' + $build7)
            Check 'critic-cycle-exe-sha-matches' ($exeSha.StartsWith($best.Sha)) ('scored sha ' + $best.Sha + ' vs exe ' + $exeSha.Substring(0, 12))
            if ($git.Available) {
                $rl = Invoke-BellwroughtNative -FilePath 'git' -ArgumentList @('-C', $RepoRoot, 'rev-list', '--count', ($best.Build7 + '..HEAD')) -TimeoutSeconds 60
                if ($rl.ExitCode -eq 0) { $after = [int] ('0' + $rl.StdOut.Trim()); Check 'no-commits-after-scored' ($after -eq 0) ($after.ToString() + ' commit(s) after ' + $best.Build7) }
                else { Check 'no-commits-after-scored' $false ('git rev-list failed for ' + $best.Build7 + ': ' + $rl.StdErr.Trim()) }
            }
        }
    }

    # ---- committed release record (SHARED_CONTRACTS 14) ----
    $result = 'PASS'
    if ($script:Failures.Count -gt 0) { $result = 'FAIL' }
    $record = [ordered] @{
        schema = 'bellwrought.release-verification/1'; build7 = $build7; commit = $commit; exe = $exe; exeSha256 = $exeSha; packageBytes = $size
        zip = $zip; zipSha256 = $zipSha; zipBytes = $zipBytes; buildDir = $BuildDir; finalGate = [bool] $FinalGate; result = $result
        verifiedUtc = (Get-Date).ToUniversalTime().ToString('o'); checks = $script:Checks; warnings = @($script:Warnings); failures = @($script:Failures)
    }
    $recordPath = Join-Path (Join-Path (Join-Path $RepoRoot 'Builds') 'release') ($build7 + '.json')
    Write-BellwroughtJson -Path $recordPath -Object $record
    Write-BellwroughtArtifact $recordPath
    if ($script:Failures.Count -gt 0) { Exit-Bellwrought -Code 1 -Message ($script:Failures.Count.ToString() + ' release check(s) failed, ' + $script:Warnings.Count + ' warning(s)') }
    Exit-Bellwrought -Code 0 -Message ('release verified: ' + $exe + ' sha256 ' + $exeSha + ' (' + $script:Warnings.Count + ' warning(s))')
} catch {
    Exit-Bellwrought -Code 1 -Message ('unexpected error: ' + $_.Exception.Message + ' ' + $_.InvocationInfo.PositionMessage)
}
