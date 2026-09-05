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
    $quoted = @()
    foreach ($a in $ArgumentList) { if ($a -match '\s') { $quoted += ('"' + $a + '"') } else { $quoted += $a } }
    $argString = ($quoted -join ' ')
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    if ($argString.Length -gt 0) {
        $proc = Start-Process -FilePath $FilePath -ArgumentList $argString -NoNewWindow -PassThru -RedirectStandardOutput $outFile -RedirectStandardError $errFile
    } else {
        $proc = Start-Process -FilePath $FilePath -NoNewWindow -PassThru -RedirectStandardOutput $outFile -RedirectStandardError $errFile
    }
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

function Test-UnityLogClean {
    <#
        Scans a Unity editor/player log for the failure signatures the release gate cares about.
        Returns an array of offending lines (empty = clean).
    #>
    param([Parameter(Mandatory)] [string] $LogPath)
    if (-not (Test-Path -LiteralPath $LogPath)) { return @('log file missing: ' + $LogPath) }
    $patterns = @(
        'error CS[0-9]{4}',
        'Exception:',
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
