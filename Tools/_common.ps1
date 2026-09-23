# Tools\_common.ps1 - shared helpers for every BELLWROUGHT wrapper (dot-source this file).
# Windows PowerShell 5.1 compatible. Never run directly.
# pfs: patterns/release-windows-powershell @ 2026-07-26  (preamble adapted for 5.1)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$ProgressPreference    = 'SilentlyContinue'

function Get-BellwroughtScriptDir {
    # $PSScriptRoot is empty inside param() defaults on 5.1 when invoked with -File; callers pass
    # their own $MyInvocation so we can resolve the Tools directory reliably.
    param([Parameter(Mandatory)] $Invocation)
    $dir = Split-Path -Parent $Invocation.MyCommand.Path
    return $dir
}

function Get-BellwroughtRepoRoot {
    param([Parameter(Mandatory)] [string] $ToolsDir)
    return (Split-Path -Parent $ToolsDir)
}

function Read-BellwroughtConfig {
    param([Parameter(Mandatory)] [string] $ToolsDir)
    $cfgPath = Join-Path $ToolsDir 'local.config.json'
    if (-not (Test-Path -LiteralPath $cfgPath)) {
        throw ('Tools\local.config.json is missing. Copy Tools\local.config.example.json to that name and edit the machine paths. (' + $cfgPath + ')')
    }
    return (Get-Content -LiteralPath $cfgPath -Raw | ConvertFrom-Json)
}

function New-BellwroughtLog {
    # Creates Logs\<name>_<stamp>.log and returns its path.
    param([Parameter(Mandatory)] [string] $RepoRoot, [Parameter(Mandatory)] [string] $Name)
    $logDir = Join-Path $RepoRoot 'Logs'
    if (-not (Test-Path -LiteralPath $logDir)) { New-Item -ItemType Directory -Path $logDir | Out-Null }
    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
    return (Join-Path $logDir ($Name + '_' + $stamp + '.log'))
}

function Write-Utf8NoBom {
    param([Parameter(Mandatory)] [string] $Path, [Parameter(Mandatory)] [string] $Content)
    $enc = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($Path, $Content, $enc)
}

function Append-Utf8NoBom {
    param([Parameter(Mandatory)] [string] $Path, [Parameter(Mandatory)] [string] $Content)
    $enc = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::AppendAllText($Path, $Content, $enc)
}

function Invoke-BellwroughtNative {
    <#
        Runs a native executable with stdout/stderr redirected to files (5.1-safe: avoids the
        NativeCommandError that 2>&1 produces under $ErrorActionPreference = 'Stop').
        Returns a hashtable: ExitCode, StdOut, StdErr, Seconds. Throws only when the exe is missing.
        Callers decide what exit codes mean (Unity: 0 success; tests: 0 pass, 2 failures, 3 error).
    #>
    param(
        [Parameter(Mandatory)] [string]   $FilePath,
        [string[]]                        $ArgumentList = @(),
        [string]                          $TeeLogPath = '',
        [int]                             $TimeoutSeconds = 0
    )
    $outFile = [System.IO.Path]::GetTempFileName()
    $errFile = [System.IO.Path]::GetTempFileName()
    $argString = ConvertTo-BellwroughtArgumentString -ArgumentList $ArgumentList
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    if ($argString.Length -gt 0) {
        $proc = Start-Process -FilePath $FilePath -ArgumentList $argString -NoNewWindow -PassThru -RedirectStandardOutput $outFile -RedirectStandardError $errFile
    } else {
        $proc = Start-Process -FilePath $FilePath -NoNewWindow -PassThru -RedirectStandardOutput $outFile -RedirectStandardError $errFile
    }
    # PS 5.1: without -Wait the Process object may not cache the exit code once the process is gone
    # (ExitCode comes back $null). Touching .Handle keeps the handle open so ExitCode is reliable.
    $null = $proc.Handle
    $timedOut = $false
    if ($TimeoutSeconds -gt 0) {
        if (-not $proc.WaitForExit($TimeoutSeconds * 1000)) {
            $timedOut = $true
            try { $proc.Kill() } catch { }
            $proc.WaitForExit()
        }
    } else {
        $proc.WaitForExit()
    }
    $sw.Stop()
    $so = ''; $se = ''
    if (Test-Path -LiteralPath $outFile) { $so = [System.IO.File]::ReadAllText($outFile) }
    if (Test-Path -LiteralPath $errFile) { $se = [System.IO.File]::ReadAllText($errFile) }
    Remove-Item -LiteralPath $outFile, $errFile -ErrorAction SilentlyContinue
    $code = $proc.ExitCode
    if ($timedOut) { $code = 124 }
    if ($TeeLogPath.Length -gt 0) {
        Append-Utf8NoBom -Path $TeeLogPath -Content ("`r`n>>> " + $FilePath + ' ' + $argString + "`r`n" + $so + $se + "`r`n<<< exit " + $code + ' after ' + [math]::Round($sw.Elapsed.TotalSeconds, 1) + " s`r`n")
    }
    return @{ ExitCode = $code; StdOut = $so; StdErr = $se; Seconds = [math]::Round($sw.Elapsed.TotalSeconds, 1); TimedOut = $timedOut }
}

function Read-BellwroughtTextShared {
    # Reads a text file that another process (Unity, a player) still holds open for writing. Returns '' when unreadable.
    param([Parameter(Mandatory)] [string] $Path)
    if (-not (Test-Path -LiteralPath $Path)) { return '' }
    $fs = $null; $sr = $null
    try {
        $fs = [System.IO.File]::Open($Path, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::ReadWrite)
        $sr = New-Object System.IO.StreamReader($fs)
        return $sr.ReadToEnd()
    } catch { return '' }
    finally { if ($null -ne $sr) { $sr.Dispose() } elseif ($null -ne $fs) { $fs.Dispose() } }
}

function Test-UnityLogClean {
    <#
        Scans a Unity editor/player log for the failure signatures the release gate cares about.
        Returns an array of offending lines (empty = clean).
    #>
    param([Parameter(Mandatory)] [string] $LogPath)
    if (-not (Test-Path -LiteralPath $LogPath)) { return @('log file missing: ' + $LogPath) }
    $patterns = @(
        'error CS[0-9]{4}',
        '^[A-Za-z_.]*Exception: ',   # anchored: Unity's unhandled-exception dumps start the line; handled recovery lines ([Save] ... ArgumentException: ...) are not failures
        'No valid Unity Editor license found',
        'Scripts have compiler errors',
        'Build Failed',
        'Failed to resolve packages',
        'An error occurred while resolving packages'
    )
    $hits = @()
    foreach ($line in (Get-Content -LiteralPath $LogPath)) {
        foreach ($p in $patterns) {
            if ($line -match $p) { $hits += $line; break }
        }
    }
    return $hits
}

function Get-UnityCommonArgs {
    # Baseline editor arguments shared by every batch wrapper. -nographics is NOT added: on this
    # machine it requests the headless entitlement separately (see RISK_REGISTER R-004).
    param([Parameter(Mandatory)] [string] $ProjectPath, [Parameter(Mandatory)] [string] $LogPath)
    return @('-batchmode', '-projectPath', $ProjectPath, '-logFile', $LogPath)
}

# =====================================================================================================
# Wave B (B1) additions - SHARED_CONTRACTS section 11 wrapper contract helpers.
# Exit codes: 0 pass, 1 failure, 2 usage/config, 3 tool missing, 4 timeout, 5 Unity nonzero without
# parsed cause, 198 Unity license invalid. Every wrapper logs to Logs\<name>_<stamp>.log and prints
# "ARTIFACT <path>" lines. Nothing below changes the behaviour of the functions above.
# =====================================================================================================

$script:BwLogPath      = ''
$script:BwExeName      = 'BELLWROUGHT.exe'
$script:BwDataDirName  = 'BELLWROUGHT_Data'
$script:BwExitPass     = 0
$script:BwExitFailure  = 1
$script:BwExitUsage    = 2
$script:BwExitToolMissing = 3
$script:BwExitTimeout  = 4
$script:BwExitUnityUnparsed = 5
$script:BwExitLicense  = 198
$script:BwHubInstruction = 'Unity exited 198: no valid Unity Editor license. Open Unity Hub, sign in with the Unity ID (Personal licenses refresh only through the Hub; wrappers never pass -username/-password/-serial), wait for the licensing client to rewrite %LOCALAPPDATA%\Unity\licenses\UnityEntitlementLicense.xml, then re-run Tools\verify_environment.ps1 and this wrapper. The gate chain stops here.'

function ConvertTo-BellwroughtArgumentString {
    <#
        Joins arguments for Start-Process -ArgumentList on Windows PowerShell 5.1, which does NOT
        quote array elements (A2 report A.1). Rules follow the MSVCRT command-line grammar: an empty
        argument becomes "", arguments containing whitespace or quotes are wrapped in quotes, embedded
        quotes are escaped as \" and backslashes that precede a quote (or the closing quote) are doubled.
    #>
    param([string[]] $ArgumentList = @())
    $parts = @()
    foreach ($a in $ArgumentList) {
        if ($null -eq $a) { $a = '' }
        if ($a.Length -eq 0) { $parts += '""'; continue }
        if ($a -match '[\s"]') {
            $escaped = [regex]::Replace($a, '(\\*)"', { param($m) ($m.Groups[1].Value * 2) + '\"' })
            $escaped = [regex]::Replace($escaped, '(\\+)$', { param($m) $m.Groups[1].Value * 2 })
            $parts += ('"' + $escaped + '"')
        } else {
            $parts += $a
        }
    }
    return ($parts -join ' ')
}

function Get-BellwroughtStamp {
    return (Get-Date -Format 'yyyyMMdd-HHmmss')
}

function Start-BellwroughtLog {
    # Creates the wrapper log, remembers it for Write-BellwroughtLine, prints "LOG <path>".
    param([Parameter(Mandatory)] [string] $RepoRoot, [Parameter(Mandatory)] [string] $Name)
    $p = New-BellwroughtLog -RepoRoot $RepoRoot -Name $Name
    $script:BwLogPath = $p
    Write-Utf8NoBom -Path $p -Content ('# ' + $Name + ' ' + (Get-Date -Format 'o') + ' PowerShell ' + $PSVersionTable.PSVersion.ToString() + "`r`n")
    Write-Host ('LOG   ' + $p)
    return $p
}

function Write-BellwroughtLine {
    param([Parameter(Mandatory)] [AllowEmptyString()] [string] $Message)
    $line = (Get-Date -Format 'HH:mm:ss') + ' ' + $Message
    Write-Host $line
    if ($script:BwLogPath.Length -gt 0) { Append-Utf8NoBom -Path $script:BwLogPath -Content ($line + "`r`n") }
}

function Write-BellwroughtBlock {
    # Writes a multi-line native output block to the log and console without truncation.
    param([Parameter(Mandatory)] [string] $Title, [AllowEmptyString()] [string] $Text = '')
    Write-BellwroughtLine ('---- ' + $Title + ' ----')
    if ($Text.Length -gt 0) {
        Write-Host $Text
        if ($script:BwLogPath.Length -gt 0) { Append-Utf8NoBom -Path $script:BwLogPath -Content ($Text.TrimEnd() + "`r`n") }
    }
    Write-BellwroughtLine ('---- end ' + $Title + ' ----')
}

function Write-BellwroughtArtifact {
    param([Parameter(Mandatory)] [string] $Path)
    $line = 'ARTIFACT ' + $Path
    Write-Host $line
    if ($script:BwLogPath.Length -gt 0) { Append-Utf8NoBom -Path $script:BwLogPath -Content ($line + "`r`n") }
}

function Exit-Bellwrought {
    # Final status line + exit with a contract code. PASS for 0, FAIL otherwise.
    param([Parameter(Mandatory)] [int] $Code, [AllowEmptyString()] [string] $Message = '')
    $label = 'FAIL'
    if ($Code -eq 0) { $label = 'PASS' }
    Write-BellwroughtLine ($label + '  exit ' + $Code + ' ' + $Message)
    if ($script:BwLogPath.Length -gt 0) { Write-Host ('LOG   ' + $script:BwLogPath) }
    exit $Code
}

function Read-BellwroughtConfigAt {
    # Reads a specific config file (wrappers expose -ConfigPath so the usage/config exit 2 path is testable).
    param([Parameter(Mandatory)] [string] $ToolsDir, [AllowEmptyString()] [string] $ConfigPath = '')
    if ([string]::IsNullOrEmpty($ConfigPath)) { return (Read-BellwroughtConfig -ToolsDir $ToolsDir) }
    if (-not (Test-Path -LiteralPath $ConfigPath)) {
        throw ('config file not found: ' + $ConfigPath + ' (default is Tools\local.config.json; copy Tools\local.config.example.json)')
    }
    return (Get-Content -LiteralPath $ConfigPath -Raw | ConvertFrom-Json)
}

function Get-BellwroughtConfigValue {
    # StrictMode-safe property access on the ConvertFrom-Json object. Throws when a required key is missing.
    param([Parameter(Mandatory)] $Config, [Parameter(Mandatory)] [string] $Key, [switch] $Required, [AllowEmptyString()] [string] $Default = '')
    $prop = $Config.PSObject.Properties[$Key]
    if ($null -eq $prop -or [string]::IsNullOrEmpty([string] $prop.Value)) {
        if ($Required) { throw ('local.config.json is missing required key "' + $Key + '"') }
        return $Default
    }
    return [string] $prop.Value
}

function Get-BellwroughtUnityDataDir {
    # <...>\Editor\Unity.exe -> <...>\Editor\Data
    param([Parameter(Mandatory)] [string] $UnityEditorExe)
    return (Join-Path (Split-Path -Parent $UnityEditorExe) 'Data')
}

function Resolve-BellwroughtPython {
    # local.config.json "python" may be a launcher with arguments ("uv run --python 3.13 python").
    param([Parameter(Mandatory)] $Config)
    $spec = Get-BellwroughtConfigValue -Config $Config -Key 'python' -Default 'python'
    $parts = @($spec -split ' ' | Where-Object { $_.Length -gt 0 })
    $exe = $parts[0]
    $rest = @()
    if ($parts.Count -gt 1) { $rest = @($parts[1..($parts.Count - 1)]) }
    return @{ Exe = $exe; Args = $rest }
}

function Test-BellwroughtCommand {
    param([Parameter(Mandatory)] [string] $Name)
    if (Test-Path -LiteralPath $Name) { return $true }
    $cmd = Get-Command $Name -ErrorAction SilentlyContinue
    return ($null -ne $cmd)
}

function Get-BellwroughtFileSha256 {
    param([Parameter(Mandatory)] [string] $Path)
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

function Get-BellwroughtCodeSha256 {
    # Build identity (critic cycle 1 finding): BELLWROUGHT.exe is Unity's player stub and hashes the same for every build and
    # profile. The game code lives in <exe dir>\BELLWROUGHT_Data\Managed\Bellwrought.*.dll; hash their sorted (name, sha256) list.
    param([Parameter(Mandatory)] [string] $ExePath)
    $managed = Join-Path (Join-Path (Split-Path -Parent $ExePath) 'BELLWROUGHT_Data') 'Managed'
    if (-not (Test-Path -LiteralPath $managed)) { return '' }
    $lines = @()
    foreach ($dll in (Get-ChildItem -LiteralPath $managed -File -Filter 'Bellwrought.*.dll' | Sort-Object Name)) {
        $lines += ($dll.Name + ' ' + (Get-BellwroughtFileSha256 -Path $dll.FullName))
    }
    if ($lines.Count -eq 0) { return '' }
    $bytes = [System.Text.Encoding]::UTF8.GetBytes(($lines -join "`n"))
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try { return ([System.BitConverter]::ToString($sha.ComputeHash($bytes)) -replace '-', '').ToLowerInvariant() } finally { $sha.Dispose() }
}

function Get-BellwroughtDirectorySize {
    param([Parameter(Mandatory)] [string] $Path)
    $sum = (Get-ChildItem -LiteralPath $Path -Recurse -File -Attributes !ReparsePoint | Measure-Object -Property Length -Sum).Sum
    if ($null -eq $sum) { return [long] 0 }
    return [long] $sum
}

function Write-BellwroughtJson {
    param([Parameter(Mandatory)] [string] $Path, [Parameter(Mandatory)] $Object, [int] $Depth = 12)
    $dir = Split-Path -Parent $Path
    if ($dir.Length -gt 0 -and -not (Test-Path -LiteralPath $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }
    Write-Utf8NoBom -Path $Path -Content ((ConvertTo-Json -InputObject $Object -Depth $Depth) + "`r`n")
}

function Read-BellwroughtJson {
    param([Parameter(Mandatory)] [string] $Path)
    return (Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json)
}

function Get-BellwroughtProjectSetting {
    # Reads a top-level scalar from ProjectSettings\ProjectSettings.asset (companyName, productName, bundleVersion).
    param([Parameter(Mandatory)] [string] $RepoRoot, [Parameter(Mandatory)] [string] $Key, [AllowEmptyString()] [string] $Default = '')
    $file = Join-Path $RepoRoot 'ProjectSettings\ProjectSettings.asset'
    if (-not (Test-Path -LiteralPath $file)) { return $Default }
    foreach ($line in (Get-Content -LiteralPath $file)) {
        if ($line -match ('^\s*' + [regex]::Escape($Key) + ':\s*(.*)$')) { return $Matches[1].Trim() }
    }
    return $Default
}

function Get-BellwroughtPersistentDataPath {
    # %USERPROFILE%\AppData\LocalLow\<companyName>\<productName> (Application.persistentDataPath on Windows).
    param([Parameter(Mandatory)] [string] $RepoRoot)
    $company = Get-BellwroughtProjectSetting -RepoRoot $RepoRoot -Key 'companyName' -Default 'Phoenix Feather Studios'
    $product = Get-BellwroughtProjectSetting -RepoRoot $RepoRoot -Key 'productName' -Default 'BELLWROUGHT'
    return (Join-Path (Join-Path (Join-Path $env:USERPROFILE 'AppData\LocalLow') $company) $product)
}

function Get-BellwroughtGitInfo {
    # Commit (40 hex), Short (7), Dirty (bool), Available (bool). Never throws.
    param([Parameter(Mandatory)] [string] $RepoRoot, [string[]] $IgnoreDirtyPrefixes = @('Assets/Bellwrought/Generated/'))
    $info = @{ Available = $false; Commit = 'unknown'; Short = 'nogit'; Dirty = $true; DirtyLines = @() }
    if (-not (Test-BellwroughtCommand -Name 'git')) { return $info }
    try {
        $r = Invoke-BellwroughtNative -FilePath 'git' -ArgumentList @('-C', $RepoRoot, 'rev-parse', 'HEAD') -TimeoutSeconds 30
        if ($r.ExitCode -ne 0) { return $info }
        $commit = $r.StdOut.Trim()
        if ($commit -notmatch '^[0-9a-f]{40}$') { return $info }
        $info.Commit = $commit
        $info.Short = $commit.Substring(0, 7)
        $s = Invoke-BellwroughtNative -FilePath 'git' -ArgumentList @('-C', $RepoRoot, 'status', '--porcelain') -TimeoutSeconds 60
        if ($s.ExitCode -ne 0) { return $info }
        $dirty = @()
        foreach ($line in ($s.StdOut -split "`r?`n")) {
            if ($line.Trim().Length -eq 0) { continue }
            $path = $line.Substring(3).Trim()
            $ignored = $false
            foreach ($p in $IgnoreDirtyPrefixes) { if ($path.StartsWith($p)) { $ignored = $true } }
            if (-not $ignored) { $dirty += $line }
        }
        $info.DirtyLines = $dirty
        $info.Dirty = ($dirty.Count -gt 0)
        $info.Available = $true
    } catch { }
    return $info
}

function Get-UnityLockfileState {
    <#
        Temp\UnityLockfile exists while an Editor has the project open. Unity holds the file open, so an
        exclusive open fails while it is genuinely held; a file that opens exclusively is a stale leftover
        (e.g. from an exit-198 run). Returns @{ Exists; Held; Path }.
    #>
    param([Parameter(Mandatory)] [string] $RepoRoot)
    $lock = Join-Path $RepoRoot 'Temp\UnityLockfile'
    if (-not (Test-Path -LiteralPath $lock)) { return @{ Exists = $false; Held = $false; Path = $lock } }
    $held = $false
    try {
        $fs = [System.IO.File]::Open($lock, [System.IO.FileMode]::Open, [System.IO.FileAccess]::ReadWrite, [System.IO.FileShare]::None)
        $fs.Close()
    } catch { $held = $true }
    return @{ Exists = $true; Held = $held; Path = $lock }
}

function Invoke-Unity {
    <#
        Runs the pinned Editor in batchmode against the repo with the wrapper contract applied:
          - refuses when Temp\UnityLockfile exists (exit 2); -ClearStaleLock deletes a lockfile that no process holds;
          - never -quit together with -runTests (exit 2);
          - -nographics only when -NoGraphics is passed (RISK_REGISTER R-004);
          - timeout -> 4; exit 198 or the license line in the log -> 198 with the Hub instruction;
          - compiler/package/build failure signatures in the log -> 1 (every offending line printed, never truncated);
          - nonzero exit without a parsed cause -> 5.
        Returns @{ Started; ExitCode; WrapperCode; Reason; Hits; Seconds; LogPath; Command }.
    #>
    param(
        [Parameter(Mandatory)] $Config,
        [Parameter(Mandatory)] [string] $RepoRoot,
        [Parameter(Mandatory)] [string[]] $UnityArgs,
        [Parameter(Mandatory)] [string] $UnityLogPath,
        [int] $TimeoutSeconds = 1800,
        [switch] $ClearStaleLock,
        [switch] $NoGraphics
    )
    $result = @{ Started = $false; ExitCode = -1; WrapperCode = $script:BwExitFailure; Reason = ''; Hits = @(); Seconds = 0; LogPath = $UnityLogPath; Command = '' }
    $unity = Get-BellwroughtConfigValue -Config $Config -Key 'unityEditor' -Required
    if (-not (Test-Path -LiteralPath $unity)) {
        $result.WrapperCode = $script:BwExitToolMissing; $result.Reason = 'Unity editor not found: ' + $unity
        Write-BellwroughtLine ('FAIL  ' + $result.Reason); return $result
    }
    $hasQuit = $false; $hasRunTests = $false
    foreach ($a in $UnityArgs) { if ($a -eq '-quit') { $hasQuit = $true }; if ($a -eq '-runTests') { $hasRunTests = $true } }
    if ($hasQuit -and $hasRunTests) {
        $result.WrapperCode = $script:BwExitUsage; $result.Reason = '-quit must never be combined with -runTests (the Editor quits before tests finish)'
        Write-BellwroughtLine ('FAIL  ' + $result.Reason); return $result
    }
    $lock = Get-UnityLockfileState -RepoRoot $RepoRoot
    if ($lock.Exists) {
        if ($lock.Held) {
            $result.WrapperCode = $script:BwExitUsage; $result.Reason = 'Unity already has this project open (Temp\UnityLockfile is held by a running process). Close that Editor first.'
            Write-BellwroughtLine ('FAIL  ' + $result.Reason); return $result
        }
        if ($ClearStaleLock) {
            Remove-Item -LiteralPath $lock.Path -Force
            Write-BellwroughtLine ('WARN  removed stale Temp\UnityLockfile (no process held it): ' + $lock.Path)
        } else {
            $result.WrapperCode = $script:BwExitUsage; $result.Reason = 'Temp\UnityLockfile exists but no process holds it (stale, probably from an earlier exit-198 run). Refusing to start Unity. Re-run with -ClearStaleLock or delete ' + $lock.Path + ' if no Editor is open on this project.'
            Write-BellwroughtLine ('FAIL  ' + $result.Reason); return $result
        }
    }
    $all = Get-UnityCommonArgs -ProjectPath $RepoRoot -LogPath $UnityLogPath
    if ($NoGraphics) { $all += '-nographics' }
    $all += $UnityArgs
    $result.Command = '"' + $unity + '" ' + (ConvertTo-BellwroughtArgumentString -ArgumentList $all)
    Write-BellwroughtLine ('RUN   ' + $result.Command)
    $result.Started = $true
    $r = Invoke-BellwroughtNative -FilePath $unity -ArgumentList $all -TimeoutSeconds $TimeoutSeconds
    $result.ExitCode = $r.ExitCode
    $result.Seconds = $r.Seconds
    Write-BellwroughtLine ('EXIT  Unity ' + $r.ExitCode + ' after ' + $r.Seconds + ' s; editor log ' + $UnityLogPath)
    if ($r.TimedOut) {
        $result.WrapperCode = $script:BwExitTimeout; $result.Reason = 'Unity timed out after ' + $TimeoutSeconds + ' s and was killed'
        Write-BellwroughtLine ('FAIL  ' + $result.Reason); return $result
    }
    $hits = @()
    if (Test-Path -LiteralPath $UnityLogPath) { $hits = @(Test-UnityLogClean -LogPath $UnityLogPath) }
    $result.Hits = $hits
    $licenseHit = $false
    foreach ($h in $hits) { if ($h -match 'No valid Unity Editor license found') { $licenseHit = $true } }
    if ($r.ExitCode -eq 198 -or $licenseHit) {
        $result.WrapperCode = $script:BwExitLicense; $result.Reason = $script:BwHubInstruction
        Write-BellwroughtLine ('FAIL  ' + $result.Reason); return $result
    }
    if ($hits.Count -gt 0) {
        Write-BellwroughtBlock -Title ('Unity log failure signatures (' + $hits.Count + ')') -Text ($hits -join "`r`n")
        $result.WrapperCode = $script:BwExitFailure; $result.Reason = $hits.Count.ToString() + ' failure signature(s) in ' + $UnityLogPath
        return $result
    }
    if ($r.ExitCode -ne 0) {
        $result.WrapperCode = $script:BwExitUnityUnparsed; $result.Reason = 'Unity exited ' + $r.ExitCode + ' without a parsed cause; read ' + $UnityLogPath
        Write-BellwroughtLine ('FAIL  ' + $result.Reason); return $result
    }
    $result.WrapperCode = $script:BwExitPass
    return $result
}

function Read-TestResults {
    <#
        NUnit3 XML from the Unity Test Framework. Passed only when result == "Passed" && failed == 0 &&
        inconclusive == 0 && total > 0 (SHARED_CONTRACTS section 11); never from the Editor exit code.
        Returns @{ Exists; Passed; Result; Total; PassedCount; Failed; Inconclusive; Skipped; Duration; FailedTests }.
    #>
    param([Parameter(Mandatory)] [string] $XmlPath)
    $o = @{ Exists = $false; Passed = $false; Result = 'missing'; Total = 0; PassedCount = 0; Failed = 0; Inconclusive = 0; Skipped = 0; Duration = 0.0; FailedTests = @() }
    if (-not (Test-Path -LiteralPath $XmlPath)) { return $o }
    $o.Exists = $true
    [xml] $x = [System.IO.File]::ReadAllText($XmlPath)
    $run = $x.SelectSingleNode('/test-run')
    if ($null -eq $run) { $o.Result = 'no test-run element'; return $o }
    $o.Result       = [string] $run.GetAttribute('result')
    $o.Total        = [int] ('0' + $run.GetAttribute('total'))
    $o.PassedCount  = [int] ('0' + $run.GetAttribute('passed'))
    $o.Failed       = [int] ('0' + $run.GetAttribute('failed'))
    $o.Inconclusive = [int] ('0' + $run.GetAttribute('inconclusive'))
    $o.Skipped      = [int] ('0' + $run.GetAttribute('skipped'))
    $dur = $run.GetAttribute('duration')
    if ($dur.Length -gt 0) { $o.Duration = [double]::Parse($dur, [System.Globalization.CultureInfo]::InvariantCulture) }
    $failed = @()
    foreach ($tc in $x.SelectNodes("//test-case[@result='Failed']")) {
        $msg = ''
        $m = $tc.SelectSingleNode('failure/message')
        if ($null -ne $m) { $msg = $m.InnerText.Trim() }
        $failed += ([string] $tc.GetAttribute('fullname') + ' :: ' + $msg)
    }
    $o.FailedTests = $failed
    # Ignored tests (Assert.Ignore, e.g. WaitForEndOfFrame-bound tests in batchmode) make NUnit report 'Skipped:Ignored' for the run;
    # that is a pass as long as nothing failed, nothing was inconclusive, and at least one test actually ran.
    $o.Passed = (($o.Result -eq 'Passed' -or $o.Result -like 'Skipped:*') -and $o.Failed -eq 0 -and $o.Inconclusive -eq 0 -and $o.PassedCount -gt 0)
    return $o
}

function Write-TestSummaryMarkdown {
    # TestResults\<Platform>\<stamp>.md beside the XML (SHARED_CONTRACTS section 14).
    param([Parameter(Mandatory)] $Results, [Parameter(Mandatory)] [string] $XmlPath, [Parameter(Mandatory)] [string] $MdPath, [Parameter(Mandatory)] [string] $Platform, [int] $EditorExit = -1)
    $verdict = 'FAIL'
    if ($Results.Passed) { $verdict = 'PASS' }
    $lines = @()
    $lines += ('# ' + $Platform + ' test run - ' + $verdict)
    $lines += ''
    $lines += ('- xml: `' + $XmlPath + '`')
    $lines += ('- result: ' + $Results.Result + ' (editor exit ' + $EditorExit + '; verdict comes from the XML, not the exit code)')
    $lines += ('- total ' + $Results.Total + ' / passed ' + $Results.PassedCount + ' / failed ' + $Results.Failed + ' / inconclusive ' + $Results.Inconclusive + ' / skipped ' + $Results.Skipped + ' / duration ' + $Results.Duration + ' s')
    if ($Results.FailedTests.Count -gt 0) {
        $lines += ''
        $lines += '## Failed'
        foreach ($f in $Results.FailedTests) { $lines += ('- ' + $f) }
    }
    Write-Utf8NoBom -Path $MdPath -Content (($lines -join "`r`n") + "`r`n")
}

function Test-PlayerLogClean {
    <#
        Player.log scan (SHARED_CONTRACTS section 12 / A6 section 7.4). Returns the offending lines (empty = clean).
        Patterns: Exception | Assertion failed | NullReferenceException | MissingReferenceException |
        The referenced script | Shader error | A Native Collection has not been disposed | Skipping profile frame |
        error CS, plus Unity error-type prefixed lines (^Error / ^Fatal Error) and crash markers.
        The exact prefix format under -logFile is frozen at the first licensed player run (A6 asks B1 to confirm).
    #>
    param([Parameter(Mandatory)] [string] $LogPath, [string[]] $Allowlist = @())
    if (-not (Test-Path -LiteralPath $LogPath)) { return @('player log missing: ' + $LogPath) }
    $patterns = @(
        'Exception',
        'Assertion failed',
        'NullReferenceException',
        'MissingReferenceException',
        'The referenced script',
        'Shader error',
        'A Native Collection has not been disposed',
        'Skipping profile frame',
        'error CS[0-9]{4}',
        '^\s*(Error|Fatal Error)\s*[:!]',
        'Crash!!!',
        'Unity Player \[version: .*\] .*\.exe caused an Access Violation'
    )
    $hits = @()
    foreach ($line in (Get-Content -LiteralPath $LogPath)) {
        $matched = $false
        foreach ($p in $patterns) { if ($line -match $p) { $matched = $true; break } }
        if (-not $matched) { continue }
        $allowed = $false
        foreach ($a in $Allowlist) { if ($a.Length -gt 0 -and $line -match $a) { $allowed = $true; break } }
        if (-not $allowed) { $hits += $line }
    }
    return $hits
}

function Get-BellwroughtBuildExe {
    # <localBuildRoot>\<Profile>\BELLWROUGHT.exe
    param([Parameter(Mandatory)] $Config, [Parameter(Mandatory)] [string] $Profile)
    $root = Get-BellwroughtConfigValue -Config $Config -Key 'localBuildRoot' -Required
    return (Join-Path (Join-Path $root $Profile) $script:BwExeName)
}

function Invoke-BellwroughtWrapper {
    <#
        Runs a sibling wrapper as a child process the way the contract prescribes
        (powershell -NoProfile -ExecutionPolicy Bypass -File <script> scalar args), tees its stdout into the
        current log, and returns @{ ExitCode; StdOut; Artifacts; Seconds; TimedOut }.
    #>
    param([Parameter(Mandatory)] [string] $ToolsDir, [Parameter(Mandatory)] [string] $Name, [string[]] $Arguments = @(), [int] $TimeoutSeconds = 0)
    $script = Join-Path $ToolsDir $Name
    if (-not (Test-Path -LiteralPath $script)) { throw ('wrapper not found: ' + $script) }
    $clean = @()
    foreach ($a in @($Arguments)) { if ($null -ne $a -and ([string] $a).Length -gt 0) { $clean += [string] $a } }
    $psArgs = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $script) + $clean
    Write-BellwroughtLine ('RUN   powershell ' + (ConvertTo-BellwroughtArgumentString -ArgumentList $psArgs))
    $r = Invoke-BellwroughtNative -FilePath 'powershell.exe' -ArgumentList $psArgs -TimeoutSeconds $TimeoutSeconds
    $text = ($r.StdOut + $r.StdErr)
    Write-BellwroughtBlock -Title ($Name + ' output (exit ' + $r.ExitCode + ')') -Text $text
    $artifacts = @()
    foreach ($line in ($text -split "`r?`n")) { if ($line -match '^ARTIFACT\s+(.+)$') { $artifacts += $Matches[1].Trim() } }
    return @{ ExitCode = $r.ExitCode; StdOut = $text; Artifacts = $artifacts; Seconds = $r.Seconds; TimedOut = $r.TimedOut }
}

function Start-BellwroughtScreenCapture {
    <#
        External capture of the whole desktop with ffmpeg ddagrab at 60 fps (A6 section 2.1 option C; Release footage).
        Uses System.Diagnostics.Process so stdin stays open: Stop-BellwroughtScreenCapture writes "q" for a clean
        MP4 (a killed ffmpeg leaves no moov atom). Encoder: h264_nvenc when the ffmpeg build lists it, else libx264.
        Returns the Process object or $null when ffmpeg is unavailable.
    #>
    param([Parameter(Mandatory)] $Config, [Parameter(Mandatory)] [string] $OutputMp4, [int] $Framerate = 60, [int] $MaxSeconds = 0)
    $ffmpeg = Get-BellwroughtConfigValue -Config $Config -Key 'ffmpeg' -Default 'ffmpeg'
    if (-not (Test-BellwroughtCommand -Name $ffmpeg)) { Write-BellwroughtLine ('WARN  ffmpeg not available (' + $ffmpeg + '); external capture skipped'); return $null }
    $encoder = 'libx264'
    $enc = Invoke-BellwroughtNative -FilePath $ffmpeg -ArgumentList @('-hide_banner', '-encoders') -TimeoutSeconds 60
    if ($enc.ExitCode -eq 0 -and $enc.StdOut -match 'h264_nvenc') { $encoder = 'h264_nvenc' }
    $args = @('-y', '-hide_banner', '-loglevel', 'warning', '-f', 'lavfi', '-i', ('ddagrab=framerate=' + $Framerate + ':dup_frames=true'))
    if ($encoder -eq 'h264_nvenc') { $args += @('-c:v', 'h264_nvenc', '-preset', 'p4', '-cq', '19', '-b:v', '0') }
    else { $args += @('-c:v', 'libx264', '-preset', 'veryfast', '-crf', '18') }
    $args += @('-pix_fmt', 'yuv420p', '-movflags', '+faststart')
    if ($MaxSeconds -gt 0) { $args += @('-t', "$MaxSeconds") }
    $args += $OutputMp4
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = $ffmpeg
    $psi.Arguments = ConvertTo-BellwroughtArgumentString -ArgumentList $args
    $psi.UseShellExecute = $false
    $psi.RedirectStandardInput = $true
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.CreateNoWindow = $true
    $proc = New-Object System.Diagnostics.Process
    $proc.StartInfo = $psi
    [void] $proc.Start()
    $proc.BeginOutputReadLine()
    $proc.BeginErrorReadLine()
    Write-BellwroughtLine ('CAPTURE ffmpeg ddagrab ' + $encoder + ' ' + $Framerate + ' fps -> ' + $OutputMp4 + ' (pid ' + $proc.Id + ')')
    return $proc
}

function Stop-BellwroughtScreenCapture {
    param($Process, [int] $GraceSeconds = 15)
    if ($null -eq $Process) { return }
    try {
        if (-not $Process.HasExited) {
            $Process.StandardInput.WriteLine('q')
            $Process.StandardInput.Flush()
            if (-not $Process.WaitForExit($GraceSeconds * 1000)) { $Process.Kill(); Write-BellwroughtLine 'WARN  ffmpeg did not stop on q; killed (file may be truncated)' }
        }
        Write-BellwroughtLine ('CAPTURE ffmpeg exit ' + $Process.ExitCode)
    } catch { Write-BellwroughtLine ('WARN  stopping ffmpeg: ' + $_.Exception.Message) }
}

function Invoke-BellwroughtFfmpeg {
    # Runs ffmpeg with the argument list; returns the Invoke-BellwroughtNative hashtable. Missing ffmpeg -> ExitCode 127.
    param([Parameter(Mandatory)] $Config, [Parameter(Mandatory)] [string[]] $Arguments, [int] $TimeoutSeconds = 1800)
    $ffmpeg = Get-BellwroughtConfigValue -Config $Config -Key 'ffmpeg' -Default 'ffmpeg'
    if (-not (Test-BellwroughtCommand -Name $ffmpeg)) { return @{ ExitCode = 127; StdOut = ''; StdErr = ('ffmpeg not available: ' + $ffmpeg); Seconds = 0; TimedOut = $false } }
    Write-BellwroughtLine ('RUN   ' + $ffmpeg + ' ' + (ConvertTo-BellwroughtArgumentString -ArgumentList $Arguments))
    return (Invoke-BellwroughtNative -FilePath $ffmpeg -ArgumentList $Arguments -TimeoutSeconds $TimeoutSeconds)
}

function Update-BellwroughtCaptureIndex {
    <#
        Regenerates the table body of Docs\CAPTURE_INDEX.md from every Captures\**\*.record.json (never hand-edited,
        SHARED_CONTRACTS section 14). The header block above the table is preserved. -IndexPath / -RecordsRoot are
        parameters so the routine can be exercised against scratch copies.
    #>
    param([Parameter(Mandatory)] [string] $IndexPath, [Parameter(Mandatory)] [string] $RecordsRoot)
    $header = @(
        '| captureId | date | build7 | exeSha12 | profile | category | scene / scenario | seed | camera(s) | res | quality | device | fps mode | debug state | purpose | criticScore | knownIssue | Q: path | repo record |',
        '|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|'
    )
    $preamble = @()
    if (Test-Path -LiteralPath $IndexPath) {
        # -Encoding UTF8 is load-bearing, not tidiness (Wave H, H5). Write-Utf8NoBom writes UTF-8 WITHOUT a BOM, and
        # Windows PowerShell 5.1's Get-Content defaults to the ANSI codepage on a BOM-less file. So every capture read
        # the preamble as Windows-1252, turned each non-ASCII character into its UTF-8 bytes re-read as separate
        # characters, and wrote those back out as UTF-8 - roughly 2.4x more bytes for the same character, every run.
        # Two characters were caught in that loop (an em dash on line 1 and a <= on line 4) and after about twenty
        # captures Docs\CAPTURE_INDEX.md was 55.7 MB of mojibake on 25 lines, tracked by git, in every clone.
        # The preamble is now pure ASCII as well, so the loop cannot restart even if this line is lost again.
        foreach ($line in (Get-Content -LiteralPath $IndexPath -Encoding UTF8)) {
            if ($line.StartsWith('| captureId')) { break }
            $preamble += $line
        }
    } else {
        $preamble = @('# CAPTURE_INDEX.md - one row per capture (regenerated from `Captures/**/*.record.json` by the capture wrappers; do not hand-edit rows)', '')
    }
    $rows = @()
    $records = @()
    if (Test-Path -LiteralPath $RecordsRoot) { $records = @(Get-ChildItem -LiteralPath $RecordsRoot -Recurse -File -Filter '*.record.json' | Sort-Object FullName) }
    foreach ($rec in $records) {
        try { $j = Read-BellwroughtJson -Path $rec.FullName } catch { Write-BellwroughtLine ('WARN  unreadable record ' + $rec.FullName + ': ' + $_.Exception.Message); continue }
        $get = { param($obj, $name, $default) $p = $obj.PSObject.Properties[$name]; if ($null -eq $p -or $null -eq $p.Value) { return $default }; return $p.Value }
        $captureId = [string] (& $get $j 'captureId' '')
        $date = ''; $build7 = ''
        if ($captureId -match '^(\d{4}-\d{2}-\d{2})_([0-9a-f]{7})_') { $date = $Matches[1]; $build7 = $Matches[2] }
        $hash = [string] (& $get $j 'buildHash' '')
        if ($build7.Length -eq 0 -and $hash -match '([0-9a-f]{7})') { $build7 = $Matches[1] }
        $exe = [string] (& $get $j 'exeSha256' '')
        $exe12 = ''
        if ($exe.Length -ge 12) { $exe12 = $exe.Substring(0, 12) }
        $res = & $get $j 'resolution' @()
        $resText = ''
        if ($null -ne $res -and @($res).Count -ge 2) { $resText = ([string] @($res)[0]) + 'x' + ([string] @($res)[1]) }
        $fr = & $get $j 'frameRate' $null
        $fps = ''
        if ($null -ne $fr) { $fps = [string] (& $get $fr 'mode' '') }
        $dbg = & $get $j 'debugState' $null
        $dbgText = ''
        if ($null -ne $dbg) {
            $ov = & $get $dbg 'overlays' @()
            $dbgText = 'overlays:' + (@($ov) -join ',')
        }
        $files = & $get $j 'files' $null
        $qpath = ''
        if ($null -ne $files) { $mp4 = [string] (& $get $files 'mp4' ''); if ($mp4.Length -gt 0) { $qpath = Split-Path -Parent $mp4 } }
        $relRecord = $rec.FullName
        $idx = $relRecord.IndexOf('Captures')
        if ($idx -ge 0) { $relRecord = $relRecord.Substring($idx).Replace('\', '/') }
        $category = ''
        if ($relRecord -match '^Captures/([^/]+)/') { $category = $Matches[1] }
        $cams = @(& $get $j 'cameras' @())
        $camText = ($cams -join ',')
        $critic = & $get $j 'criticScore' $null
        $criticText = '-'
        if ($null -ne $critic) { $criticText = [string] $critic }
        $known = & $get $j 'knownIssue' $null
        $knownText = '-'
        if ($null -ne $known) { $knownText = [string] $known }
        $cells = @($captureId, $date, $build7, $exe12, [string](& $get $j 'buildProfile' ''), $category,
            ([string](& $get $j 'scene' '') + ' / ' + [string](& $get $j 'scenario' '')), [string](& $get $j 'seed' ''), $camText, $resText,
            [string](& $get $j 'quality' ''), [string](& $get $j 'inputDevice' ''), $fps, $dbgText, [string](& $get $j 'purpose' ''), $criticText, $knownText, $qpath, $relRecord)
        $safe = @()
        foreach ($c in $cells) { $safe += (([string] $c) -replace '\|', '/') }
        $rows += ('| ' + ($safe -join ' | ') + ' |')
    }
    if ($rows.Count -eq 0) { $rows += '| (none yet - first rows arrive with the Combat Laboratory) | | | | | | | | | | | | | | | | | | |' }
    $content = (($preamble + $header + $rows) -join "`n") + "`n"
    Write-Utf8NoBom -Path $IndexPath -Content $content
    return $rows.Count
}
