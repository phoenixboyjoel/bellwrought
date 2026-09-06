# Tools\compile_offline.ps1 - compile BELLWROUGHT assemblies with Unity's bundled Roslyn, without opening the Editor.
# asmdef-driven (Fencepost 1+): every Assets\**\*.asmdef is a target. References resolve by name to
#   - other asmdefs in this repo (compiled first, dependency order; output DLLs under -OutDir),
#   - Library\ScriptAssemblies\<name>.dll for package / test-runner assemblies (written by the last Editor import;
#     from a worktree point local.config.json "scriptAssembliesDir" at the main checkout's Library\ScriptAssemblies),
#   - the Editor's UnityEngine.*Module.dll set (all runtime assemblies) and UnityEditor.*Module.dll set (Editor-only asmdefs).
# defineConstraints are treated as satisfied (BELLWROUGHT_DEV / BELLWROUGHT_QA / UNITY_INCLUDE_TESTS become defines).
# -AsEditor compiles runtime asmdefs with the Editor's define set and UnityEditor module references (Unity does this for every
# runtime assembly inside the Editor), so `#if UNITY_EDITOR` blocks in Core & co. are compile-checked too. Use a private -OutDir.
# Proves syntax and API usage. It is NOT a Unity import: autoReferenced, analyzers, Roslyn source generators, and the exact
# Unity define set are approximated; .meta files and Test Framework execution still need the licensed Editor.
# Windows PowerShell 5.1 compatible. Exit 0 = compiled; 1 = compiler errors; 2 = usage/config; 3 = toolchain/reference missing.
# pfs: patterns/release-windows-powershell @ 2026-07-26  (preamble adapted for 5.1)
[CmdletBinding()]
param(
    [string] $Assembly = 'All',   # asmdef name (Bellwrought.Core), short alias (Core, TestsEditMode), or All
    [string] $ConfigPath = '',
    [string] $OutDir = '',
    [switch] $WarnAsError,
    [switch] $AsEditor,           # compile runtime asmdefs the way the Editor does (UNITY_EDITOR defines + UnityEditor modules) to prove #if UNITY_EDITOR blocks
    [string] $Define = '',        # extra scripting defines, ';'-separated (e.g. BELLWROUGHT_QA;BELLWROUGHT_DEV) to prove profile-gated #if blocks
    [switch] $ListOnly            # print the resolved plan (targets, sources, references) and exit 0 without compiling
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
    Write-BellwroughtLine 'usage: compile_offline.ps1 [-Assembly <asmdef name|alias|All>] [-ConfigPath <json>] [-OutDir <dir>] [-WarnAsError] [-ListOnly]'
    Exit-Bellwrought -Code 2 -Message $_.Exception.Message
}

$data        = Get-BellwroughtUnityDataDir -UnityEditorExe $unityExe
$dotnet      = Join-Path $data 'NetCoreRuntime\dotnet.exe'
$csc         = Join-Path $data 'DotNetSdkRoslyn\csc.dll'
$netstd      = Join-Path $data 'NetStandard\ref\2.1.0\netstandard.dll'
$shimsNetfx  = Join-Path $data 'NetStandard\compat\2.1.0\shims\netfx'
$shimsNetstd = Join-Path $data 'NetStandard\compat\2.1.0\shims\netstandard'
$modules     = Join-Path $data 'Managed\UnityEngine'
$nunit       = Join-Path $data 'Resources\PackageManager\BuiltInPackages\com.unity.ext.nunit\net40\unity-custom\nunit.framework.dll'
foreach ($t in @($dotnet, $csc, $netstd, (Join-Path $modules 'UnityEngine.CoreModule.dll'))) {
    if (-not (Test-Path -LiteralPath $t)) { Exit-Bellwrought -Code 3 -Message ('toolchain file missing: ' + $t) }
}
if ($OutDir.Length -eq 0) { $OutDir = Join-Path $RepoRoot 'Logs\offline' }
# A relative -OutDir must resolve against the repo, never the caller's cwd: agents run with the session cwd set to
# C:\Users\phoen\OneDrive\... which is read-only legacy storage (studio rule) and the compile then fails writing the .rsp.
elseif (-not [System.IO.Path]::IsPathRooted($OutDir)) { $OutDir = Join-Path $RepoRoot $OutDir }
if (-not (Test-Path -LiteralPath $OutDir)) { New-Item -ItemType Directory -Path $OutDir -Force | Out-Null }
$scriptAsm = Get-BellwroughtConfigValue -Config $cfg -Key 'scriptAssembliesDir' -Default (Join-Path $RepoRoot 'Library\ScriptAssemblies')

# ---------------------------------------------------------------------------------------------------------------------
# Reference sets
# ---------------------------------------------------------------------------------------------------------------------
function Get-DllsIn([string] $Folder) {
    if (-not (Test-Path -LiteralPath $Folder)) { return @() }
    return @(Get-ChildItem -LiteralPath $Folder -File -Filter '*.dll' | Sort-Object Name | ForEach-Object { $_.FullName })
}
# Managed\UnityEditor.dll is NOT a facade in 6000.3 (it duplicates the module types -> CS0433); reference modules only.
$engineModules = @(Get-ChildItem -LiteralPath $modules -File -Filter 'UnityEngine.*Module.dll' | Sort-Object Name | ForEach-Object { $_.FullName })
$editorModules = @(Get-ChildItem -LiteralPath $modules -File -Filter 'UnityEditor.*Module.dll' | Sort-Object Name | ForEach-Object { $_.FullName })
$shims = @((Get-DllsIn $shimsNetfx) + (Get-DllsIn $shimsNetstd))
function Get-OutDll([string] $Name) { return (Join-Path $OutDir ($Name + '.dll')) }

# ---------------------------------------------------------------------------------------------------------------------
# asmdef discovery
# ---------------------------------------------------------------------------------------------------------------------
function Get-JsonProp($Obj, [string] $Name, $Default) {
    if ($null -eq $Obj) { return $Default }
    $p = $Obj.PSObject.Properties[$Name]
    if ($null -eq $p -or $null -eq $p.Value) { return $Default }
    return $p.Value
}
function Get-MetaGuid([string] $AsmdefPath) {
    $meta = $AsmdefPath + '.meta'
    if (-not (Test-Path -LiteralPath $meta)) { return '' }
    foreach ($line in (Get-Content -LiteralPath $meta)) {
        if ($line -match '^guid:\s*([0-9a-fA-F]{32})') { return $Matches[1].ToLowerInvariant() }
    }
    return ''
}

$assetsRoot = Join-Path $RepoRoot 'Assets'
$asmdefFiles = @(Get-ChildItem -LiteralPath $assetsRoot -Recurse -File -Filter '*.asmdef' -Attributes !ReparsePoint | Sort-Object FullName)
if ($asmdefFiles.Count -eq 0) { Exit-Bellwrought -Code 2 -Message ('no .asmdef under ' + $assetsRoot) }

$targets = @{}      # name -> hashtable(Name, Dir, Path, Refs(names), IncludePlatforms, Constraints, NoEngine, Precompiled, IsEditor)
$guidToName = @{}
$dirToName = @{}
foreach ($f in $asmdefFiles) {
    $j = $null
    try { $j = Get-Content -LiteralPath $f.FullName -Raw | ConvertFrom-Json } catch { Exit-Bellwrought -Code 2 -Message ('asmdef is not valid JSON: ' + $f.FullName + ' - ' + $_.Exception.Message) }
    $name = [string] (Get-JsonProp $j 'name' '')
    if ($name.Length -eq 0) { Exit-Bellwrought -Code 2 -Message ('asmdef without "name": ' + $f.FullName) }
    if ($targets.ContainsKey($name)) { Exit-Bellwrought -Code 2 -Message ('duplicate asmdef name ' + $name + ': ' + $f.FullName + ' and ' + $targets[$name].Path) }
    $inc = @(Get-JsonProp $j 'includePlatforms' @())
    $t = @{
        Name        = $name
        Dir         = $f.DirectoryName
        Path        = $f.FullName
        RawRefs     = @(Get-JsonProp $j 'references' @())
        Refs        = @()
        IncludePlatforms = $inc
        Constraints = @(Get-JsonProp $j 'defineConstraints' @())
        NoEngine    = [bool] (Get-JsonProp $j 'noEngineReferences' $false)
        Precompiled = @(Get-JsonProp $j 'precompiledReferences' @())
        IsEditor    = ($inc.Count -eq 1 -and [string] $inc[0] -eq 'Editor')
    }
    $targets[$name] = $t
    $dirToName[$f.DirectoryName.TrimEnd('\') + '\'] = $name
    $guid = Get-MetaGuid $f.FullName
    if ($guid.Length -gt 0) { $guidToName[$guid] = $name }
}
# Resolve GUID: references (asmdef "Use GUIDs") to names where the target is in this repo.
foreach ($name in @($targets.Keys)) {
    $t = $targets[$name]
    $resolved = @()
    foreach ($r in $t.RawRefs) {
        $rs = [string] $r
        if ($rs -match '^GUID:([0-9a-fA-F]{32})$') {
            $g = $Matches[1].ToLowerInvariant()
            if ($guidToName.ContainsKey($g)) { $resolved += $guidToName[$g] } else { Exit-Bellwrought -Code 2 -Message ($name + ': GUID reference ' + $rs + ' is not an asmdef in this repo (turn "Use GUIDs" off; SHARED_CONTRACTS section 9)') }
        } elseif ($rs.Length -gt 0) { $resolved += $rs }
    }
    $t.Refs = @($resolved | Select-Object -Unique)
}

# Source ownership: a .cs belongs to the asmdef whose folder is its longest matching ancestor (Unity's nearest-asmdef rule).
$owned = @{}
foreach ($name in $targets.Keys) { $owned[$name] = New-Object System.Collections.Generic.List[string] }
$asmdefDirs = @($dirToName.Keys | Sort-Object { $_.Length } -Descending)
foreach ($cs in @(Get-ChildItem -LiteralPath $assetsRoot -Recurse -File -Filter '*.cs' -Attributes !ReparsePoint | Sort-Object FullName)) {
    $full = $cs.FullName
    foreach ($d in $asmdefDirs) {
        if ($full.StartsWith($d, [StringComparison]::OrdinalIgnoreCase)) { $owned[$dirToName[$d]].Add($full); break }
    }
}

# ---------------------------------------------------------------------------------------------------------------------
# Plan: which targets, in dependency order
# ---------------------------------------------------------------------------------------------------------------------
function Resolve-TargetName([string] $Requested) {
    if ($targets.ContainsKey($Requested)) { return $Requested }
    $c = 'Bellwrought.' + $Requested
    if ($targets.ContainsKey($c)) { return $c }
    if ($Requested -match '^Tests(.+)$') { $c = 'Bellwrought.Tests.' + $Matches[1]; if ($targets.ContainsKey($c)) { return $c } }
    return ''
}
$order = New-Object System.Collections.Generic.List[string]
$visiting = @{}
function Add-WithDeps([string] $Name) {
    if ($order.Contains($Name)) { return }
    if ($visiting.ContainsKey($Name)) { Exit-Bellwrought -Code 2 -Message ('asmdef reference cycle through ' + $Name) }
    $visiting[$Name] = $true
    foreach ($r in $targets[$Name].Refs) { if ($targets.ContainsKey([string] $r)) { Add-WithDeps ([string] $r) } }
    $visiting.Remove($Name)
    $order.Add($Name)
}
if ($Assembly -eq 'All') {
    foreach ($n in ($targets.Keys | Sort-Object)) { Add-WithDeps $n }
} else {
    $n = Resolve-TargetName $Assembly
    if ($n.Length -eq 0) { Exit-Bellwrought -Code 2 -Message ('unknown assembly "' + $Assembly + '"; known: ' + (($targets.Keys | Sort-Object) -join ', ')) }
    Add-WithDeps $n
}

# Unity defines UNITY_INCLUDE_TESTS for EVERY assembly whenever test assemblies are part of the compilation (always in the
# Editor, never in a normal player). Mirror that: if any planned target carries the constraint, the whole plan gets the define
# (Core's InternalsVisibleTo for the test assemblies lives behind it).
$planIncludesTests = $false
foreach ($n in $order) { foreach ($c in $targets[$n].Constraints) { if (([string] $c).Trim() -eq 'UNITY_INCLUDE_TESTS') { $planIncludesTests = $true } } }

function Get-TargetDefines($T) {
    $d = New-Object System.Collections.Generic.List[string]
    foreach ($x in @('UNITY_6000_3', 'UNITY_6000_3_OR_NEWER', 'UNITY_6000_0_OR_NEWER', 'UNITY_64', 'UNITY_STANDALONE', 'UNITY_STANDALONE_WIN', 'ENABLE_INPUT_SYSTEM')) { $d.Add($x) }
    if ($T.IsEditor -or $AsEditor) { foreach ($x in @('UNITY_EDITOR', 'UNITY_EDITOR_64', 'UNITY_EDITOR_WIN')) { $d.Add($x) } }
    if ($planIncludesTests) { $d.Add('UNITY_INCLUDE_TESTS') }
    foreach ($x in ($Define -split ';')) { $xs = $x.Trim(); if ($xs.Length -gt 0 -and -not $d.Contains($xs)) { $d.Add($xs) } }
    foreach ($c in $T.Constraints) {
        $cs = ([string] $c).Trim()
        if ($cs.Length -eq 0 -or $cs.StartsWith('!')) { continue }   # negative constraints: leave the symbol undefined
        if (-not $d.Contains($cs)) { $d.Add($cs) }
    }
    return @($d)
}
function Get-TargetRefs($T) {
    # Returns @{ Paths = string[]; Missing = string[] }
    $paths = New-Object System.Collections.Generic.List[string]
    $missing = New-Object System.Collections.Generic.List[string]
    $paths.Add($netstd)
    foreach ($s in $shims) { $paths.Add($s) }
    if (-not $T.NoEngine) { foreach ($m in $engineModules) { $paths.Add($m) } }
    if ($T.IsEditor -or $AsEditor) { foreach ($m in $editorModules) { $paths.Add($m) } }
    $needsNunit = $false
    foreach ($r in $T.Refs) {
        $rs = [string] $r
        if ($targets.ContainsKey($rs)) { $paths.Add((Get-OutDll $rs)); continue }
        if ($rs -match '^Unity(Engine|Editor)\.TestRunner$') { $needsNunit = $true }
        $p = Join-Path $scriptAsm ($rs + '.dll')
        if (Test-Path -LiteralPath $p) { $paths.Add($p) } else { $missing.Add($rs) }
    }
    if ($needsNunit) { if (Test-Path -LiteralPath $nunit) { $paths.Add($nunit) } else { $missing.Add('nunit.framework') } }
    foreach ($pc in $T.Precompiled) {
        $pcs = [string] $pc
        if ($pcs -ieq 'nunit.framework.dll') {   # Unity's test asmdef template lists it; it ships in the built-in ext.nunit package
            if (Test-Path -LiteralPath $nunit) { $paths.Add($nunit) } else { $missing.Add('nunit.framework') }
            continue
        }
        $hit = @(Get-ChildItem -LiteralPath $assetsRoot -Recurse -File -Filter $pcs -Attributes !ReparsePoint | Select-Object -First 1)
        if ($hit.Count -gt 0) { $paths.Add($hit[0].FullName) } else { $missing.Add($pcs) }
    }
    return @{ Paths = @($paths | Select-Object -Unique); Missing = @($missing) }
}

if ($ListOnly) {
    foreach ($name in $order) {
        $t = $targets[$name]
        $refs = Get-TargetRefs $t
        Write-BellwroughtLine ('PLAN  ' + $name + ' [' + $(if ($t.IsEditor) { 'Editor' } else { 'Runtime' }) + '] ' + $owned[$name].Count + ' source(s), ' + $refs.Paths.Count + ' reference(s), defines ' + ((Get-TargetDefines $t) -join ';'))
        foreach ($r in $t.Refs) { Write-BellwroughtLine ('        -> ' + $r + $(if ($targets.ContainsKey([string] $r)) { ' (repo)' } else { ' (ScriptAssemblies)' })) }
        foreach ($m in $refs.Missing) { Write-BellwroughtLine ('        MISSING ' + $m) }
    }
    Exit-Bellwrought -Code 0 -Message ('planned ' + $order.Count + ' target(s)')
}

# ---------------------------------------------------------------------------------------------------------------------
# Compile
# ---------------------------------------------------------------------------------------------------------------------
function Invoke-Csc($Target) {
    $sources = @($owned[$Target.Name])   # @(): a one-file folder unrolls to a scalar on return (StrictMode .Count)
    if ($sources.Count -eq 0) { Write-BellwroughtLine ('SKIP  ' + $Target.Name + ': no .cs sources under ' + $Target.Dir); return $true }
    $refs = Get-TargetRefs $Target
    if ($refs.Missing.Count -gt 0) {
        Write-BellwroughtLine ('FAIL  ' + $Target.Name + ': unresolved reference(s) ' + ($refs.Missing -join ', ') + ' - not under ' + $scriptAsm + ' (run Tools\open_editor.ps1 -Batch once, or set "scriptAssembliesDir" in local.config.json)')
        return $false
    }
    foreach ($ref in $refs.Paths) {
        if (-not (Test-Path -LiteralPath $ref)) { Write-BellwroughtLine ('FAIL  ' + $Target.Name + ': reference missing: ' + $ref); return $false }
    }
    $defines = @(Get-TargetDefines $Target)
    $dll = Get-OutDll $Target.Name
    $rsp = Join-Path $OutDir ($Target.Name + '.rsp')
    $log = Join-Path $OutDir ($Target.Name + '_compile.log')
    # -noconfig must be on the command line itself (csc ignores it inside a response file: CS2023).
    $lines = @('-nologo', '-nostdlib', '-target:library', '-langversion:9.0', '-nullable:disable', '-deterministic', '-warn:4', '-nowarn:1701,1702')
    if ($WarnAsError) { $lines += '-warnaserror+' }
    if ($defines.Count -gt 0) { $lines += ('-define:' + ($defines -join ';')) }
    $lines += ('-out:"' + $dll + '"')
    foreach ($ref in $refs.Paths) { $lines += ('-r:"' + $ref + '"') }
    foreach ($src in $sources) { $lines += ('"' + $src + '"') }
    Write-Utf8NoBom -Path $rsp -Content (($lines -join "`r`n") + "`r`n")
    if (Test-Path -LiteralPath $dll) { Remove-Item -LiteralPath $dll -Force }
    Write-BellwroughtLine ('CSC   ' + $Target.Name + ': ' + $sources.Count + ' source file(s), ' + $refs.Paths.Count + ' reference(s), defines ' + ($defines -join ';'))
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
        ('asmdef: ' + $Target.Path),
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

$failed = @()
foreach ($name in $order) {
    $ok = Invoke-Csc $targets[$name]
    if (-not $ok) {
        $failed += $name
        Write-BellwroughtLine ('STOP  dependants of ' + $name + ' are skipped')
        break
    }
}
if ($failed.Count -gt 0) { Exit-Bellwrought -Code 1 -Message ('compile failed: ' + ($failed -join ', ')) }
Exit-Bellwrought -Code 0 -Message ('compiled ' + ($order -join ', ') + ' into ' + $OutDir)
