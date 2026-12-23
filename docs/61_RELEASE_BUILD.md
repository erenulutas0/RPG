# 61 - The release build (runbook, 2026-11-19)

The release pipeline of docs/59 section 3 item 4: an Android App Bundle (AAB) for Google Play, built beside the prototype's
development APK and never instead of it. This document is the runbook: how the owner makes the upload key, how Play App
Signing uses it, how versions are numbered, what the report checks, and what the closed test still needs.

| Piece | Where |
|---|---|
| The build (Unity Editor, batch) | `Assets/_Project/Scripts/Editor/AndroidReleaseBuild.cs`, menu *Cryptforge > Build Android Release (AAB)* |
| Its pure rules (version file, signing environment, settings plan, AAB manifest, JAR signature) | `Assets/_Project/Scripts/Editor/Release/` |
| The wrapper and the report | `Tools/Build-Release.ps1` |
| The checklist before an upload | `Tools/Check-Release.ps1` (section 5) |
| The version | `Tools/Release/version.txt` (committed) |
| The tests | `ReleaseBuildTests` (EditMode and `Tools/CombatChecks`), `ReleaseBuildSettingsTests` (EditMode only) |
| Outputs | `Builds/Release/` (ignored by Git, as are `*.aab`, `*.keystore` and `*.jks`) |

## 1. What the build makes

- **An AAB**, not an APK, and **not a development build**: `BuildOptions.None`, `EditorUserBuildSettings.development = false`,
  `androidBuildType = Release`, so Gradle runs its release build type.
- **IL2CPP** (Release compiler configuration), **arm64-v8a only**, portrait.
- **targetSdk pinned to 36** and **minSdk 26** for the build: the project's "automatic" target would follow the highest
  installed SDK, and a missing SDK could lower it.
- **The version** from `Tools/Release/version.txt` (section 4). The build bumps nothing.
- **The package** `com.cryptforge.prototype`, behind one constant (`ReleaseSettings.DefaultPackageName`) and an optional
  `-PackageName` for a trial build. **The permanent name is chosen with the owner before the first upload: Play never
  lets it change afterwards** (docs/59 section 2). Until then `ReleaseSettings.PermanentPackageChosen` is `false`
  ("permanent package chosen: no") and `com.cryptforge.prototype` is a placeholder (2026-12-05): **the upload key never
  signs it**. An upload-key build of it fails before Unity starts with "placeholder package - choose the permanent name
  first (docs/61 section 7 item 1)", the build refuses it as well (the Editor's menu item included), and the report
  FAILs any AAB that carries it under another key than the debug key. A debug-key dry build still passes, stamped
  **NOT FOR PLAY: debug key (...); placeholder package com.cryptforge.prototype**. A trial package is not the placeholder.
- **Signed with the upload key** when the four `CRYPTFORGE_*` variables are set (section 2), otherwise with Unity's debug
  key: the file is then named `...-debugkey.aab` and the report says **NOT FOR PLAY: debug key**.
- **The development APK and a release build do not take turns on one phone** (2026-12-05). Both are
  `com.cryptforge.prototype`, and the development APK is always versionCode 1 (ProjectSettings' `AndroidBundleVersionCode`;
  only the release build reads `version.txt`). After the first bump, a release build installed on the phone (section 5's
  `install-apks`) blocks `adb install -r` of the development APK with `INSTALL_FAILED_VERSION_DOWNGRADE` (`adb install -d`
  downgrades a debuggable app only, and a release build is not one). An install from Play carries Google's app signing
  key (section 3), so the debug-signed development APK can neither replace it nor stand beside it, and Play cannot
  install over the APK either (`INSTALL_FAILED_UPDATE_INCOMPATIBLE`, signatures that differ). The only way across is
  `adb uninstall com.cryptforge.prototype`, which **deletes the phone's profile and telemetry** with the app: back them
  up first and push the profile back after the install (docs/23's runbook, steps 3, 4 and 9; the owner's OK for each).
  A development build with an application id of its own would let both stay installed: the owner's decision (section 7);
  the id is not changed.
- **No reward over the offline fakes** (2026-12-04, docs/58 7.9): until the SDKs come (docs/59 item 5) the release build
  runs the monetisation's fakes as no network at all. Outside the Editor and a development build the consent stand-in
  refuses, so the result screen shows no offer, and the pause overlay has no "Skip reward videos" entry (2026-12-22: both
  were shown and could only fail); the rewarded video never fills and the store sells and owns nothing (every purchase fails, and the
  boot's query takes back a skip a development build cached), so no free +50 % and no free skip enter a release build or
  its data. The Editor and a development build keep `development/ads.txt` and the cached purchase as before.
- **No development file is read** (2026-12-04): outside the Editor and a development build every switch under
  `<persistentDataPath>/development/` reads nothing (`DevelopmentStart`'s one gate, `ReadFirstLine`/`Exists`), so a file
  a development APK left on the phone - `gate-arrival.txt`, `autopilot.txt`, `skills.txt` - never shuts the map choice
  or plays the gate's arrival; and each kind of build keeps its lifetime counters in a file of its own
  (`telemetry/lifetime.release.json`, `lifetime.development.json`; the single `lifetime.json` of 2026-12-04 migrated once
  by the kind it names), so a release build installed over the development APK (section 5's `install-apks`) counts its
  own launches and writes its own `first_open`, `first_death` and `first_basma`, and installed back after a development
  build finds its own counters again.

**ProjectSettings/ is unchanged on disk after a build.** Every PlayerSettings and EditorUserBuildSettings value the build
changes is in one table (`AndroidReleaseBuild.Settings`, 16 entries, the same names as `ReleaseSettings.Names`). The
build saves the whole table, applies the plan only through it, and restores it in a `finally` block; nothing calls
`AssetDatabase.SaveAssets`. The EditMode suite holds the table to the plan's list and round-trips every entry. The
wrapper also hashes every file under `ProjectSettings/` before and after the Unity run; should one differ all the same, it
puts the file back from a copy taken before the run and the report shows a **WARN** naming it.

**Why Unity never sees the upload key.** Unity 6 writes a custom keystore's passwords in plain text into `Library/Bee`:
the build program's input data (`Player*-inputdata.json`, field `KeystorePassword`) and the generated
`launcher/build.gradle` (`storePassword '...'`, the template in `Unity.Android.Gradle.dll`), both checked on 2026-11-19.
So the build keeps `useCustomKeystore = false`. Unity signs with its debug key, then `AabSigner`:

1. checks the upload key before the build: `keytool -list ... -storepass:env CRYPTFORGE_KEYSTORE_PASS` opens the
   keystore and finds the alias's private key; then `jarsigner` signs a one-entry test archive in
   `Builds/Release/work/key-check/` with the very arguments of step 3 (`AabSigner.SignArguments`), which open the key
   itself with `-keypass:env CRYPTFORGE_KEY_PASS` (`keytool -list` never reads the key's password), and the archive must
   come out signed by the alias's certificate. A wrong keystore password, alias or **key password** fails in seconds,
   not after the build (2026-12-05: a wrong key password used to pass this check and fail only at step 3); the test
   archive is deleted either way;
2. removes the debug signature (`META-INF/MANIFEST.MF` and the `.SF`/`.RSA` pair; every other entry keeps its bytes);
3. signs with `jarsigner -sigalg SHA256withRSA -digestalg SHA-256 ... -storepass:env CRYPTFORGE_KEYSTORE_PASS
   -keypass:env CRYPTFORGE_KEY_PASS`, the JAR signature Play expects on a bundle;
4. verifies it (`jarsigner -verify`) and checks that the signed file's certificate is the upload key's.

The passwords stay in the environment and reach `keytool` and `jarsigner` by variable name. No password is in a command
line, a file, the Unity log or the report.

## 2. The upload key (the owner, once)

The owner makes the key, keeps it and its password **outside the repository**, with a backup. Nobody else creates a
keystore, and no agent ever sees the password.

1. Pick a folder outside `E:\MobileGame`, for example `D:\CryptforgeKeys\`.
2. Run Unity's own `keytool` (no Java install needed). It asks for the password twice; type it there, never on the command
   line, so it stays out of the shell's history:

   ```powershell
   & 'E:/Unity/Editors/6000.0.65f1/Editor/Data/PlaybackEngines/AndroidPlayer/OpenJDK/bin/keytool.exe' -genkeypair -v `
     -keystore 'D:/CryptforgeKeys/cryptforge-upload.jks' -storetype PKCS12 `
     -alias cryptforge-upload -keyalg RSA -keysize 4096 -validity 10000 `
     -dname 'CN=Cryptforge upload key, C=TR'
   ```

   - RSA 4096, valid about 27 years; the pipeline signs with SHA256withRSA, so keep the key RSA.
   - A PKCS12 keystore has one password for the store and the key: `CRYPTFORGE_KEY_PASS` is the same value.
   - The certificate's name is seen by Google only (Play signs the installed app with its own key, section 3), so
     `-dname` may stay this plain.
3. **Back it up now:** the `.jks` file in two places (for example an encrypted USB stick and the password manager's
   file attachment), and the password in the password manager. Losing the upload key is recoverable (section 3) but takes
   days; the repository never holds either.
4. Note the key's SHA-256 fingerprint, shown by the command above (or by
   `keytool -list -v -keystore D:/CryptforgeKeys/cryptforge-upload.jks -alias cryptforge-upload`). The report prints the
   signed AAB's fingerprint, and Play Console shows the upload certificate's; all three must match.

**For each build session** (PowerShell; nothing is stored, `setx` is not used):

```powershell
$env:CRYPTFORGE_KEYSTORE_PATH = 'D:/CryptforgeKeys/cryptforge-upload.jks'
$env:CRYPTFORGE_KEY_ALIAS = 'cryptforge-upload'
pwsh -File Tools/Build-Release.ps1 -AskPasswords -BumpVersion
```

`-AskPasswords` asks for both passwords (masked; Enter at the second reuses the first), puts them into the build's own
environment and removes them when Unity exits. Setting `$env:CRYPTFORGE_KEYSTORE_PASS` and `$env:CRYPTFORGE_KEY_PASS`
by hand works too; then `Remove-Item Env:CRYPTFORGE_KEYSTORE_PASS, Env:CRYPTFORGE_KEY_PASS` afterwards. Set all four or
none: two or three set is an error that names the missing ones, never a quiet debug-key build.

## 3. Play App Signing

Every new app on Play uses Play App Signing. There are two keys:

- the **app signing key** is Google's: Play signs every APK it delivers with it. At the first release, accept *Google
  generates and protects the key* (the default). It never leaves Google and nobody here has to guard it.
- the **upload key** is ours (section 2): it only proves to Play that an upload comes from us. Play registers its
  certificate from the first AAB uploaded.

Consequences:

- **A lost or leaked upload key is not the end of the app:** the account owner asks for an *upload key reset* in Play
  Console (*Test and release > App integrity > App signing*), sends a new certificate made with `keytool -export -rfc`, and
  waits for Google (typically a few days). Avoid it all the same: backups (section 2, step 3).
- An SDK that asks for the app's SHA-1 or SHA-256 (Play Games, Firebase, Google Sign-In) needs the **app signing
  certificate** from *App integrity*, not the upload key's.
- A debug-key AAB is refused by Play once the upload certificate is registered, and should never be the first upload:
  Play would take the debug certificate as the upload key. The `-debugkey` name and the report's stamp are there for this.

## 4. The versionCode scheme

`Tools/Release/version.txt` holds two keys, and only those (an unknown or repeated key is an error, so a typo cannot keep
an old value in force):

```
versionName=0.1.0
versionCode=1
```

- **versionCode is a counter:** one higher for every AAB that may be uploaded to Play, on any track. Play keeps every
  code it has seen, even from a discarded draft, so a code is **never reused and never lowered**. Gaps are harmless.
  Ceiling 2,100,000,000. Not derived from versionName: a hotfix of the same name still needs a new code.
- `pwsh -File Tools/Build-Release.ps1 -BumpVersion` raises it by one before the build. The build itself bumps nothing;
  local trial builds without `-BumpVersion` reuse the current code.
- **The bump stands exactly when the AAB does** (2026-12-05). A build that fails once Unity has started - in Unity, at
  the signature, at the build's own check of the AAB, at the report, or the wrapper itself stopping on an error before
  its report has kept the AAB - leaves **no AAB, no report and no `last-build.txt`** under its name (nor a tag it made),
  so a rejected bundle is never left under the name that gets uploaded, and the bump is undone: nothing of it can have
  been uploaded. A build refused before Unity starts never writes the bump. One case
  keeps both: Unity exiting with an error **after** the build completed, that is `last-build.txt` - the build's very last
  write, deleted by the wrapper before Unity starts - naming this AAB at the size it has on disk (a crash at quit). That
  AAB is whole: the report checks it like any other with a **WARN** for Unity's exit, and the bump stays with the AAB
  that carries the code.
- **The codes upload-key builds used are tagged** (2026-12-05). Every upload-key build that passes its report gets the
  local Git tag `play-code-<versionCode>` on the commit it started from (a lightweight tag; the script never pushes);
  should `git tag` fail, the build fails and leaves no AAB. An upload-key build whose code is not above the highest
  `play-code-*` tag is refused before Unity starts, with the code to raise it to. Debug-key builds neither check nor tag.
  Never delete a `play-code-*` tag: a gap in the codes is harmless, a code used twice is refused by Play. The tags live
  in the clone that made them: push them with the release commit (`git push origin play-code-<N>`, the owner's call), and
  fetch them (`git fetch --tags`) before a release build in another clone.
- **Commit the bumped file** with the release candidate (`release: 0.1.0 (2)`), so the code an uploaded AAB carries is in
  Git.
- **versionName** is MAJOR.MINOR.PATCH, edited by hand: 0.x through the closed test, 1.0.0 at the Turkish release, PATCH
  for fixes, MINOR for content.

## 5. The report

`Tools/Build-Release.ps1` runs Unity in batch, then reads **the AAB itself**, the file that is uploaded, and writes
`Builds/Release/Cryptforge-<name>-<code>[-debugkey].report.txt` (also printed). Exit code 0 when no check fails.

| Check | How |
|---|---|
| package, versionName, versionCode | the bundle's `base/manifest/AndroidManifest.xml` (aapt2's protobuf XML, read by `AabManifest`; `aapt2 dump` cannot read a bundle's manifest), against the build's plan |
| minSdk 26, targetSdk 36 | the same manifest |
| not debuggable | the same manifest: Play refuses a debuggable app |
| ABIs = arm64-v8a | the bundle's `base/lib/*/` folders |
| 16 KB alignment | every `base/lib/arm64-v8a/*.so`, extracted and read with the NDK's `llvm-readelf -lW`: each LOAD segment's alignment must be 0x4000 or more |
| base module under 200 MB | the compressed size of `base/` in the bundle, an approximation of Play's limit on the install-time download |
| signature verifies | `jarsigner -verify`; the signer's owner and SHA-256 from `keytool -printcert -jarfile` |
| upload-key package | the manifest's package against the placeholder (`ReleaseSettings.IsPlaceholderPackage`, section 1): FAIL when any key but the debug key signed it; PASS with the debug key, the report stamped NOT FOR PLAY |
| play-code tag | made after an upload-key build that passes (section 4); FAIL, and no AAB kept, when `git tag` fails. Any AAB not signed with the debug key prints its tag, or its absence, as "Play tag" |
| Gradle's merged manifest agrees | `Library/Bee/.../merged_manifest/release/processReleaseMainManifest/AndroidManifest.xml`, removed before each build so it is this build's; a cross-check only, skipped when absent |
| ProjectSettings unchanged | SHA-256 of every file before and after (WARN, put back, when not) |
| Unity exit | WARN when Unity exited with an error after the build completed (section 4) |

Also listed: size and SHA-256 of the AAB, each library's size, the base module by folder, the manifest's permissions (for
the data-safety form, docs/59 item 6), and **where the build came from**: the commit (`git rev-parse HEAD`) and the
tracked files modified then (`git status --porcelain --untracked-files=no`: counted, the first five named; untracked files
are not counted), both taken by the wrapper before Unity starts and kept in `last-build.txt`, so a later `-ReportOnly`
prints the build's own record and not the checkout of the moment (2026-12-05: the report read HEAD when it was written,
and counted every untracked file - 1203 on the first run).

**Before an upload, `pwsh -File Tools/Check-Release.ps1 -Aab <path>`** (2026-12-22). It runs the report above on that AAB, then
checks what the report does not: `bundletool validate`, Play's own download size (`get-size total`), `zipalign -P 16` on the
split APKs, the permissions against `docs/store/closed-test-forms.md`, the name and icon a phone shows, the native symbols,
the privacy policy's address, and the store texts and graphics against Play's limits. Offline; `-TextsOnly` needs no AAB.
FAIL is wrong, OPEN is not done yet; exit code 0 only without either. bundletool needs no download: Unity's Android module
ships it (`AndroidPlayer/Tools/bundletool-all-1.17.2.jar`), which this section and the first run's notes used to deny.

Still not run: `bundletool build-apks --connected-device`, then `install-apks`, installs the bundle on a phone exactly as Play
would split it. It replaces the development build on that phone (section 1), so it waits for the owner.

`-ReportOnly` writes the report again without Unity; `-ReportOnly -Aab <path>` inspects any AAB. For an AAB that is not
the last build's, its versionName and versionCode are printed as its manifest gives them and not checked against
`version.txt`, which names the next build (2026-12-05: an older AAB failed on its versionCode), and its commit is not
recorded; its package is still checked, against `-PackageName` or the default. `-ReportOnly` never deletes, bumps or tags.

## 6. The command the lead runs (main checkout)

No Unity may have `E:\MobileGame` open, an Editor or a batch run (the wrapper refuses otherwise). One with another checkout open, as
`Run-UnityGate.ps1`'s light ones, is no hindrance since 2026-12-23.
First the new EditMode tests, then the build:

```powershell
cd E:\MobileGame
pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -Filter "Cryptforge.Tests.ReleaseBuildTests;Cryptforge.Tests.ReleaseBuildSettingsTests" -SkipApk
pwsh -File Tools/Build-Release.ps1
```

With no `CRYPTFORGE_*` variable set this makes `Builds/Release/Cryptforge-0.1.0-1-debugkey.aab` and its report, stamped
NOT FOR PLAY: that is the expected result until the owner's upload key exists. Then:

- `git status ProjectSettings` must be clean, and the report's Settings line must say *unchanged*;
- every check PASS; the alignment rows list libunity, libil2cpp, libmain, libswappywrapper and libc++_shared, as
  docs/59 section 2 measured on the APK;
- since 2026-12-05: the stamp reads *NOT FOR PLAY: debug key (...); placeholder package com.cryptforge.prototype*, the
  *upload-key package* row PASSes as the debug key's, and the Commit line names the commit the build started from with
  its modified tracked files (none, or `version.txt` after `-BumpVersion`), not the untracked ones; `last-build.txt`
  ends with the wrapper's rows (`commit`, `tracked_modified`, `tracked_modified_paths`, `unity_exit`);
- note the AAB's size beside the APK's 60,957,067 bytes of docs/23.

Expect the first release build to take longer than a prototype build: IL2CPP's Release configuration has its own cache,
and switching back to the development APK afterwards rebuilds the Development one. `-Clean` rebuilds everything when a
build looks stale. The Unity log is `Builds/Release/Cryptforge-<name>-<code>.unity.log`; exit 198 means the license
lapsed (docs/23). The checkout may sit under a path with spaces: the wrapper quotes Unity's arguments itself
(`ReleaseArguments.CommandLine`), as `Start-Process` quotes none (2026-12-05).

## 7. What the closed test still needs

From docs/59 sections 3 and 4, in the order they block the first upload:

1. **The permanent package name**, chosen with the owner, then `ReleaseSettings.DefaultPackageName` set to it and
   `ReleaseSettings.PermanentPackageChosen` to `true` in one commit (with the two values `ReleaseBuildTests` pins). Until
   then an upload-key build of the placeholder fails (section 1).
2. **The owner's Play Console account** (personal, verified on an Android 10+ phone) and the app created in it with that
   name.
3. **The upload key** (section 2) and a build with it: no NOT FOR PLAY stamp, every check PASS, versionCode bumped and
   committed.
4. **The Play Console forms:** store listing (Turkish first), content rating (IARC), data safety (the report's permissions
   and the SDK list), target audience, ads declaration, the privacy policy URL (the site is decided later, docs/59
   decision 4) and the reviewer's path to the reward offer (docs/59 item 6).
5. **The SDKs** (docs/59 item 5) when the owner's accounts exist: after each, a release build and its report again, for
   the 16 KB rows and the size.
6. **Native debug symbols:** Play Console warns when a bundle with native code has none, and a crash in the closed test is
   then hard to read. Unity 6 can produce them (`UnityEditor.Android.UserBuildSettings.DebugSymbols`, a `symbols.zip`
   to upload or symbols inside the bundle). **Since 2026-12-22** the plan asks for symbol tables inside the bundle, which Play
   strips from the download. The first build with it (2026-12-23) shows PASS on Check-Release's *native debug symbols* row: the
   tables of all five libraries are in.
7. **The name under the icon, and the icon,** once the owner has chosen them: `pwsh -File Tools/Set-AppIdentity.ps1 -Name Cryptforge
   -Icon` in the closed project, then `git diff`, a commit and a build. Tried on 2026-12-23 in a spare checkout: it changed the
   product name and the 18 Android icon entries of `ProjectSettings.asset` alone (the adaptive pair, the round and the plain one)
   and added `Assets/_Project/AppIcon/`; the APK built after it carries the label and all six densities of each icon.
8. **The closed track:** at least 12 testers opted in for 14 continuous days (docs/59 section 4); Play's pre-launch report
   runs on every upload and is worth reading.

**The owner's decision, not blocking the upload: a development build with an application id of its own** (2026-12-05).
The development APK and the release build share `com.cryptforge.prototype`, and the APK is always versionCode 1. After
the first bump, a release build on the phone blocks `adb install -r` of the APK (`INSTALL_FAILED_VERSION_DOWNGRADE`),
and an install from Play, signed with Google's key, cannot be replaced by the debug-signed APK nor stand beside it
(`INSTALL_FAILED_UPDATE_INCOMPATIBLE`). The way back is an uninstall, which wipes the phone's profile and telemetry: back
them up first (docs/23's runbook, step 3, and the warning in its step 4). A development id (for example
`com.cryptforge.prototype.dev`, set by the development build alone) would let both stay installed, each with its own
data folder - and then the runbook's `/sdcard/Android/data/...` paths and focus checks follow the development id. Until
the owner decides, nothing changes the id.

## The first run (2026-11-23, the lead, in the main checkout)

The command was `pwsh -File Tools/Build-Release.ps1`, run with no CRYPTFORGE_* variables set. It produced
`Builds/Release/Cryptforge-0.1.0-1-debugkey.aab`, stamped **NOT FOR PLAY: debug key**.

- **Size:** 57,309,047 bytes (54.7 MB); the base module, compressed, is 57,261,131 bytes, under the 200 MB limit.
- **Manifest:** com.cryptforge.prototype 0.1.0 (1), minSdk 26, targetSdk 36.
- **16 KB alignment:** every LOAD segment of the five arm64-v8a libraries is aligned to 0x4000 or more (libunity,
  libil2cpp, libmain, libswappywrapper, libc++_shared).
- **Signature:** `jarsigner -verify` reports "jar verified" (debug key).
- **Settings:** 14 changed and restored. ProjectSettings/ was unchanged on disk afterwards; `git status` was clean.
- **Time:** 975 s in Unity, the first IL2CPP release build.
- **Not run then:** bundletool's size and APK checks. Run on 2026-12-22 over the AAB of 2026-12-05 (section 5): valid, at most
  56.9 MB to download, 16 KB aligned in the split APKs.

## The run of 2026-12-23 (the lead, in the main checkout at 81c22841, no CRYPTFORGE_* variable)

- **Size:** 105,873,465 bytes; the base module 98,433,895 compressed; **at most 93.8 MB to download** (56.9 on 2026-12-05). The new megabytes are
  art: the four heroes, floors 4 and 5, the hordes of floors 2 and 3, the decor, the busts.
- **Every check passes** but the six that wait for a decision or a file: the key and the package, the name under the icon, the icon, the privacy
  policy's address, and the screenshots of both languages (docs/59 section 8).
- **New since the last run and fine:** the native libraries lie in the APKs as they are (docs/84 6.1), the Audio module, the symbol tables of all
  five libraries, no permission still.
- **Settings:** 16 changed and restored, ProjectSettings/ unchanged. **Time:** 247 s in Unity.
