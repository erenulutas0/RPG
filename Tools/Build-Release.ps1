#requires -Version 7
<#
Builds the release AAB for Google Play (docs/61) with Unity in batch mode, then writes its report. Close any Editor that
has this project open first. The development APK stays Tools/Run-UnityTests.ps1's.

  pwsh -File Tools/Build-Release.ps1                          # Builds/Release/Cryptforge-<name>-<code>[-debugkey].aab + report
  pwsh -File Tools/Build-Release.ps1 -BumpVersion             # versionCode + 1 in Tools/Release/version.txt first (undone when no AAB is left)
  pwsh -File Tools/Build-Release.ps1 -AskPasswords            # asks (masked) for the upload key's two passwords, for this run only
  pwsh -File Tools/Build-Release.ps1 -PackageName com.x.y     # a trial package; the permanent one is chosen with the owner
  pwsh -File Tools/Build-Release.ps1 -Clean                   # rebuilds the player data and IL2CPP from scratch
  pwsh -File Tools/Build-Release.ps1 -ReportOnly [-Aab <path>] # the report again, without Unity (default: the last build's AAB)

Signing: with none of CRYPTFORGE_KEYSTORE_PATH, CRYPTFORGE_KEYSTORE_PASS, CRYPTFORGE_KEY_ALIAS, CRYPTFORGE_KEY_PASS set,
the AAB keeps Unity's debug key, its name ends in -debugkey and the report says "NOT FOR PLAY: debug key". With all four
set, the build signs with the upload key through jarsigner, which reads the passwords from the environment by name. This
script never prints, logs or writes a password.

Before Unity starts, an upload-key build is refused when its package is the placeholder (ReleaseSettings.
PermanentPackageChosen is false: "placeholder package - choose the permanent name first (docs/61 section 7 item 1)") or
when its versionCode is not above the highest local Git tag play-code-<N>; every upload-key build that passes tags the
commit it started from play-code-<versionCode> (a local tag: this script never pushes). A debug-key build neither checks
nor tags.

The bump stands exactly when the AAB does (docs/61 section 4). A build that fails once Unity has started - in Unity, at the
signature, at the build's own check of the AAB, at this report, or this script stopping on an error before its report
kept the AAB - leaves no AAB, report or last-build.txt under its name and undoes -BumpVersion. A Unity that exits with an
error after the build completed (last-build.txt written, naming this AAB at its size: a crash at quit) leaves both, and
the report checks the AAB with a WARN for the exit.

The report checks the AAB itself: its size, its ABIs (arm64-v8a only), every arm64 library's LOAD segment alignment
(llvm-readelf -lW, 0x4000 or more for 16 KB pages), its protobuf manifest (package, versionName, versionCode, minSdk 26,
targetSdk 36, not debuggable), its signature, that the upload key signed no placeholder package, and that ProjectSettings/
is byte for byte as before the build. It names the commit the build started from and the tracked files modified then,
both taken before Unity starts and kept in last-build.txt. Outputs and the Unity log land in Builds/Release/ (ignored by
Git). A Unity exit code of 198 means the license lapsed (docs/23).
#>
param(
  [switch] $BumpVersion,
  [string] $PackageName = '',
  [switch] $Clean,
  [switch] $AskPasswords,
  [switch] $ReportOnly,
  [string] $Aab = '',
  [string] $UnityEditor = 'E:/Unity/Editors/6000.0.65f1/Editor/Unity.exe'
)
$ErrorActionPreference = 'Stop'
# The report's numbers in one format whatever the system's language (a Turkish Windows writes 1.234,5).
[Globalization.CultureInfo]::CurrentCulture = [Globalization.CultureInfo]::InvariantCulture
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path.Replace('\', '/')
$androidPlayer = (Join-Path (Split-Path $UnityEditor -Parent) 'Data/PlaybackEngines/AndroidPlayer').Replace('\', '/')
$readelf = "$androidPlayer/NDK/toolchains/llvm/prebuilt/windows-x86_64/bin/llvm-readelf.exe"
$jdkBin = "$androidPlayer/OpenJDK/bin"
$outDir = "$root/Builds/Release"
$versionPath = "$root/Tools/Release/version.txt"
$summaryPath = "$root/Builds/Release/last-build.txt"
$mergedManifest = "$root/Library/Bee/Android/Prj/IL2CPP/Gradle/launcher/build/intermediates/merged_manifest/release/processReleaseMainManifest/AndroidManifest.xml"
$androidNs = 'http://schemas.android.com/apk/res/android'
$english = @('-J-Duser.language=en', '-J-Duser.country=US')
foreach ($tool in @($readelf, "$jdkBin/keytool.exe", "$jdkBin/jarsigner.exe")) {
  if (-not (Test-Path $tool)) { throw "Missing $tool (the Android module of Unity $UnityEditor)." }
}
New-Item -ItemType Directory -Force $outDir | Out-Null

# The version file's parser, the build's rules and the AAB's manifest reader, compiled from the sources Unity builds.
if (-not ('Cryptforge.Editor.Release.ReleaseVersion' -as [type])) {
  Add-Type -Path "$root/Assets/_Project/Scripts/Editor/Release/ReleaseRules.cs", "$root/Assets/_Project/Scripts/Editor/Release/AabManifest.cs"
}
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem

function Get-SettingsHashes([string] $folder) {
  $hashes = @{}
  Get-ChildItem $folder -Recurse -File | ForEach-Object {
    $hashes[[IO.Path]::GetRelativePath($folder, $_.FullName)] = (Get-FileHash $_.FullName -Algorithm SHA256).Hash
  }
  return $hashes
}

# Deletes one of this build's files when it is there, and says so unless -Quiet.
function Remove-BuildFile([string] $path, [switch] $Quiet) {
  if ($path -and (Test-Path -LiteralPath $path)) {
    Remove-Item -LiteralPath $path -Force
    if (-not $Quiet) { Write-Output "Removed $path" }
  }
}

# The bump stands exactly when the AAB does (docs/61 section 4).
function Undo-Bump {
  if ($script:bumped) {
    [IO.File]::WriteAllText($versionPath, $versionBefore)
    $script:bumped = $false
    Write-Output 'versionCode bump undone: the build left no AAB.'
  }
}

# A build that fails once Unity has started leaves nothing under its name - no AAB (never a rejected bundle under the name
# that gets uploaded), no report, no last-build.txt naming it - and no bump.
function Undo-Build {
  Remove-BuildFile $finalAab
  Remove-BuildFile $finalReport
  Remove-BuildFile $summaryPath
  Undo-Bump
}

# Should this script fail on its own once Unity has run, before its report has kept the AAB, nothing of the build is kept
# either: no AAB, report or last-build.txt, no bump and no tag of this run (docs/61 section 4). Before Unity runs, the
# build's own catch below undoes the bump only.
trap {
  if ($script:unityRan -and -not $script:finished) {
    if ($script:tagMade) { git -C $root tag -d $script:playTag | Out-Null }
    Undo-Build
  }
  break
}

# --- the build ---
$settingsResult = 'not checked: no build in this run (-ReportOnly)'
$settingsPass = $true
$unityExit = $null
$uploadKey = $false
$bumped = $false
$unityRan = $false
$tagMade = $false
$finished = $false
if ($ReportOnly) {
  if ($BumpVersion -or $Clean -or $AskPasswords) { throw '-ReportOnly builds nothing: drop -BumpVersion, -Clean and -AskPasswords.' }
} else {
  if ($Aab) { throw '-Aab is for -ReportOnly; a build writes its own AAB.' }
  # A Unity with another checkout open (the light ones of Run-UnityGate.ps1) is no hindrance: only one with this project is.
  $mine = '(?i)-projectPath\s+"?' + [regex]::Escape($root) + '/?("|\s|$)'
  if (Get-CimInstance Win32_Process -Filter "Name = 'Unity.exe'" | Where-Object { "$($_.CommandLine)".Replace('\', '/') -match $mine }) { throw 'Unity has this project open; close it (or wait for it) first.' }
  if (Test-Path "$root/Temp/UnityLockfile") { throw 'Temp/UnityLockfile exists: an Editor has the project open, or a run was killed. Remove it only when no Unity process is running.' }
  if ($AskPasswords -and (-not $env:CRYPTFORGE_KEYSTORE_PATH -or -not $env:CRYPTFORGE_KEY_ALIAS)) {
    throw '-AskPasswords asks for the two passwords only: set CRYPTFORGE_KEYSTORE_PATH and CRYPTFORGE_KEY_ALIAS first (docs/61 section 2).'
  }
  if ($AskPasswords -and -not [IO.File]::Exists($env:CRYPTFORGE_KEYSTORE_PATH.Trim())) {
    throw "CRYPTFORGE_KEYSTORE_PATH names no file: $($env:CRYPTFORGE_KEYSTORE_PATH.Trim())"
  }

  # Which key will sign, by the build's own rule: -AskPasswords is the upload key (its passwords are asked below);
  # otherwise all four CRYPTFORGE_* variables are the upload key, none the debug key, and some an error naming the rest.
  $uploadKey = [bool] $AskPasswords
  if (-not $AskPasswords) {
    $signing = [Cryptforge.Editor.Release.ReleaseSigning]::Resolve(
      [Func[string, string]] { param($name) [Environment]::GetEnvironmentVariable($name) },
      [Func[string, bool]] { param($path) [IO.File]::Exists($path) })
    $uploadKey = $signing.Kind -eq [Cryptforge.Editor.Release.ReleaseSigningKind]::UploadKey
  }
  $signingKind = if ($uploadKey) { [Cryptforge.Editor.Release.ReleaseSigningKind]::UploadKey } else { [Cryptforge.Editor.Release.ReleaseSigningKind]::DebugKey }

  # The version this build carries; written to version.txt only once the checks before Unity have passed.
  $versionBefore = [IO.File]::ReadAllText($versionPath)
  $versionText = if ($BumpVersion) { [Cryptforge.Editor.Release.ReleaseVersion]::Bump($versionBefore) } else { $versionBefore }
  $version = [Cryptforge.Editor.Release.ReleaseVersion]::Parse($versionText)

  if ($uploadKey) {
    # Play fixes the package at the first upload and takes each versionCode once (docs/61 sections 1 and 4).
    $buildPackage = if ($PackageName) { $PackageName } else { [Cryptforge.Editor.Release.ReleaseSettings]::DefaultPackageName }
    $packageProblem = [Cryptforge.Editor.Release.ReleaseSettings]::UploadKeyPackageProblem($buildPackage)
    if ($packageProblem) { throw $packageProblem }
    $playTags = @(git -C $root tag --list "$([Cryptforge.Editor.Release.PlayCodeTags]::Prefix)*")
    if ($LASTEXITCODE -ne 0) { throw "git tag --list failed in ${root}: an upload-key build checks its versionCode against the play-code tags." }
    $codeProblem = [Cryptforge.Editor.Release.PlayCodeTags]::Problem($version.Code, [string[]] $playTags)
    if ($codeProblem) { throw $codeProblem }
  }

  # This build's files, as the build names them: a failure once Unity has started leaves nothing under these names.
  $finalAab = "$outDir/$([Cryptforge.Editor.Release.ReleaseSettings]::AabFileName($version, $signingKind))"
  $finalReport = [IO.Path]::ChangeExtension($finalAab, '.report.txt')
  $log = "$outDir/Cryptforge-$($version.Name)-$($version.Code).unity.log"
  $arguments = @('-batchmode', '-quit', '-projectPath', $root, '-buildTarget', 'Android',
    '-executeMethod', 'Cryptforge.Editor.AndroidReleaseBuild.Build', '-logFile', $log)
  if ($PackageName) { $arguments += @('-packageName', $PackageName) }
  if ($Clean) { $arguments += '-cleanBuild' }
  # Start-Process joins an argument array with spaces and quotes nothing, so a path with a space would reach Unity as two
  # arguments: the command line is built here, each argument quoted as Windows reads it back.
  $commandLine = [Cryptforge.Editor.Release.ReleaseArguments]::CommandLine([string[]] $arguments)

  # ProjectSettings/ before the build: hashes, and a copy to put back should Unity save a changed settings asset.
  $settingsBackup = Join-Path ([IO.Path]::GetTempPath()) ('cryptforge-projectsettings-' + [Guid]::NewGuid().ToString('N'))
  Copy-Item "$root/ProjectSettings" $settingsBackup -Recurse
  $settingsBefore = Get-SettingsHashes "$root/ProjectSettings"

  $askedPasswords = $false
  try {
    if ($AskPasswords) {
      # Into this process's environment only, which the Unity process inherits; removed below whatever happens.
      $store = Read-Host 'Upload keystore password' -AsSecureString
      $key = Read-Host 'Upload key password (Enter: the same as the keystore''s)' -AsSecureString
      $env:CRYPTFORGE_KEYSTORE_PASS = ConvertFrom-SecureString $store -AsPlainText
      $env:CRYPTFORGE_KEY_PASS = if ($key.Length -gt 0) { ConvertFrom-SecureString $key -AsPlainText } else { $env:CRYPTFORGE_KEYSTORE_PASS }
      Remove-Variable store, key
      $askedPasswords = $true
    }
    if ($BumpVersion) {
      [IO.File]::WriteAllText($versionPath, $versionText)
      $bumped = $true
    }
    Write-Output "--- release build $version$(if ($BumpVersion) { ' (bumped)' }), $(if ($uploadKey) { 'upload key' } else { 'debug key' })"

    # Where the build comes from, taken now, before Unity starts, for last-build.txt and the report: the commit, and the
    # tracked files that differ from it (with -BumpVersion, version.txt at least). Untracked files are not counted.
    $buildCommit = "$(git -C $root rev-parse HEAD)".Trim()
    if ($LASTEXITCODE -ne 0 -or $buildCommit -notmatch '^[0-9a-f]{40,64}$') { throw "git rev-parse HEAD failed in ${root}: the report names the commit a build starts from." }
    $trackedStatus = @(git -C $root status --porcelain --untracked-files=no)
    if ($LASTEXITCODE -ne 0) { throw "git status failed in ${root}: the report counts the tracked files modified at the build's start." }
    $provenance = [Cryptforge.Editor.Release.ReleaseProvenance]::Rows($buildCommit, [string[]] $trackedStatus)
    Write-Output "From $buildCommit with $($trackedStatus.Count) modified tracked file(s)"

    # Nothing older under this build's names. last-build.txt is the build's very last write, so one there after the run is
    # this run's.
    Remove-BuildFile $finalAab -Quiet
    Remove-BuildFile $finalReport -Quiet
    Remove-BuildFile $summaryPath -Quiet

    $started = Get-Date
    $process = Start-Process -FilePath $UnityEditor -ArgumentList $commandLine -PassThru -WindowStyle Hidden
    # Wait for the Editor itself: -Wait also waits for long-lived licensing/helper descendants on Windows.
    $process.WaitForExit()
    $unityRan = $true
    $unityExit = $process.ExitCode
    Write-Output "Unity exit: $unityExit after $([int]((Get-Date) - $started).TotalSeconds) s; log $log"
  } catch {
    # Unity never ran, or this script failed around it: no AAB of this run is kept, so neither is the bump.
    Undo-Bump
    Remove-Item $settingsBackup -Recurse -Force -ErrorAction SilentlyContinue
    throw
  } finally {
    if ($askedPasswords) { Remove-Item Env:CRYPTFORGE_KEYSTORE_PASS, Env:CRYPTFORGE_KEY_PASS -ErrorAction SilentlyContinue }
  }

  # ProjectSettings/ after: the build restores every setting it changed and saves no settings asset. Should a file differ
  # all the same, it is put back from the copy and the report says which.
  $settingsAfter = Get-SettingsHashes "$root/ProjectSettings"
  $differing = @(@($settingsBefore.Keys) + @($settingsAfter.Keys) | Sort-Object -Unique | Where-Object { $settingsBefore[$_] -ne $settingsAfter[$_] })
  if ($differing.Count -eq 0) {
    $settingsResult = 'unchanged (SHA-256 of every file before and after the build)'
  } else {
    foreach ($relative in $differing) {
      $saved = Join-Path $settingsBackup $relative
      $current = Join-Path "$root/ProjectSettings" $relative
      if (Test-Path $saved) { Copy-Item $saved $current -Force } else { Remove-Item $current -Force }
    }
    $settingsPass = $false
    $settingsResult = "CHANGED by the build and put back from the copy taken before it: $($differing -join ', ')"
  }
  Remove-Item $settingsBackup -Recurse -Force
  Write-Output "ProjectSettings: $settingsResult"

  # Did the build complete? Its summary is its very last write, and none was there when Unity started: one naming this
  # AAB, there at the size it records, means the build got through the signature and its own check of the AAB, even when
  # Unity then exited with an error (a crash at quit). That AAB, and its bump, stay for the report to check; otherwise
  # neither does.
  $written = if (Test-Path -LiteralPath $summaryPath) { [Cryptforge.Editor.Release.ReleaseSummary]::Read([IO.File]::ReadAllText($summaryPath)) } else { $null }
  $aabBytes = if (Test-Path -LiteralPath $finalAab) { (Get-Item -LiteralPath $finalAab).Length } else { -1 }
  if (-not [Cryptforge.Editor.Release.ReleaseSummary]::Completed($written, $finalAab, $aabBytes)) {
    Write-Output "--- the release build failed$(if ($unityExit -eq 0) { ': Unity exited 0 without completing it (no last-build.txt naming the AAB at its size)' })"
    Undo-Build
    if (Test-Path -LiteralPath $log) {
      Select-String -LiteralPath $log -Pattern 'BuildFailedException|ReleaseConfigException|error CS|Exception:|Settings not restored|No valid Unity Editor license' |
        Select-Object -Last 12 | ForEach-Object { Write-Output "  $($_.Line)" }
    }
    exit 1
  }
  $exitShown = if ($null -eq $unityExit) { 'unknown' } else { "$unityExit" }
  if ($exitShown -ne '0') {
    Write-Output "Unity's exit code was $exitShown after the build completed (last-build.txt written): the AAB is kept, and the report checks it."
  }
  # The wrapper's own rows: where the build came from, and how Unity exited.
  $provenance.Add([Collections.Generic.KeyValuePair[string, string]]::new('unity_exit', $exitShown))
  [IO.File]::AppendAllText($summaryPath, [Cryptforge.Editor.Release.ReleaseSummary]::Write($provenance))
}

# --- the report ---
$built = -not $ReportOnly
$summary = [Cryptforge.Editor.Release.ReleaseSummary]::Read($(if (Test-Path -LiteralPath $summaryPath) { [IO.File]::ReadAllText($summaryPath) } else { '' }))
if (-not $Aab) {
  if (-not $summary.ContainsKey('aab')) { throw "No AAB to report on: $summaryPath is missing; build first or pass -Aab." }
  $Aab = $summary['aab']
}
$Aab = (Resolve-Path -LiteralPath $Aab).Path.Replace('\', '/')
$isLastBuild = $summary.ContainsKey('aab') -and ($summary['aab'] -eq $Aab)
$expected = $null
if ($isLastBuild) {
  $expected = [Cryptforge.Editor.Release.ReleaseVersion]::new($summary['versionName'], [int]$summary['versionCode'])
  $expectedPackage = $summary['package']
} else {
  # Any AAB (docs/61 section 5): version.txt names the next build's version, not an older bundle's, so this one's is
  # printed as its manifest gives it and not checked.
  $expectedPackage = if ($PackageName) { $PackageName } else { [Cryptforge.Editor.Release.ReleaseSettings]::DefaultPackageName }
}

$checks = [Collections.Generic.List[object]]::new()
function Add-Check([string] $name, [bool] $pass, [string] $detail, [switch] $WarnOnly) {
  $status = if ($pass) { 'PASS' } elseif ($WarnOnly) { 'WARN' } else { 'FAIL' }
  $checks.Add([pscustomobject]@{ Name = $name; Status = $status; Detail = $detail })
}
function Test-Same([string] $name, $actual, $wanted) {
  Add-Check $name ("$actual" -ceq "$wanted") "$(if ($null -eq $actual) { 'missing' } else { $actual })$(if ("$actual" -cne "$wanted") { ", expected $wanted" })"
}

$file = Get-Item -LiteralPath $Aab
$sha256 = (Get-FileHash -LiteralPath $Aab -Algorithm SHA256).Hash
$work = Join-Path $outDir ('inspect-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $work | Out-Null
$libraryRows = [Collections.Generic.List[string]]::new()
$moduleRows = [Collections.Generic.List[string]]::new()
try {
  $zip = [IO.Compression.ZipFile]::OpenRead($Aab)
  try {
    [string[]] $names = @($zip.Entries | ForEach-Object { $_.FullName })

    # The manifest Play reads, from the AAB.
    $entry = $zip.GetEntry([Cryptforge.Editor.Release.AabManifest]::EntryName)
    if (-not $entry) { throw "$Aab has no $([Cryptforge.Editor.Release.AabManifest]::EntryName): not an Android App Bundle." }
    $bytes = [IO.MemoryStream]::new()
    $stream = $entry.Open(); $stream.CopyTo($bytes); $stream.Dispose()
    $manifest = [Cryptforge.Editor.Release.AabManifest]::Parse($bytes.ToArray())
    Test-Same 'package' $manifest.Package $expectedPackage
    if ($expected) {
      Test-Same 'versionName' $manifest.VersionName $expected.Name
      Test-Same 'versionCode' $manifest.VersionCode $expected.Code
    }
    Test-Same 'minSdkVersion' $manifest.MinSdk ([Cryptforge.Editor.Release.ReleaseSettings]::MinSdk)
    Test-Same 'targetSdkVersion' $manifest.TargetSdk ([Cryptforge.Editor.Release.ReleaseSettings]::TargetSdk)
    Add-Check 'not debuggable' (-not $manifest.Debuggable) $(if ($manifest.Debuggable) { 'android:debuggable="true": Play refuses it' } else { 'no android:debuggable' })

    # The ABIs and every arm64 library's LOAD segments (16 KB pages need 0x4000 or more).
    $abis = [Cryptforge.Editor.Release.AabLayout]::Abis($names)
    Test-Same 'ABIs' ($abis -join ',') 'arm64-v8a'
    $libraries = [Cryptforge.Editor.Release.AabLayout]::NativeLibraries($names, 'arm64-v8a')
    $aligned = $libraries.Count -gt 0
    foreach ($library in $libraries) {
      $libraryEntry = $zip.GetEntry($library)
      $target = Join-Path $work ([IO.Path]::GetFileName($library))
      [IO.Compression.ZipFileExtensions]::ExtractToFile($libraryEntry, $target, $true)
      $headers = & $readelf -lW $target 2>&1
      $aligns = @($headers | Where-Object { "$_" -match '^\s*LOAD\s' } | ForEach-Object { [Convert]::ToInt64((("$_").Trim() -split '\s+')[-1], 16) })
      [long] $minimum = if ($aligns.Count -gt 0) { ($aligns | Measure-Object -Minimum).Minimum } else { 0 }
      $ok = $aligns.Count -gt 0 -and $minimum -ge 0x4000
      if (-not $ok) { $aligned = $false }
      $libraryRows.Add(('  {0,-28} {1,12:N0} bytes  {2} LOAD, min align 0x{3:X}  {4}' -f [IO.Path]::GetFileName($library), $libraryEntry.Length, $aligns.Count, $minimum, $(if ($ok) { 'ok' } else { 'BELOW 0x4000' })))
    }
    Add-Check '16 KB alignment' $aligned "$($libraries.Count) arm64-v8a libraries, every LOAD segment aligned to 0x4000 or more"

    # Where the bytes are: the base module's folders, uncompressed and as stored in the bundle.
    $baseCompressed = 0
    $zip.Entries | Where-Object { $_.FullName.StartsWith('base/') } | Group-Object { $_.FullName.Split('/')[1] } | ForEach-Object {
      $raw = ($_.Group | Measure-Object Length -Sum).Sum
      $packed = ($_.Group | Measure-Object CompressedLength -Sum).Sum
      $baseCompressed += $packed
      $moduleRows.Add(('  base/{0,-14} {1,12:N0} bytes, {2,12:N0} compressed, {3} entries' -f $_.Name, $raw, $packed, $_.Count))
    }
    # Play's limit on the compressed download of the base module is 500 MB; from 200 MB on, a player on mobile data is shown a notice of the size (docs/266).
    Add-Check 'base module under 500 MB' ($baseCompressed -lt 500MB) ('{0:N0} bytes compressed in the bundle' -f $baseCompressed)
    Add-Check 'base module under 200 MB' ($baseCompressed -lt 200MB) -WarnOnly ('{0:N0} bytes compressed in the bundle (bundletool get-size total gives Play''s own figure)' -f $baseCompressed)
  } finally {
    $zip.Dispose()
  }
} finally {
  Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
}

# The signature: which certificate, and whether it verifies.
$printcert = (& "$jdkBin/keytool.exe" @english -printcert -jarfile $Aab 2>&1 | Out-String)
$owner = if ($printcert -match 'Owner:\s*([^\r\n]+)') { $Matches[1].Trim() } else { $null }
$signerSha = if ($printcert -match 'SHA-?256\)?:\s*((?:[0-9A-F]{2}:){31}[0-9A-F]{2})') { $Matches[1] } else { $null }
$verify = (& "$jdkBin/jarsigner.exe" @english -verify $Aab 2>&1 | Out-String)
Add-Check 'signature verifies' ($verify -match 'jar verified') $(if ($verify -match 'jar verified') { 'jarsigner -verify: jar verified' } else { ($verify.Trim() -split "`n")[0] })
$debugKey = (-not $owner) -or ($owner -match 'CN=Android Debug')
$signingLine = if (-not $owner) { 'NOT FOR PLAY: unsigned' } elseif ($debugKey) { "NOT FOR PLAY: debug key ($owner)" } else { "upload key: $owner" }

# The placeholder package (permanent package chosen: no) goes with the debug key only (docs/61 section 1).
$placeholder = [Cryptforge.Editor.Release.ReleaseSettings]::IsPlaceholderPackage($manifest.Package)
if (-not $placeholder) {
  Add-Check 'upload-key package' $true "$($manifest.Package), not the placeholder"
} elseif ($debugKey) {
  Add-Check 'upload-key package' $true "$($manifest.Package) is the placeholder (permanent package chosen: no): NOT FOR PLAY, debug key only"
} else {
  Add-Check 'upload-key package' $false "$($manifest.Package) is a $([Cryptforge.Editor.Release.ReleaseSettings]::PlaceholderPackageMessage); signed by $owner"
}
$notForPlay = @(
  $(if (-not $owner) { 'unsigned' } elseif ($debugKey) { "debug key ($owner)" }),
  $(if ($placeholder) { "placeholder package $($manifest.Package)" })) | Where-Object { $_ }
$stamp = if ($notForPlay) { 'NOT FOR PLAY: ' + ($notForPlay -join '; ') } else { $null }

# Cross-check: the release manifest Gradle merged for the last build (removed before each build, so it is this build's).
$crossCheck = 'skipped: the AAB is not the last build''s'
if ($isLastBuild) {
  if (Test-Path $mergedManifest) {
    $xml = [xml](Get-Content $mergedManifest -Raw)
    $sdk = $xml.manifest.SelectSingleNode('uses-sdk')
    $gradle = @($xml.manifest.GetAttribute('package'), $xml.manifest.GetAttribute('versionName', $androidNs), $xml.manifest.GetAttribute('versionCode', $androidNs),
      $(if ($sdk) { $sdk.GetAttribute('minSdkVersion', $androidNs) }), $(if ($sdk) { $sdk.GetAttribute('targetSdkVersion', $androidNs) })) -join ' '
    $bundle = @($manifest.Package, $manifest.VersionName, $manifest.VersionCode, $manifest.MinSdk, $manifest.TargetSdk) -join ' '
    Add-Check 'Gradle merged manifest agrees' ($gradle -ceq $bundle) "Library/Bee release merged manifest: $gradle"
    $crossCheck = $null
  } else {
    $crossCheck = "skipped: no $mergedManifest"
  }
}

$unityVersion = (Select-String -Path "$root/ProjectSettings/ProjectVersion.txt" -Pattern '^m_EditorVersion:\s*(.+)$').Matches[0].Groups[1].Value
# Put back already, so the AAB and the checkout are both as they should be; a warning, because the in-memory restore did
# not hold and the pipeline wants a look.
if (-not $settingsPass) { Add-Check 'ProjectSettings unchanged' $false $settingsResult -WarnOnly }
# A crash at quit after the build completed: the AAB is whole and checked here like any other; a warning all the same.
if ($isLastBuild -and $summary.ContainsKey('unity_exit') -and $summary['unity_exit'] -ne '0') {
  Add-Check 'Unity exit' $false "exit code $($summary['unity_exit']) after the build completed (last-build.txt written): the AAB was kept and is checked here" -WarnOnly
}

# play-code-<versionCode> (docs/61 section 4), made on the commit an upload-key build that passes started from. Without the
# tag the AAB is not kept: the tag is what keeps the next upload-key build off a code Play may already hold.
$playTagLine = $null
if (-not $debugKey) {
  $playTag = "$([Cryptforge.Editor.Release.PlayCodeTags]::Prefix)$($manifest.VersionCode)"
  if ($built -and $uploadKey -and @($checks | Where-Object { $_.Status -eq 'FAIL' }).Count -eq 0) {
    $tagOutput = (git -C $root tag $playTag $buildCommit 2>&1 | Out-String).Trim()
    if ($LASTEXITCODE -eq 0) {
      $tagMade = $true
      $playTagLine = "$playTag on $buildCommit, made now (a local tag; this script never pushes)"
    } else {
      Add-Check 'play-code tag' $false "git tag $playTag $buildCommit failed: $tagOutput"
    }
  } else {
    $tagged = "$(git -C $root rev-list -n 1 "refs/tags/$playTag" 2>$null)".Trim()
    $playTagLine = if ($LASTEXITCODE -eq 0 -and $tagged) { "$playTag on $tagged" } else { "no $playTag tag" }
  }
}
$allPass = @($checks | Where-Object { $_.Status -eq 'FAIL' }).Count -eq 0
$warnings = @($checks | Where-Object { $_.Status -eq 'WARN' }).Count

# Where the AAB came from: the build's own record, taken before Unity started; never the checkout of the moment.
$provenanceText = if ($isLastBuild) { [Cryptforge.Editor.Release.ReleaseProvenance]::Describe($summary) } else { $null }
if (-not $provenanceText) {
  $provenanceText = if ($isLastBuild) { 'not recorded: last-build.txt names no commit (a build from the Editor''s menu, not this script)' } else { 'not recorded for this AAB: last-build.txt holds the last build''s only' }
}

$report = [Collections.Generic.List[string]]::new()
$report.Add('Cryptforge release build report (docs/61)')
if ($stamp) { $report.Add("*** $stamp ***") }
$report.Add("Written     $([DateTime]::UtcNow.ToString('yyyy-MM-dd HH:mm:ss', [Globalization.CultureInfo]::InvariantCulture)) UTC")
$report.Add("Commit      $provenanceText; Unity $unityVersion")
$report.Add("AAB         $Aab")
$report.Add(('Size        {0:N0} bytes ({1:N1} MB); SHA-256 {2}' -f $file.Length, ($file.Length / 1MB), $sha256))
$report.Add("Signing     $signingLine")
if ($signerSha) { $report.Add("Signer      SHA-256 $signerSha") }
if ($playTagLine) { $report.Add("Play tag    $playTagLine") }
if ($isLastBuild) {
  $report.Add("Build       $($summary['signing_note']); $($summary['settings_restored']) settings changed and restored; $($summary['unity_seconds']) s in Unity$(if ($summary['clean_build'] -eq 'true') { ', clean' })")
}
$report.Add("Settings    ProjectSettings/ $settingsResult")
$report.Add("Manifest    $($manifest.Package) $($manifest.VersionName) ($($manifest.VersionCode)), minSdk $($manifest.MinSdk), targetSdk $($manifest.TargetSdk)")
if (-not $isLastBuild) { $report.Add("Version     $($manifest.VersionName) ($($manifest.VersionCode)) as the manifest gives it; not checked against version.txt: not the last build's AAB") }
$report.Add("Permissions $(if ($manifest.Permissions.Count -gt 0) { $manifest.Permissions -join ', ' } else { 'none' })")
if ($crossCheck) { $report.Add("Cross-check $crossCheck") }
$report.Add('')
$report.Add('Checks')
foreach ($check in $checks) { $report.Add(('  {0}  {1,-30} {2}' -f $check.Status, $check.Name, $check.Detail)) }
$report.Add('')
$report.Add('Native libraries (base/lib/arm64-v8a, llvm-readelf -lW)')
foreach ($row in $libraryRows) { $report.Add($row) }
$report.Add('')
$report.Add('Base module')
foreach ($row in $moduleRows) { $report.Add($row) }
$report.Add('')
$report.Add('Before an upload: Tools/Check-Release.ps1 -Aab <this file> (Play''s download size, permissions, name, icon, store texts;')
$report.Add('docs/61 section 5).')
$report.Add('')
$report.Add("Result      $(if ($allPass) { 'PASS' } else { 'FAIL' })$(if ($warnings -gt 0) { " with $warnings warning(s)" })$(if ($stamp) { " - $stamp" })")

$reportPath = [IO.Path]::ChangeExtension($Aab, '.report.txt')
$report | ForEach-Object { Write-Output $_ }
if ($built -and -not $allPass) {
  # A bundle that fails its report is not kept under the name that gets uploaded, and its bump goes with it.
  Write-Output '--- the release build failed its report (above): it leaves no AAB'
  Undo-Build
  exit 1
}
[IO.File]::WriteAllText($reportPath, ($report -join "`n") + "`n")
$finished = $true
Write-Output "Report: $reportPath"
exit $(if ($allPass) { 0 } else { 1 })
