#requires -Version 7
<#
The checklist before a release AAB goes to a Google Play test track (docs/59 section 7, docs/61 section 5). Offline: it uploads
and downloads nothing, and every tool it runs came with Unity's Android module (bundletool, aapt2, zipalign, the JDK).

  pwsh -File Tools/Check-Release.ps1 -Aab Builds/Release/Cryptforge-0.1.0-1-debugkey.aab
  pwsh -File Tools/Check-Release.ps1 -TextsOnly            # the store texts, the graphics and the policy's address, without an AAB

It runs Build-Release.ps1 -ReportOnly on the AAB first (package, version, SDKs, ABI, 16 KB, signature), then what that report
does not see: bundletool's own validation, Play's download size, the permissions against docs/store/closed-test-forms.md, the
name and icon a phone would show, and the texts of StoreListing/text against Play's limits.

  PASS  as Google Play and our own answers want it
  WARN  worth a look, stops nothing
  OPEN  not done yet: a decision or a file is missing (docs/59 section 7 says whose)
  FAIL  wrong: do not upload

Exit code 0 only without a FAIL or an OPEN.
#>
param(
  [string] $Aab = '',
  [switch] $TextsOnly,
  [string] $UnityEditor = 'E:/Unity/Editors/6000.0.65f1/Editor/Unity.exe'
)
$ErrorActionPreference = 'Stop'
[Globalization.CultureInfo]::CurrentCulture = [Globalization.CultureInfo]::InvariantCulture
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path.Replace('\', '/')
if ([bool] $Aab -eq [bool] $TextsOnly) { throw 'Name the bundle with -Aab, or pass -TextsOnly.' }

$checks = [Collections.Generic.List[object]]::new()
function Add-Check([string] $status, [string] $name, [string] $detail) {
  $checks.Add([pscustomobject]@{ Status = $status; Name = $name; Detail = $detail })
}

# The permissions docs/store/closed-test-forms.md answers for: none. A new one changes the Data safety form first.
$declaredPermissions = @()

if ($Aab) {
  $Aab = (Resolve-Path -LiteralPath $Aab).Path.Replace('\', '/')
  $player = (Join-Path (Split-Path $UnityEditor -Parent) 'Data/PlaybackEngines/AndroidPlayer').Replace('\', '/')
  $java = "$player/OpenJDK/bin/java.exe"
  $bundletool = @(Get-ChildItem "$player/Tools" -Filter 'bundletool-all-*.jar' -ErrorAction SilentlyContinue)[0]
  $buildTools = @(Get-ChildItem "$player/SDK/build-tools" -Directory -ErrorAction SilentlyContinue | Sort-Object { [version] $_.Name })[-1]
  if (-not (Test-Path $java) -or -not $bundletool -or -not $buildTools) { throw "Unity's Android module is incomplete under ${player}: its JDK, bundletool and build-tools are needed." }
  $work = Join-Path ([IO.Path]::GetTempPath()) ('cryptforge-check-' + [Guid]::NewGuid().ToString('N'))
  New-Item -ItemType Directory $work | Out-Null
  function Invoke-Bundletool([string[]] $arguments) {
    $output = & $java "-Djava.io.tmpdir=$work" -jar $bundletool.FullName @arguments 2>&1 | Out-String
    if ($LASTEXITCODE -ne 0) { throw "bundletool $($arguments[0]) failed: $($output.Trim())" }
    return $output
  }
  try {
    $report = & (Get-Process -Id $PID).Path -NoProfile -File "$PSScriptRoot/Build-Release.ps1" -ReportOnly -Aab $Aab -UnityEditor $UnityEditor 2>&1 | Out-String
    $reportPassed = $LASTEXITCODE -eq 0
    $failed = @([regex]::Matches($report, '(?m)^  FAIL  (.+?)\s*$') | ForEach-Object { $_.Groups[1].Value })
    Add-Check $(if ($reportPassed) { 'PASS' } else { 'FAIL' }) 'build report' $(if ($reportPassed) { 'every check of Build-Release.ps1 -ReportOnly' } elseif ($failed) { $failed -join '; ' } else { $report.Trim() })
    $stamp = [regex]::Match($report, '(?m)^\*\*\* (NOT FOR PLAY: .+?) \*\*\*')
    if ($stamp.Success) { Add-Check 'OPEN' 'key and package' $stamp.Groups[1].Value }
    elseif ($reportPassed) { Add-Check 'PASS' 'key and package' 'the upload key signed a permanent package' }

    Invoke-Bundletool @('validate', "--bundle=$Aab") | Out-Null
    Add-Check 'PASS' 'bundletool validate' "bundletool $((Invoke-Bundletool @('version')).Trim())"

    $manifestText = Invoke-Bundletool @('dump', 'manifest', "--bundle=$Aab")
    $manifest = [xml] $manifestText.Substring($manifestText.IndexOf('<manifest'))
    $ns = 'http://schemas.android.com/apk/res/android'
    $permissions = @($manifest.SelectNodes('/manifest/*[starts-with(local-name(), "uses-permission")]') | ForEach-Object { $_.GetAttribute('name', $ns) } | Sort-Object -Unique)
    $undeclared = @($permissions | Where-Object { $_ -notin $declaredPermissions })
    Add-Check $(if ($undeclared) { 'FAIL' } else { 'PASS' }) 'permissions' $(if ($undeclared) { "$($undeclared -join ', '): not in docs/store/closed-test-forms.md; answer the Data safety form for it first" } elseif ($permissions) { $permissions -join ', ' } else { 'none: the app cannot open a network connection' })
    $backup = $manifest.SelectSingleNode('/manifest/application').GetAttribute('allowBackup', $ns)
    Add-Check $(if ($backup -eq 'false') { 'WARN' } else { 'PASS' }) 'Android backup' $(if ($backup -eq 'false') { 'off: the privacy policy says it is on' } else { 'on, as the privacy policy says' })

    $config = (Invoke-Bundletool @('dump', 'config', "--bundle=$Aab")) | ConvertFrom-Json
    $alignment = $config.optimizations.uncompressNativeLibraries.alignment
    Add-Check $(if ($alignment -eq 'PAGE_ALIGNMENT_16K') { 'PASS' } else { 'FAIL' }) '16 KB in the config' "$alignment"

    # The APKs a phone gets, as bundletool splits them; signed with the machine's debug key or not at all, never kept.
    Invoke-Bundletool @('build-apks', "--bundle=$Aab", "--output=$work/app.apks") | Out-Null
    $size = [long] ((Invoke-Bundletool @('get-size', 'total', "--apks=$work/app.apks")).Trim() -split "`r?`n")[-1].Split(',')[1]
    # Play takes a base module of up to 500 MB; from 200 MB on, a player on mobile data is shown a notice of the size (docs/266).
    Add-Check $(if ($size -ge 500MB) { 'FAIL' } elseif ($size -ge 200MB) { 'WARN' } else { 'PASS' }) 'download size' ('{0:N1} MB at most (Play allows 500 MB; from 200 MB on a player on mobile data sees a notice)' -f ($size / 1MB))
    [IO.Compression.ZipFile]::ExtractToDirectory("$work/app.apks", "$work/apks")
    $misaligned = @(Get-ChildItem "$work/apks/splits" -Filter *.apk | Where-Object { & "$($buildTools.FullName)/zipalign.exe" -c -P 16 4 $_.FullName | Out-Null; $LASTEXITCODE -ne 0 })
    Add-Check $(if ($misaligned) { 'FAIL' } else { 'PASS' }) '16 KB in the APKs' $(if ($misaligned) { $misaligned.Name -join ', ' } else { 'zipalign -P 16 on every split' })

    # As they are, so the phone runs them from the APK and holds them once (AndroidLibraryPackaging; docs/84 section 6 point 1).
    $libraries = @(Get-ChildItem "$work/apks/splits" -Filter *.apk | ForEach-Object {
        $split = [IO.Compression.ZipFile]::OpenRead($_.FullName)
        try { $split.Entries | Where-Object { $_.FullName -like 'lib/*.so' } } finally { $split.Dispose() } })
    $squeezed = @($libraries | Where-Object { $_.CompressedLength -ne $_.Length })
    Add-Check $(if ($libraries.Count -gt 0 -and $squeezed.Count -eq 0) { 'PASS' } else { 'FAIL' }) 'native libraries stored' $(if ($squeezed) { "squeezed: $($squeezed.Name -join ', ')" } else { "$($libraries.Count) in the APKs, as they are" })

    $badging = & "$($buildTools.FullName)/aapt2.exe" dump badging "$work/apks/splits/base-master.apk" | Out-String
    $label = [regex]::Match($badging, "(?m)^application-label:'(.*)'").Groups[1].Value
    Add-Check $(if (-not $label -or $label -match 'Project|Prototype') { 'OPEN' } else { 'PASS' }) 'name under the icon' "`"$label`""
    $zip = [IO.Compression.ZipFile]::OpenRead($Aab)
    try { $entries = @($zip.Entries.FullName) } finally { $zip.Dispose() }
    # Unity's stand-in comes in one density, mdpi; an icon set in the player settings comes in all of them.
    $icon = @($entries | Where-Object { $_ -match '^base/res/mipmap-x+hdpi[^/]*/app_icon' })
    Add-Check $(if ($icon) { 'PASS' } else { 'OPEN' }) 'launcher icon' $(if ($icon) { "$($icon.Count) images for sharp screens" } else { "Unity's default icon (docs/59 section 7)" })
    $symbols = @($entries | Where-Object { $_ -like 'BUNDLE-METADATA/com.android.tools.build.debugsymbols/*' })
    Add-Check $(if ($symbols) { 'PASS' } else { 'WARN' }) 'native debug symbols' $(if ($symbols) { "$($symbols.Count) files in the bundle" } else { 'none in the bundle: Play shows native crashes without names (builds before 2026-12-22)' })
  } finally {
    Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
  }
}

# The privacy policy's address, as the build carries it.
Add-Type -Path "$root/Assets/_Project/Scripts/Core/PrivacyPolicy.cs" -IgnoreWarnings -WarningAction SilentlyContinue
$policyProblem = [Cryptforge.Core.PrivacyPolicy]::Problem([Cryptforge.Core.PrivacyPolicy]::PublishedUrl)
Add-Check $(if ($policyProblem) { 'OPEN' } else { 'PASS' }) 'privacy policy' $(if ($policyProblem) { "$policyProblem (PrivacyPolicy.PublishedUrl)" } else { [Cryptforge.Core.PrivacyPolicy]::PublishedUrl })

# The texts to paste, against Play's limits: characters as Play counts them, line breaks as one.
$limits = [ordered]@{ 'title' = 30; 'short-description' = 80; 'full-description' = 4000; 'release-notes' = 500 }
# Google's metadata rules refuse rankings and calls to install; {{ and [[ are the drafts' own markers.
$refused = '\{\{|\[\[|#\s?1\b|\bbest\b|\ben iyi\b|\bdownload now\b|\binstall now\b|\bhemen indir\b'
foreach ($language in 'tr-TR', 'en-US') {
  $counts = foreach ($name in $limits.Keys) {
    $path = "$root/StoreListing/text/$language/$name.txt"
    if (-not (Test-Path $path)) { Add-Check 'FAIL' "$language $name" "missing: $path"; continue }
    $text = [IO.File]::ReadAllText($path).Replace("`r`n", "`n").TrimEnd("`n")
    $length = [Globalization.StringInfo]::new($text).LengthInTextElements
    if ($length -eq 0 -or $length -gt $limits[$name]) { Add-Check 'FAIL' "$language $name" "$length characters, 1 to $($limits[$name]) allowed" }
    $found = [regex]::Match($text, $refused, 'IgnoreCase, CultureInvariant')
    if ($found.Success) { Add-Check 'FAIL' "$language $name" "says `"$($found.Value)`"" }
    "$name $length/$($limits[$name])"
  }
  if (-not ($checks | Where-Object { $_.Status -eq 'FAIL' -and $_.Name -like "$language *" })) { Add-Check 'PASS' "$language texts" ($counts -join ', ') }
}

# The graphics, from the PNG's own header: width, height, and colour type 2 (24-bit, no alpha).
foreach ($graphic in @(@('icon-512.png', 512, 512, $false), @('feature-graphic-1024x500.png', 1024, 500, $true))) {
  $path = "$root/StoreListing/graphics/$($graphic[0])"
  if (-not (Test-Path $path)) { Add-Check 'FAIL' $graphic[0] 'missing'; continue }
  $bytes = [IO.File]::ReadAllBytes($path)
  $width = [Buffers.Binary.BinaryPrimitives]::ReadInt32BigEndian([byte[]] $bytes[16..19])
  $height = [Buffers.Binary.BinaryPrimitives]::ReadInt32BigEndian([byte[]] $bytes[20..23])
  $ok = $width -eq $graphic[1] -and $height -eq $graphic[2] -and (-not $graphic[3] -or $bytes[25] -eq 2) -and ($graphic[0] -notlike 'icon*' -or $bytes.Length -le 1MB)
  Add-Check $(if ($ok) { 'PASS' } else { 'FAIL' }) $graphic[0] "$width x $height, $([int]($bytes.Length / 1KB)) KB, PNG colour type $($bytes[25])"
}
foreach ($language in 'tr-TR', 'en-US') {
  $shots = @(Get-ChildItem "$root/StoreListing/screenshots/$language" -File -ErrorAction SilentlyContinue | Where-Object Extension -in '.png', '.jpg', '.jpeg')
  Add-Check $(if ($shots.Count -ge 2 -and $shots.Count -le 8) { 'PASS' } elseif ($shots) { 'FAIL' } else { 'OPEN' }) "$language screenshots" "$($shots.Count) in StoreListing/screenshots/$language (2 to 8)"
}

foreach ($check in $checks) { Write-Output ('  {0}  {1,-28} {2}' -f $check.Status, $check.Name, $check.Detail) }
$fail = @($checks | Where-Object Status -eq 'FAIL').Count
$open = @($checks | Where-Object Status -eq 'OPEN').Count
Write-Output "Result  $(if ($fail) { "FAIL: $fail wrong, $open open" } elseif ($open) { "NOT READY: $open open" } else { 'READY for the upload' })"
exit $(if ($fail -or $open) { 1 } else { 0 })
