# 59 - The path to the Turkish release (plan, 2026-11-18)

The owner researched the release path for a Turkish individual developer: Play Console, tax, the ad network, the
first players and retention benchmarks. The report is `docs/research/2026-11-18_release_path_owner_report.md` (in
Turkish). This document records the decisions taken on it, what the build already meets, and the order of work.
Monetisation itself is docs/58; the arena's release order is docs/55 section 9.

**Where it stands today is section 7 (checked 2026-12-22); the steps and the owner's list are section 8.** Sections 1-6 are the plan
as it was made, with what has changed since noted in place.

## 1. Decisions (2026-11-18)

| # | Decision | By |
|---|---|---|
| 1 | **Turkish and English** at release. The game opens in the phone's language (Turkish when the system language is Turkish, English otherwise), and the language can be changed in the settings | owner |
| 2 | **GameAnalytics** measures retention (D1/D7/D30), sessions and the game's own events. The report's benchmark table comes from the same tool, so our cohorts compare directly | owner |
| 3 | The **personal Play Console account opens near the end**, when a release candidate exists. The owner knows that a personal account that earns money shows its full address on the store page | owner |
| 4 | The **developer site** (privacy policy, support, `app-ads.txt`) is decided later | owner |
| 5 | **AdMob alone** at first: one rewarded unit and Google's UMP consent. Mediation (LevelPlay, MAX) only after 2-4 weeks of our own Turkish numbers show a second network fills what AdMob misses | lead, from the report |

## 2. What the build already meets (measured 2026-11-18 on the APK of main 99f8d780)

| Requirement (Nov 2026) | Ours | Status |
|---|---|---|
| targetSdkVersion 36+ for new apps (from 31 Aug 2026) | target "automatic" = the highest installed, android-36; `aapt2` reads `targetSdkVersion:'36'`; compileSdk 36 | **met**; pin it to 36 explicitly in the release build so a missing SDK cannot lower it |
| ARM64, IL2CPP | IL2CPP, `arm64-v8a` only; minSdk 26 | **met** |
| 16 KB memory pages | every native library's LOAD segments align to 0x4000 (`llvm-readelf -lW`: libunity, libil2cpp, libmain, libswappywrapper, libc++_shared) | **met**; re-check on the release AAB and after each SDK is added |
| An AAB, a release (non-development) build, Play App Signing, an upload key | the prototype pipeline builds a development APK (`AndroidPrototypeBuild`, `buildAppBundle = false`) | **built** (docs/61); the first upload still needs the owner's key |
| Play Billing Library 8+ for new uploads | no IAP package yet | **at integration**: the Unity IAP version must bundle PBL 8+ |
| A permanent package name | `com.cryptforge.prototype` | **to choose with the owner** before the first upload; it can never change after |

## 3. Engineering work before the closed test

1. **Localisation, TR + EN** (decision 1):
   - a string table, a lookup, the system-language default and a settings toggle stored apart from the save;
   - every UI string moved into the table;
   - a Turkish glossary for the game's terms. Basma and efsun are already Turkish; the owner reviews the Turkish column;
   - font coverage for ş ğ ı İ ç ö ü;
   - **culture safety**: saves, telemetry and parsers use the invariant culture whatever the phone's locale (Turkish writes "1,5", and "i".ToUpper() gives "İ"); numbers shown to the player use the chosen language's format on purpose.
2. **Monetisation scaffolding** (docs/58 section 6): `IRewardedVideo`, `IStoreEntitlements` and a consent gate (`CanRequestAds`). Offline fakes stand in for each. Also the result-screen offer and save-before-video. Without consent the offer shows no button and counts no attempt (`NoConsent`), and a release build's fakes reward nothing until the SDKs come: no video fills, nothing is sold (docs/58 7.9, docs/61).
3. **The analytics seam:** an `IAnalytics` sink behind the existing telemetry. It keeps the local file log and later gains the GameAnalytics backend. The report's minimum events:
   - first open, run start and end, first death, first basma, the second run;
   - the reward offer, the player's choice and the reward credited;
   - purchases.
   Background trips to a video must not count as a new session.

   **Built** (docs/58 7.5 and 7.9, docs/10): `first_open` (and `session_start.launch_ordinal`), `run_start` / `run_end`,
   `first_death`, `first_basma`, and the second run as `run_start.lifetime_run` 2 - the install's lifetime counters in
   `telemetry/lifetime.development.json` or `lifetime.release.json` (each kind of build its own, docs/58 7.10), each first
   written once an install and on disk as its counter is; `reward_offer`, `reward_result` (one a run, `left` for an offer
   the app left open and never came back to) and `ad_counters`; `store_purchase`, a Pending purchase that cleared later
   included (`purchased_late`). A trip to a screen the game opens - the video, the store's purchase sheet - keeps the
   session (`SessionClock`), and every trip away is timed with the phone's sleep included: on Android's elapsedRealtime,
   which a change of the device's time does not move, else on the wall clock.
4. **The release build pipeline** (built, docs/61): AAB, release configuration, versionCode scheme, the upload keystore, a pinned target SDK, and the 16 KB and size checks (`bundletool get-size total`) in its report.
5. **SDK integration**, once the owner's accounts exist: the Google Mobile Ads Unity plugin with UMP, Unity IAP (PBL 8+), GameAnalytics. These are Packages changes, made then at the owner's request. Each is measured for size and checked for 16 KB.
6. **Store and policy texts**, drafted by the lead for the owner to publish:
   - the privacy policy (TR and EN, naming AdMob, Google UMP and GameAnalytics), with the KVKK disclosure kept apart from consent;
   - the data-safety answers from the real SDK list, and the IARC answers;
   - the store listing in Turkish. The screenshots show real vertical combat, then "your item never breaks", then the efsun choice. Note: the report's draft line says "one-handed", but the game is two-handed (docs/57 section 12).
   - the reviewer's path to the reward offer.

   **Drafted 2026-11-19 in `docs/store/`** (its README lists the placeholders the owner fills, the open legal
   questions and what the build must settle first).

## 4. The owner's tasks, in order (from the report's section 6, timed to "near the end")

| When | Task |
|---|---|
| A week before the release candidate | Recruit **18-24 testers** with different phones (friends and university clubs, Turkish developer forums, players of the genre) |
| At the release candidate | Open the **personal Play Console account**: $25, ID, address, then device verification on an Android 10+ phone. Choose the package name with the lead |
| Same week | Apply for the **GVK 20/B certificate** (Dijital Vergi Dairesi). Open or designate the dedicated bank account. Notify its IBAN to the tax office within a month |
| Before any real income | Set up the **Play payments profile** and the **AdMob publisher account**: bank, tax forms (W-8BEN if asked), identity and PIN steps. **Ask an SMMM whether AdMob's direct payments fall under 20/B**: the report found no official source that names AdMob, and asks for a written opinion if it matters |
| Closed test | The testers opt in. **At least 12 must stay opted in for 14 continuous days.** Keep a record of bugs found and fixed, because the production-access request asks for it |
| After 14 days | Request production access (usually 7 days or less), then submit the release; AdMob runs its own app review |

## 5. Soft-launch gates (the report's decision rules, adopted)

- **Trial targets** (ours, not genre averages):
  - D1 30-35 %, D7 10-12 %, D30 4-6 %;
  - sessions of 6-10 minutes, 2-4 sessions a day.
  - For reference, GameAnalytics' October 2026 medians: D1 20.8 %, D7 3.8 %, D30 0.9 %; the top quarter: 28.3 / 6.9 / 2.0 %.
- **The closed test (12-24 people) reads behaviour and bugs, not market fit.** One tester is 8.3 points.
- **The soft launch:** 300-500 new, voluntary first opens in Turkey, with friends, paid and organic traffic kept apart.
  - **D1 < 25 %:** fix the first minute, the controls, loading and the first death first.
  - **D1 ≥ 30 % but D7 < 8 %:** fix the first basma, the next item goal and the second session before adding anything.
  - **D7 ≥ 10 % and a mature D30 ≥ 4 %, in two cohorts:** widen the Turkish test.
- D30 is read only after a cohort's full 30 days. Retention is cohorted by first-open day on Europe/Istanbul days.

## 6. Order

1. **Now (game work):**
   - finish the tiers, the Regent and hero skills phases 1-4;
   - P0's local arena;
   - the monetisation scaffolding and the analytics seam;
   - localisation;
   - the V0.1 device row on the owner's S23.
2. **The release candidate:** the release pipeline, the policy and store drafts, and the owner's account steps (section 4).
3. **SDKs:** integrated and measured, then tested with test ads and license testers.
4. **The closed test:** at least 14 days. Then production access and the Turkish release.

Since 2026-12-22 the recommendation is step 4 before step 3 (section 7).

The report puts this at **4-7 weeks** from a playable release candidate, plus a month for the first D30.

## 7. How far the closed test is (checked 2026-12-22)

**Nothing in the code stops a closed test. What is left is a fresh build and the owner's own steps.**

**Decided by the owner on 2026-12-22 (docs/95): the first closed test runs without the ad, purchase and analytics SDKs.** The game is complete without them, the
forms shrink to "nothing collected", and none of the open legal questions (consent, transfers abroad, tax) has to be answered to start
the 14-day clock. The SDKs then go in on the same track, before production, with the second set of forms (docs/store/README.md).
The cost: this test gives no retention numbers, only what testers write and Play's own install and crash figures.

### What was checked

| Requirement | Today | How it is known |
|---|---|---|
| Target API 36 for new apps since 31 Aug 2026 ([source](https://support.google.com/googleplay/android-developer/answer/11926878)) | **met**: target 36, min 26 | the AAB's manifest |
| 64-bit, 16 KB pages ([source](https://developer.android.com/guide/practices/page-sizes)) | **met**: arm64-v8a only, five libraries aligned | `llvm-readelf`, `zipalign -P 16`, the bundle's config |
| App bundle, not debuggable, valid | **met** | `bundletool validate`; at most 93.8 MB to download of the 200 allowed (56.9 on 2026-12-05, before the four heroes and the floors' new art) |
| Signing without secrets in the repository | **met**; the key itself is the owner's | docs/61 sections 1-2 |
| versionCode scheme | **met**: a counter, tagged | docs/61 section 4 |
| Permissions | **none**, not even INTERNET | the AAB's manifest |
| Nothing leaves the phone | **true**: no network code, no SDK package | `ReleaseSurfaceTests`, and the missing permission |
| Development switches | **off in a release build**: every `development/*.txt` is read behind `DevelopmentStart`'s one gate; the render probe has its own | `ReleaseSurfaceTests`; `DevelopmentSwitchTests` (Unity) |
| Dead buttons | **fixed**: a release build showed a video offer and a purchase that could only fail | `RewardOfferTests`; `RewardOfferFlowTests` (Unity) |
| Privacy policy inside the app ([source](https://support.google.com/googleplay/android-developer/answer/10144311)) | **built, hidden** until the page exists: `PrivacyPolicy.PublishedUrl` is one line in `Scripts/Core/PrivacyPolicy.cs`; the link then shows on the Settings page, from the pause overlay and from the map screen | `ReleaseSurfaceTests`; `RewardOfferFlowTests` (Unity) |
| Crash reports | Play's Android vitals only. C# exceptions reach the phone's log, not us; native crashes get names from the symbol tables the build now asks for | docs/61 section 7 item 6 |
| First launch offline | nothing in the game needs a connection | the missing permission |
| Debug screens, log noise | none a player can open; the log gets warnings and errors on real faults | code read |
| Store texts | within limits, TR and EN | `Tools/Check-Release.ps1` |

Tests marked (Unity) have run since: the whole gate passed on 2026-12-23 (docs/HANDOFF_REPORTS.md). The AAB was built and measured again that
day from 81c22841, with the debug key: no check of the two scripts fails.

**In the way of an upload today** (`Tools/Check-Release.ps1` lists them as OPEN): the debug key and the placeholder package, the name
"Project Cryptforge" under the icon, Unity's default icon, no policy address, no screenshots.

### Google's rules for the test (read 2026-12-22)

- A personal account opened after 13 Nov 2023 needs at least 12 testers opted in for 14 days in a row before it may ask for production;
  the answer usually takes 7 days or less ([source](https://support.google.com/googleplay/android-developer/answer/14151465)).
- The internal track (up to 100 testers) needs no Data safety form and is the quickest first upload. It does not count towards the 14
  days ([tracks](https://support.google.com/googleplay/android-developer/answer/9845334),
  [Data safety](https://support.google.com/googleplay/android-developer/answer/10787469)).
- Listing: name 30, short 80, full 4,000 characters, 2 to 8 phone screenshots
  ([source](https://support.google.com/googleplay/android-developer/answer/9859152)); release notes 500 a language
  ([source](https://support.google.com/googleplay/android-developer/answer/9859348)).

## 8. The steps, and whose they are

| # | Step | State | Who | What is needed |
|---|---|---|---|---|
| 1 | Closed test without SDKs first | **decided: yes** (docs/95) | - | nothing |
| 2 | Unity licence | **renewed 2026-12-23**, valid to 2027-01-21 | - | the Hub renews it; docs/86 section 1 |
| 3 | Permanent package name | open | owner | one name; it can never change. Then the lead sets it (docs/61 section 7 item 1) |
| 4 | Name under the icon, and the icon | drafts ready | owner, then lead | "Cryptforge"? and the icon in `StoreListing/graphics/`? After the yes one command sets both, tried on a build (`Tools/Set-AppIdentity.ps1`, docs/61 section 7) |
| 5 | Play Console account | not open | owner | $25, ID, address, an Android 10+ phone to verify |
| 6 | Upload key and its backup | not made | owner | docs/61 section 2, about ten minutes |
| 7 | Privacy policy page | text ready; one command makes the page | owner | the developer name and a contact e-mail (both become public), then a web address for the page `Tools/Build-PrivacyPage.ps1` writes from `docs/store/closed-test-privacy-policy.md` |
| 8 | The policy's address in the game | one line | lead | step 7's address |
| 9 | Unity tests, then a signed AAB | pipeline ready, tried again on 2026-12-23 with the debug key (docs/61) | lead; the owner types the password | steps 2, 3, 4, 6, 8; then `Tools/Check-Release.ps1` |
| 10 | Screenshots, TR and EN | eight each, all from the real game since 2026-12-23; their order and words are approved (docs/95) | owner's look at the new pictures, then the lead copies them to `StoreListing/screenshots/` | - |
| 11 | Icon, feature graphic, store texts, `settings.privacy_policy` | drafts | owner | approval |
| 12 | Play Console forms | answers ready | owner | `docs/store/closed-test-forms.md` |
| 13 | 18-24 testers | not recruited | owner | their Gmail addresses; `docs/store/closed-test-testers.md` |
| 14 | Upload to the internal track, then the closed track | waits for 3-13 | owner | the AAB |
| 15 | 14 days, a fix list | waits | testers, lead, owner | at least 12 opted in throughout |
| 16 | SDKs, the second forms, the lawyer's and accountant's answers | not started | owner, then lead | accounts for AdMob and GameAnalytics; docs/store/README.md's questions |
| 17 | Production access, then the release | waits for 15, 16 | owner | the answers collected in 15 |

### Sahibin yapacakları, sırayla

1. ~~Karar ver: ilk kapalı test reklamsız, satın almasız ve ölçümsüz çıksın mı?~~ **Karar: evet** (22 Aralık).
2. ~~Unity'ye giriş yap ve lisansı yenile.~~ **Yapıldı** (23 Aralık); 21 Ocak 2027'ye kadar geçerli.
3. **Paket adını seç.** İlk yüklemeden sonra bir daha değişmez.
4. **Oyunun adını ve ikonunu onayla:** simgenin altında "Cryptforge" yazsın mı, `StoreListing/graphics/icon-512.png` olsun mu?
5. **Play Console'da kişisel hesap aç:** 25 dolar, kimlik, adres, telefonla doğrulama. Onay birkaç gün sürebilir, erken başla.
6. **Yükleme anahtarını oluştur ve iki yere yedekle** (docs/61 bölüm 2). Parolayı kimseye, bana da yazma.
7. **Gizlilik politikası sayfasını yayımla:** görünecek geliştirici adını ve iletişim e-postanı söyle, sayfayı hazır dosya olarak veririm (`Tools/Build-PrivacyPage.ps1`); sen internete koyar, adresini bana verirsin.
8. **18-24 test kullanıcısı bul,** Gmail adreslerini topla (davet metni: `docs/store/closed-test-testers.md`).
9. Ben sürümü derleyince **parolayı sen gir;** ekran görüntülerini, mağaza metinlerini ve özellik görselini onayla.
10. **Play Console formlarını doldur** (`docs/store/closed-test-forms.md`) ve AAB'yi yükle.
11. **14 gün boyunca en az 12 kişinin testte kaldığını izle,** gelen sorunları bana ilet.
12. Bu sırada reklam, satın alma ve ölçüm için **hukukçuya ve mali müşavire sor** (docs/store/README.md'deki sorular).

## 9. The settings page (built 2026-12-22; on for players since docs/95 decision 15)

Every player has it. The word "off" in `development/settings.txt` takes it away in the Editor and a development build, and the pause
overlay and the map choice are then as they were before it. One "Settings" button stands where the language toggle did on both, and the
toggle, the sound row, the skip and the policy's link are on its page alone.
Pictures, both languages: `ArtDirection/2026-12-22/settings-built/` (drawn from the code's numbers; Unity had no licence that night).

| Entry | On the page | Still open |
|---|---|---|
| Sound | the row of docs/85, only when the run has a `SoundStage` (`development/sound.txt`; the Audio module is in since docs/95 decision 19) | the owner hears the sounds on a phone, then `sound.txt` goes on for players |
| Language | one wide button, the same toggle | nothing |
| Skip reward videos | only where the store sells it, so not in a release build yet | the store's SDK |
| Privacy policy | only once `PrivacyPolicy.PublishedUrl` is filled | the published page (section 8 steps 7 and 8) |
| Credits and licences | a scrolled text, `Resources/Localisation/Licences.txt` | the list below |
| Delete my data | from the map choice; closed during a run, with the reason in one line over the button | an arena account, once one exists, must go too, and Play then asks for a web address that does the same |
| Version | `Application.version` at the foot | the commit: no build writes it into the player (it is only in `last-build.txt` and the APK's name), so the line cannot show it |

An entry the build does not have leaves no hole. The code: `SettingsView` (the page), `SettingsFlow` (what a press does), `SettingsLayout`
(where things stand), `SettingsText`, `PageShell` (the frame, shared with the achievements page).

**Delete my data.** Two presses on two buttons: the first opens a question whose yes stands in the middle of the screen, and "Keep my
data" stands exactly where the first press was. The yes is not under a finger until the page's delay is over, so a press begun too early
counts for nothing. The phone's back button never deletes.

- *What goes:* `SavedData` is the one list, fed by the stores' own constants: `profile.json` (and `.unreadable`), `climb-checkpoint.txt`,
  `achievements.json`, `first-run.json`, `arena.json`, `rewards.json`, `entitlements.json`, telemetry's three `events` files and three
  `lifetime` files, each saved one with its `.tmp` and `.bak`, and the PlayerPrefs keys of the language and the sound. By name, never by a
  wildcard or a folder: the development switches stay, and so does the empty `telemetry` folder.
- *A new store cannot be forgotten:* `SavedDataTests` reads the scripts and fails when one writes a file, or uses a PlayerPrefs key, that
  the list does not have.
- *Nothing comes back:* the old scene still holds the old game for a moment. `SaveFence` numbers the folder; a store made before the
  deletion writes nothing after it, and saves held in memory for a full disk are dropped. Then the scene loads as a first launch.
- *A file that cannot go:* the page says so and offers another try; the way out loads the scene.
- A bought skip comes back from the store, not from a file. Today's fake store keeps its purchases in `entitlements.json`, so in a
  development build a "bought" skip goes with the rest.

**Credits: what is listed, and why.** A library is listed when the editor's own notices (`Editor/Data/Resources/legal.txt`, 6000.0.65f1)
name it and the built `libunity.so` holds its code: FMOD, PhysX, Enlighten, FreeType, libvorbis, ogg, LZ4, rapidjson, Recast/Detour,
crunch, smol-v, TinyXML2, zlib, libpng. Read again on 2026-12-23 on the first build with the Audio module (`ad64ef1e`): the module brought
no new library with it, and Enlighten and smol-v, which the list of 2026-12-12 had missed, were added. The texts are copied from that file. The font is Liberation Sans under the SIL Open Font License 1.1, as
the font's own name table in the Android player's `unity default resources` says. The sounds are the game's own (docs/85), and `Assets/`
holds no font, plugin or third-party package.

**To be checked before release (no licence was found on this machine, so none is claimed in the game):**

1. The frame pacing library (`androidx.games:games-frame-pacing` 1.10.0): its package carries no licence text here.
2. In the player but not named by `legal.txt`: HarfBuzz, Mbed TLS (inside `unitytls`), ICU, SpookyHash, xxHash, and the IL2CPP
   runtime's bdwgc and libatomic_ops (`il2cpp/external`). Also `libc++_shared.so` from the NDK.
3. The PhysX and FMOD notices name terms of their own; whether Unity's licence covers them for a shipped game is Unity's to answer.
4. Whether Unity asks for more than this list in the game (its terms, a logo). The page names no people: the owner's decision (docs/95, 16).
5. The list again after an editor upgrade or an SDK: each changes what the player carries.
