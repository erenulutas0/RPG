#requires -Version 7
<#
Whether an APK's native libraries lie in it as they are, aligned to 16 KB, so the phone runs them from there and keeps no second
copy (AndroidLibraryPackaging, docs/84 section 6). Run-UnityTests.ps1 and Run-UnityGate.ps1 ask it after each build.

  pwsh -File Tools/Test-ApkLibraries.ps1 -Apk Builds/Android/Cryptforge-Prototype.apk
#>
param(
  [Parameter(Mandatory)] [string] $Apk,
  [string] $UnityEditor = 'E:/Unity/Editors/6000.0.65f1/Editor/Unity.exe'
)
$ErrorActionPreference = 'Stop'
$path = (Resolve-Path $Apk).Path
$zip = [IO.Compression.ZipFile]::OpenRead($path)
try { $libraries = @($zip.Entries | Where-Object { $_.FullName -like 'lib/*.so' }) } finally { $zip.Dispose() }
$squeezed = @($libraries | Where-Object { $_.CompressedLength -ne $_.Length })
$tools = Get-ChildItem (Join-Path (Split-Path $UnityEditor) 'Data/PlaybackEngines/AndroidPlayer/SDK/build-tools') -Directory |
  Sort-Object { [version] $_.Name } | Select-Object -Last 1
& "$($tools.FullName)/zipalign.exe" -c -P 16 4 $path | Out-Null
$aligned = $LASTEXITCODE -eq 0
if ($libraries.Count -eq 0 -or $squeezed.Count -gt 0 -or -not $aligned) {
  Write-Output "FAIL native libraries: $($libraries.Count) in the APK, squeezed: $($squeezed.Name -join ', '); 16 KB alignment $(if ($aligned) { 'ok' } else { 'broken' })"
  exit 1
}
Write-Output "native libraries: $($libraries.Count), stored as they are, 16 KB aligned"
exit 0
