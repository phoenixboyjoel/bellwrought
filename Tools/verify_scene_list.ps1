# Tools\verify_scene_list.ps1 - asserts ProjectSettings/EditorBuildSettings.asset carries every scene on disk (R-034).
#
#   Why this exists as a SEPARATE, Unity-free check. EditorSceneListGenerator maintains that file and, since Wave D,
#   verifies its own bytes and errors loudly. But the drift it is guarding against was invisible for two weeks precisely
#   because the thing that maintained the file was also the only thing that checked it: Unity 6's
#   EditorBuildSettings.scenes getter answers with the ACTIVE BUILD PROFILE's list, while the .asset file serializes
#   globalScenes, so with the Development profile active (overrideGlobalScenes = true) every regenerate compared the
#   profile against itself, reported "already matches", and never wrote the file. Editor play mode was broken the whole
#   time and no gate said so.
#   A checker that shares a mechanism with the thing it checks cannot fail independently. This one reads the YAML and
#   the filesystem directly and needs no Editor, so it disagrees when the generator is wrong.
#
# Windows PowerShell 5.1 compatible. Exit 0 when the list is correct, 1 when it is not, 2 on bad usage.
[CmdletBinding()]
param(
    [string] $ConfigPath = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) '_common.ps1')
$ToolsDir = Get-BellwroughtScriptDir -Invocation $MyInvocation
$RepoRoot = Get-BellwroughtRepoRoot -ToolsDir $ToolsDir
$null = Start-BellwroughtLog -RepoRoot $RepoRoot -Name 'verify_scene_list'

try {
    $assetRel = 'ProjectSettings/EditorBuildSettings.asset'
    $assetFull = Join-Path $RepoRoot ($assetRel -replace '/', '\')
    if (-not (Test-Path -LiteralPath $assetFull)) {
        Exit-Bellwrought -Code 1 -Message ('missing ' + $assetRel)
    }

    $sceneDir = Join-Path $RepoRoot 'Assets\Bellwrought\Scenes'
    if (-not (Test-Path -LiteralPath $sceneDir)) {
        Exit-Bellwrought -Code 1 -Message ('missing ' + $sceneDir)
    }

    # Every scene file that exists, as the forward-slash asset path Unity serializes.
    $onDisk = @()
    Get-ChildItem -LiteralPath $sceneDir -Filter '*.unity' -Recurse -File | ForEach-Object {
        $rel = $_.FullName.Substring($RepoRoot.Length).TrimStart('\', '/')
        $onDisk += ($rel -replace '\\', '/')
    }
    $onDisk = @($onDisk | Sort-Object)

    # The m_Scenes block of the asset: path + enabled, in order.
    $listed = New-Object System.Collections.Generic.List[object]
    $inScenes = $false
    $pending = $null
    foreach ($line in (Get-Content -LiteralPath $assetFull)) {
        if ($line -like '  m_Scenes:*') { $inScenes = $true; continue }
        if (-not $inScenes) { continue }
        if ($line -notlike '  - *' -and $line -notlike '    *') { break }
        $t = $line.Trim()
        if ($t -like 'enabled:*') { $pending = ($t.Substring(8).Trim() -eq '1'); continue }
        if ($t -like 'path:*') {
            $enabled = $true
            if ($null -ne $pending) { $enabled = $pending }
            $listed.Add(@{ path = $t.Substring(5).Trim(); enabled = $enabled })
            $pending = $null
        }
    }

    $listedPaths = @($listed | ForEach-Object { $_.path })
    $problems = @()

    # Bootstrap must be build index 0 or GameFlow's persistent root never loads first.
    if ($listed.Count -eq 0) {
        $problems += 'the scene list is empty'
    } elseif ($listedPaths[0] -ne 'Assets/Bellwrought/Scenes/Bootstrap.unity') {
        $problems += ('build index 0 is "' + $listedPaths[0] + '", expected Assets/Bellwrought/Scenes/Bootstrap.unity')
    }

    foreach ($s in $onDisk) {
        if ($listedPaths -notcontains $s) {
            $problems += ('on disk but NOT in the scene list: ' + $s + '  (SceneUtility.GetBuildIndexByScenePath returns -1, so GameFlow and HubScenes.IsLoadable both refuse it in the Editor)')
        }
    }
    foreach ($e in $listed) {
        if ($onDisk -notcontains $e.path) {
            $problems += ('in the scene list but NOT on disk: ' + $e.path)
        } elseif (-not $e.enabled) {
            $problems += ('listed but disabled: ' + $e.path)
        }
    }

    Write-BellwroughtLine ('scenes on disk: ' + $onDisk.Count + '  listed: ' + $listed.Count)
    foreach ($s in $onDisk) { Write-BellwroughtLine ('  disk  ' + $s) }
    foreach ($e in $listed) { Write-BellwroughtLine ('  list  ' + $e.path + '  enabled=' + $e.enabled) }

    if ($problems.Count -gt 0) {
        foreach ($p in $problems) { Write-BellwroughtLine ('PROBLEM ' + $p) }
        Exit-Bellwrought -Code 1 -Message ($assetRel + ' does not match the scenes on disk (' + $problems.Count + ' problem(s)); run regenerate_unity_content.ps1 and read EditorSceneListGenerator''s output')
    }
    Exit-Bellwrought -Code 0 -Message ($assetRel + ' lists all ' + $onDisk.Count + ' scene(s) on disk, Bootstrap first, all enabled')
} catch {
    Exit-Bellwrought -Code 1 -Message ('unexpected error: ' + $_.Exception.Message + ' ' + $_.InvocationInfo.PositionMessage)
}
