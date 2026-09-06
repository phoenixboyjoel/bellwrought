# Tools\build_windows.ps1 - build one Build Profile through Bellwrought.Editor.BuildCommands.Build (spec 9.2/9.5, SHARED_CONTRACTS 9/14, A6 7.1).
#   -Profile Development | QACapture | ReleaseWin64  -> <localBuildRoot>\<Profile>\BELLWROUGHT.exe + build-report.json
#   Builds\<Profile>\<build7>.json (committed: sha256 + size); ReleaseWin64 is zipped to
#   <buildArchiveRoot>\PFS_BELLW_ReleaseWin64_v<M>.<m>_<yyyy-MM-dd>.zip (studio artifact name).
# Windows PowerShell 5.1 compatible. Exit 0 pass, 1 build failed, 2 usage/config/lockfile, 3 tool missing, 4 timeout, 5 Unity nonzero (unparsed), 198 license.
# pfs: patterns/release-windows-powershell @ 2026-07-26  (preamble adapted for 5.1)
[CmdletBinding()]
param(
    [ValidateSet('Development', 'QACapture', 'ReleaseWin64')] [string] $Profile = 'Development',
    [string] $Version = '',
    [int] $TimeoutSeconds = 3600,
    [switch] $NoGraphics,
    [switch] $ClearStaleLock,
    [switch] $NoArchive,
    [switch] $Mono,               # ReleaseWin64 only: build with the Mono backend instead of IL2CPP (-> -bwMono; recorded in build-report.json)
    [string] $ConfigPath = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) '_common.ps1')
$ToolsDir = Get-BellwroughtScriptDir -Invocation $MyInvocation
$RepoRoot = Get-BellwroughtRepoRoot -ToolsDir $ToolsDir
$null = Start-BellwroughtLog -RepoRoot $RepoRoot -Name ('build_windows_' + $Profile)

$cfg = $null
try {
    $cfg = Read-BellwroughtConfigAt -ToolsDir $ToolsDir -ConfigPath $ConfigPath
    $null = Get-BellwroughtConfigValue -Config $cfg -Key 'unityEditor' -Required
    $localBuildRoot = Get-BellwroughtConfigValue -Config $cfg -Key 'localBuildRoot' -Required
    $buildArchiveRoot = Get-BellwroughtConfigValue -Config $cfg -Key 'buildArchiveRoot' -Required
} catch {
    Write-BellwroughtLine 'usage: build_windows.ps1 -Profile <Development|QACapture|ReleaseWin64> [-Version <M.m.p>] [-Mono] [-TimeoutSeconds <n>] [-NoGraphics] [-ClearStaleLock] [-NoArchive] [-ConfigPath <json>]'
    Exit-Bellwrought -Code 2 -Message $_.Exception.Message
}

try {
    if ($Version.Length -eq 0) { $Version = Get-BellwroughtProjectSetting -RepoRoot $RepoRoot -Key 'bundleVersion' -Default '0.0.0' }
    if ($Version -notmatch '^\d+\.\d+(\.\d+)?') { Exit-Bellwrought -Code 2 -Message ('version must look like M.m[.p]: "' + $Version + '"') }
    $stamp = Get-BellwroughtStamp
    $outDir = Join-Path $localBuildRoot $Profile
    if (-not (Test-Path -LiteralPath $outDir)) { New-Item -ItemType Directory -Path $outDir -Force | Out-Null }
    $exe = Join-Path $outDir $script:BwExeName
    $reportPath = Join-Path $outDir 'build-report.json'
    if (Test-Path -LiteralPath $reportPath) { Remove-Item -LiteralPath $reportPath -Force }
    $unityLog = Join-Path (Join-Path $RepoRoot 'Logs') ('build_windows_' + $Profile + '_unity_' + $stamp + '.log')
    $gitBefore = Get-BellwroughtGitInfo -RepoRoot $RepoRoot
    if ($Profile -eq 'ReleaseWin64' -and $gitBefore.Dirty) { Write-BellwroughtLine ('WARN  building Release from a dirty tree (' + $gitBefore.DirtyLines.Count + ' change(s)); verify_release.ps1 -FinalGate will refuse it') }

    # BuildCommands.Build ends in EditorApplication.Exit, so -quit is not passed.
    $args = @('-executeMethod', 'Bellwrought.Editor.BuildCommands.Build', '-bwProfile', $Profile, '-bwOut', $outDir, '-bwVersion', $Version)
    if ($Mono) {
        if ($Profile -ne 'ReleaseWin64') { Write-BellwroughtLine ('INFO  -Mono has no effect on ' + $Profile + ' (Development and QACapture already build with Mono; SHARED_CONTRACTS 9)') }
        else { Write-BellwroughtLine 'INFO  ReleaseWin64 with the Mono backend (-bwMono); the IL2CPP decision must be recorded in DECISIONS.md' }
        $args += '-bwMono'
    }
    $u = Invoke-Unity -Config $cfg -RepoRoot $RepoRoot -UnityArgs $args -UnityLogPath $unityLog -TimeoutSeconds $TimeoutSeconds -ClearStaleLock:$ClearStaleLock -NoGraphics:$NoGraphics
    if (Test-Path -LiteralPath $unityLog) { Write-BellwroughtArtifact $unityLog }
    if ($u.WrapperCode -ne 0) { Exit-Bellwrought -Code $u.WrapperCode -Message $u.Reason }
    if (-not (Test-Path -LiteralPath $reportPath)) { Exit-Bellwrought -Code 5 -Message ('Unity exited 0 but wrote no ' + $reportPath) }
    $report = Read-BellwroughtJson -Path $reportPath
    Write-BellwroughtArtifact $reportPath
    $result = Get-BellwroughtConfigValue -Config $report -Key 'result' -Default 'unknown'
    if ($result -ne 'Succeeded') { Exit-Bellwrought -Code 1 -Message ('build result ' + $result + ' (errors ' + (Get-BellwroughtConfigValue -Config $report -Key 'errors' -Default '?') + '); see ' + $unityLog) }
    if (-not (Test-Path -LiteralPath $exe)) { Exit-Bellwrought -Code 1 -Message ('build reported Succeeded but the executable is missing: ' + $exe) }

    $commit = Get-BellwroughtConfigValue -Config $report -Key 'commit' -Default $gitBefore.Commit
    $build7 = 'nogit'
    if ($commit -match '^[0-9a-f]{7}') { $build7 = $commit.Substring(0, 7) }
    $exeSha = Get-BellwroughtFileSha256 -Path $exe
    $codeSha = Get-BellwroughtCodeSha256 -ExePath $exe   # identity of the game code (the exe is Unity's stub)
    $size = Get-BellwroughtDirectorySize -Path $outDir
    Write-BellwroughtLine ('BUILT ' + $exe + ' exe-sha256 ' + $exeSha + ' code-sha256 ' + $codeSha + ' package ' + [math]::Round($size / 1MB, 1) + ' MB')
    Write-BellwroughtArtifact $exe

    $record = [ordered] @{
        schema = 'bellwrought.build-record/1'; profile = $Profile; commit = $commit; build7 = $build7
        dirty = [bool] (Get-BellwroughtConfigValue -Config $report -Key 'dirty' -Default 'True')
        version = $Version; unity = (Get-BellwroughtConfigValue -Config $report -Key 'unityVersion' -Default '')
        builtUtc = (Get-BellwroughtConfigValue -Config $report -Key 'builtUtc' -Default ''); exe = $exe; exeSha256 = $exeSha; codeSha256 = $codeSha
        packageBytes = $size; defines = (Get-BellwroughtConfigValue -Config $report -Key 'defines' -Default '')
        scriptingBackend = (Get-BellwroughtConfigValue -Config $report -Key 'scriptingBackend' -Default '')
        developmentBuild = [bool] (Get-BellwroughtConfigValue -Config $report -Key 'developmentBuild' -Default 'False')
        buildOptions = (Get-BellwroughtConfigValue -Config $report -Key 'buildOptions' -Default '')
        requestedBackend = (Get-BellwroughtConfigValue -Config $report -Key 'requestedBackend' -Default '')
        monoForced = [bool] (Get-BellwroughtConfigValue -Config $report -Key 'monoForced' -Default 'False')
        frameTimingStats = [bool] (Get-BellwroughtConfigValue -Config $report -Key 'frameTimingStats' -Default 'False')
        strippingLevel = (Get-BellwroughtConfigValue -Config $report -Key 'strippingLevel' -Default '')
        profileDevelopmentFlag = (Get-BellwroughtConfigValue -Config $report -Key 'profileDevelopmentFlag' -Default '')
        playerSettingsRestored = [bool] (Get-BellwroughtConfigValue -Config $report -Key 'playerSettingsRestored' -Default 'False')
        scenes = @($report.scenes); zip = ''; zipSha256 = ''; zipBytes = 0
    }
    Write-BellwroughtLine ('PROFILE ' + $Profile + ': backend ' + $record.scriptingBackend + ' (requested ' + $record.requestedBackend + $(if ($record.monoForced) { ', -Mono' } else { '' }) + '), options [' + $record.buildOptions + '], frameTimingStats ' + $record.frameTimingStats + ', stripping ' + $record.strippingLevel + ', defines [' + $record.defines + '], ' + @($record.scenes).Count + ' scene(s), playerSettingsRestored ' + $record.playerSettingsRestored)
    if (-not $record.playerSettingsRestored) { Write-BellwroughtLine 'WARN  BuildCommands could not restore PlayerSettings after the build; ProjectSettings/ProjectSettings.asset may be dirty (check git status)' }

    if ($Profile -eq 'ReleaseWin64' -and -not $NoArchive) {
        if (-not (Test-Path -LiteralPath $buildArchiveRoot)) { Exit-Bellwrought -Code 2 -Message ('buildArchiveRoot not reachable: ' + $buildArchiveRoot) }
        $mm = ($Version -split '\.')[0] + '.' + ($Version -split '\.')[1]
        $zip = Join-Path $buildArchiveRoot ('PFS_BELLW_ReleaseWin64_v' + $mm + '_' + (Get-Date -Format 'yyyy-MM-dd') + '.zip')
        if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
        Compress-Archive -Path (Join-Path $outDir '*') -DestinationPath $zip -CompressionLevel Optimal
        $record.zip = $zip
        $record.zipSha256 = Get-BellwroughtFileSha256 -Path $zip
        $record.zipBytes = (Get-Item -LiteralPath $zip).Length
        Write-BellwroughtLine ('ARCHIVED ' + $zip + ' sha256 ' + $record.zipSha256 + ' ' + [math]::Round($record.zipBytes / 1MB, 1) + ' MB')
        Write-BellwroughtArtifact $zip
    }

    $recordDir = Join-Path (Join-Path $RepoRoot 'Builds') $Profile
    $recordPath = Join-Path $recordDir ($build7 + '.json')
    Write-BellwroughtJson -Path $recordPath -Object $record
    Write-BellwroughtArtifact $recordPath
    Exit-Bellwrought -Code 0 -Message ($Profile + ' built: ' + $exe)
} catch {
    Exit-Bellwrought -Code 1 -Message ('unexpected error: ' + $_.Exception.Message + ' ' + $_.InvocationInfo.PositionMessage)
}
