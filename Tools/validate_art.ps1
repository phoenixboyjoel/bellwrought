# Tools\validate_art.ps1 - Blender-side validators (scene, rigs, actions, exports) + stale-export detection (spec 25.9, SHARED_CONTRACTS 13).
# Staleness: SHA-256(source .blend) != sidecar.sourceSha256 -> fail; source mtime newer than export -> warn, fail under -Strict.
# Windows PowerShell 5.1 compatible. Exit 0 pass, 1 validation failure, 2 usage/config, 3 tool or source missing, 4 timeout.
# Blender script contract: exit 0 pass / 1 validation fail / 2 usage / 3 export failure.
# pfs: patterns/release-windows-powershell @ 2026-07-26  (preamble adapted for 5.1)
[CmdletBinding()]
param(
    [switch] $Strict,
    [string] $Category = '',
    [string] $Subject = '',
    [int] $TimeoutSeconds = 600,
    [string] $ConfigPath = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) '_common.ps1')
$ToolsDir = Get-BellwroughtScriptDir -Invocation $MyInvocation
$RepoRoot = Get-BellwroughtRepoRoot -ToolsDir $ToolsDir
$null = Start-BellwroughtLog -RepoRoot $RepoRoot -Name 'validate_art'
$Usage = 'usage: validate_art.ps1 [-Strict] [-Category <characters|bosses|weapons|hub|arenas>] [-Subject <name>] [-TimeoutSeconds <n>] [-ConfigPath <json>]'

$cfg = $null
try {
    $cfg = Read-BellwroughtConfigAt -ToolsDir $ToolsDir -ConfigPath $ConfigPath
    $blender = Get-BellwroughtConfigValue -Config $cfg -Key 'blender' -Required
    $artSourceRoot = Get-BellwroughtConfigValue -Config $cfg -Key 'artSourceRoot' -Required
} catch {
    Write-BellwroughtLine $Usage
    Exit-Bellwrought -Code 2 -Message $_.Exception.Message
}

try {
    if (-not (Test-Path -LiteralPath $blender)) { Exit-Bellwrought -Code 3 -Message ('Blender not found: ' + $blender) }
    $scripts = @{}
    $missing = @()
    foreach ($name in @('validate_scene.py', 'validate_rigs.py', 'validate_actions.py', 'validate_exports.py')) {
        $p = Join-Path $ToolsDir ('blender\' + $name)
        if (Test-Path -LiteralPath $p) { $scripts[$name] = $p } else { $missing += $p }
    }
    if ($missing.Count -gt 0) { Exit-Bellwrought -Code 3 -Message ('Blender validator script(s) missing (Blender pipeline agent deliverable): ' + ($missing -join '; ')) }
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
    $genRoot = Join-Path $RepoRoot 'Assets\Bellwrought\Art\Generated'
    if ($sources.Count -eq 0) {
        Exit-Bellwrought -Code 3 -Message ('nothing to validate: no bellwrought_<subject>.blend sources under ' + $artSourceRoot + ' (filters: category "' + $Category + '", subject "' + $Subject + '")')
    }

    $stamp = Get-BellwroughtStamp
    $reportDir = Join-Path (Join-Path $RepoRoot 'Logs') ('validate_art_' + $stamp)
    New-Item -ItemType Directory -Path $reportDir -Force | Out-Null
    $errors = 0; $warnings = 0; $timedOut = $false; $usageError = $false
    $rows = @()

    function Find-ExportDir([string] $Cat, [string] $Subj) {
        # The exporter owns the Generated\<Category>\<subject> layout; match the subject folder case-insensitively.
        if (-not (Test-Path -LiteralPath $genRoot)) { return '' }
        $hit = Get-ChildItem -LiteralPath $genRoot -Recurse -Directory -Attributes !ReparsePoint | Where-Object { $_.Name -ieq $Subj } | Select-Object -First 1
        if ($null -eq $hit) { return '' }
        return $hit.FullName
    }

    foreach ($s in $sources) {
        foreach ($name in @('validate_scene.py', 'validate_rigs.py', 'validate_actions.py')) {
            $report = Join-Path $reportDir ($s.Subject + '.' + $name.Replace('.py', '') + '.json')
            $args = @('--background', '--factory-startup', $s.Blend, '--python', $scripts[$name], '--', '--report', $report)
            Write-BellwroughtLine ('RUN   "' + $blender + '" ' + (ConvertTo-BellwroughtArgumentString -ArgumentList $args))
            $r = Invoke-BellwroughtNative -FilePath $blender -ArgumentList $args -TimeoutSeconds $TimeoutSeconds
            $text = ($r.StdOut + $r.StdErr)
            if ($r.ExitCode -ne 0 -or $text -match 'Traceback \(most recent call last\)') { Write-BellwroughtBlock -Title ($name + ' ' + $s.Subject + ' output') -Text $text }
            $status = 'ok'
            if ($r.TimedOut) { $status = 'timeout'; $timedOut = $true; $errors++ }
            elseif ($r.ExitCode -eq 0 -and $text -match 'Traceback \(most recent call last\)') { $status = 'traceback'; $errors++ }
            elseif ($r.ExitCode -eq 1) { $status = 'validation-failed'; $errors++ }
            elseif ($r.ExitCode -eq 2) { $status = 'usage'; $usageError = $true; $errors++ }
            elseif ($r.ExitCode -ne 0) { $status = 'exit-' + $r.ExitCode; $errors++ }
            if (-not (Test-Path -LiteralPath $report) -and $status -eq 'ok') { $status = 'no-report'; $errors++ }
            Write-BellwroughtLine (('OK    ', 'FAIL  ')[$status -ne 'ok'] + $name + ' ' + $s.Category + '/' + $s.Subject + ' -> ' + $status)
            $rows += @{ subject = $s.Subject; validator = $name; exit = $r.ExitCode; status = $status; report = $report; seconds = $r.Seconds }
            if (Test-Path -LiteralPath $report) { Write-BellwroughtArtifact $report }
        }
        $exportDir = Find-ExportDir $s.Category $s.Subject
        if ($exportDir.Length -eq 0) {
            $errors++
            Write-BellwroughtLine ('FAIL  no exports for ' + $s.Subject + ' under ' + $genRoot + ' (run rebuild_art.ps1)')
            $rows += @{ subject = $s.Subject; validator = 'validate_exports.py'; exit = -1; status = 'no-exports'; report = ''; seconds = 0 }
        } else {
            $args = @('--background', '--factory-startup', $s.Blend, '--python', $scripts['validate_exports.py'], '--', '--exports', $exportDir)
            if ($Strict) { $args += '--strict' }
            Write-BellwroughtLine ('RUN   "' + $blender + '" ' + (ConvertTo-BellwroughtArgumentString -ArgumentList $args))
            $r = Invoke-BellwroughtNative -FilePath $blender -ArgumentList $args -TimeoutSeconds $TimeoutSeconds
            $text = ($r.StdOut + $r.StdErr)
            if ($r.ExitCode -ne 0 -or $text -match 'Traceback \(most recent call last\)') { Write-BellwroughtBlock -Title ('validate_exports.py ' + $s.Subject + ' output') -Text $text }
            $status = 'ok'
            if ($r.TimedOut) { $status = 'timeout'; $timedOut = $true; $errors++ }
            elseif ($r.ExitCode -eq 0 -and $text -match 'Traceback \(most recent call last\)') { $status = 'traceback'; $errors++ }
            elseif ($r.ExitCode -eq 1) { $status = 'validation-failed'; $errors++ }
            elseif ($r.ExitCode -eq 2) { $status = 'usage'; $usageError = $true; $errors++ }
            elseif ($r.ExitCode -ne 0) { $status = 'exit-' + $r.ExitCode; $errors++ }
            Write-BellwroughtLine (('OK    ', 'FAIL  ')[$status -ne 'ok'] + 'validate_exports.py ' + $s.Category + '/' + $s.Subject + ' -> ' + $status)
            $rows += @{ subject = $s.Subject; validator = 'validate_exports.py'; exit = $r.ExitCode; status = $status; report = $exportDir; seconds = $r.Seconds }
        }
    }

    # Stale detection over every sidecar (hash primary; mtime secondary) and unmanaged exports.
    $stale = @()
    if (Test-Path -LiteralPath $genRoot) {
        foreach ($side in (Get-ChildItem -LiteralPath $genRoot -Recurse -File -Filter '*.export.json' -Attributes !ReparsePoint)) {
            $meta = $null
            try { $meta = Read-BellwroughtJson -Path $side.FullName } catch { $errors++; Write-BellwroughtLine ('FAIL  unreadable sidecar ' + $side.FullName); continue }
            $export = $side.FullName.Substring(0, $side.FullName.Length - '.export.json'.Length)
            if (-not (Test-Path -LiteralPath $export)) { $errors++; Write-BellwroughtLine ('FAIL  sidecar without export: ' + $side.FullName); continue }
            $src = Get-BellwroughtConfigValue -Config $meta -Key 'source'
            $sha = (Get-BellwroughtConfigValue -Config $meta -Key 'sourceSha256').ToLowerInvariant()
            if ($src.Length -eq 0 -or -not (Test-Path -LiteralPath $src)) { $errors++; Write-BellwroughtLine ('FAIL  source missing for ' + $export + ': "' + $src + '"'); continue }
            $actual = Get-BellwroughtFileSha256 -Path $src
            if ($actual -ne $sha) { $errors++; $stale += $export; Write-BellwroughtLine ('FAIL  stale (source hash changed): ' + $export); continue }
            $srcTime = (Get-Item -LiteralPath $src).LastWriteTimeUtc
            $expTime = (Get-Item -LiteralPath $export).LastWriteTimeUtc
            if ($srcTime -gt $expTime) {
                if ($Strict) { $errors++; $stale += $export; Write-BellwroughtLine ('FAIL  stale (source newer than export, -Strict): ' + $export) }
                else { $warnings++; Write-BellwroughtLine ('WARN  source newer than export (hash equal; mtime only): ' + $export) }
            }
        }
        foreach ($f in (Get-ChildItem -LiteralPath $genRoot -Recurse -File -Attributes !ReparsePoint | Where-Object { $_.Extension -ieq '.fbx' -or $_.Extension -ieq '.glb' })) {
            if (-not (Test-Path -LiteralPath ($f.FullName + '.export.json'))) { $errors++; Write-BellwroughtLine ('FAIL  export without sidecar: ' + $f.FullName) }
        }
    }

    $summary = Join-Path $reportDir 'validation.json'
    Write-BellwroughtJson -Path $summary -Object @{ schema = 'bellwrought.validate-art/1'; utc = (Get-Date).ToUniversalTime().ToString('o'); strict = [bool] $Strict; sources = $sources.Count; errors = $errors; warnings = $warnings; stale = $stale; rows = $rows }
    Write-BellwroughtArtifact $summary
    if ($usageError) { Exit-Bellwrought -Code 2 -Message 'a validator rejected the arguments (exit 2); reconcile the CLI contract' }
    if ($timedOut) { Exit-Bellwrought -Code 4 -Message ('a validator exceeded ' + $TimeoutSeconds + ' s') }
    if ($errors -gt 0) { Exit-Bellwrought -Code 1 -Message ($errors.ToString() + ' art validation error(s), ' + $warnings + ' warning(s); see ' + $summary) }
    Exit-Bellwrought -Code 0 -Message ('art validated: ' + $sources.Count + ' source(s), ' + $warnings + ' warning(s)')
} catch {
    Exit-Bellwrought -Code 1 -Message ('unexpected error: ' + $_.Exception.Message + ' ' + $_.InvocationInfo.PositionMessage)
}
