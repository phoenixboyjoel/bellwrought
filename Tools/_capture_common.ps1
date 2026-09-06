# Tools\_capture_common.ps1 - shared deterministic-capture pipeline for capture_combat_lab.ps1 and capture_boss.ps1
# (A6 section 2, D-011, SHARED_CONTRACTS 10/14). Dot-source after _common.ps1. Never run directly.
# Windows PowerShell 5.1 compatible.

function Get-BellwroughtNextTake {
    param([Parameter(Mandatory)] [string] $SessionDir, [Parameter(Mandatory)] [string] $Scenario)
    $n = 1
    if (Test-Path -LiteralPath $SessionDir) {
        foreach ($f in (Get-ChildItem -LiteralPath $SessionDir -File -Filter ($Scenario + '_t*.record.json'))) {
            if ($f.Name -match '_t(\d+)\.record\.json$') { $v = [int] $Matches[1]; if ($v -ge $n) { $n = $v + 1 } }
        }
    }
    return $n
}

function Invoke-BellwroughtScenarioCapture {
    <#
        Runs one deterministic scenario in the QACapture build, assembles the ffmpeg outputs, runs the contact analyzer,
        completes record.json, mirrors the text evidence into the repo and regenerates Docs\CAPTURE_INDEX.md.
        Returns the wrapper exit code (0 pass, 1 failure, 3 build/tool missing, 4 timeout). Never throws for expected failures.
        Runner output contract assumed under -bw-out (B6 owns ScenarioRunner): frames\<camera>\f_%05d.png (or frames\<scenario>_<camera>\),
        *.analysis.json, *.record.json (or record.json); runner exit 0 pass / 10 flags / 20 timeout / 30 exception.
    #>
    param(
        [Parameter(Mandatory)] $Config,
        [Parameter(Mandatory)] [string] $RepoRoot,
        [Parameter(Mandatory)] [string] $ToolsDir,
        [Parameter(Mandatory)] [string] $Scenario,
        [Parameter(Mandatory)] [string] $QCategory,      # combatlab | goldenboss | bosses\<bossid> | ui | performance
        [Parameter(Mandatory)] [string] $RepoCategory,   # CombatLab | GoldenBoss | Bosses\<BossId> | UI
        [string] $Exe = '',
        [string] $Profile = 'QACapture',
        [uint32] $Seed = 1,
        [string] $Cameras = 'gameplay,side,front34,hitbox,root',
        [string] $Purpose = 'contact-evidence',
        [int] $Width = 1920,
        [int] $Height = 1080,
        [int] $TimeoutSeconds = 600,
        [switch] $KeepFrames,
        [string] $IndexPath = ''
    )
    $captureRoot = Get-BellwroughtConfigValue -Config $Config -Key 'captureRoot' -Required
    $qaSaveRoot = Get-BellwroughtConfigValue -Config $Config -Key 'qaSaveRoot' -Required
    if ($Exe.Length -eq 0) { $Exe = Get-BellwroughtBuildExe -Config $Config -Profile $Profile }
    if (-not (Test-Path -LiteralPath $Exe)) { Write-BellwroughtLine ('FAIL  ' + $Profile + ' build not found: ' + $Exe + ' (run build_windows.ps1 -Profile ' + $Profile + ')'); return 3 }
    $analyzer = Join-Path $ToolsDir 'analyze\contact_analyzer.py'
    if (-not (Test-Path -LiteralPath $analyzer)) { Write-BellwroughtLine ('FAIL  analyzer missing: ' + $analyzer); return 3 }
    $py = Resolve-BellwroughtPython -Config $Config
    if (-not (Test-BellwroughtCommand -Name $py.Exe)) { Write-BellwroughtLine ('FAIL  python launcher not available: ' + $py.Exe); return 3 }
    if (-not (Test-Path -LiteralPath (Split-Path -Parent $captureRoot))) { Write-BellwroughtLine ('FAIL  captureRoot not reachable: ' + $captureRoot); return 3 }
    if ($IndexPath.Length -eq 0) { $IndexPath = Join-Path $RepoRoot 'Docs\CAPTURE_INDEX.md' }

    $exeSha = Get-BellwroughtFileSha256 -Path $Exe
    $codeSha = Get-BellwroughtCodeSha256 -ExePath $Exe   # game-code identity; the exe hash is Unity's stub (critic cycle 1)
    $build7 = 'nogit'; $unity = ''; $buildHash = ''
    $reportPath = Join-Path (Split-Path -Parent $Exe) 'build-report.json'
    if (Test-Path -LiteralPath $reportPath) {
        $rep = Read-BellwroughtJson -Path $reportPath
        $c = Get-BellwroughtConfigValue -Config $rep -Key 'commit'
        if ($c -match '^[0-9a-f]{7}') { $build7 = $c.Substring(0, 7); $buildHash = 'git:' + $c }
        $unity = Get-BellwroughtConfigValue -Config $rep -Key 'unityVersion'
    }
    if ($build7 -eq 'nogit') { $g = Get-BellwroughtGitInfo -RepoRoot $RepoRoot; if ($g.Available) { $build7 = $g.Short; $buildHash = 'git:' + $g.Commit } }
    $date = Get-Date -Format 'yyyy-MM-dd'
    $sessionDir = Join-Path (Join-Path $captureRoot $QCategory) ($date + '_' + $build7 + '_' + $Profile.ToLowerInvariant())
    New-Item -ItemType Directory -Path $sessionDir -Force | Out-Null
    $take = Get-BellwroughtNextTake -SessionDir $sessionDir -Scenario $Scenario
    $tnn = 't' + $take.ToString('00')
    $captureId = $date + '_' + $build7 + '_' + $Scenario + '_' + $tnn
    $runDir = Join-Path $sessionDir ('_run_' + $Scenario + '_' + $tnn)
    New-Item -ItemType Directory -Path $runDir -Force | Out-Null
    $playerLog = Join-Path $sessionDir ($Scenario + '_' + $tnn + '.player.log')
    $qaSave = Join-Path $qaSaveRoot ('capture_' + $captureId)
    New-Item -ItemType Directory -Path $qaSave -Force | Out-Null
    Write-BellwroughtLine ('CAPTURE ' + $captureId + ' -> ' + $sessionDir)

    $args = @('-bw-scenario', $Scenario, '-bw-seed', "$Seed", '-bw-capture', 'contact', '-bw-cameras', $Cameras, '-bw-out', $runDir,
              '-bw-qa-save', $qaSave, '-bw-exit-after-seconds', "$TimeoutSeconds", '-logFile', $playerLog,
              '-screen-width', "$Width", '-screen-height', "$Height", '-screen-fullscreen', '0')
    Write-BellwroughtLine ('RUN   "' + $Exe + '" ' + (ConvertTo-BellwroughtArgumentString -ArgumentList $args))
    $r = Invoke-BellwroughtNative -FilePath $Exe -ArgumentList $args -TimeoutSeconds ($TimeoutSeconds + 120)
    Write-BellwroughtLine ('EXIT  runner ' + $r.ExitCode + ' after ' + $r.Seconds + ' s')
    if (Test-Path -LiteralPath $playerLog) { Write-BellwroughtArtifact $playerLog }
    if ($r.TimedOut) { Write-BellwroughtLine 'FAIL  runner did not exit; killed'; return 4 }
    $runnerStatus = 'pass'
    if ($r.ExitCode -eq 10) { $runnerStatus = 'flags' } elseif ($r.ExitCode -eq 20) { $runnerStatus = 'scenario-timeout' } elseif ($r.ExitCode -eq 30) { $runnerStatus = 'exception' } elseif ($r.ExitCode -ne 0) { $runnerStatus = 'exit-' + $r.ExitCode }
    $logHits = @(Test-PlayerLogClean -LogPath $playerLog)
    if ($logHits.Count -gt 0) { Write-BellwroughtBlock -Title ('Player.log failure signatures (' + $logHits.Count + ')') -Text ($logHits -join "`r`n") }

    # Locate runner outputs.
    $analysisSrc = Get-ChildItem -LiteralPath $runDir -Recurse -File -Filter '*.analysis.json' | Select-Object -First 1
    $recordSrc = Get-ChildItem -LiteralPath $runDir -Recurse -File | Where-Object { $_.Name -ieq 'record.json' -or $_.Name -like '*.record.json' } | Select-Object -First 1
    $framesRoot = Join-Path $runDir 'frames'
    $cameraDirs = @()
    if (Test-Path -LiteralPath $framesRoot) { $cameraDirs = @(Get-ChildItem -LiteralPath $framesRoot -Directory | Sort-Object Name) }
    $failed = ($runnerStatus -ne 'pass' -and $runnerStatus -ne 'flags')
    if ($null -eq $analysisSrc) { Write-BellwroughtLine ('FAIL  runner wrote no *.analysis.json under ' + $runDir); $failed = $true }
    if ($cameraDirs.Count -eq 0) { Write-BellwroughtLine ('FAIL  runner wrote no frames under ' + $framesRoot); $failed = $true }

    # ffmpeg assembly per camera: mp4 (libx264 crf 14), 0.25x review, 12-frame strip.
    $ffmpegOk = $true
    $mp4s = @{}; $strips = @{}; $reviews = @{}
    foreach ($camDir in $cameraDirs) {
        $cam = $camDir.Name
        if ($cam.StartsWith($Scenario + '_')) { $cam = $cam.Substring($Scenario.Length + 1) }
        $frames = @(Get-ChildItem -LiteralPath $camDir.FullName -File -Filter 'f_*.png')
        if ($frames.Count -eq 0) { Write-BellwroughtLine ('WARN  no f_*.png frames in ' + $camDir.FullName); continue }
        $pattern = Join-Path $camDir.FullName 'f_%05d.png'
        $base = 'cap_' + $Scenario + '_' + $cam + '_' + $tnn
        $mp4 = Join-Path $sessionDir ($base + '.mp4')
        $review = Join-Path $sessionDir ($base + '_review025.mp4')
        $strip = Join-Path $sessionDir ($base + '_strip.png')
        $a = Invoke-BellwroughtFfmpeg -Config $Config -Arguments @('-y', '-hide_banner', '-loglevel', 'error', '-framerate', '60', '-start_number', '0', '-i', $pattern, '-c:v', 'libx264', '-crf', '14', '-preset', 'medium', '-pix_fmt', 'yuv420p', '-movflags', '+faststart', $mp4)
        if ($a.ExitCode -ne 0) { Write-BellwroughtBlock -Title ('ffmpeg mp4 ' + $cam + ' failed (exit ' + $a.ExitCode + ')') -Text ($a.StdOut + $a.StdErr); $ffmpegOk = $false; continue }
        $b = Invoke-BellwroughtFfmpeg -Config $Config -Arguments @('-y', '-hide_banner', '-loglevel', 'error', '-i', $mp4, '-vf', 'setpts=4*PTS', '-r', '60', '-c:v', 'libx264', '-crf', '18', '-preset', 'fast', '-pix_fmt', 'yuv420p', '-an', $review)
        if ($b.ExitCode -ne 0) { Write-BellwroughtBlock -Title ('ffmpeg review ' + $cam + ' failed (exit ' + $b.ExitCode + ')') -Text ($b.StdOut + $b.StdErr); $ffmpegOk = $false }
        $step = [math]::Max(1, [math]::Ceiling($frames.Count / 12.0))
        $c = Invoke-BellwroughtFfmpeg -Config $Config -Arguments @('-y', '-hide_banner', '-loglevel', 'error', '-framerate', '60', '-start_number', '0', '-i', $pattern, '-vf', ("select='not(mod(n," + $step + "))',scale=320:-1,tile=12x1"), '-frames:v', '1', $strip)
        if ($c.ExitCode -ne 0) { Write-BellwroughtBlock -Title ('ffmpeg strip ' + $cam + ' failed (exit ' + $c.ExitCode + ')') -Text ($c.StdOut + $c.StdErr); $ffmpegOk = $false }
        $mp4s[$cam] = $mp4; $reviews[$cam] = $review; $strips[$cam] = $strip
        Write-BellwroughtArtifact $mp4
        if (Test-Path -LiteralPath $review) { Write-BellwroughtArtifact $review }
        if (Test-Path -LiteralPath $strip) { Write-BellwroughtArtifact $strip }
        Write-BellwroughtLine ('OK    ' + $cam + ': ' + $frames.Count + ' frames -> ' + $base + '.mp4')
    }
    if (-not $ffmpegOk) { $failed = $true }

    # Analyzer (schema validation + flags table).
    $analysisPath = ''; $analysisReport = ''; $analyzerCode = -1; $analysisSummary = $null
    if ($null -ne $analysisSrc) {
        $analysisPath = Join-Path $sessionDir ($Scenario + '_' + $tnn + '.analysis.json')
        Copy-Item -LiteralPath $analysisSrc.FullName -Destination $analysisPath -Force
        $analysisReport = Join-Path $sessionDir ($Scenario + '_' + $tnn + '.analysis.report.md')
        $summaryJson = Join-Path $sessionDir ($Scenario + '_' + $tnn + '.analysis.summary.json')
        $pyArgs = $py.Args + @($analyzer, '--analysis', $analysisPath, '--report', $analysisReport, '--json-out', $summaryJson)
        Write-BellwroughtLine ('RUN   ' + $py.Exe + ' ' + (ConvertTo-BellwroughtArgumentString -ArgumentList $pyArgs))
        $pa = Invoke-BellwroughtNative -FilePath $py.Exe -ArgumentList $pyArgs -TimeoutSeconds 300
        $analyzerCode = $pa.ExitCode
        Write-BellwroughtBlock -Title ('contact_analyzer exit ' + $pa.ExitCode) -Text ($pa.StdOut + $pa.StdErr)
        if (Test-Path -LiteralPath $analysisReport) { Write-BellwroughtArtifact $analysisReport }
        Write-BellwroughtArtifact $analysisPath
        if (Test-Path -LiteralPath $summaryJson) { try { $analysisSummary = Read-BellwroughtJson -Path $summaryJson } catch { } }
        if ($pa.ExitCode -eq 10) { Write-BellwroughtLine 'FAIL  analyzer reported flags (contact rule violated)'; $failed = $true }
        elseif ($pa.ExitCode -ne 0) { Write-BellwroughtLine ('FAIL  analyzer exit ' + $pa.ExitCode + ' (1 = schema invalid, 2 = usage)'); $failed = $true }
    }

    # record.json: start from the runner's record when present, then complete the SHARED_CONTRACTS 14 / A6 2.6 fields.
    $record = [ordered] @{}
    if ($null -ne $recordSrc) {
        try {
            $src = Read-BellwroughtJson -Path $recordSrc.FullName
            foreach ($p in $src.PSObject.Properties) { $record[$p.Name] = $p.Value }
        } catch { Write-BellwroughtLine ('WARN  unreadable runner record ' + $recordSrc.FullName) }
    } else {
        Write-BellwroughtLine 'WARN  runner wrote no record.json; the wrapper synthesises one'
    }
    $record['schema'] = 'bellwrought.capture-record/1'
    $record['captureId'] = $captureId
    $record['buildHash'] = $buildHash
    $record['exeSha256'] = $exeSha
    $record['codeSha256'] = $codeSha
    if ($unity.Length -gt 0) { $record['unity'] = $unity }
    $record['buildProfile'] = $Profile
    $record['scenario'] = $Scenario
    $record['seed'] = $Seed
    $record['resolution'] = @($Width, $Height)
    $record['cameras'] = @($Cameras -split ',')
    if (-not $record.Contains('quality')) { $record['quality'] = 'High' }
    if (-not $record.Contains('inputDevice')) { $record['inputDevice'] = 'script' }
    if (-not $record.Contains('frameRate')) { $record['frameRate'] = @{ mode = 'fixedStep60'; measuredMedianMs = $null } }
    if (-not $record.Contains('debugState')) { $record['debugState'] = @{ overlays = @($record['cameras'] | Where-Object { $_ -eq 'hitbox' -or $_ -eq 'root' }); invincible = $false; slowmo = 1.0; aiFreeze = $false } }
    $record['purpose'] = $Purpose
    if (-not $record.Contains('criticScore')) { $record['criticScore'] = $null }
    if (-not $record.Contains('knownIssue')) { $record['knownIssue'] = $null }
    $primaryCam = 'gameplay'
    if (-not $mp4s.ContainsKey($primaryCam)) { foreach ($k in $mp4s.Keys) { $primaryCam = $k; break } }
    $files = [ordered] @{ mp4 = ''; strip = ''; frames = $framesRoot; analysis = $analysisPath; analysisReport = $analysisReport; playerLog = $playerLog; reviews = @($reviews.Values); allMp4 = @($mp4s.Values) }
    if ($mp4s.ContainsKey($primaryCam)) { $files.mp4 = $mp4s[$primaryCam]; $files.strip = $strips[$primaryCam] }
    $record['files'] = $files
    $record['runner'] = @{ exitCode = $r.ExitCode; status = $runnerStatus; seconds = $r.Seconds; analyzerExit = $analyzerCode; playerLogHits = $logHits.Count }
    if ($null -ne $analysisSummary) { $record['analysisSummary'] = $analysisSummary }
    $record['capturedUtc'] = (Get-Date).ToUniversalTime().ToString('o')
    $record['operator'] = 'agent:B1-wrapper'
    $recordPath = Join-Path $sessionDir ($Scenario + '_' + $tnn + '.record.json')
    Write-BellwroughtJson -Path $recordPath -Object $record
    Write-BellwroughtArtifact $recordPath

    # Repo mirror (text only) + index regeneration.
    $repoDir = Join-Path (Join-Path $RepoRoot 'Captures') $RepoCategory
    New-Item -ItemType Directory -Path $repoDir -Force | Out-Null
    $repoRecord = Join-Path $repoDir ($captureId + '.record.json')
    Copy-Item -LiteralPath $recordPath -Destination $repoRecord -Force
    Write-BellwroughtArtifact $repoRecord
    if ($analysisPath.Length -gt 0 -and (Test-Path -LiteralPath $analysisPath)) {
        $len = (Get-Item -LiteralPath $analysisPath).Length
        if ($len -le 204800) { $repoAnalysis = Join-Path $repoDir ($captureId + '.analysis.json'); Copy-Item -LiteralPath $analysisPath -Destination $repoAnalysis -Force; Write-BellwroughtArtifact $repoAnalysis }
        else { Write-BellwroughtLine ('INFO  analysis.json is ' + $len + ' B (> 200 KB); kept on Q: only') }
    }
    $rows = Update-BellwroughtCaptureIndex -IndexPath $IndexPath -RecordsRoot (Join-Path $RepoRoot 'Captures')
    Write-BellwroughtLine ('INDEX ' + $IndexPath + ' regenerated: ' + $rows + ' row(s)')
    Write-BellwroughtArtifact $IndexPath

    if (-not $KeepFrames -and $ffmpegOk -and $mp4s.Count -gt 0) {
        Remove-Item -LiteralPath $framesRoot -Recurse -Force
        Write-BellwroughtLine 'INFO  frames deleted after MP4 verification (-KeepFrames retains them)'
    }
    if ($logHits.Count -gt 0) { $failed = $true }
    if ($failed) { return 1 }
    return 0
}
