<#
.SYNOPSIS
  Project Dusk Alpha verification pipeline (Faz 5 / P5-001).
  Runs EditMode + PlayMode suites in Unity batchmode and writes ONE dated
  summary file (Tools/VerificationReports/summary-<stamp>.txt).
  Exit code 0 only if both suites pass with zero failures.
.PARAMETER UnityPath
  Unity editor executable (default: 6000.6.11f1 hub install).
.PARAMETER DryRun
  Print the commands without executing Unity.
.EXAMPLE
  .\Tools\Verify-Project.ps1
  .\Tools\Verify-Project.ps1 -DryRun
#>
param(
    [string]$UnityPath = 'C:\Program Files\Unity\Hub\Editor\6000.6.11f1\Editor\Unity.exe',
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
if (-not $project) { $project = (Get-Location).Path }
$reports = Join-Path $PSScriptRoot 'VerificationReports'
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'

function Invoke-UnitySuite([string]$Platform) {
    $xml = Join-Path $reports "verify-$($Platform.ToLower())-$stamp.xml"
    $log = Join-Path $reports "verify-$($Platform.ToLower())-$stamp.log"
    $args = @(
        '-batchmode', '-nographics',
        '-projectPath', $project,
        '-runTests', '-testPlatform', $Platform,
        '-testResults', $xml,
        '-logFile', $log
    )
    if ($DryRun) {
        Write-Host "[DryRun] $UnityPath $($args -join ' ')"
        return @{ Xml = $xml; Log = $log; ExitCode = 0 }
    }
    $proc = Start-Process -FilePath $UnityPath -ArgumentList $args -Wait -PassThru -NoNewWindow
    return @{ Xml = $xml; Log = $log; ExitCode = $proc.ExitCode }
}

function Get-SuiteCounts([string]$XmlPath) {
    if (-not (Test-Path $XmlPath)) { return @{ Total = -1; Passed = 0; Failed = -1; Result = 'NO-RESULTS' } }
    [xml]$doc = Get-Content $XmlPath
    $run = $doc.'test-run'
    if (-not $run) { $run = $doc.SelectSingleNode('//test-run') }
    return @{
        Total  = [int]$run.total
        Passed = [int]$run.passed
        Failed = [int]$run.failed
        Result = [string]$run.result
    }
}

if (-not $DryRun -and -not (Test-Path $UnityPath)) {
    Write-Error "Unity bulunamadi: $UnityPath"
}
New-Item -ItemType Directory -Path $reports -Force | Out-Null

# DG rule (permanent, 2026-12-13): no tracked file over 10 MB may enter the repo.
$oversized = @()
foreach ($rel in (git -C $project ls-files)) {
    $full = Join-Path $project $rel
    if ((Test-Path $full) -and ((Get-Item $full).Length -gt 10MB)) { $oversized += $rel }
}
if ($oversized.Count -gt 0) {
    Write-Host "FAIL: 10 MB ustu tracked dosya(lar) repoda: $($oversized -join ', ')"
    exit 1
}
Write-Host "size-gate: PASS (en buyuk tracked dosya <= 10 MB)"

$edit = Invoke-UnitySuite 'EditMode'
$play = Invoke-UnitySuite 'PlayMode'

if ($DryRun) { return }

$editCounts = Get-SuiteCounts $edit.Xml
$playCounts = Get-SuiteCounts $play.Xml
$ok = ($editCounts.Failed -eq 0) -and ($playCounts.Failed -eq 0) -and ($editCounts.Total -gt 0) -and ($playCounts.Total -gt 0)

$summary = @(
    "stamp=$stamp"
    "editmode total=$($editCounts.Total) passed=$($editCounts.Passed) failed=$($editCounts.Failed) result=$($editCounts.Result) results=$($edit.Xml)"
    "playmode total=$($playCounts.Total) passed=$($playCounts.Passed) failed=$($playCounts.Failed) result=$($playCounts.Result) results=$($play.Xml)"
    "overall=$(if ($ok) { 'PASS' } else { 'FAIL' })"
)
$summaryPath = Join-Path $reports "summary-$stamp.txt"
$summary | Set-Content -Path $summaryPath -Encoding UTF8
$summary | ForEach-Object { Write-Host $_ }
Write-Host "summary=$summaryPath"

if (-not $ok) { exit 1 }
