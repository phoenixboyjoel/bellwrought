# Tools\compile_offline.ps1 - compile a BELLWROUGHT assembly with Unity's bundled Roslyn, without opening the Editor.
# Proves syntax and API usage while the Editor license is unavailable (RISK_REGISTER R-001). It is NOT a Unity import:
# asmdef semantics, .meta files, and Test Framework execution still need the licensed Editor.
# Windows PowerShell 5.1 compatible. Exit 0 = compiled; 1 = compiler errors; 2 = usage/config; 3 = toolchain file missing.
# pfs: patterns/release-windows-powershell @ 2026-07-26  (preamble adapted for 5.1)
[CmdletBinding()]
param(
    [ValidateSet('Contracts', 'Core', 'Editor', 'TestsFixtures', 'TestsEditMode', 'All')] [string] $Assembly = 'All',
    [string] $ConfigPath = '',
    [string] $OutDir = '',
    [switch] $WarnAsError
)

. (Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) '_common.ps1')
$ToolsDir = Get-BellwroughtScriptDir -Invocation $MyInvocation
$RepoRoot = Get-BellwroughtRepoRoot -ToolsDir $ToolsDir
$null = Start-BellwroughtLog -RepoRoot $RepoRoot -Name 'compile_offline'

$cfg = $null
try {
    $cfg = Read-BellwroughtConfigAt -ToolsDir $ToolsDir -ConfigPath $ConfigPath
    $unityExe = Get-BellwroughtConfigValue -Config $cfg -Key 'unityEditor' -Required
} catch {
    Write-BellwroughtLine 'usage: compile_offline.ps1 -Assembly <Contracts|Core|Editor|TestsFixtures|TestsEditMode|All> [-ConfigPath <json>] [-OutDir <dir>] [-WarnAsError]'
    Exit-Bellwrought -Code 2 -Message $_.Exception.Message
}

$data        = Get-BellwroughtUnityDataDir -UnityEditorExe $unityExe
$dotnet      = Join-Path $data 'NetCoreRuntime\dotnet.exe'
$csc         = Join-Path $data 'DotNetSdkRoslyn\csc.dll'
$netstd      = Join-Path $data 'NetStandard\ref\2.1.0\netstandard.dll'
$shimsNetfx  = Join-Path $data 'NetStandard\compat\2.1.0\shims\netfx'
$shimsNetstd = Join-Path $data 'NetStandard\compat\2.1.0\shims\netstandard'
$managed     = Join-Path $data 'Managed'
$modules     = Join-Path $managed 'UnityEngine'
$nunit       = Join-Path $data 'Resources\PackageManager\BuiltInPackages\com.unity.ext.nunit\net40\unity-custom\nunit.framework.dll'
foreach ($t in @($dotnet, $csc, $netstd, (Join-Path $modules 'UnityEngine.CoreModule.dll'))) {
    if (-not (Test-Path -LiteralPath $t)) { Exit-Bellwrought -Code 3 -Message ('toolchain file missing: ' + $t) }
}
if ($OutDir.Length -eq 0) { $OutDir = Join-Path $RepoRoot 'Logs\offline' }
if (-not (Test-Path -LiteralPath $OutDir)) { New-Item -ItemType Directory -Path $OutDir -Force | Out-Null }

function Get-SourceFiles([string] $Folder) {
    if (-not (Test-Path -LiteralPath $Folder)) { return @() }
    return @(Get-ChildItem -LiteralPath $Folder -Recurse -File -Filter '*.cs' -Attributes !ReparsePoint | Sort-Object FullName | ForEach-Object { $_.FullName })
}
function Get-ShimReferences() {
    $refs = @()
    foreach ($dir in @($shimsNetfx, $shimsNetstd)) {
        if (Test-Path -LiteralPath $dir) { $refs += @(Get-ChildItem -LiteralPath $dir -File -Filter '*.dll' | Sort-Object Name | ForEach-Object { $_.FullName }) }
    }
    return $refs
}
function Get-OutDll([string] $Name) { return (Join-Path $OutDir ($Name + '.dll')) }

$coreModule    = Join-Path $modules 'UnityEngine.CoreModule.dll'
$jsonModule    = Join-Path $modules 'UnityEngine.JSONSerializeModule.dll'
$physicsModule = Join-Path $modules 'UnityEngine.PhysicsModule.dll'
# Managed\UnityEditor.dll is NOT a facade in 6000.3 (it duplicates the module types -> CS0433); reference modules only.
$editorCore    = Join-Path $modules 'UnityEditor.CoreModule.dll'
$editorProfile = Join-Path $modules 'UnityEditor.BuildProfileModule.dll'
$assetsRoot    = Join-Path $RepoRoot 'Assets\Bellwrought'

# Reference chain (SHARED_CONTRACTS section 9): Core -> Contracts; Editor -> Core + Contracts + UnityEditor;
# Tests.Fixtures (runtime MonoBehaviour probes, no editor refs) -> Core + Contracts; tests -> nunit + Core + Contracts + Fixtures.
$targets = @(
    @{ Key = 'Contracts'; Name = 'Bellwrought.Contracts'; Source = (Join-Path $assetsRoot 'Scripts\Contracts');
       Refs = @($netstd, $coreModule); Defines = @('UNITY_6000_3', 'UNITY_STANDALONE_WIN'); Deps = @() },
    @{ Key = 'Core'; Name = 'Bellwrought.Core'; Source = (Join-Path $assetsRoot 'Scripts\Core');
       Refs = @($netstd, $coreModule, $jsonModule, $physicsModule, (Get-OutDll 'Bellwrought.Contracts')); Defines = @('UNITY_6000_3', 'UNITY_STANDALONE_WIN'); Deps = @('Contracts') },
    @{ Key = 'Editor'; Name = 'Bellwrought.Editor'; Source = (Join-Path $assetsRoot 'Scripts\Editor');
       Refs = (@($netstd) + (Get-ShimReferences) + @($coreModule, $jsonModule, $editorCore, $editorProfile, (Get-OutDll 'Bellwrought.Contracts'), (Get-OutDll 'Bellwrought.Core')));
       Defines = @('UNITY_EDITOR', 'UNITY_EDITOR_WIN', 'UNITY_6000_3', 'UNITY_STANDALONE_WIN'); Deps = @('Contracts', 'Core') },
    @{ Key = 'TestsFixtures'; Name = 'Bellwrought.Tests.Fixtures'; Source = (Join-Path $assetsRoot 'Tests\Fixtures');
       Refs = @($netstd, $coreModule, (Get-OutDll 'Bellwrought.Contracts'), (Get-OutDll 'Bellwrought.Core'));
       Defines = @('UNITY_INCLUDE_TESTS', 'UNITY_6000_3', 'UNITY_STANDALONE_WIN'); Deps = @('Contracts', 'Core') },
    @{ Key = 'TestsEditMode'; Name = 'Bellwrought.Tests.EditMode'; Source = (Join-Path $assetsRoot 'Tests\EditMode');
       Refs = (@($netstd) + (Get-ShimReferences) + @($coreModule, $jsonModule, $nunit, (Get-OutDll 'Bellwrought.Contracts'), (Get-OutDll 'Bellwrought.Core'), (Get-OutDll 'Bellwrought.Tests.Fixtures')));
       Defines = @('UNITY_INCLUDE_TESTS', 'UNITY_EDITOR', 'UNITY_6000_3', 'UNITY_STANDALONE_WIN'); Deps = @('Contracts', 'Core', 'TestsFixtures') }
)

function Get-Target([string] $Key) { foreach ($t in $targets) { if ($t.Key -eq $Key) { return $t } }; return $null }

function Invoke-Csc($Target) {
    $sources = @(Get-SourceFiles $Target.Source)   # @(): a one-file folder unrolls to a scalar on return (StrictMode .Count)
    if ($sources.Count -eq 0) { Write-BellwroughtLine ('FAIL  no .cs sources under ' + $Target.Source); return $false }
    foreach ($ref in $Target.Refs) {
        if (-not (Test-Path -LiteralPath $ref)) { Write-BellwroughtLine ('FAIL  reference missing: ' + $ref); return $false }
    }
    $dll = Get-OutDll $Target.Name
    $rsp = Join-Path $OutDir ($Target.Key + '.rsp')
    $log = Join-Path $OutDir ($Target.Key + '_compile.log')
    # -noconfig must be on the command line itself (csc ignores it inside a response file: CS2023).
    $lines = @('-nologo', '-nostdlib', '-target:library', '-langversion:9.0', '-nullable:disable', '-deterministic', '-warn:4', '-nowarn:1701,1702')
    if ($WarnAsError) { $lines += '-warnaserror+' }
    if ($Target.Defines.Count -gt 0) { $lines += ('-define:' + ($Target.Defines -join ';')) }
    $lines += ('-out:"' + $dll + '"')
    foreach ($ref in $Target.Refs) { $lines += ('-r:"' + $ref + '"') }
    foreach ($src in $sources) { $lines += ('"' + $src + '"') }
    Write-Utf8NoBom -Path $rsp -Content (($lines -join "`r`n") + "`r`n")
    if (Test-Path -LiteralPath $dll) { Remove-Item -LiteralPath $dll -Force }
    Write-BellwroughtLine ('CSC   ' + $Target.Name + ': ' + $sources.Count + ' source file(s), ' + $Target.Refs.Count + ' reference(s), defines ' + ($Target.Defines -join ';'))
    $r = Invoke-BellwroughtNative -FilePath $dotnet -ArgumentList @($csc, '-noconfig', ('@' + $rsp)) -TimeoutSeconds 600
    $output = ($r.StdOut + $r.StdErr).TrimEnd()
    $errors = 0; $warnings = 0
    foreach ($line in ($output -split "`r?`n")) {
        if ($line -match '\berror CS\d{4}\b') { $errors++ }
        elseif ($line -match '\bwarning CS\d{4}\b') { $warnings++ }
    }
    $ok = ($r.ExitCode -eq 0) -and (Test-Path -LiteralPath $dll) -and (-not $r.TimedOut)
    $header = @(
        ('# compile_offline ' + $Target.Name + ' ' + (Get-Date -Format 'o')),
        ('command: "' + $dotnet + '" "' + $csc + '" -noconfig @' + $rsp),
        ('exit: ' + $r.ExitCode + ' after ' + $r.Seconds + ' s; errors ' + $errors + '; warnings ' + $warnings + '; result ' + $(if ($ok) { 'OK' } else { 'FAILED' })),
        ('output: ' + $dll),
        '',
        '## response file',
        (Get-Content -LiteralPath $rsp -Raw).TrimEnd(),
        '',
        '## compiler output (complete, never truncated)',
        $output
    )
    Write-Utf8NoBom -Path $log -Content (($header -join "`r`n") + "`r`n")
    if ($output.Length -gt 0) { Write-BellwroughtBlock -Title ($Target.Name + ' compiler output') -Text $output }
    $sizeText = ''
    if (Test-Path -LiteralPath $dll) { $sizeText = ' (' + (Get-Item -LiteralPath $dll).Length + ' bytes)' }
    Write-BellwroughtLine (('OK    ', 'FAIL  ')[!$ok] + $Target.Name + ' exit ' + $r.ExitCode + ' errors ' + $errors + ' warnings ' + $warnings + ' in ' + $r.Seconds + ' s' + $sizeText)
    Write-BellwroughtArtifact $log
    if ($ok) { Write-BellwroughtArtifact $dll }
    return $ok
}

# Resolve the ordered set of targets to compile (dependencies first, each once).
$order = New-Object System.Collections.Generic.List[string]
function Add-WithDeps([string] $Key) {
    $t = Get-Target $Key
    if ($null -eq $t) { throw ('unknown target ' + $Key) }
    foreach ($d in $t.Deps) { Add-WithDeps $d }
    if (-not $order.Contains($Key)) { $order.Add($Key) }
}
if ($Assembly -eq 'All') { foreach ($t in $targets) { Add-WithDeps $t.Key } } else { Add-WithDeps $Assembly }

$failed = @()
foreach ($key in $order) {
    $t = Get-Target $key
    $ok = Invoke-Csc $t
    if (-not $ok) {
        $failed += $t.Name
        Write-BellwroughtLine ('STOP  dependants of ' + $t.Name + ' are skipped')
        break
    }
}
if ($failed.Count -gt 0) { Exit-Bellwrought -Code 1 -Message ('compile failed: ' + ($failed -join ', ')) }
Exit-Bellwrought -Code 0 -Message ('compiled ' + (($order | ForEach-Object { (Get-Target $_).Name }) -join ', ') + ' into ' + $OutDir)
