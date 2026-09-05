# Tools\open_editor.ps1 - open the BELLWROUGHT project in the pinned Unity editor (interactive GUI).
# Windows PowerShell 5.1 compatible.
[CmdletBinding()]
param(
    [switch] $Batch   # -Batch: run a headless import/compile pass (-batchmode -quit) and exit with Unity's code
)

. (Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) '_common.ps1')
$ToolsDir = Get-BellwroughtScriptDir -Invocation $MyInvocation
$RepoRoot = Get-BellwroughtRepoRoot -ToolsDir $ToolsDir
$cfg      = Read-BellwroughtConfig -ToolsDir $ToolsDir
$log      = New-BellwroughtLog -RepoRoot $RepoRoot -Name 'unity_editor'

if (-not (Test-Path -LiteralPath $cfg.unityEditor)) { Write-Error ('Unity editor not found: ' + $cfg.unityEditor); exit 2 }

if ($Batch) {
    $args = (Get-UnityCommonArgs -ProjectPath $RepoRoot -LogPath $log) + @('-quit')
    Write-Host ('Unity batch import: ' + $cfg.unityEditor + ' ' + ($args -join ' '))
    $r = Invoke-BellwroughtNative -FilePath $cfg.unityEditor -ArgumentList $args -TimeoutSeconds 1800
    $hits = @(Test-UnityLogClean -LogPath $log)
    Write-Host ('exit ' + $r.ExitCode + ' after ' + $r.Seconds + ' s; log ' + $log)
    if ($hits.Count -gt 0) { Write-Host 'Log failure signatures:'; $hits | Select-Object -First 20 | ForEach-Object { Write-Host ('  ' + $_) } }
    if ($r.ExitCode -ne 0 -or $hits.Count -gt 0) { exit 1 }
    exit 0
}

Write-Host ('Opening ' + $RepoRoot + ' in Unity ' + $cfg.unityVersion + ' (log ' + $log + ')')
Start-Process -FilePath $cfg.unityEditor -ArgumentList @('-projectPath', ('"' + $RepoRoot + '"'), '-logFile', ('"' + $log + '"')) | Out-Null
exit 0
