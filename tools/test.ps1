<#
.SYNOPSIS
  Runs every test project at once, and the Avalonia UI tests split into groups, each group in its own process.

.DESCRIPTION
  The UI tests share one headless Avalonia session per process, so they queue on a single UI thread. Several processes means
  several UI threads. Each group runs the test host exe directly with a TUnit tree-node filter on the test class. Each writes
  its own log, and at the end the logs of failed groups are printed with a combined summary.

  Classes listed in $UiGroups run in those groups. Every other test class of the UI project goes into a last group, so a new
  test class is never skipped.

.EXAMPLE
  pwsh tools/test.ps1             # build, then run everything
  pwsh tools/test.ps1 -NoBuild    # run what is built
  pwsh tools/test.ps1 -ShowAll    # print every group's log, not only the failed ones
#>
param(
    [switch] $NoBuild,
    [switch] $ShowAll,
    [string] $Configuration = 'Debug'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$framework = 'net11.0'
$uiProject = 'Ww.Blaze.Client.Avalonia.Tests'

# The slow live tests, in groups of about equal time (measured 2026-12-08). Keep each group to classes that are slow together.
$UiGroups = [ordered]@{
    'ui-world'   = @('LiveWorldTests', 'LiveMenuTests')
    'ui-combat'  = @('LiveCombatTests', 'LiveCardsTests')
    'ui-story'   = @('LiveCreateHeroTests', 'LiveLevelUpTests', 'LiveHeroSheetTests')
}

# Classes too slow for one process: their tests are dealt round robin into this many processes.
$SplitClasses = [ordered]@{
    'LiveDungeonTests' = 3
}

if (-not $NoBuild) {
    Write-Host 'Building...'
    dotnet build $root -c $Configuration --nologo -v q | Out-Host
    if ($LASTEXITCODE -ne 0) { Write-Host 'Build failed.' -ForegroundColor Red; exit 1 }
}

function Get-TestExe([string] $project) {
    $exe = Join-Path $root "tests/$project/bin/$Configuration/$framework/$project.exe"
    if (-not (Test-Path $exe)) { $exe = Join-Path $root "tests/$project/bin/$Configuration/$framework/$project" }   # no .exe off Windows
    if (-not (Test-Path $exe)) { throw "Not built: $exe" }
    $exe
}

# ---- the runs: one per non-UI project, one per UI group, one for the rest of the UI classes
$runs = [System.Collections.Generic.List[object]]::new()
foreach ($dir in Get-ChildItem (Join-Path $root 'tests') -Directory | Where-Object { $_.Name -like '*.Tests' -and $_.Name -ne $uiProject }) {
    $short = ($dir.Name -replace '^Ww\.Blaze\.', '') -replace '\.Tests$', ''
    $runs.Add([pscustomobject]@{ Name = $short; Exe = (Get-TestExe $dir.Name); Filter = $null })
}

$uiExe = Get-TestExe $uiProject
$grouped = @($UiGroups.Values | ForEach-Object { $_ }) + @($SplitClasses.Keys)
$allUi = Get-ChildItem (Join-Path $root "tests/$uiProject") -Filter '*.cs' |
    Select-String -Pattern 'public\s+(?:sealed\s+)?class\s+(\w+Tests)\b' |
    ForEach-Object { $_.Matches[0].Groups[1].Value } | Sort-Object -Unique
$rest = @($allUi | Where-Object { $_ -notin $grouped })
$unknown = @($grouped | Where-Object { $_ -notin $allUi })
if ($unknown.Count -gt 0) { Write-Host "Warning: no such test class in ${uiProject}: $($unknown -join ', ')" -ForegroundColor Yellow }

function Get-ClassFilter([string[]] $classes) { '/*/*/' + (($classes | ForEach-Object { "($_)" }) -join '|') + '/*' }
foreach ($g in $UiGroups.GetEnumerator()) { $runs.Add([pscustomobject]@{ Name = $g.Key; Exe = $uiExe; Filter = Get-ClassFilter $g.Value }) }
foreach ($s in $SplitClasses.GetEnumerator()) {
    $tests = @(& $uiExe --list-tests --treenode-filter "/*/*/$($s.Key)/*" | Where-Object { $_ -match '^\s{2}(\w+)\s*$' } | ForEach-Object { $_.Trim() })
    if ($tests.Count -eq 0) { Write-Host "Warning: no tests found in $($s.Key)" -ForegroundColor Yellow; continue }
    for ($i = 0; $i -lt $s.Value; $i++) {
        $part = @(for ($j = $i; $j -lt $tests.Count; $j += $s.Value) { $tests[$j] })
        if ($part.Count -eq 0) { continue }
        $runs.Add([pscustomobject]@{ Name = "ui-$($s.Key -replace 'Tests$', '')-$($i + 1)"; Exe = $uiExe; Filter = "/*/*/$($s.Key)/" + (($part | ForEach-Object { "($_)" }) -join '|') })
    }
}
if ($rest.Count -gt 0) { $runs.Add([pscustomobject]@{ Name = 'ui-rest'; Exe = $uiExe; Filter = Get-ClassFilter $rest }) }

# ---- start them all
$logDir = Join-Path $root 'TestResults/parallel'
New-Item -ItemType Directory -Force $logDir | Out-Null
$clock = [System.Diagnostics.Stopwatch]::StartNew()
foreach ($r in $runs) {
    $log = Join-Path $logDir "$($r.Name).log"
    $arguments = @('--no-progress', '--results-directory', (Join-Path $logDir $r.Name))
    if ($r.Filter) { $arguments += @('--treenode-filter', "`"$($r.Filter)`"") }
    $p = Start-Process -FilePath $r.Exe -ArgumentList $arguments -WorkingDirectory (Split-Path $r.Exe) -NoNewWindow -PassThru `
        -RedirectStandardOutput $log -RedirectStandardError "$log.err"
    $r | Add-Member Process $p
    $r | Add-Member Log $log
    $r | Add-Member Started $clock.Elapsed
}
Write-Host "Started $($runs.Count) processes: $(($runs | ForEach-Object Name) -join ', ')"

foreach ($r in $runs) {
    $r.Process.WaitForExit()
    $r | Add-Member Seconds ([math]::Round(($r.Process.ExitTime - $r.Process.StartTime).TotalSeconds))
}

# ---- combine
function Get-Count([string] $text, [string] $label) {
    if ($text -match "(?m)^\s*${label}:\s*(\d+)") { [int]$Matches[1] } else { 0 }
}
$rows = foreach ($r in $runs) {
    $text = (Get-Content $r.Log -Raw) + (Get-Content "$($r.Log).err" -Raw -ErrorAction SilentlyContinue)
    [pscustomobject]@{
        Group = $r.Name; Total = Get-Count $text 'total'; Failed = Get-Count $text 'failed'; Passed = Get-Count $text 'succeeded'
        Skipped = Get-Count $text 'skipped'; Seconds = $r.Seconds; Exit = $r.Process.ExitCode; Text = $text
    }
}

foreach ($row in $rows) {
    $bad = $row.Exit -ne 0 -or $row.Failed -gt 0 -or $row.Total -eq 0
    if ($ShowAll -or $bad) {
        Write-Host "`n===== $($row.Group) =====" -ForegroundColor ($bad ? 'Red' : 'Cyan')
        Write-Host $row.Text
    }
}

Write-Host ''
$rows | Format-Table Group, Total, Passed, Failed, Skipped, Seconds, Exit -AutoSize | Out-Host
$sum = { param($p) ($rows | Measure-Object $p -Sum).Sum }
$failedRuns = @($rows | Where-Object { $_.Exit -ne 0 -or $_.Failed -gt 0 -or $_.Total -eq 0 })
$color = $failedRuns.Count -eq 0 ? 'Green' : 'Red'
Write-Host ("total: {0}  passed: {1}  failed: {2}  skipped: {3}  wall time: {4:0}s" -f (& $sum Total), (& $sum Passed), (& $sum Failed), (& $sum Skipped), $clock.Elapsed.TotalSeconds) -ForegroundColor $color
Write-Host "Logs: $logDir"
exit ($failedRuns.Count -eq 0 ? 0 : 1)
