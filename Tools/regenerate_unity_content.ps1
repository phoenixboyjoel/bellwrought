# Tools\regenerate_unity_content.ps1 - regenerate scenes/prefabs/data/settings through Bellwrought.Editor.ContentCommands.Regenerate
# (spec 9.2, SHARED_CONTRACTS 9, DECISIONS D-017). Every [ContentGenerator(order)] method in the loaded Bellwrought.* assemblies runs
# in ascending order; the schema-2 content report (generators ran, items, problems) is printed here and kept under Logs\.
#   -Only <GeneratorName>  -> -bwOnly <name>   (run one generator; name = declaring type name or [ContentGenerator(Name=...)])
#   -Verbose               -> -bwVerbose       (generators log every item they touch)
# Windows PowerShell 5.1 compatible. Exit 0 pass, 1 content errors, 2 usage/config/lockfile, 3 tool missing, 4 timeout, 5 Unity nonzero (unparsed), 198 license.
# pfs: patterns/release-windows-powershell @ 2026-07-26  (preamble adapted for 5.1)
[CmdletBinding()]
param(
    [string] $Only = '',
    [string] $ReportPath = '',    # where Unity writes content-report.json (default Logs\content-report_<stamp>.json)
    [int] $TimeoutSeconds = 1800,
    [switch] $NoGraphics,
    [switch] $ClearStaleLock,
    [string] $ConfigPath = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) '_common.ps1')
$ToolsDir = Get-BellwroughtScriptDir -Invocation $MyInvocation
$RepoRoot = Get-BellwroughtRepoRoot -ToolsDir $ToolsDir
$null = Start-BellwroughtLog -RepoRoot $RepoRoot -Name 'regenerate_unity_content'

# -Verbose is a CmdletBinding common parameter (a param named Verbose would collide), so read it from the bound parameters.
$VerboseRequested = $false
if ($PSBoundParameters.ContainsKey('Verbose') -and [bool] $PSBoundParameters['Verbose']) { $VerboseRequested = $true }

$cfg = $null
try {
    $cfg = Read-BellwroughtConfigAt -ToolsDir $ToolsDir -ConfigPath $ConfigPath
    $null = Get-BellwroughtConfigValue -Config $cfg -Key 'unityEditor' -Required
} catch {
    Write-BellwroughtLine 'usage: regenerate_unity_content.ps1 [-Only <GeneratorName>] [-Verbose] [-ReportPath <json>] [-TimeoutSeconds <n>] [-NoGraphics] [-ClearStaleLock] [-ConfigPath <json>]'
    Exit-Bellwrought -Code 2 -Message $_.Exception.Message
}

function Get-ReportList($Report, [string] $Key) {
    # StrictMode-safe array read from the ConvertFrom-Json object; always returns an array (possibly empty).
    $prop = $Report.PSObject.Properties[$Key]
    if ($null -eq $prop -or $null -eq $prop.Value) { return @() }
    return @($prop.Value)
}

try {
    $stamp = Get-BellwroughtStamp
    $logDir = Join-Path $RepoRoot 'Logs'
    $report = Join-Path $logDir ('content-report_' + $stamp + '.json')
    if ($ReportPath.Length -gt 0) { $report = [System.IO.Path]::GetFullPath($ReportPath) }
    $unityLog = Join-Path $logDir ('regenerate_unity_content_unity_' + $stamp + '.log')
    # The method calls EditorApplication.Exit itself, so -quit is not passed.
    $args = @('-executeMethod', 'Bellwrought.Editor.ContentCommands.Regenerate', '-bwReport', $report)
    if ($Only.Length -gt 0) { $args += @('-bwOnly', $Only); Write-BellwroughtLine ('INFO  only generator: ' + $Only) }
    if ($VerboseRequested) { $args += '-bwVerbose'; Write-BellwroughtLine 'INFO  verbose generator logging (-bwVerbose)' }
    $u = Invoke-Unity -Config $cfg -RepoRoot $RepoRoot -UnityArgs $args -UnityLogPath $unityLog -TimeoutSeconds $TimeoutSeconds -ClearStaleLock:$ClearStaleLock -NoGraphics:$NoGraphics
    if (Test-Path -LiteralPath $unityLog) { Write-BellwroughtArtifact $unityLog }
    if ($u.WrapperCode -ne 0 -and -not (Test-Path -LiteralPath $report)) { Exit-Bellwrought -Code $u.WrapperCode -Message $u.Reason }
    if (-not (Test-Path -LiteralPath $report)) { Exit-Bellwrought -Code 5 -Message ('Unity exited 0 but wrote no content report at ' + $report) }
    $r = Read-BellwroughtJson -Path $report
    $schema = Get-BellwroughtConfigValue -Config $r -Key 'schema' -Default '(none)'
    $errors = [int] (Get-BellwroughtConfigValue -Config $r -Key 'errors' -Default '0')
    $generated = [int] (Get-BellwroughtConfigValue -Config $r -Key 'generated' -Default '0')
    $warnings = [int] (Get-BellwroughtConfigValue -Config $r -Key 'warnings' -Default '0')
    $generators = [int] (Get-BellwroughtConfigValue -Config $r -Key 'generators' -Default '0')
    $seconds = Get-BellwroughtConfigValue -Config $r -Key 'seconds' -Default '?'
    $note = Get-BellwroughtConfigValue -Config $r -Key 'note' -Default ''

    # Schema-2 report (D-017): which generators ran, what they produced, what went wrong.
    Write-BellwroughtLine ('REPORT ' + $schema + ': ' + $generators + ' generator(s) ran, ' + $generated + ' item(s), ' + $errors + ' error(s), ' + $warnings + ' warning(s) in ' + $seconds + ' s')
    $ran = @(Get-ReportList $r 'ran')
    if ($ran.Count -eq 0) { Write-BellwroughtLine 'RAN   (no generators ran)' }
    foreach ($g in $ran) { Write-BellwroughtLine ('RAN   ' + [string] $g) }
    $items = @(Get-ReportList $r 'items')
    foreach ($it in $items) { Write-BellwroughtLine ('ITEM  ' + [string] $it) }
    $problems = @(Get-ReportList $r 'problems')
    foreach ($p in $problems) { Write-BellwroughtLine ('PROBLEM ' + [string] $p) }
    if ($note.Length -gt 0) { Write-BellwroughtLine ('NOTE  ' + $note) }
    Write-BellwroughtArtifact $report
    if ($u.WrapperCode -ne 0) { Exit-Bellwrought -Code $u.WrapperCode -Message $u.Reason }
    if ($Only.Length -gt 0 -and $ran.Count -eq 0) { Exit-Bellwrought -Code 2 -Message ('no generator named "' + $Only + '" was found (names are the declaring type or [ContentGenerator(Name=...)])') }
    if ($errors -gt 0) { Exit-Bellwrought -Code 1 -Message ($errors.ToString() + ' content error(s); see ' + $report) }
    Exit-Bellwrought -Code 0 -Message ('regenerated ' + $generated + ' item(s) from ' + $generators + ' generator(s), ' + $warnings + ' warning(s)')
} catch {
    Exit-Bellwrought -Code 1 -Message ('unexpected error: ' + $_.Exception.Message + ' ' + $_.InvocationInfo.PositionMessage)
}
