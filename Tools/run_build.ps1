# Tools\run_build.ps1 - launch a built player with QA save redirection, a session Player.log and the release-smoke scripted steps (spec 9.2/27.6, SHARED_CONTRACTS 10-12, A6 7.3/7.4).
#   -Profile <Development|QACapture|ReleaseWin64> [-Exe <path>] [-Args "<extra player args>"] [-Smoke] [-Capture]
#   QA profiles get -bw-qa-save <qaSaveRoot>\<stamp> so the real save is never opened; Release smoke moves the real save
#   folder aside and restores it byte-for-byte afterwards (never deletes). -Capture records the desktop with ffmpeg ddagrab @60 fps.
# Windows PowerShell 5.1 compatible. Exit 0 pass, 1 player failure / log hits, 2 usage/config, 3 build or tool missing, 4 timeout.
# pfs: patterns/release-windows-powershell @ 2026-07-26  (preamble adapted for 5.1)
[CmdletBinding()]
param(
    [ValidateSet('Development', 'QACapture', 'ReleaseWin64')] [string] $Profile = 'Development',
    [string] $Exe = '',
    [Alias('Args')] [string] $PlayerArgs = '',
    [switch] $Smoke,
    [switch] $Capture,
    [int] $Width = 1920,
    [int] $Height = 1080,
    [switch] $Fullscreen,
    [string] $Scenario = '',
    [int] $Seed = -1,
    [int] $ExitAfterSeconds = 0,
    [int] $TimeoutSeconds = 0,
    [int] $TitleTimeoutSeconds = 30,
    [string] $ConfigPath = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) '_common.ps1')
$ToolsDir = Get-BellwroughtScriptDir -Invocation $MyInvocation
$RepoRoot = Get-BellwroughtRepoRoot -ToolsDir $ToolsDir
$null = Start-BellwroughtLog -RepoRoot $RepoRoot -Name ('run_build_' + $Profile)
$Usage = 'usage: run_build.ps1 -Profile <Development|QACapture|ReleaseWin64> [-Exe <path>] [-Args "<player args>"] [-Smoke] [-Capture] [-Width n -Height n] [-Fullscreen] [-Scenario <name>] [-Seed <uint>] [-ExitAfterSeconds n] [-TimeoutSeconds n] [-ConfigPath <json>]'

$cfg = $null
try {
    $cfg = Read-BellwroughtConfigAt -ToolsDir $ToolsDir -ConfigPath $ConfigPath
    $qaSaveRoot = Get-BellwroughtConfigValue -Config $cfg -Key 'qaSaveRoot' -Required
    $captureRoot = Get-BellwroughtConfigValue -Config $cfg -Key 'captureRoot' -Required
} catch {
    Write-BellwroughtLine $Usage
    Exit-Bellwrought -Code 2 -Message $_.Exception.Message
}

function Split-PlayerArgs([string] $Text) {
    # Tokenises a scalar argument string; double quotes group words (5.1 mis-binds array literals through -File).
    $out = @()
    if ($Text.Trim().Length -eq 0) { return $out }
    foreach ($m in [regex]::Matches($Text, '"([^"]*)"|(\S+)')) {
        if ($m.Groups[1].Success) { $out += $m.Groups[1].Value } else { $out += $m.Groups[2].Value }
    }
    return $out
}

function Get-FolderHashes([string] $Root) {
    $map = @{}
    if (-not (Test-Path -LiteralPath $Root)) { return $map }
    foreach ($f in (Get-ChildItem -LiteralPath $Root -Recurse -File -Attributes !ReparsePoint)) {
        $map[$f.FullName.Substring($Root.Length)] = Get-BellwroughtFileSha256 -Path $f.FullName
    }
    return $map
}

try {
    if ($Exe.Length -eq 0) { $Exe = Get-BellwroughtBuildExe -Config $cfg -Profile $Profile }
    if (-not (Test-Path -LiteralPath $Exe)) { Exit-Bellwrought -Code 3 -Message ($Profile + ' build not found: ' + $Exe + ' (run build_windows.ps1 -Profile ' + $Profile + ')') }
    $isRelease = ($Profile -eq 'ReleaseWin64')
    $stamp = Get-BellwroughtStamp
    $sessionDir = Join-Path (Join-Path $RepoRoot 'Logs') ('run_build_' + $Profile + '_' + $stamp)
    New-Item -ItemType Directory -Path $sessionDir -Force | Out-Null
    $playerLog = Join-Path $sessionDir 'player.log'
    $exeSha = Get-BellwroughtFileSha256 -Path $Exe
    $build7 = 'nogit'
    $reportPath = Join-Path (Split-Path -Parent $Exe) 'build-report.json'
    if (Test-Path -LiteralPath $reportPath) {
        $rep = Read-BellwroughtJson -Path $reportPath
        $c = Get-BellwroughtConfigValue -Config $rep -Key 'commit'
        if ($c -match '^[0-9a-f]{7}') { $build7 = $c.Substring(0, 7) }
    }

    # A smoke run has to end by itself. Without this the player is killed at the timeout and reports exit 4 whether it
    # booted cleanly or hung, which is the opposite of what a smoke test is for. 45 s clears the observed 11.2 s boot
    # with room to spare; pass -ExitAfterSeconds explicitly to override.
    if ($Smoke -and $ExitAfterSeconds -le 0) {
        $ExitAfterSeconds = 45
        Write-BellwroughtLine 'INFO  -Smoke: exit-after-seconds defaulted to 45 s so the player ends the run itself'
    }
    $args = @('-logFile', $playerLog, '-screen-width', "$Width", '-screen-height', "$Height", '-screen-fullscreen', (('0', '1')[[bool] $Fullscreen]))
    $qaSave = ''
    if (-not $isRelease) {
        $qaSave = Join-Path $qaSaveRoot ('run_' + $stamp)
        New-Item -ItemType Directory -Path $qaSave -Force | Out-Null
        $args += @('-bw-qa-save', $qaSave)
        if ($Scenario.Length -gt 0) { $args += @('-bw-scenario', $Scenario) }
        if ($Seed -ge 0) { $args += @('-bw-seed', "$Seed") }
        if ($ExitAfterSeconds -gt 0) { $args += @('-bw-exit-after-seconds', "$ExitAfterSeconds") }
    } else {
        if ($Scenario.Length -gt 0 -or $Seed -ge 0 -or $ExitAfterSeconds -gt 0) { Write-BellwroughtLine 'WARN  Release ignores -bw-* switches (parsed only under BELLWROUGHT_QA); scenario/seed/exit-after are not passed' }
    }
    $args += (Split-PlayerArgs $PlayerArgs)
    if ($TimeoutSeconds -le 0) { if ($ExitAfterSeconds -gt 0) { $TimeoutSeconds = $ExitAfterSeconds + 60 } else { $TimeoutSeconds = 1800 } }

    # Release smoke step 0: move the real save aside (never delete), restore at step 14 with a byte-equal check.
    $saveDir = Get-BellwroughtPersistentDataPath -RepoRoot $RepoRoot
    $asidePath = ''
    $asideHashes = @{}
    if ($isRelease -and $Smoke -and (Test-Path -LiteralPath $saveDir)) {
        $asidePath = Join-Path $qaSaveRoot ('pre-smoke_' + $stamp)
        $asideHashes = Get-FolderHashes $saveDir
        Move-Item -LiteralPath $saveDir -Destination $asidePath
        Write-BellwroughtLine ('SAVE  moved aside ' + $saveDir + ' -> ' + $asidePath + ' (' + $asideHashes.Count + ' file(s))')
    }

    $captureProc = $null
    $mp4 = ''
    if ($Capture) {
        $capDir = Join-Path (Join-Path $captureRoot 'final') ((Get-Date -Format 'yyyy-MM-dd') + '_' + $build7 + '_' + $Profile.ToLowerInvariant())
        if (-not (Test-Path -LiteralPath (Split-Path -Parent (Split-Path -Parent $capDir)))) { $capDir = $sessionDir; Write-BellwroughtLine ('WARN  captureRoot unreachable; recording into ' + $capDir) }
        New-Item -ItemType Directory -Path $capDir -Force | Out-Null
        $mp4 = Join-Path $capDir ('cap_live_' + $Profile.ToLowerInvariant() + '_' + $stamp + '.mp4')
        $captureProc = Start-BellwroughtScreenCapture -Config $cfg -OutputMp4 $mp4 -Framerate 60 -MaxSeconds ($TimeoutSeconds + 30)
    }

    Write-BellwroughtLine ('RUN   "' + $Exe + '" ' + (ConvertTo-BellwroughtArgumentString -ArgumentList $args))
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = $Exe
    $psi.Arguments = ConvertTo-BellwroughtArgumentString -ArgumentList $args
    $psi.UseShellExecute = $false
    $psi.WorkingDirectory = Split-Path -Parent $Exe
    $proc = New-Object System.Diagnostics.Process
    $proc.StartInfo = $psi
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    [void] $proc.Start()
    $titleReadySeconds = -1.0
    $timedOut = $false
    while (-not $proc.WaitForExit(1000)) {
        if ($titleReadySeconds -lt 0 -and (Test-Path -LiteralPath $playerLog)) {
            # The player keeps its log open for writing; an exclusive ReadAllText throws (swallowed) and the title line is never seen.
            $txt = Read-BellwroughtTextShared -Path $playerLog
            if ($txt -match '\[Boot\] Title ready') { $titleReadySeconds = [math]::Round($sw.Elapsed.TotalSeconds, 1); Write-BellwroughtLine ('TITLE ready after ' + $titleReadySeconds + ' s') }
        }
        if ($sw.Elapsed.TotalSeconds -gt $TimeoutSeconds) { $timedOut = $true; try { $proc.Kill() } catch { }; $proc.WaitForExit(); break }
    }
    $sw.Stop()
    $exitCode = $proc.ExitCode
    if ($titleReadySeconds -lt 0 -and (Test-Path -LiteralPath $playerLog)) {
        # Final check after exit (a run shorter than one poll interval): the line exists, its time is at most the run length.
        $final = Read-BellwroughtTextShared -Path $playerLog
        if ($final -match '\[Boot\] Title ready') { $titleReadySeconds = [math]::Round($sw.Elapsed.TotalSeconds, 1); Write-BellwroughtLine ('TITLE ready (seen after exit; upper bound ' + $titleReadySeconds + ' s)') }
    }
    Write-BellwroughtLine ('EXIT  player ' + $exitCode + ' after ' + [math]::Round($sw.Elapsed.TotalSeconds, 1) + ' s')
    if ($captureProc -ne $null) { Stop-BellwroughtScreenCapture -Process $captureProc; if ($mp4.Length -gt 0 -and (Test-Path -LiteralPath $mp4)) { Write-BellwroughtArtifact $mp4 } }

    # Restore the real save (step 14) and prove it is byte-equal.
    $restoreOk = $true
    if ($asidePath.Length -gt 0) {
        if (Test-Path -LiteralPath $saveDir) {
            $smokeSave = Join-Path $qaSaveRoot ('smoke-save_' + $stamp)
            Move-Item -LiteralPath $saveDir -Destination $smokeSave
            Write-BellwroughtLine ('SAVE  smoke-run save kept at ' + $smokeSave)
            Write-BellwroughtArtifact $smokeSave
        }
        Move-Item -LiteralPath $asidePath -Destination $saveDir
        $after = Get-FolderHashes $saveDir
        foreach ($k in $asideHashes.Keys) { if (-not $after.ContainsKey($k) -or $after[$k] -ne $asideHashes[$k]) { $restoreOk = $false; Write-BellwroughtLine ('FAIL  restored save differs: ' + $k) } }
        if ($after.Count -ne $asideHashes.Count) { $restoreOk = $false }
        Write-BellwroughtLine (('OK    ', 'FAIL  ')[!$restoreOk] + 'real save restored to ' + $saveDir + ' (' + $after.Count + ' file(s), byte-equal ' + $restoreOk + ')')
    }

    $hits = @(Test-PlayerLogClean -LogPath $playerLog)
    if ($hits.Count -gt 0) { Write-BellwroughtBlock -Title ('Player.log failure signatures (' + $hits.Count + ')') -Text ($hits -join "`r`n") }
    if (Test-Path -LiteralPath $playerLog) { Write-BellwroughtArtifact $playerLog }
    $runnerMeaning = ''
    if ($exitCode -eq 10) { $runnerMeaning = 'scenario runner: analysis flags' }
    elseif ($exitCode -eq 20) { $runnerMeaning = 'scenario runner: scenario timeout' }
    elseif ($exitCode -eq 30) { $runnerMeaning = 'scenario runner: exception logged' }

    $report = [ordered] @{
        schema = 'bellwrought.smoke-report/1'; profile = $Profile; exe = $Exe; exeSha256 = $exeSha; build7 = $build7
        args = $args; exitCode = $exitCode; exitMeaning = $runnerMeaning; seconds = [math]::Round($sw.Elapsed.TotalSeconds, 1); timedOut = $timedOut
        titleReadySeconds = $titleReadySeconds; titleTimeoutSeconds = $TitleTimeoutSeconds; playerLog = $playerLog; logHits = $hits
        qaSave = $qaSave; realSaveMovedAside = ($asidePath.Length -gt 0); realSaveRestoredByteEqual = $restoreOk; capture = $mp4
        smoke = [bool] $Smoke; utc = (Get-Date).ToUniversalTime().ToString('o')
    }
    $reportFile = Join-Path $sessionDir 'smoke-report.json'
    Write-BellwroughtJson -Path $reportFile -Object $report
    Write-BellwroughtArtifact $reportFile

    if ($timedOut) { Exit-Bellwrought -Code 4 -Message ('player did not exit within ' + $TimeoutSeconds + ' s and was killed') }
    if (-not $restoreOk) { Exit-Bellwrought -Code 1 -Message 'real save directory was not restored byte-equal (kept copies listed above)' }
    if ($Smoke -and $titleReadySeconds -lt 0) { Exit-Bellwrought -Code 1 -Message ('smoke: "[Boot] Title ready" never appeared in ' + $playerLog + ' (limit ' + $TitleTimeoutSeconds + ' s)') }
    if ($Smoke -and $titleReadySeconds -gt $TitleTimeoutSeconds) { Exit-Bellwrought -Code 1 -Message ('smoke: title took ' + $titleReadySeconds + ' s (limit ' + $TitleTimeoutSeconds + ' s)') }
    if ($hits.Count -gt 0) { Exit-Bellwrought -Code 1 -Message ($hits.Count.ToString() + ' Player.log failure signature(s)') }
    if ($exitCode -ne 0) { Exit-Bellwrought -Code 1 -Message ('player exited ' + $exitCode + ' ' + $runnerMeaning) }
    Exit-Bellwrought -Code 0 -Message ($Profile + ' player ran clean; log ' + $playerLog)
} catch {
    Exit-Bellwrought -Code 1 -Message ('unexpected error: ' + $_.Exception.Message + ' ' + $_.InvocationInfo.PositionMessage)
}
