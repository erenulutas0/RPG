#requires -Version 7
<#
A build to play in a window on this computer: the mouse is the finger, the arrows or WASD walk, 1 (or the space bar), 2 and 3 are the skills.
It is for trying the game, not for measuring it: a computer's frame rate says nothing about a phone.

  pwsh -File Tools/Build-Playtest.ps1 -Project <a clean, closed, disposable checkout at the commit wanted> [-Output <folder>]

The two sources of Tools/Playtest go into that checkout for the build and out of it again; nothing of it can reach a release.
#>
param([Parameter(Mandatory)][string] $Project, [string] $Output = '', [string] $UnityEditor = 'E:/Unity/Editors/6000.0.65f1/Editor/Unity.exe')
$ErrorActionPreference = 'Stop'; $PSNativeCommandUseErrorActionPreference = $false
$Project = (Resolve-Path $Project).Path
if (Test-Path "$Project/Temp/UnityLockfile") { throw "$Project is open in an Editor." }
if (git -C $Project status --porcelain) { throw "$Project is not clean." }
$short = (git -C $Project rev-parse --short=8 HEAD).Trim()
$copies = @(
  @{ From = "$PSScriptRoot/Playtest/WindowsPlaytestBuild.cs"; To = "$Project/Assets/_Project/Scripts/Editor/WindowsPlaytestBuild.cs" },
  @{ From = "$PSScriptRoot/Playtest/PlaytestKeys.cs"; To = "$Project/Assets/_Project/Scripts/UI/PlaytestKeys.cs" })
function Start-Editor([string[]] $Arguments, [string] $Log) {
  $process = Start-Process -FilePath $UnityEditor -ArgumentList (@('-batchmode', '-quit', '-projectPath', "`"$Project`"") + $Arguments + @('-logFile', "`"$Log`"")) -PassThru -WindowStyle Hidden
  $process.WaitForExit(); $process.ExitCode
}
$log = Join-Path $Project 'Logs/playtest-build.log'; New-Item -ItemType Directory -Force (Split-Path $log) | Out-Null
$started = Get-Date
try {
  foreach ($copy in $copies) { Copy-Item -LiteralPath $copy.From -Destination $copy.To }
  $exit = Start-Editor @('-buildTarget', 'Win64', '-executeMethod', 'Cryptforge.Editor.WindowsPlaytestBuild.Build') $log
} finally {
  foreach ($copy in $copies) { Remove-Item -LiteralPath $copy.To, "$($copy.To).meta" -Force -ErrorAction SilentlyContinue }
  # The build's own touches (the player settings it wrote and put back).
  $touched = @(git -C $Project diff --name-only -- ProjectSettings)
  foreach ($file in $touched) { git -C $Project checkout -q -- $file }
}
"exit $exit after $([int]((Get-Date) - $started).TotalSeconds) s"
Select-String -Path $log -Pattern 'Playtest built|BuildFailedException|error CS' | Select-Object -Last 4 | ForEach-Object { $_.Line }
if ($exit) { exit $exit }
if (-not $Output) { $Output = Join-Path $Project "Builds/Playtest-$short" }
New-Item -ItemType Directory -Force $Output | Out-Null
Copy-Item -Path "$Project/Builds/Playtest/*" -Destination $Output -Recurse -Force
# What a player has, with both new maps open and the sound on.
@'
@echo off
set "D=%USERPROFILE%\AppData\LocalLow\CryptforgePrototype\Project Cryptforge Playtest\development"
if not exist "%D%" mkdir "%D%"
>"%D%\maps.txt" echo all
>"%D%\sound.txt" echo on
start "" "%~dp0Oyun.exe" -screen-fullscreen 0 -screen-width 450 -screen-height 975
'@ | Set-Content -LiteralPath "$Output/Oyna.bat" -Encoding ascii
"$Output, $([math]::Round(((Get-ChildItem $Output -Recurse -File | Measure-Object Length -Sum).Sum) / 1MB)) MB"
# The checkout goes back to the phone's platform, which every test and APK build expects.
"back to Android: exit $(Start-Editor @('-buildTarget', 'Android') (Join-Path $Project 'Logs/playtest-back.log'))"
git -C $Project status --porcelain | Select-Object -First 5
