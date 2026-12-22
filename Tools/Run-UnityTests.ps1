#requires -Version 7
<#
Runs the Unity test suites in batch mode and, when every requested suite passes, builds the development APK.
The APK is never built on a failing suite. Close any Editor that has this project open first.

  pwsh -File Tools/Run-UnityTests.ps1                          # EditMode, PlayMode, then the APK
  pwsh -File Tools/Run-UnityTests.ps1 -SkipApk                 # the suites only
  pwsh -File Tools/Run-UnityTests.ps1 -Platform PlayMode -Filter ArenaWalkTests -SkipApk
  pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk
  pwsh -File Tools/Run-UnityTests.ps1 -Platform PlayMode -Filter Cryptforge.Tests.FoundryXrayGateRenderTests -Graphics -SkipApk

-Graphics keeps the graphics device (no -nographics), for the explicit tests that compare rendered images; they run by
name only.

Results land in TestResults/ (ignored by Git): <platform>.xml and .log, android-build.log, and the APK under
Builds/Android/. A Unity exit code of 198 means the license lapsed (docs/23). Run this outside restricted sandboxes;
the Editor needs its AppData caches. Never pipe this script through Tee-Object: an aborted run can leave the log locked
and a Unity process running; check for a stray Unity process and Temp/UnityLockfile before running it again.
#>
param(
  [ValidateSet('Both', 'EditMode', 'PlayMode')] [string] $Platform = 'Both',
  [string] $Filter = '',
  [switch] $SkipApk,
  [switch] $Graphics,
  [string] $UnityEditor = 'E:/Unity/Editors/6000.0.65f1/Editor/Unity.exe'
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path.Replace('\', '/')
$out = "$root/TestResults"
New-Item -ItemType Directory -Force $out | Out-Null
if (Get-Process -Name Unity -ErrorAction SilentlyContinue) { throw 'A Unity process is already running; close it (or wait for it) first.' }
if (Test-Path "$root/Temp/UnityLockfile") { throw 'Temp/UnityLockfile exists: an Editor has the project open, or a run was killed. Remove it only when no Unity process is running.' }

$platforms = if ($Platform -eq 'Both') { @('EditMode', 'PlayMode') } else { @($Platform) }
$allPassed = $true
foreach ($p in $platforms) {
  $name = $p.ToLower() + $(if ($Filter) { '-filter' } else { '' })
  Remove-Item -LiteralPath "$out/$name.xml" -Force -ErrorAction SilentlyContinue
  $arguments = @('-batchmode')
  if (-not $Graphics) { $arguments += '-nographics' }
  $arguments += @('-projectPath', $root, '-runTests', '-testPlatform', $p, '-testResults', "$out/$name.xml", '-logFile', "$out/$name.log")
  if ($Filter) { $arguments += @('-testFilter', $Filter) }
  $started = Get-Date
  $process = Start-Process -FilePath $UnityEditor -ArgumentList $arguments -PassThru -WindowStyle Hidden
  # Wait for the Editor itself: -Wait also waits for long-lived licensing/helper descendants on Windows.
  $process.WaitForExit()
  Write-Output "$p exit: $($process.ExitCode) after $([int]((Get-Date) - $started).TotalSeconds) s"
  if (Test-Path "$out/$name.xml") {
    $run = ([xml](Get-Content "$out/$name.xml")).'test-run'
    Write-Output "${p}: result=$($run.result) total=$($run.total) passed=$($run.passed) failed=$($run.failed) skipped=$($run.skipped) duration=$($run.duration)"
    foreach ($case in $run.GetElementsByTagName('test-case')) {
      if ($case.result -ne 'Passed') { Write-Output "  FAIL $($case.name): $($case.failure.message.InnerText)" }
    }
    if ($run.result -ne 'Passed') { $allPassed = $false }
  } else {
    Write-Output "${p}: no results file"
    Select-String -Path "$out/$name.log" -Pattern 'error CS|Exception|No valid Unity Editor license' | Select-Object -First 10 | ForEach-Object { Write-Output "  $($_.Line)" }
    $allPassed = $false
  }
}

if ($SkipApk) { Write-Output '--- APK build skipped on request'; exit ($allPassed ? 0 : 1) }
if (-not $allPassed) { Write-Output '--- a suite failed; build skipped'; exit 1 }
if ($Platform -ne 'Both' -or $Filter) { Write-Output '--- only part of the suites ran; build skipped (run without -Platform and -Filter to build)'; exit 0 }

Write-Output '--- both suites passed; building APK'
$process = Start-Process -FilePath $UnityEditor -ArgumentList @('-batchmode', '-quit', '-projectPath', $root, '-buildTarget', 'Android', '-executeMethod', 'Cryptforge.Editor.AndroidPrototypeBuild.Build', '-logFile', "$out/android-build.log") -PassThru -WindowStyle Hidden
$process.WaitForExit()
Write-Output "Build exit: $($process.ExitCode)"
Select-String -Path "$out/android-build.log" -Pattern 'Android prototype built|BuildFailedException|error CS' | Select-Object -Last 3 | ForEach-Object { Write-Output $_.Line }
$apk = "$root/Builds/Android/Cryptforge-Prototype.apk"
if (Test-Path $apk) {
  $file = Get-Item $apk
  Write-Output "APK: $($file.Length) bytes, $($file.LastWriteTime), SHA-256 $((Get-FileHash $apk -Algorithm SHA256).Hash)"
  # The native libraries lie in it as they are and page aligned, so the phone runs them from there (AndroidLibraryPackaging).
  $zip = [IO.Compression.ZipFile]::OpenRead($apk)
  try { $libraries = @($zip.Entries | Where-Object { $_.FullName -like 'lib/*.so' }) } finally { $zip.Dispose() }
  $squeezed = @($libraries | Where-Object { $_.CompressedLength -ne $_.Length })
  $zipalign = Get-ChildItem (Join-Path (Split-Path $UnityEditor) 'Data/PlaybackEngines/AndroidPlayer/SDK/build-tools') -Directory | Sort-Object { [version] $_.Name } | Select-Object -Last 1 | ForEach-Object { "$($_.FullName)/zipalign.exe" }
  & $zipalign -c -P 16 4 $apk | Out-Null
  $aligned = $LASTEXITCODE -eq 0
  if ($libraries.Count -eq 0 -or $squeezed.Count -gt 0 -or -not $aligned) {
    Write-Output "FAIL native libraries: $($libraries.Count) in the APK, squeezed: $($squeezed.Name -join ', '); 16 KB alignment $(if ($aligned) { 'ok' } else { 'broken' })"
    exit 1
  }
  Write-Output "native libraries: $($libraries.Count), stored as they are, 16 KB aligned"
}
exit $process.ExitCode
