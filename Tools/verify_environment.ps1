# Tools\verify_environment.ps1 - BELLWROUGHT environment verification
# Windows PowerShell 5.1 compatible (no pwsh-only syntax). Exit 0 = all required checks pass.
# pfs: patterns/release-windows-powershell @ 2026-07-26  (preamble adapted for 5.1)
[CmdletBinding()]
param(
    [string] $ConfigPath = (Join-Path $PSScriptRoot 'local.config.json'),
    [string] $LogDir     = (Join-Path (Split-Path -Parent $PSScriptRoot) 'Logs')
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$ProgressPreference    = 'SilentlyContinue'

$script:Lines    = New-Object System.Collections.Generic.List[string]
$script:Failures = New-Object System.Collections.Generic.List[string]

function Note([string] $Message) { $script:Lines.Add($Message); Write-Host $Message }
function Pass([string] $Message) { Note ('PASS  ' + $Message) }
function Warn([string] $Message) { Note ('WARN  ' + $Message) }
function Fail([string] $Message) { $script:Failures.Add($Message); Note ('FAIL  ' + $Message) }

function Write-Utf8NoBom([string] $Path, [string] $Content) {
    $enc = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($Path, $Content, $enc)
}

function Invoke-NativeCapture([string] $FilePath, [string[]] $ArgumentList) {
    # Returns first line of stdout; throws if the exe is missing; records exit code in $script:LastNativeExit.
    $output = & $FilePath @ArgumentList 2>&1 | Out-String
    $script:LastNativeExit = $LASTEXITCODE
    $first = ($output -split "`r?`n" | Where-Object { $_.Trim().Length -gt 0 } | Select-Object -First 1)
    if ($null -eq $first) { return '' }
    return $first.Trim()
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
    if (Test-Path -LiteralPath $lic) { Pass ('Unity entitlement license file present: ' + $lic) } else { Warn 'Unity entitlement license file not found; batchmode may fail to license' }

    # ---- Blender ----
    if (Test-Path -LiteralPath $cfg.blender) {
        $bl = Invoke-NativeCapture $cfg.blender @('--version')
        if ($script:LastNativeExit -eq 0 -and $bl -like ('Blender ' + $cfg.blenderVersion + '*')) {
            Pass ($bl + '  ' + $cfg.blender)
        } else {
            Fail ('Blender check failed (exit ' + $script:LastNativeExit + '): "' + $bl + '" expected ' + $cfg.blenderVersion)
        }
        $py = Invoke-NativeCapture $cfg.blender @('--background', '--factory-startup', '--python-expr', 'import bpy; print("BLENDER_PY_OK", bpy.app.version_string)')
        $pyLine = (& $cfg.blender --background --factory-startup --python-expr 'import bpy; print("BLENDER_PY_OK", bpy.app.version_string)' 2>&1 | Out-String) -split "`r?`n" | Where-Object { $_ -like 'BLENDER_PY_OK*' } | Select-Object -First 1
        if ($LASTEXITCODE -eq 0 -and $null -ne $pyLine) { Pass ('Blender headless Python: ' + $pyLine.Trim()) } else { Fail 'Blender headless Python smoke failed' }
    } else {
        Fail ('Blender not found: ' + $cfg.blender)
    }

    # ---- ffmpeg / git / lfs / python ----
    try { $ff = Invoke-NativeCapture $cfg.ffmpeg @('-version'); if ($script:LastNativeExit -eq 0) { Pass $ff } else { Fail 'ffmpeg -version failed' } } catch { Fail ('ffmpeg not on PATH: ' + $_.Exception.Message) }
    try { $g = Invoke-NativeCapture 'git' @('--version'); if ($script:LastNativeExit -eq 0) { Pass $g } else { Fail 'git failed' } } catch { Fail 'git not on PATH' }
    try { $l = Invoke-NativeCapture 'git' @('lfs', 'version'); if ($script:LastNativeExit -eq 0) { Pass $l } else { Warn 'git lfs not available' } } catch { Warn 'git lfs not available' }
    try {
        $pyParts = ($cfg.python -split ' ')
        $pyExe = $pyParts[0]; $pyArgs = @(); if ($pyParts.Length -gt 1) { $pyArgs = $pyParts[1..($pyParts.Length - 1)] }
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
