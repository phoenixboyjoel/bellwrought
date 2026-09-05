# Tools\rebuild_art.ps1 - export every bellwrought_<subject>.blend source through Tools\blender\export_all.py (spec 9.2, SHARED_CONTRACTS 13).
# Sources: <artSourceRoot>\<category>\bellwrought_<subject>\bellwrought_<subject>.blend, category in characters|bosses|weapons|hub|arenas.
# Windows PowerShell 5.1 compatible. Exit 0 pass, 1 export/validation failure, 2 usage/config, 3 tool or source missing, 4 timeout.
# Blender script contract: exit 0 pass / 1 validation fail / 2 usage / 3 export failure.
# pfs: patterns/release-windows-powershell @ 2026-07-26  (preamble adapted for 5.1)
[CmdletBinding()]
param(
    [string] $Category = '',
    [string] $Subject = '',
    [ValidateSet('fbx', 'glb')] [string] $Format = 'fbx',
    [int] $TimeoutSeconds = 900,
    [string] $ConfigPath = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) '_common.ps1')
$ToolsDir = Get-BellwroughtScriptDir -Invocation $MyInvocation
$RepoRoot = Get-BellwroughtRepoRoot -ToolsDir $ToolsDir
$null = Start-BellwroughtLog -RepoRoot $RepoRoot -Name 'rebuild_art'
$Usage = 'usage: rebuild_art.ps1 [-Category <characters|bosses|weapons|hub|arenas>] [-Subject <name>] [-Format fbx|glb] [-TimeoutSeconds <n>] [-ConfigPath <json>]'

$cfg = $null
try {
    $cfg = Read-BellwroughtConfigAt -ToolsDir $ToolsDir -ConfigPath $ConfigPath
    $blender = Get-BellwroughtConfigValue -Config $cfg -Key 'blender' -Required
    $artSourceRoot = Get-BellwroughtConfigValue -Config $cfg -Key 'artSourceRoot' -Required
    $captureRoot = Get-BellwroughtConfigValue -Config $cfg -Key 'captureRoot' -Required
} catch {
    Write-BellwroughtLine $Usage
    Exit-Bellwrought -Code 2 -Message $_.Exception.Message
}

try {
    $exportScript = Join-Path $ToolsDir 'blender\export_all.py'
    if (-not (Test-Path -LiteralPath $blender)) { Exit-Bellwrought -Code 3 -Message ('Blender not found: ' + $blender) }
    if (-not (Test-Path -LiteralPath $exportScript)) { Exit-Bellwrought -Code 3 -Message ('Tools\blender\export_all.py missing (Blender pipeline agent deliverable): ' + $exportScript) }
    if (-not (Test-Path -LiteralPath $artSourceRoot)) { Exit-Bellwrought -Code 3 -Message ('artSourceRoot not reachable: ' + $artSourceRoot) }

    $categories = @('characters', 'bosses', 'weapons', 'hub', 'arenas')
    if ($Category.Length -gt 0) {
        if ($categories -notcontains $Category.ToLowerInvariant()) { Write-BellwroughtLine $Usage; Exit-Bellwrought -Code 2 -Message ('unknown category ' + $Category) }
        $categories = @($Category.ToLowerInvariant())
    }
    $sources = @()
    foreach ($cat in $categories) {
        $catDir = Join-Path $artSourceRoot $cat
        if (-not (Test-Path -LiteralPath $catDir)) { continue }
        foreach ($dir in (Get-ChildItem -LiteralPath $catDir -Directory -Filter 'bellwrought_*' | Sort-Object Name)) {
            $subj = $dir.Name.Substring('bellwrought_'.Length)
            if ($Subject.Length -gt 0 -and $subj -ne $Subject) { continue }
            $blend = Join-Path $dir.FullName ($dir.Name + '.blend')
            if (-not (Test-Path -LiteralPath $blend)) { Write-BellwroughtLine ('WARN  source folder without ' + $dir.Name + '.blend: ' + $dir.FullName); continue }
            $sources += @{ Category = $cat; Subject = $subj; Blend = $blend }
        }
    }
    if ($sources.Count -eq 0) {
        Exit-Bellwrought -Code 3 -Message ('no bellwrought_<subject>.blend sources found under ' + $artSourceRoot + '\{' + ($categories -join ',') + '}\bellwrought_<subject>\ (filters: category "' + $Category + '", subject "' + $Subject + '"). Author sources on Q: first (SHARED_CONTRACTS 13).')
    }

    $outRoot = Join-Path $RepoRoot 'Assets\Bellwrought\Art\Generated'
    $manifest = Join-Path $RepoRoot 'Docs\ASSET_MANIFEST.json'
    $previewRoot = Join-Path (Split-Path -Parent $captureRoot) 'previews'
    if (-not (Test-Path -LiteralPath $outRoot)) { New-Item -ItemType Directory -Path $outRoot -Force | Out-Null }
    $stamp = Get-BellwroughtStamp
    $results = @()
    $failed = 0; $usageError = $false; $timedOut = $false
    foreach ($s in $sources) {
        $blog = Join-Path (Join-Path $RepoRoot 'Logs') ('rebuild_art_' + $s.Subject + '_' + $stamp + '.txt')
        $previewDir = Join-Path $previewRoot $s.Subject
        $args = @('--background', '--factory-startup', $s.Blend, '--python', $exportScript, '--',
                  '--out', $outRoot, '--category', $s.Category, '--subject', $s.Subject, '--format', $Format,
                  '--manifest', $manifest, '--preview-dir', $previewDir, '--log', $blog)
        Write-BellwroughtLine ('RUN   "' + $blender + '" ' + (ConvertTo-BellwroughtArgumentString -ArgumentList $args))
        $r = Invoke-BellwroughtNative -FilePath $blender -ArgumentList $args -TimeoutSeconds $TimeoutSeconds
        $text = ($r.StdOut + $r.StdErr)
        Write-BellwroughtBlock -Title ('blender ' + $s.Subject + ' (exit ' + $r.ExitCode + ', ' + $r.Seconds + ' s)') -Text $text
        $status = 'ok'
        if ($r.TimedOut) { $status = 'timeout'; $timedOut = $true; $failed++ }
        elseif ($r.ExitCode -eq 0) { if ($text -match 'Traceback \(most recent call last\)') { $status = 'traceback'; $failed++ } }
        elseif ($r.ExitCode -eq 1) { $status = 'validation-failed'; $failed++ }
        elseif ($r.ExitCode -eq 2) { $status = 'usage'; $usageError = $true; $failed++ }
        elseif ($r.ExitCode -eq 3) { $status = 'export-failed'; $failed++ }
        else { $status = 'exit-' + $r.ExitCode; $failed++ }
        Write-BellwroughtLine (('OK    ', 'FAIL  ')[$status -ne 'ok'] + $s.Category + '/' + $s.Subject + ' -> ' + $status)
        $results += @{ category = $s.Category; subject = $s.Subject; source = $s.Blend; exit = $r.ExitCode; status = $status; seconds = $r.Seconds; log = $blog }
        Write-BellwroughtArtifact $blog
    }
    $summary = Join-Path (Join-Path $RepoRoot 'Logs') ('rebuild_art_' + $stamp + '.json')
    Write-BellwroughtJson -Path $summary -Object @{ schema = 'bellwrought.rebuild-art/1'; utc = (Get-Date).ToUniversalTime().ToString('o'); format = $Format; outRoot = $outRoot; manifest = $manifest; sources = $sources.Count; failed = $failed; results = $results }
    Write-BellwroughtArtifact $summary
    Write-BellwroughtArtifact $outRoot
    if (Test-Path -LiteralPath $manifest) { Write-BellwroughtArtifact $manifest }
    if ($usageError) { Exit-Bellwrought -Code 2 -Message 'export_all.py rejected the arguments (exit 2); the CLI contract in SHARED_CONTRACTS 13 / B1 report must be reconciled' }
    if ($timedOut) { Exit-Bellwrought -Code 4 -Message ('at least one export exceeded ' + $TimeoutSeconds + ' s') }
    if ($failed -gt 0) { Exit-Bellwrought -Code 1 -Message ($failed.ToString() + ' of ' + $sources.Count + ' export(s) failed') }
    Exit-Bellwrought -Code 0 -Message ('exported ' + $sources.Count + ' source(s) to ' + $outRoot)
} catch {
    Exit-Bellwrought -Code 1 -Message ('unexpected error: ' + $_.Exception.Message + ' ' + $_.InvocationInfo.PositionMessage)
}
