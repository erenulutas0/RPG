# 114 - Google's rules, read again (2026-12-24)

LIST-6 task 83. A read-only check of `docs/59_RELEASE_PATH.md` sections 7 and 8 and all twelve files in `docs/store/`
(the repository at origin/main 1671b2da) against Google's official pages as they read on **2026-12-24**. Not legal advice.

**Labels.** Every rule carries one:

- **[G]** Google states it on the linked page (a claim by Google, read 2026-12-24).
- **[M]** measured or read from our own files today.
- **[R]** my reading or guess; Google does not say it.

Every link was read on 2026-12-24 unless the line says otherwise. Quotes are verbatim and one sentence or shorter. The
links are collected in "Sources" at the end.

Values marked "ProjectSettings" are origin/main's `ProjectSettings/ProjectSettings.asset` (1671b2da). No built AAB or APK was
found on disk, so nothing in a merged manifest was measured today.

## 1. What in docs/59 and docs/store is still right

| # | Claim in our docs | Where | Today | Label, source |
|---|---|---|---|---|
| 1 | A personal account opened after 13 Nov 2023 needs at least 12 testers opted in for 14 days in a row before it can ask for production | docs/59 §7; `closed-test-testers.md` | Right. "At least 12 testers must be opted in to your closed test continuously for the preceding 14 days." | [G] [testreq] |
| 2 | A tester who leaves starts again | `closed-test-testers.md` | Right. Testers who opt out before 14 days "do not count toward the requirement"; if one opts back in, "the 14 days must be consecutive" | [G] [testreq] |
| 3 | Apply on the Dashboard; the answer usually takes 7 days or less | docs/59 §7; `closed-test-forms.md` §6 | Right. "Review usually takes seven days or less, but can occasionally take longer." | [G] [testreq] |
| 4 | The application asks three groups of questions | `closed-test-forms.md` §6 | Right: "About your closed test", "About your app/game", "About your production readiness". Some questions are missing from our table: §2 item 5 | [G] [testreq] |
| 5 | The internal track takes up to 100 testers and needs no Data safety form | docs/59 §7 | Right. "An internal test can have up to 100 testers per app"; apps active only on internal testing "do not need to complete the Data safety form" | [G] [tracks], [ds] |
| 6 | The internal track does not count towards the 14 days | docs/59 §7 | Consistent: the requirement names a closed test, and no Google page says an internal test counts | [R] [testreq] |
| 7 | Data safety is required on closed, open and production tracks, even when nothing is collected; "collect" means sent off the phone | `closed-test-forms.md` §2; `data-safety-answers.md` | Right. "'Collect' means transmitting data from your app off a user's device." Also: "Even developers with apps that do not collect any user data must complete this form" | [G] [ds] |
| 8 | A privacy policy is needed even with nothing collected, linked in Play Console and inside the app; a public HTML page, not geofenced, not a PDF | `closed-test-forms.md` §1; README | Right. "Apps that do not access any personal and sensitive user data must still submit a privacy policy." The URL must be active, public and non-geofenced, "(no PDFs) and is non-editable" | [G] [ud] |
| 9 | The policy names the developer as the store shows it | README (placeholders) | Right, and a rule: the entity named in the store listing "must appear in the privacy policy" | [G] [ud] |
| 10 | The account deletion web link is required only of apps that let users create an account | `data-safety-answers.md` §1 | Right for us. Accounts "created and operated offline are not app accounts and do not fall within policy scope"; the game has no account of any kind | [G] [del]; [M] `closed-test-privacy-policy.md` |
| 11 | A content rating is required; Turkey is rated by PEGI; a new questionnaire is due when an answer changes; ads are not rated but must not be more mature than the app | `iarc-answers.md`; `closed-test-forms.md` §3 | Right. "All apps must have a content rating from the IARC to be on Google Play." Turkey is in the PEGI list. Ads "must not be significantly more mature in content than the primary content within the app itself." | [G] [cr], [crauth], [crq] |
| 12 | Target API 36 for new apps since 31 Aug 2026; our AAB targets 36 | docs/59 §7 | Right. From 31 Aug 2026 new apps and updates must "target Android 16 (API level 36) or higher". The extension (to 1 Nov 2026) has passed. Target 36 was measured by the lead on 2026-12-23, not again today | [G] [api], [apidev]; [M] docs/59 §7 |
| 13 | 64-bit, 16 KB pages: met | docs/59 §7 | Right. There is now an enforcement date: §3.4 | [G] [16kb] |
| 14 | Listing: name 30, short description 80, full description 4,000 characters; 2 to 8 phone screenshots; release notes 500 a language | docs/59 §7; `store-listing-*.md` | Right. "You can enter release notes using up to 500 Unicode characters per language." | [G] [list], [assets], [notes] |
| 15 | Play Console account: $25, ID, address, an Android 10+ phone to verify | docs/59 §8 step 5 | Right. The phone must be a "non-rooted physical Android mobile device that runs at least the Android 10 operating system". The Play help page does not state the fee; Google's verification FAQ calls it "Play's $25 registration fee" | [G] [device], [acct], [dvfaq] |
| 16 | A personal account that earns money shows its full address | docs/59 §1 decision 3; README | Right. "If you monetize on Google Play, Google displays your full address." More is public than our docs say: §2 item 7 | [G] [acct] |
| 17 | With `allowBackup` unset, Android backs the app's files up | README; `data-safety-answers.md` §5 | Right. "The default value is `true`." | [G] [ab] |
| 18 | The tester's link may not open at once | `closed-test-testers.md` | Right. The opt-in link appears only when the app's status is "Published"; for a first upload the link can take "several hours" | [G] [tracks] |

## 2. What changed, or what our docs get wrong

1. **The save does come back after a reinstall, while `allowBackup` is unset.** `reviewer-notes.md` §2.3 says "the save
   itself is local and does not come back". `privacy-policy-en.md` and `privacy-policy-tr.md` §2 say uninstalling "does
   the same" as "Delete my data". Android restores app data "whenever the app is installed, whether from the Play Store,
   during device setup ..., or by running `adb` install" [G] [ab]. This needs a backup to have run first (backup on, 24
   hours since the last one, phone idle, Wi-Fi) [G] [ab]. `closed-test-privacy-policy.md` already says the save "may come
   back"; the two later policies and the reviewer notes should say the same [R]. The lead's answer of 2026-11-19 in the
   README ("a new phone keeps the player's progress") holds only under the same conditions [R].
2. **"Delete my data" does not reach the copy in Google Drive at once.** "Only the most recent backup is stored." A new
   backup replaces the old one, and backups run at most once in 24 hours, when the phone is idle and on Wi-Fi [G] [ab].
   So after "Delete my data" the old save stays in the player's backup until the next backup run replaces it. A player
   who uninstalls before that run gets the deleted save back on the next install [R]. "We have no copy" is still true of
   us; the policy could add one sentence about the backup [R].
3. **Deleting the backup.** The closed-test policy says "You can delete the backup in your Google account's settings".
   Google's Android help says backups are managed in the Google Account dashboard, and that "Delete all data" removes all
   of the device's data; it does not describe deleting one app's data [G] [abhelp]. Safer wording: the player can manage
   or delete the phone's whole backup, not one game's [R].
4. **The README's backup plan is incomplete.** "The backup rules are not built yet ... they come with the store SDK."
   With minSdk 26, rules need two files: `android:fullBackupContent` for Android 8-11 and `android:dataExtractionRules` for
   Android 12 and later [G] [ab]. And on Android 12+, "On devices from some device manufacturers, specifying
   `android:allowBackup="false"` does disable backups to Google Drive, but doesn't disable D2D transfers for the app." [G]
   [a12]. Not wrong today; incomplete for later.
5. **The production-access form asks more than `closed-test-forms.md` §6 lists** [G] [testreq]:
   - about the test: how easy it was to recruit testers; whether testers used all the features; whether their use
     matched what you expect in production; a summary of the feedback and how it was collected;
   - about the game: the target audience; for games, what makes it unique; an estimated install range for the first year;
   - about readiness: what changed because of the test, and how you decided the game was ready.
   Answers are lost if you leave a page before "Next". Add the missing rows to the table [R].
6. **What counts as "opted in".** Google counts testers who stay "opted in continuously" and does not say they must
   install or play [G] [testreq]. But "insufficient tester engagement during the testing period" is one of the two reasons
   it gives for asking for more testing [G] [testreq]. So the testers' instructions (install, play on day one, stay 14 days)
   are the right reading [R]. How Google measures engagement is not published [R].
7. **More is public than the address.** "Google displays your legal name, your country (based on your legal address), and
   your developer email address on Google Play." [G] [acct] The README says the store's developer name "may be different".
   That is true ("Developer name (can differ from your legal name)"), but the legal name is shown as well [G] [acct].
   docs/59 §1 decision 3 names only the address.
8. **Screenshot size for recommendations.** For games, Google asks for at least three 9:16 portrait screenshots of at least
   1080 x 1920 px to be eligible for its screenshot-based recommendation formats [G] [assets]. The resolution of our eight
   screenshots was not measured today [R].
9. **Android backup and the Data safety "No".** `closed-test-forms.md` says the device backup "is between the player and
   Google". The Data safety page does not mention Auto Backup. Its nearest rule is that data a user uploads to their own
   Google Drive account, which the app never accesses, need not be declared [G] [ds]. Auto Backup is the same kind of
   thing, so "No" stays defensible [R]; Google does not say so in so many words.

## 3. What is new (not in our docs)

### 3.1 Android developer verification

- **What a Play developer does.** For identity, "no new action": the Play Console verification counts [G] [dvplay]. For
  the app, "when you create an app in the Google Play Console, Google Play automatically registers the package name and
  links it to your account" [G] [dvplay]. If another developer already uses the name, Play Console asks for another [G]
  [dvplay]. That bears on docs/59 §8 step 3 (the permanent package name) [R].
- **It is a Play Console rule now.** Under "Before submitting an app": "Register app package names in Play Console to
  comply with Android developer verification requirements." [G] [pcreq]. Announced in the policy update of 15 July 2026
  [G] [polupd].
- **Dates and regions.**
  - From 30 Sep 2026: users who install from participating stores, Google Play among them, in Brazil, Indonesia,
    Singapore and Thailand [G] [dv], [dvjun].
  - Google's post of 19 Nov 2026 says the "global rollout will begin in January 2027". The seven distributors include
    Google Play. Protections then reach "all countries" gradually "over several months" [G] [dv27].
  - Turkey's month is not published [R].
- **Devices.** It "will apply to all certified Android devices running Android 8 (API level 26) or higher" [G] [dvfaq].
  The game's minSdk is 26, so that is every phone it runs on [M] docs/59 §7.
- **Keys.** With Play App Signing, apps are claimed automatically [G] [dvfaq]. "If you lose your signing key you won't be
  able to register your packages." [G] [dvfaq]. That makes step 6 (the upload key and its two backups) weigh more [R].
- **Test installs.** Installs over `adb` are not affected [G] [dvfaq]. When the rollout reaches Turkey, an APK sent to a
  friend to sideload will need its package and key registered, or the "advanced flow" on the friend's phone [R from
  [dvfaq]].
- **Not needed.** "Limited distribution" accounts (up to 50 devices, no ID, no fee) [G] [dv27] are not needed for a Play
  release [R].

### 3.2 Target API: the next step

- Play's help page lists nothing after API 36 today [G] [api], [apidev].
- The policy: new apps and updates "MUST target an Android API level within one year" of the latest major release [G]
  [apipol].
- Android 17 (API 37) came out on 16 Jun 2026 [G] [a17].
- Google's Android blog (13 Feb 2026): new apps and updates "will be required to target API level 37" for Google Play,
  "in August 2027" [G] [a17lg]. The day is not published; 31 August is the yearly habit, not a promise [R].
- **What API 37 changes for a portrait game.** On large screens (smallest width 600 dp and over), Android 17 ignores
  `screenOrientation`, `resizeableActivity` and the aspect-ratio limits for apps targeting 37. But "Games (based on app
  category in Google Play) remain exempt." [G] [a17]. The earlier post names the `android:appCategory` flag for the same
  exemption [G] [a17lg].
- ProjectSettings has `AndroidIsGame: 1`, `useAndroidAppCategory: 1`, `androidAppCategory: 3` [M]. Whether the release
  manifest says `appCategory="game"` was not checked; no AAB was on disk [R].
- The planned Play category, Action, is a game category, which should be enough on its own [R].

### 3.3 Large screens and foldables: two new rules for games

Google Play's announcement of 18 Nov 2026 [G] [fold]:

- **April 2027:** "New games and updates are required to include dedicated foldable screenshots at submission". That
  means "at least 3 foldable screenshots" besides the phone screenshot, in the game's main orientation.
- **August 2027:** games must meet the baseline "Tier 3 (Ready)" level "to publish new and updates to games on Google Play".

The help page already lists foldable screenshots as optional, without the April date [G] [assets]:

- 3 to 8 screenshots, each side 960 to 3,840 px;
- for games, at least one 1:1 inner screen, one 4:3 or 3:4 inner screen, and one 16:10 or 10:16 outer screen.

Tier 3 for a portrait-only game [G] [tier3]:

- Portrait-only games "don't lock orientation on unfolded foldables and support rotating to landscape orientation".
- Full screen on 1:1 and 10:9 inner screens; on 4:3 foldables and 16:10 tablets the game rotates and "cleanly pillarboxes
  itself" without the system's compatibility mode.
- `android:resizeableActivity="true"`.
- Game state, touch alignment and audio kept across folding, unfolding, rotation and window resizing.
- Fully playable in a 50/50 split screen.
- Controls clear of cutouts and system bars.

Today [M]: ProjectSettings has `defaultScreenOrientation: 0` (portrait), `androidResizeableActivity: 1`,
`androidMinAspectRatio: 1`, `androidMaxAspectRatio: 2.4`. No file in `docs/` mentions foldables or large screens.

How much work this is was not checked [R]. If the production release comes after April 2027, the foldable screenshots
are needed for it. After August 2027, Tier 3 is needed for the release and every update [R from the dates].

### 3.4 16 KB pages: the enforcement date

"Starting February 1, 2027, if your app updates don't support 16 KB memory page sizes, you won't be able to release these
updates." [G] [16kb]. We already meet it [M] docs/59 §7. Re-check after each SDK, as docs/59 §2 already says.

### 3.5 Age signals

- Google's post of 29 Jul 2026 announced a "full global rollout to all users later this year" for the Play Age Signals
  API [G] [age].
- Google presents it as a tool developers choose to use [G] [age]. The overview says it also helps "meet your compliance
  obligation in different regulated regions" [G] [ageov].
- Whether a law in some market of the worldwide release obliges us to use it was not checked; that is for a lawyer [R].
- For the Turkish release, with a 13+ audience and no chat, I see no action [R].

### 3.6 `allowBackup`: what Android does with the saves (task item 7)

**Where the saves are.**

- `Application.persistentDataPath` "is resolved using android.content.Context.getExternalFilesDir" [G-Unity] [upath].
  `ProfileLocation.Resolve()` returns it [M].
- On Android, PlayerPrefs live in `/data/data/pkg-name/shared_prefs/pkg-name.v2.playerprefs.xml` [G-Unity] [uprefs].
- "Delete my data" (`DataEraser.Erase`) deletes the files, then the PlayerPrefs keys [M].

**What Auto Backup takes by default** [G] [ab]:

- shared preferences;
- files under `getFilesDir()` and `getDatabasePath()`;
- files under `getExternalFilesDir()`;
- never `getCacheDir()`, `getCodeCacheDir()` or `getNoBackupFilesDir()`.

So the backup holds the save, the arena save, the play log (about 768 KB at most, per the policy text), the lifetime
counters, the first-run file and the language and sound settings [R from [ab] and our paths].

**Who takes part.** Apps targeting Android 6.0 or higher "automatically participate", and `allowBackup` defaults to true
[G] [ab].

**Size.** "Every app can allocate up to 25 MB of backup data per app user." [G] [ab]. Over 25 MB the system "doesn't back
up data to the cloud" at all, until the data shrinks again [G] [ab]. Ours should be far under; the files were not
measured today [R].

**Where it is stored** [G] [ab]:

- in a private folder in the user's Google Drive, not counted against their quota;
- end-to-end encrypted on Android 9+ with the screen lock;
- only the latest backup is kept.

**When a backup runs** [G] [ab]:

- the user has backup on;
- 24 hours have passed since the last backup;
- the phone is idle and on Wi-Fi (unless the user allowed mobile data).

"In practice, these conditions occur roughly every night." A backup is uploaded only if the data changed, and an app in
the foreground is skipped.

**When a restore happens** [G] [ab]:

- on any install: from the Play Store, at device setup, or by `adb install`;
- "after the APK is installed but before the app is available to be launched by the user";
- on a new phone, the setup wizard asks which backup to restore from;
- without the wizard, a phone restores only from its own backups.

**Device-to-device transfer.** This is a separate channel. On Android 12+ it has its own rules, and `allowBackup="false"`
does not stop it on some manufacturers' phones [G] [a12].

**Google's view.** "Preserving this data and personalization for users when they upgrade to a new device or re-install
your app is an important part of ensuring a great user experience." [G] [bo]. It also lists "Files that have
device-specific identifiers" among the files typically excluded [G] [ab].

**What this means for the game** [R]:

- There is no cloud save, so Auto Backup is the only way progress survives a new phone or a reinstall.
- A reinstall brings the old save back if a backup ran before the uninstall. That includes a save the player had just
  deleted, if no backup ran in between (§2 item 2).
- Closed-test saves would follow testers into the production release if the package name stays the same. That can be
  wanted (testers keep their progress) or not (a save made under test balance). A restored older save loads like a save
  after an update.
- The lifetime counters come back too. A reinstall then is not a "first open", which will matter for GameAnalytics D1
  numbers later.
- A random install ID (the README's plan for deletion requests) would also come back. Google suggests excluding such
  device-specific IDs.

**Is restoring old saves likely wanted?** [R] For the save and the settings, probably yes: +9 gear, unlocked heroes and
floors are what a player expects to keep, and Google recommends it. For the play log, the counters, temporary files and
any future install ID or purchase cache, probably not. The owner decides.

**The options** (not decided here):

| Option | What it means | For the player | Cost and risk |
|---|---|---|---|
| A. Leave it unset (today) | Same as `allowBackup="true"`; everything in the folders above goes | Progress survives a new phone or a reinstall | The log and counters come back too; a deleted save can return (§2 item 2). `Tools/Check-Release.ps1` passes it [M]; the closed-test policy already describes it |
| B. Set `allowBackup="true"` and give rules | `fullBackupContent` (Android 8-11) and `dataExtractionRules` (12+). Include the save, the arena save and the PlayerPrefs file; leave out the log, the counters, later the purchase cache and install ID. Optionally `disableIfNoEncryptionCapabilities="true"`. Note: once an `<include>` is listed, "the system ... backs up only the files specified" [G] [ab]. Google also recommends setting the attribute explicitly [G] [ab] | Progress survives, without the noise | Two XML files and a custom manifest in the Unity build [R]; to be tested with Android's backup test tools ([abtest], not read today) |
| C. `allowBackup="false"` | Nothing goes to Drive. To stop device-to-device copies too, also exclude everything under `<device-transfer>` in `dataExtractionRules` [G] [a12] | A new phone or a reinstall starts from zero | The backup paragraph leaves both policies; `Check-Release.ps1` then warns "the privacy policy says it is on" [M] |
| D. A cloud save of our own | Outside this page | | Needs a server or a Google sign-in; brings back the account-deletion rules [R] |

## 4. What the owner has to do, and by when

| # | Action | By when | Link |
|---|---|---|---|
| 1 | Open the personal Play Console account. Legal name and address come from the payments profile. Verify the contact e-mail, phone and developer e-mail by one-time code, and the phone with the Play Console app on a non-rooted Android 10+ device. Fee $25. Your legal name, country and developer e-mail become public, and the full address once the game earns money | No Google deadline; before the first upload. The payment method check can take up to five days [G] | [acct], [device] |
| 2 | Choose the permanent package name, then create the app in Play Console; that registers the name for developer verification. If the name is taken, Play asks for another | Before the first upload. Best done before verification reaches Turkey: the global rollout starts January 2027, Turkey's month is not published | [dvplay], [dv27] |
| 3 | Make the upload key and its two backups; use Play App Signing | Before the first upload. A lost signing key means the package cannot be registered | [dvfaq] |
| 4 | Decide the Android backup: option A, B or C (§3.6) | Before the closed-test build is uploaded; testers' saves start going to Drive from their first night [R] | [ab], [a12] |
| 5 | Publish the policy page (the entity named as on the listing) and give the lead its address; approve the backup sentences of §2 items 1-3 | Before the closed track; the Data safety form needs the link | [ud], [ds] |
| 6 | App content: policy URL, Data safety ("No"), ads, target audience, content rating questionnaire | Before the closed-test release; an internal-only app needs no Data safety form | [ds], [crq] |
| 7 | Find 18-24 testers, publish the closed track, keep at least 12 opted in for 14 consecutive days | The opt-in link appears only once the release is "Published" | [testreq], [tracks] |
| 8 | Apply for production. Keep notes during the test: how hard recruiting was, which features testers used, the feedback summary, a first-year install estimate, what changed | After day 14; review "usually takes seven days or less" | [testreq] |
| 9 | After creating the app, check its status on Play Console's Android developer verification page | At app creation; before January 2027 if the app exists by then | [dvfaq] |
| 10 | Foldable screenshots: at least three (1:1 inner; 4:3 or 3:4 inner; 16:10 or 10:16 outer) | April 2027, for any new game or listing update | [fold], [assets] |
| 11 | Decide when the Tier 3 work is done: the portrait game rotates to landscape on foldables and tablets, pillarboxed, state kept | August 2027, for new games and every update | [tier3], [fold] |
| 12 | A build targeting API 37 | August 2027 (day not yet published) | [a17lg], [api] |
| 13 | Keep 16 KB alignment after each SDK goes in | 1 Feb 2027 for updates (already met) | [16kb] |

### Not verified

- Whether the Data safety form skips every later question after "No". That needs a signed-in Play Console.
- Turkey's month in the developer verification rollout.
- The exact day in August 2027 for API 37. Play's help page does not list the step yet.
- Whether the release manifest carries `appCategory="game"`. `androidAppCategory: 3` could not be mapped to a name, and
  no AAB was found.
- Our screenshots' resolution, and the total size of the save files.
- Whether a player can delete one app's Android backup, rather than the whole phone's.
- The IARC questionnaire's wording, which is only visible inside Play Console. No 2026 change to it was found.
- Whether any law in a worldwide market requires age signals.
- Not re-checked (outside this task): the Advertising ID declaration and the Play Billing Library version.

## Sources (all read 2026-12-24)

- `testreq`: <https://support.google.com/googleplay/android-developer/answer/14151465> (testing requirements for new personal accounts)
- `tracks`: <https://support.google.com/googleplay/android-developer/answer/9845334> (test tracks)
- `ds`: <https://support.google.com/googleplay/android-developer/answer/10787469> (Data safety)
- `ud`: <https://support.google.com/googleplay/android-developer/answer/10144311> (User Data policy)
- `del`: <https://support.google.com/googleplay/android-developer/answer/13327111> (account deletion)
- `cr`: <https://support.google.com/googleplay/android-developer/answer/9898843> (content ratings)
- `crq`: <https://support.google.com/googleplay/android-developer/answer/9859655> (rating questionnaire)
- `crauth`: <https://support.google.com/googleplay/android-developer/answer/188189> (rating authorities)
- `api`: <https://support.google.com/googleplay/android-developer/answer/11926878> (target API, Play help)
- `apidev`: <https://developer.android.com/google/play/requirements/target-sdk>
- `apipol`: <https://support.google.com/googleplay/android-developer/answer/16561298> (target API policy)
- `a17`: <https://developer.android.com/blog/posts/android-17-is-here> (16 Jun 2026)
- `a17lg`: <https://developer.android.com/blog/posts/prepare-your-app-for-the-resizability-and-orientation-changes-in-android-17> (13 Feb 2026)
- `16kb`: <https://developer.android.com/guide/practices/page-sizes>
- `list`: <https://support.google.com/googleplay/android-developer/answer/9859152> (store listing)
- `assets`: <https://support.google.com/googleplay/android-developer/answer/9866151> (preview assets)
- `notes`: <https://support.google.com/googleplay/android-developer/answer/9859348> (release notes)
- `acct`: <https://support.google.com/googleplay/android-developer/answer/13628312> (account information)
- `device`: <https://support.google.com/googleplay/android-developer/answer/14316361> (device verification)
- `pcreq`: <https://support.google.com/googleplay/android-developer/answer/10788890> (Play Console requirements)
- `polupd`: <https://support.google.com/googleplay/android-developer/answer/17134731> (policy update, 15 Jul 2026)
- `dv`: <https://developer.android.com/developer-verification>
- `dvplay`: <https://developer.android.com/developer-verification/guides/google-play-console>
- `dvfaq`: <https://developer.android.com/developer-verification/guides/faq>
- `dvjun`: <https://android-developers.googleblog.com/2026/06/android-developer-verification.html> (18 Jun 2026)
- `dv27`: <https://developer.android.com/blog/posts/android-developer-verification-2027> (19 Nov 2026)
- `fold`: <https://developer.android.com/blog/posts/elevating-game-quality-foldables-large-screens-google-play> (18 Nov 2026)
- `tier3`: <https://developer.android.com/games/large-screen/tier-3>
- `age`: <https://developer.android.com/blog/posts/delivering-safer-age-appropriate-experiences-on-google-play> (29 Jul 2026)
- `ageov`: <https://developer.android.com/google/play/age-signals/overview>
- `ab`: <https://developer.android.com/identity/data/autobackup>
- `bo`: <https://developer.android.com/guide/topics/data/backup>
- `a12`: <https://developer.android.com/about/versions/12/backup-restore>
- `abhelp`: <https://support.google.com/android/answer/2819582> (Android help: back up or restore data)
- `upath`: <https://docs.unity.com/en-us/engine/current/script-reference/unityengine/application/persistentdatapath>
- `uprefs`: <https://docs.unity.com/en-us/engine/current/script-reference/unityengine/playerprefs>
- `abtest`: <https://developer.android.com/guide/topics/data/testingbackup> (not read today)

[testreq]: https://support.google.com/googleplay/android-developer/answer/14151465
[tracks]: https://support.google.com/googleplay/android-developer/answer/9845334
[ds]: https://support.google.com/googleplay/android-developer/answer/10787469
[ud]: https://support.google.com/googleplay/android-developer/answer/10144311
[del]: https://support.google.com/googleplay/android-developer/answer/13327111
[cr]: https://support.google.com/googleplay/android-developer/answer/9898843
[crq]: https://support.google.com/googleplay/android-developer/answer/9859655
[crauth]: https://support.google.com/googleplay/android-developer/answer/188189
[api]: https://support.google.com/googleplay/android-developer/answer/11926878
[apidev]: https://developer.android.com/google/play/requirements/target-sdk
[apipol]: https://support.google.com/googleplay/android-developer/answer/16561298
[a17]: https://developer.android.com/blog/posts/android-17-is-here
[a17lg]: https://developer.android.com/blog/posts/prepare-your-app-for-the-resizability-and-orientation-changes-in-android-17
[16kb]: https://developer.android.com/guide/practices/page-sizes
[list]: https://support.google.com/googleplay/android-developer/answer/9859152
[assets]: https://support.google.com/googleplay/android-developer/answer/9866151
[notes]: https://support.google.com/googleplay/android-developer/answer/9859348
[acct]: https://support.google.com/googleplay/android-developer/answer/13628312
[device]: https://support.google.com/googleplay/android-developer/answer/14316361
[pcreq]: https://support.google.com/googleplay/android-developer/answer/10788890
[polupd]: https://support.google.com/googleplay/android-developer/answer/17134731
[dv]: https://developer.android.com/developer-verification
[dvplay]: https://developer.android.com/developer-verification/guides/google-play-console
[dvfaq]: https://developer.android.com/developer-verification/guides/faq
[dvjun]: https://android-developers.googleblog.com/2026/06/android-developer-verification.html
[dv27]: https://developer.android.com/blog/posts/android-developer-verification-2027
[fold]: https://developer.android.com/blog/posts/elevating-game-quality-foldables-large-screens-google-play
[tier3]: https://developer.android.com/games/large-screen/tier-3
[age]: https://developer.android.com/blog/posts/delivering-safer-age-appropriate-experiences-on-google-play
[ageov]: https://developer.android.com/google/play/age-signals/overview
[ab]: https://developer.android.com/identity/data/autobackup
[bo]: https://developer.android.com/guide/topics/data/backup
[a12]: https://developer.android.com/about/versions/12/backup-restore
[abhelp]: https://support.google.com/android/answer/2819582
[upath]: https://docs.unity.com/en-us/engine/current/script-reference/unityengine/application/persistentdatapath
[uprefs]: https://docs.unity.com/en-us/engine/current/script-reference/unityengine/playerprefs
[abtest]: https://developer.android.com/guide/topics/data/testingbackup

## Özet

1. docs/59 ve docs/store'daki Google kuralları büyük ölçüde hâlâ doğru: 12 test kullanıcısı, 14 gün kesintisiz katılım, üretim başvurusu (genelde 7 gün), hedef API 36, Veri güvenliği formu, gizlilik politikası, Türkiye için PEGI.
2. Yanlış olan bir şey var: Android yedeği açıkken oyun silinip yeniden kurulunca kayıt geri gelebilir. reviewer-notes ve büyük gizlilik politikaları "geri gelmez" diyor; düzeltilmeli.
3. "Verilerimi sil" Google Drive'daki yedeği hemen silmez; bir sonraki gece yedeğine kadar eski kayıt orada kalır.
4. Yeni: Android geliştirici doğrulaması Ocak 2027'de dünyaya yayılıyor. Play Console'da uygulamayı oluşturunca paket adı kendiliğinden kaydolur; imza anahtarını kaybetmemek şart.
5. Yeni: Nisan 2027'den itibaren oyunlar için en az 3 katlanabilir ekran görüntüsü gerekiyor. Ağustos 2027'den itibaren de "Tier 3" şartı var: dikey oyun, katlanabilir telefon ve tablette yan çevrilince düzgün kenar boşluğuyla dönmeli.
6. Ağustos 2027'de hedef API 37 (Google blogu söylüyor, günü henüz yok). 16 KB şartı 1 Şubat 2027'de başlıyor; bizde zaten tamam.
7. Kişisel hesapta yasal adın, ülken ve geliştirici e-postan herkese görünür; para kazanınca tam adresin de.
8. Yedek için seçenekler: olduğu gibi bırakmak, kurallarla yalnızca kaydı yedeklemek ya da tamamen kapatmak. Karar senin; kapalı test yüklenmeden önce verilmeli.
