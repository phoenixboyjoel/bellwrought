# Tools\verify_environment.ps1 - BELLWROUGHT environment verification
# Windows PowerShell 5.1 compatible (no pwsh-only syntax). Exit 0 = all required checks pass.
# pfs: patterns/release-windows-powershell @ 2026-07-26  (preamble adapted for 5.1)
[CmdletBinding()]
param(
    [string] $ConfigPath = '',
    [string] $LogDir     = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$ProgressPreference    = 'SilentlyContinue'

# Windows PowerShell 5.1 leaves $PSScriptRoot empty inside param() defaults when run with -File;
# resolve the script directory in the body instead.
$ScriptDir = $PSScriptRoot
if ([string]::IsNullOrEmpty($ScriptDir)) { $ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path }
$RepoRoot = Split-Path -Parent $ScriptDir
if ([string]::IsNullOrEmpty($ConfigPath)) { $ConfigPath = Join-Path $ScriptDir 'local.config.json' }
if ([string]::IsNullOrEmpty($LogDir))     { $LogDir     = Join-Path $RepoRoot 'Logs' }

$script:Lines            = New-Object System.Collections.Generic.List[string]
$script:Failures         = New-Object System.Collections.Generic.List[string]
$script:LastNativeExit   = 0
$script:LastNativeOutput = ''

function Note([string] $Message) { $script:Lines.Add($Message); Write-Host $Message }
function Pass([string] $Message) { Note ('PASS  ' + $Message) }
function Warn([string] $Message) { Note ('WARN  ' + $Message) }
function Fail([string] $Message) { $script:Failures.Add($Message); Note ('FAIL  ' + $Message) }

function Write-Utf8NoBom([string] $Path, [string] $Content) {
    $enc = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($Path, $Content, $enc)
}

function Invoke-NativeCapture([string] $FilePath, [string[]] $ArgumentList) {
    # Runs a native exe with stdout/stderr redirected to temp files (5.1-safe: no 2>&1 ErrorRecord
    # wrapping, no NativeCommandError under $ErrorActionPreference = 'Stop').
    # Sets $script:LastNativeExit and $script:LastNativeOutput; returns the first non-empty output line.
    $outFile = [System.IO.Path]::GetTempFileName()
    $errFile = [System.IO.Path]::GetTempFileName()
    $quoted = @()
    foreach ($a in $ArgumentList) { if ($a -match '\s') { $quoted += ('"' + $a + '"') } else { $quoted += $a } }
    $argString = ($quoted -join ' ')
    $proc = $null
    if ($argString.Length -gt 0) {
        $proc = Start-Process -FilePath $FilePath -ArgumentList $argString -NoNewWindow -Wait -PassThru -RedirectStandardOutput $outFile -RedirectStandardError $errFile
    } else {
        $proc = Start-Process -FilePath $FilePath -NoNewWindow -Wait -PassThru -RedirectStandardOutput $outFile -RedirectStandardError $errFile
    }
    $script:LastNativeExit = $proc.ExitCode
    $so = ''; $se = ''
    if (Test-Path -LiteralPath $outFile) { $so = [System.IO.File]::ReadAllText($outFile) }
    if (Test-Path -LiteralPath $errFile) { $se = [System.IO.File]::ReadAllText($errFile) }
    Remove-Item -LiteralPath $outFile, $errFile -ErrorAction SilentlyContinue
    $script:LastNativeOutput = $so + $se
    $first = ($script:LastNativeOutput -split "`r?`n" | Where-Object { $_.Trim().Length -gt 0 } | Select-Object -First 1)
    if ($null -eq $first) { return '' }
    return $first.Trim()
}

function Find-OutputLine([string] $Pattern) {
    $line = ($script:LastNativeOutput -split "`r?`n" | Where-Object { $_ -like $Pattern } | Select-Object -First 1)
    if ($null -eq $line) { return '' }
    return $line.Trim()
}

if (-not (Test-Path -LiteralPath $LogDir)) { New-Item -ItemType Directory -Path $LogDir | Out-Null }
$stamp   = Get-Date -Format 'yyyyMMdd-HHmmss'
$logPath = Join-Path $LogDir ('verify_environment_' + $stamp + '.log')

Note ('BELLWROUGHT verify_environment ' + (Get-Date -Format 'o'))
Note ('Windows PowerShell ' + $PSVersionTable.PSVersion.ToString())
Note ('Config: ' + $ConfigPath)

$cfg = $null
if (-not (Test-Path -LiteralPath $ConfigPath)) {
    Fail ('local config missing: ' + $ConfigPath + '  (copy Tools\local.config.example.json and edit paths)')
} else {
    $cfg = Get-Content -LiteralPath $ConfigPath -Raw | ConvertFrom-Json
}

if ($null -ne $cfg) {
    # ---- Unity ----
    if (Test-Path -LiteralPath $cfg.unityEditor) {
        $vi = (Get-Item -LiteralPath $cfg.unityEditor).VersionInfo
        $pv = [string] $vi.ProductVersion
        if ($pv -like ($cfg.unityVersion + '*')) {
            Pass ('Unity ' + $pv + '  ' + $cfg.unityEditor)
        } else {
            Fail ('Unity version mismatch: exe reports "' + $pv + '" but config expects ' + $cfg.unityVersion)
        }
        $editorRoot = Split-Path -Parent $cfg.unityEditor
        $winSupport = Join-Path $editorRoot 'Data\PlaybackEngines\windowsstandalonesupport'
        if (Test-Path -LiteralPath $winSupport) { Pass 'Unity Windows Standalone module present' } else { Fail 'Unity Windows Standalone module missing' }
        $il2cpp = Join-Path $winSupport 'Variations\win64_player_nondevelopment_il2cpp'
        if (Test-Path -LiteralPath $il2cpp) { Pass 'Unity win64 IL2CPP variation present' } else { Warn 'Unity win64 IL2CPP variation missing (Mono builds only)' }
        $tpl = Join-Path $editorRoot 'Data\Resources\PackageManager\ProjectTemplates'
        $urpTpl = Get-ChildItem -LiteralPath $tpl -Filter 'com.unity.template.3d-cross-platform-*.tgz' -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($null -ne $urpTpl) { Pass ('URP template ' + $urpTpl.Name) } else { Warn 'URP project template tgz not found (only needed to re-scaffold)' }
    } else {
        Fail ('Unity editor not found: ' + $cfg.unityEditor)
    }
    $lic = Join-Path $env:LOCALAPPDATA 'Unity\licenses\UnityEntitlementLicense.xml'
    if (Test-Path -LiteralPath $lic) { Pass ('Unity entitlement license file present: ' + $lic) } else { Fail 'Unity entitlement license file not found; sign in to Unity Hub to obtain one' }
    # License freshness heuristic: the licensing client logs "Ignoring license ... offline validity period"
    # when the cached Personal entitlement can no longer be used offline. Batchmode then exits 198.
    $licLog = Join-Path $env:LOCALAPPDATA 'Unity\Unity.Licensing.Client.log'
    if (Test-Path -LiteralPath $licLog) {
        $recent = Get-Content -LiteralPath $licLog -Tail 400 | Where-Object { $_ -match 'Ignoring license|Unable to find valid licenses|Rebuilding resolvers' }
        $last = $recent | Select-Object -Last 1
        if ($null -ne $last -and ($last -match 'Ignoring license' -or $last -match 'Unable to find valid licenses')) {
            Fail 'Unity license is not currently valid for offline use (licensing client is ignoring the cached entitlement). Open Unity Hub, sign in, then re-run this script.'
        } else {
            Pass 'Unity licensing client log shows no current license rejection'
        }
    } else {
        Warn 'Unity licensing client log not found; license freshness unknown'
    }

    # ---- Blender ----
    if (Test-Path -LiteralPath $cfg.blender) {
        $bl = Invoke-NativeCapture $cfg.blender @('--version')
        if ($script:LastNativeExit -eq 0 -and $bl -like ('Blender ' + $cfg.blenderVersion + '*')) {
            Pass ($bl + '  ' + $cfg.blender)
        } else {
            Fail ('Blender check failed (exit ' + $script:LastNativeExit + '): "' + $bl + '" expected ' + $cfg.blenderVersion)
        }
        $probe = Join-Path $ScriptDir 'blender\probe_version.py'
        if (Test-Path -LiteralPath $probe) {
            [void](Invoke-NativeCapture $cfg.blender @('--background', '--factory-startup', '--python', $probe))
            $pyLine = Find-OutputLine 'BLENDER_PY_OK*'
            if ($script:LastNativeExit -eq 0 -and $pyLine.Length -gt 0) { Pass ('Blender headless Python: ' + $pyLine) } else { Fail ('Blender headless Python smoke failed (exit ' + $script:LastNativeExit + ')') }
        } else {
            Warn ('Blender probe script missing: ' + $probe)
        }
    } else {
        Fail ('Blender not found: ' + $cfg.blender)
    }

    # ---- ffmpeg / git / lfs / python ----
    try { $ff = Invoke-NativeCapture $cfg.ffmpeg @('-version'); if ($script:LastNativeExit -eq 0) { Pass $ff } else { Fail 'ffmpeg -version failed' } } catch { Fail ('ffmpeg not on PATH: ' + $_.Exception.Message) }
    try { $g = Invoke-NativeCapture 'git' @('--version'); if ($script:LastNativeExit -eq 0) { Pass $g } else { Fail 'git failed' } } catch { Fail 'git not on PATH' }
    try { $l = Invoke-NativeCapture 'git' @('lfs', 'version'); if ($script:LastNativeExit -eq 0) { Pass $l } else { Warn 'git lfs not available' } } catch { Warn 'git lfs not available' }
    try {
        $pyParts = ([string] $cfg.python) -split ' '
        $pyExe = $pyParts[0]
        $pyArgs = @()
        if ($pyParts.Length -gt 1) { $pyArgs = @($pyParts[1..($pyParts.Length - 1)]) }
        $p = Invoke-NativeCapture $pyExe ($pyArgs + @('--version'))
        if ($script:LastNativeExit -eq 0) { Pass ('Python: ' + $p) } else { Fail ('Python launcher failed: ' + $cfg.python) }
    } catch { Fail ('Python not available: ' + $cfg.python) }

    # ---- media roots (studio rule: heavy media on Q:) ----
    if (Test-Path -LiteralPath $cfg.mediaRoot) { Pass ('media root ' + $cfg.mediaRoot) } else { Fail ('media root missing: ' + $cfg.mediaRoot) }
    foreach ($key in @('captureRoot', 'buildArchiveRoot', 'localBuildRoot', 'qaSaveRoot')) {
        $p = [string] $cfg.$key
        if (-not (Test-Path -LiteralPath $p)) { New-Item -ItemType Directory -Path $p -Force | Out-Null; Note ('      created ' + $key + ' ' + $p) } else { Pass ($key + ' ' + $p) }
    }

    # ---- disk headroom (studio alert < 100 GB on C:) ----
    $c = Get-PSDrive -Name C
    $freeGb = [math]::Round($c.Free / 1GB, 1)
    if ($freeGb -lt 100) { Warn ('C: free ' + $freeGb + ' GB is below the 100 GB studio threshold') } else { Pass ('C: free ' + $freeGb + ' GB') }

    # ---- controller (informational) ----
    $pad = Get-PnpDevice -PresentOnly -ErrorAction SilentlyContinue | Where-Object { $_.Class -eq 'XboxComposite' -or $_.FriendlyName -match 'Xbox|Gamepad|DualSense|DualShock' } | Select-Object -First 1
    if ($null -ne $pad) { Pass ('controller present: ' + $pad.FriendlyName) } else { Warn 'no physical controller detected (controller certification stays open)' }
}

Note ('---- ' + $script:Failures.Count + ' failure(s) ----')
Write-Utf8NoBom -Path $logPath -Content (($script:Lines -join "`r`n") + "`r`n")
Note ('log: ' + $logPath)
if ($script:Failures.Count -gt 0) { exit 1 }
exit 0
