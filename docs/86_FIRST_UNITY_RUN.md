# The first Unity run after 2026-12-22

**Done on 2026-12-23** on 4a57458d and ad64ef1e: sections 1 and 2 are history, every class of the table ran and passes (docs/HANDOFF_REPORTS.md has the
counts and what the first runs found). None of the doubts of section 2 came true: the grey icons, `willRenderCanvases` and the glyph checks all
work under `-nographics`. What section 3 asks of a phone is still to do, and most of section 4's switches are what players have now (docs/95,
`DevelopmentStart.Shipped`): "off" in the file takes each away again in a development build.

Unity's license lapsed on 2026-12-18, so nothing written on the night of 2026-12-22 (docs/73 section 9) has run in Unity or on a phone.
Two readers followed the code by hand instead: one the scene tests, one every change a player gets with no development switch. This
is what they found, in the order to use it. Paths in section 3 are under `Assets/_Project/Scripts/`.

## 1. Before anything

1. The owner renews the license in the Unity Hub.
2. Compile, then EditMode: `FoundrySimulationSceneValueTests`, `ReleaseBuildTests`, `DevelopmentSwitchTests`, `ProfileStoreTests`,
   `ProfileUnderFireTests`, `SoundImportTests` (it compiles only with the Audio module).
3. The scene tests of section 2, filtered, one class at a time until each has passed once.
4. The whole gate (`Tools/Run-UnityGate.ps1`, never yet run to its end), then the APK, then section 3 on the phone.

## 2. The scene tests nobody has run

"Would pass" means followed by hand through the code and the scene file. The batch window is taken to be landscape, probably 640x480
(no log read proves it): the canvases are then 1080 x 810 units at scale .593, and `ShortScreenFit` does nothing. Most of the doubts
come from that.

| # | Class | Verdict | Because |
|---|---|---|---|
| 1 | SettingsFlowTests | fixed by the lead after the reading | It stood on the batch window (778 units, the page needs 1300): now on 1080 x 1920. The page was fitted before the canvas scaler, as the resume offer was. Its raycasts move the button to the middle of the window first |
| 2 | AchievementFlowTests | fixed, one doubt | Doubt: a locked icon's grey twin goes through `Graphics.Blit` + `ReadPixels`. No older test does that under `-nographics`; if the null device logs an error there, TheResultsCardOpensThePage and AllSwitches fail. Then return null from `AchievementGreyIcons.Make` on `GraphicsDeviceType.Null` and skip the " Grey" asserts there. |
| 3 | AllSwitchesFlowTests | fixed | The longest and widest. The resume's own `[Climb]` log failed its last line; the result card was a line, not badges, on 810 units; sound.txt was missing from "all". Same doubt as 2. |
| 4 | ResumeOfferFlowTests | code fixed, two doubts | The fit ran before the canvas scaler. Doubts: does `Canvas.willRenderCanvases` fire under `-nographics` (`drawn > 0`), and the glyph check (`GetCharacterInfo`): no older test uses either. |
| 5 | HudClearFlowTests | hardened, one doubt | Tab sizes were read from a generator at window scale. Doubt: "whole label" checks at scale .593, where font sizes round to pixels. |
| 6 | SoundFlowTests | would pass, the newest tests not read | Its output is a stand-in, so the no-module warning is not logged. Read before docs/80 (j)'s tests were added |
| 7 | ArenaScreenSixHeroesTests | would pass | Seed 51 run through the real ladder code under the six heroes' table: rung 0 is a Bastion and is offered at its rating. Hints measured in Arial at 22: three lines at most in 290 units, both languages. Card rects have a gap of 1 unit or more. |
| 8 | TouchAreaFlowTests | hardened, would pass | The canvases are now updated before the raycasts. |
| 9 | FirstRunFlowTests | would pass | Hall cards have no kind label or size tag, so the word lists it compares are empty there and only the rects are compared. |
| 10 | ClimbCheckpointFlowTests, FoundryClimbResumeFlowTests | would pass | Load() neither begins nor clears the profile, so the start request stands. |
| 11 | BossBarkFlowTests, RewardOfferFlowTests, NewHeroesFlowTests, AnvilFlowTests | would pass | Same patterns as their older tests. |
| 12 | EditMode: DevelopmentSwitchTests, NewHeroKitTests, ProfileStoreTests, FoundrySimulationSceneValueTests | would pass | Script orders are -38 < -37 < 0 < 10..15 in the attributes; every CountersData field has an owner; the four hero assets hold the ids and art the test asks for. |

If the grey icons (rows 2 and 3) log an error under `-nographics`, run those two classes with a graphics device before changing them.

## 3. What a player gets with every switch off

A = meant to change for everybody, B = came along. Nothing else drawn, said, paid or rolled differs from a644a8ab; no scene, prefab,
ProjectSettings or Packages change.

| # | | Where | What a player or tester notices | One step on the phone | Verdict |
|---|---|---|---|---|---|
| 1 | A | `UI/TouchArea.cs`; rooms `UI/HudLayout.cs:47-68`; used in `UI/PauseView.cs:85`, `UI/AnvilView.cs:326,524,596,600`, `UI/MapChoiceView.cs:319,384`, `UI/RunResultView.Offer.cs:100,110`, `UI/Duel/ArenaScreen.cs:845,864,969,984`, `UI/Duel/DuelPlaybackView.cs:172,175` | A tap just outside a small button now counts. Nothing is drawn differently | On the map choice, tap a hair above or below the language toggle's plate: it switches. Then tap a hero card's top edge: the hero is chosen, not the toggle | Stays |
| 2 | A | `UI/ShortScreenFit.cs:17-56`, from `UI/PauseView.cs:86` (needs 1880), `UI/RelicForgeView.cs:190` and `UI/RunChoiceView.cs:144` (1760) | On a tablet or a 16:9 phone with a cutout, the pause, result, forge and card panels are drawn smaller. A phone with 1880 units of safe height or more is as before. The battle HUD is never touched | Reference phone: open pause, compare with an old capture: identical. The real check needs a tablet or a 16:9 device | Stays |
| 3 | A | `UI/AnvilView.cs:1155-1158` | While the hammer's result plate shows, the chance and the breakdown behind it are hidden, then come back | Forge one piece: no words show through the plate, and the chance returns after it | Stays |
| 4 | A | `Core/AltarService.cs:18` (10), `Core/PitEruptionService.cs:15` (11), `Core/BellService.cs:35` (12), `Core/AshTideService.cs:33` (13) | Only when two things land in the same frame: a kill goes to the weapon before the pit. As the simulation has always done | Not visible by eye. Unity test `FoundrySimulationSceneValueTests` (order table) | Stays |
| 5 | **B** | `Combat/ChestSpawner.cs:17` (14) | Same frame only: a pit's or a bell's blow lands before the chest heals, so a hero at the last drop of health can fall on a chest's edge. Before, the order between them was not fixed by the project. It also starts later in the load; `OnEnable` (`:93`) catches up with a wave that came first | Start a run: a chest stands in the first room. Then "Play again" on a deeper floor: a chest stands there too | Stays: it is the simulation's order, and `docs/80` d2 needs the whole order. Say five, not four |
| 6 | A | `Save/ProfileStore.cs:78-150` | After a kill in the middle of a save, the newest copy is moved into place at the next start, and a damaged main file is kept as `profile.json.unreadable`. JSON fields unchanged: an older build reads it | Play, kill the app from the recents list, open it: same gold | Stays |
| 7 | A | `Monetisation/FakeAdConsent.cs:44`, `Monetisation/Unity/MonetisationRuntime.cs:138,222`, `UI/PauseView.cs:121` | **Release build only:** no video button on the result, no "skip reward videos" in pause. Before, the button was there and always said "no video". A development build is unchanged | Release build: end a run, no offer row under the gold | Stays |
| 8 | A | `UI/Duel/ArenaScreen.cs:343` (rivals' looks) | Nothing without `arena-six.txt` | Open the arena: Vanguard and Ilya rivals look as before | Stays |
| 9 | **B** | `UI/HudLayout.cs` `ArenaLineStep` = 122 (was 120), `UI/Duel/ArenaScreen.cs:921` | Arena, build page: the second row of line chips is 2 units lower, the third 4 (about 1.5 dp). The heading below stays clear (last chip ends at 1156, heading at 1180) | Map choice > Arena > Edit build: three rows of chips, none touches the heading | Stays: the chips need it for the 117-unit touch floor. The file's comment said no player sees this layer; corrected (481fb526) |
| 10 | **B** | `Arena/ArenaSaveJson.cs:19-22,237,320-322,543` | Only on a damaged or edited arena save: ratings and counts are held to sane limits, and a rival filed under the wrong ladder is dropped | Open the arena twice, with a duel between: rating and rivals kept | Stays: format unchanged, no effect on a save the game wrote |
| 11 | **B** | `Editor/AndroidPrototypeBuild.cs:52`, `Editor/AndroidReleaseBuild.cs:117-122,251` | LZ4HC compression: the load should be a little shorter and the APK no larger. Release: symbols inside the bundle, a larger AAB to upload, not a larger download | Compare the APK's size with 90.5 MB and time a cold start | Stays (`docs/84` row 7, `docs/61`). Not built yet |
| 12 | **B** | `Resources/Sound`, `Resources/Achievements`, `Resources/Localisation/Strings.txt`, `Licences.txt` | About +1.4 MB of APK, see section 5 | APK size | Section 5 |
| 13 | **B** | The bank's ledger (`Economy/RunBank.cs:53,114`), read by `Analytics/RunTelemetry.cs:1399,1778,1788` | Nothing: `run_bank` amounts now come from the bank, and are equal on every climb that was not resumed. Measured: old and new class played side by side, 12,000 plays of three runs, every profile change in order and every banked amount the same | None needed | Stays |
| 14 | **B** | `Data/Abilities/*.asset` (six), `_tapHint` filled | Nothing: read only by the first-run guide and by skills 2 and 3 of the new heroes | None needed | Stays |
| 15 | **B** | `Save/SaveFence.cs` on every save and telemetry append; `UI/ShortScreenFit.cs:31` one compare a frame on three canvases; `Combat/BurnStatus.cs:29,69` a static event nobody hears; `Core/ClimbCheckpoints.cs:63` one reset at launch; `Economy/RunBank` one list entry a gate | Nothing. No allocation per frame was added | Frame-time probe, as usual | Stays |
| 16 | **B** | `Core/DevelopmentStart.cs` | **Development build only:** about a dozen more `File.Exists` at each scene load. A release build asks for none | None needed | Stays |

On the phone, with no switch files: rows 5, 1, 3, 9 and 6, in that order, about five minutes. On a release build: row 7, and the size.

**The day `Core/PrivacyPolicy.cs` gets its address, every player sees the link** in the pause overlay, today with a Turkish draft the
owner has not approved (`settings.privacy_policy`).

## 4. The switches

All pass through `DevelopmentStart.ReadFirstLine` / `Exists`, which answer "no file" at once in a release build, and without the file in
a development build. "off" and an empty file are off too.

| Switch | Guard |
|---|---|
| `first-run.txt` | `Core/CombatSetup.cs:262` |
| `resume.txt` | `Core/CombatSetup.cs:275` (the switch is older than tonight) |
| `achievements.txt` | `Core/CombatSetup.cs:454` |
| `sound.txt` | `Core/CombatSetup.cs:635` |
| `settings.txt` | `UI/PauseView.cs:105`, `UI/MapChoiceView.cs:313` |
| `hud-clear.txt` | `UI/RunHud.cs:157`, `UI/AnvilView.cs:271`, `UI/RelicForgeView.cs:186`, `UI/LoadoutBadgesView.cs:109`, `UI/FloorClockView.cs:93`, `UI/ScreenArtView.cs:231`, `UI/SkillToastView.cs:221` |
| `arena.txt` | `UI/Duel/ArenaDevelopmentEntry.cs:29` |

Nothing new loads a resource, subscribes, or runs at launch before its guard, except row 15. New enum values are at the end
(`CheckpointRead.Refused`); achievement save v3 and climb state v5 are written only with their switches.

## 5. What the unused files add to the APK

| What | In the repository | In the APK | How known |
|---|---|---|---|
| 82 WAV, 156 s | 10.25 MB | about 1.26 MB | 51 Vorbis files encoded here with ffmpeg at the import settings' quality: 1.07 MB (loops not resampled to 22 kHz, so an upper reading); 31 ADPCM: 0.19 MB reckoned |
| 7 icons | - | 0.11 MB (0.45 MB in memory when loaded) | encoded with Unity's astcenc, then LZ4HC |
| Strings + licences | +38 KB | 0.013 MB | LZ4HC |
| Code | about 9,300 lines | not known | needs a build |

Total about **1.4 MB on 90.5 (1.5 %)**. Also unknown until a build: the audio module is not in `Packages/manifest.json`, so what Unity does with
a WAV there, and whether `sound.txt` can play anything at all, is open (`docs/85` section 6 says the same).

**Decided on 2026-12-22 (docs/95):** none of the three folders is left out. The achievements and the four heroes go to players, the sounds follow
once the owner has listened to them on a phone.

## 6. The skill poses (branch `lead-n-char`, 2026-12-22 noon)

Every rendered hero has a pose of its own for skills 2 and 3 (`RenderedMotion.Skill2`, `Skill3`; the Vanguard's Shield Rush keeps its dash),
and the Bastion's skill 1 its own cast in place of Groundbreak's. **No switch:** the Vanguard's and Ilya's show in every build once the
branch is merged, so it is merged only after the owner has seen the pictures (`ArtDirection/2026-12-22/skill-poses/`).

- The first import: six new atlas pages, six changed sets; no shipped picture or `.meta` of a picture changed.
- EditMode: `RenderedCharacterArtTests`, `VanguardRenderedArtSetTests`, `CinderArcanistArtSetTests`, `RiftbladeArtSetTests`,
  `BastionArtSetTests`, `VoltwrightArtSetTests`, `BeaconkeeperArtSetTests`.
- PlayMode: `SkillPoseFlowTests` (new), then `VanguardRenderedAnimationTests`, `CinderArcanistAnimationTests`, `RiftbladeAnimationTests`,
  `RiftbladeFlowTests`, `NewHeroesFlowTests`, `NewHeroSkillsFlowTests`, `ArenaScreenTests`.
- On the phone: whether a pose that plants the feet slides under a walking hero; Orr's halo gone for 0.31 s beside the drawn line's
  0.25 s; Tess's coil, drawn into the pose, against the ring the game leaves on the floor.
- Memory, ASTC 4x4 (one hero loads at a time): Vanguard 5.75 to 6.50 MB, Ilya 4.20 to 5.76, Nix 2.80 to 3.94, Orr 3.87 to 5.00, Tess 3.38 to
  4.53, Sable 3.88 to 5.47.
