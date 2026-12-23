#requires -Version 7
<#
Puts the name under the icon, and the icon, into the Player settings once the owner has chosen them (docs/59 section 8 step 4, docs/61 section 7).

  pwsh -File Tools/Set-AppIdentity.ps1 -Name Cryptforge -Icon

-Icon takes the three pictures of StoreListing/graphics. Either part may be left out. It changes ProjectSettings/ProjectSettings.asset and,
with -Icon, adds Assets/_Project/AppIcon/: look at them with `git status` and `git diff`, commit both, then build; Tools/Check-Release.ps1 says
what a phone would show. The package is not set here (docs/61 section 7 item 1). The project must be closed.
#>
param(
  [string] $Name,
  [switch] $Icon,
  [string] $Project = (Resolve-Path "$PSScriptRoot/..").Path,
  [string] $UnityEditor = 'E:/Unity/Editors/6000.0.65f1/Editor/Unity.exe'
)
$ErrorActionPreference = 'Stop'
if (-not $Name -and -not $Icon) { throw 'Nothing to set: give -Name, -Icon or both.' }
if (Test-Path "$Project/Temp/UnityLockfile") { throw "$Project is open in an Editor." }
if (git -C $Project status --porcelain -- ProjectSettings Assets/_Project/AppIcon) { throw 'ProjectSettings or the icon folder has changes already; look at them first.' }
New-Item -ItemType Directory -Force "$Project/TestResults" | Out-Null
$log = "$Project/TestResults/app-identity.log"
$before = $env:CRYPTFORGE_APP_NAME, $env:CRYPTFORGE_APP_ICON
try {
  $env:CRYPTFORGE_APP_NAME = $Name
  $env:CRYPTFORGE_APP_ICON = $Icon ? 'on' : ''
  $process = Start-Process -FilePath $UnityEditor -PassThru -WindowStyle Hidden -ArgumentList '-batchmode', '-quit', '-projectPath', "`"$Project`"",
    '-buildTarget', 'Android', '-executeMethod', 'Cryptforge.Editor.AppIdentity.Apply', '-logFile', "`"$log`""
  $process.WaitForExit()
} finally {
  $env:CRYPTFORGE_APP_NAME, $env:CRYPTFORGE_APP_ICON = $before
}
if ($process.ExitCode -ne 0) { throw "Unity ended with $($process.ExitCode); see $log." }
Select-String -LiteralPath $log -Pattern '^App identity: ' | ForEach-Object Line
git -C $Project status --short -- ProjectSettings Assets/_Project/AppIcon
