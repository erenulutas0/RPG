#requires -Version 7
<#
The full Unity gate in parts that run at the same time: every EditMode test in this checkout, and every PlayMode test
split over the other checkouts given (light worktrees with their own Library; see docs/73 section 9). Every test still
runs: a PlayMode class is in exactly one part, and the run fails when a class of the sources ran in none. When all parts
pass, this checkout builds the development APK, as Run-UnityTests.ps1 does.

  pwsh -File Tools/Run-UnityGate.ps1 -PlayModeProjects E:/lead-gate-b,E:/lead-gate-c
  pwsh -File Tools/Run-UnityGate.ps1 -PlayModeProjects E:/lead-gate-b,E:/lead-gate-c -SkipApk

The PlayMode checkouts are moved to this checkout's commit first (they must be clean, and this checkout must be
committed). Classes are spread by the seconds they took in the last full PlayMode run (TestResults/playmode-times.json).
#>
param(
  [Parameter(Mandatory)] [string[]] $PlayModeProjects,
  [switch] $SkipApk,
  [string] $UnityEditor = 'E:/Unity/Editors/6000.0.65f1/Editor/Unity.exe'
)
$ErrorActionPreference = 'Stop'
$PlayModeProjects = @($PlayModeProjects | ForEach-Object { $_ -split ',' } | Where-Object { $_ })
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path.Replace('\', '/')
$out = "$root/TestResults"
New-Item -ItemType Directory -Force $out | Out-Null

$sha = (git -C $root rev-parse HEAD).Trim()
if (git -C $root status --porcelain --untracked-files=no) { throw 'This checkout has uncommitted changes: commit them first, the parts must test one commit.' }
if (git -C $root ls-files --others --exclude-standard -- Assets Packages ProjectSettings) { throw 'This checkout has untracked files under Assets, Packages or ProjectSettings: the parts would not test them.' }
foreach ($project in @($root) + $PlayModeProjects) {
  if (Test-Path "$project/Temp/UnityLockfile") { throw "$project/Temp/UnityLockfile exists: an Editor has that project open, or a run was killed." }
}
foreach ($project in $PlayModeProjects) {
  if (git -C $project status --porcelain) { throw "$project is not clean." }
  git -C $project checkout -q --detach $sha
  if ($LASTEXITCODE -ne 0) { throw "$project could not be moved to $sha." }
}

# Every PlayMode test class of the sources, spread over the parts, the longest first. A fixture marked [Explicit] is for running by
# hand, and to name it is to run it: a soak or a measurement plays for hours. They are left out by name.
$classes = @()
$byHand = @()
foreach ($file in Get-ChildItem "$root/Assets/_Project/Tests/PlayMode" -Recurse -Filter *.cs) {
  $text = [System.IO.File]::ReadAllText($file.FullName)
  if ($text -notmatch '\[(Unity)?Test(Case)?\b|\[TestCase|\[UnityTest') { continue }
  $space = [regex]::Match($text, '(?m)^\s*namespace\s+([\w.]+)').Groups[1].Value
  # A file's fixtures: every top-level class that is not static; helpers without tests simply match nothing.
  foreach ($m in [regex]::Matches($text, '(?m)^(?<marks>(?:    \[.*\]\s*?\n)*)    public\s+(?:sealed\s+|partial\s+)*class\s+(?<name>\w+)')) {
    $name = "$space.$($m.Groups['name'].Value)"
    if ($m.Groups['marks'].Value -match '\bExplicit\b') { $byHand += $name } else { $classes += $name }
  }
}
$classes = @($classes | Where-Object { $_ -notin $byHand } | Sort-Object -Unique)
if ($byHand) { Write-Output "left out, for running by hand: $((@($byHand | Sort-Object -Unique) -replace '^.*\.') -join ', ')" }
$times = @{}
if (Test-Path "$out/playmode-times.json") { $times = Get-Content "$out/playmode-times.json" -Raw | ConvertFrom-Json -AsHashtable }
# These write the language or the sound setting into PlayerPrefs, which every checkout on this machine shares, and the
# settings' deletion takes both away: one part keeps them.
$together = @('Cryptforge.Tests.RelicForgeFlowTests', 'Cryptforge.Tests.TurkishScreensTests', 'Cryptforge.Tests.TurkishTierScreensTests',
  'Cryptforge.Tests.SettingsFlowTests', 'Cryptforge.Tests.SoundFlowTests')
$parts = @(foreach ($project in $PlayModeProjects) { [pscustomobject]@{ Project = $project; Classes = [System.Collections.Generic.List[string]]::new(); Seconds = 0.0 } })
foreach ($class in $classes | Where-Object { $_ -in $together }) { $parts[0].Classes.Add($class); $parts[0].Seconds += ($times[$class] ?? 10) }
foreach ($class in $classes | Where-Object { $_ -notin $together } | Sort-Object { - ($times[$_] ?? 10) }) {
  $part = $parts | Sort-Object Seconds | Select-Object -First 1
  $part.Classes.Add($class); $part.Seconds += ($times[$class] ?? 10)
}

function Start-Suite([string] $project, [string] $platform, [string] $name, [string] $filter) {
  Remove-Item -LiteralPath "$out/$name.xml" -Force -ErrorAction SilentlyContinue
  $arguments = @('-batchmode', '-nographics', '-projectPath', $project, '-runTests', '-testPlatform', $platform, '-testResults', "$out/$name.xml", '-logFile', "$out/$name.log")
  if ($filter) { $arguments += @('-testFilter', "`"$filter`"") }
  Start-Process -FilePath $UnityEditor -ArgumentList $arguments -PassThru -WindowStyle Hidden
}

Write-Output "gate of $sha"
$started = Get-Date
$runs = @([pscustomobject]@{ Name = 'gate-editmode'; Platform = 'EditMode'; Process = (Start-Suite $root 'EditMode' 'gate-editmode' '') })
for ($i = 0; $i -lt $parts.Count; $i++) {
  Write-Output "PlayMode part $($i + 1): $($parts[$i].Classes.Count) classes, about $([int]$parts[$i].Seconds) s, $($parts[$i].Project)"
  $runs += [pscustomobject]@{ Name = "gate-playmode-$($i + 1)"; Platform = 'PlayMode'; Process = (Start-Suite $parts[$i].Project 'PlayMode' "gate-playmode-$($i + 1)" ($parts[$i].Classes -join ';')) }
}
foreach ($run in $runs) { $run.Process.WaitForExit() }
Write-Output "all parts ended after $([int]((Get-Date) - $started).TotalSeconds) s"

$allPassed = $true; $allReported = $true
$playTotal = 0; $playPassed = 0; $playSkipped = 0; $playFailed = 0
$ran = @{}
foreach ($run in $runs) {
  if (-not (Test-Path "$out/$($run.Name).xml")) {
    Write-Output "$($run.Name): no results file (exit $($run.Process.ExitCode))"
    Select-String -Path "$out/$($run.Name).log" -Pattern 'error CS|Exception|No valid Unity Editor license' | Select-Object -First 10 | ForEach-Object { Write-Output "  $($_.Line)" }
    $allPassed = $false; $allReported = $false; continue
  }
  $result = ([xml](Get-Content "$out/$($run.Name).xml")).'test-run'
  Write-Output "$($run.Name): result=$($result.result) total=$($result.total) passed=$($result.passed) failed=$($result.failed) skipped=$($result.skipped) duration=$($result.duration)"
  foreach ($case in $result.GetElementsByTagName('test-case')) {
    if ($run.Platform -eq 'PlayMode') { $ran[$case.classname] = [double]($ran[$case.classname] ?? 0) + [double]::Parse(($case.duration ?? '0'), [cultureinfo]::InvariantCulture) }
    if ($case.result -ne 'Passed') { Write-Output "  $(if ($case.result -eq 'Skipped') { 'SKIP' } else { 'FAIL' }) $($case.name): $($case.failure.message.InnerText)$($case.reason.message.InnerText)" }
  }
  if ($run.Platform -eq 'PlayMode') { $playTotal += [int]$result.total; $playPassed += [int]$result.passed; $playSkipped += [int]$result.skipped; $playFailed += [int]$result.failed }
  if ([int]$result.failed -gt 0 -or $result.result -notlike 'Passed*' -and $result.result -ne 'Skipped') { $allPassed = $false }
}
Write-Output "PlayMode together: total=$playTotal passed=$playPassed failed=$playFailed skipped=$playSkipped"
$missed = @($classes | Where-Object { -not $ran.ContainsKey($_) })
$known = @($times.Keys | Where-Object { -not $ran.ContainsKey($_) -and $_ -in $classes })
if ($known -and $allReported) { Write-Output "FAIL these classes had tests in the last full run and ran none: $($known -join ', ')"; $allPassed = $false }
elseif ($missed -and $allReported) { Write-Output "note: no test case came from $($missed -join ', ') (helpers, or a class the filter did not match)" }
if ($allPassed) { $ran | ConvertTo-Json | Set-Content "$out/playmode-times.json" }

if (-not $allPassed) { Write-Output '--- a part failed; build skipped'; exit 1 }
if ($SkipApk) { Write-Output '--- APK build skipped on request'; exit 0 }
Write-Output '--- every part passed; building APK'
$process = Start-Process -FilePath $UnityEditor -ArgumentList @('-batchmode', '-quit', '-projectPath', $root, '-buildTarget', 'Android', '-executeMethod', 'Cryptforge.Editor.AndroidPrototypeBuild.Build', '-logFile', "$out/android-build.log") -PassThru -WindowStyle Hidden
$process.WaitForExit()
Write-Output "Build exit: $($process.ExitCode)"
Select-String -Path "$out/android-build.log" -Pattern 'Android prototype built|BuildFailedException|error CS' | Select-Object -Last 3 | ForEach-Object { Write-Output $_.Line }
$apk = "$root/Builds/Android/Cryptforge-Prototype.apk"
if (Test-Path $apk) {
  $file = Get-Item $apk
  Write-Output "APK: $($file.Length) bytes, $($file.LastWriteTime), SHA-256 $((Get-FileHash $apk -Algorithm SHA256).Hash)"
  # The native libraries lie in it as they are, so the phone runs them from there (AndroidLibraryPackaging).
  & "$PSScriptRoot/Test-ApkLibraries.ps1" -Apk $apk -UnityEditor $UnityEditor
  if ($LASTEXITCODE -ne 0) { exit 1 }
}
exit $process.ExitCode
