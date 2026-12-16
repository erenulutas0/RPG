# 80 - A review of the game's code (2026-12-15)

docs/73 task 34. The lead reviewed the server; this reviews the game, five parts, one section and one PR a part. It
looks for bugs a player would meet, not for style. Each finding has:
- the file and line;
- what the player would see;
- how sure it is;
- how it was checked.

Each finding was put to a refutation first (a guard elsewhere, a path that cannot happen), and what could not be supported
is left out. Fixes go only in files that `Tools/CombatChecks` compiles, each with a test that failed first
(`Tools/CombatChecks/CodeReviewTests.cs`).

## (a) Save, Economy, Progression, Monetisation

**Read fully:**
- **Save:** ProfileSaveData, ProfileMigration, ProfileStore, ProfileGearSave, ProfileSkillsSave, ProfileTiersSave,
  UnsavedProfile, ArenaSaveStore, ProfileLoadStatus, ProfileLocation.
- **Economy:** RunBank, RunLoot, RewardService, GroundDrops.
- **Progression:** Anvil, AnvilRule, AnvilTable, EfsunRule, GearCurrency, HeroStats, ModifiableStat, StatModifier,
  UpgradeStat, HeroStatsBinding, UpgradeService, ForgeService, RelicShop, HeroSkillUnlock, MapUnlock, CheckpointService,
  DescentStart, LootRule, DifficultyTier, GearStats, GearLoadout, ItemInstance, ItemDrop, OfferWeights, UpgradeOption,
  WeaponRoster, WeaponOption, RunChoices.
- **Monetisation:** RewardLedger, RewardLedgerStore, SmallSaveFile, RewardOfferRule, AdCounters,
  RewardOfferCoordinator, EntitlementService, EntitlementCache, IStoreEntitlements, FlatJson, MonetisationRuntime.
- **Cross-checked where the paths led:** Core/RunState, parts of PlayerProfile, ProfileGear.Restore, ProfileTiers,
  ProfileSkills.Restore, excerpts of CombatSetup and of RunResultView.Offer, EncounterController's death guards.

**Skimmed:** RunRandom (its streams and NextBelow), UpgradeRarity.

**Not read:**
- **Economy:** LootText.
- **Progression:** EvolutionRule, RelicRuntime, RelicOption, SharedWeaponPool, ProgressionLever, WeaponCard, GearText,
  GearStat, ItemTemplate, UpgradeOffer, ForgeOption, CheckpointOption, the small enums and records.
- **Monetisation:** the fakes and interfaces (IAdConsent, IRewardedVideo, FakeAdConsent, FakeRewardedVideo,
  FakeStoreEntitlements), MonetisationTelemetry, PlaySessionForwarder.

**The headline:** nothing found loses or doubles gold or items, credits a reward twice, or crashes on an old save, along
every path traced end to end. Four findings survived, all of low severity.

| # | Where | What the player sees | How sure | Done |
|---|---|---|---|---|
| 1 | Monetisation/EntitlementCache.cs: Load, Read, Save | After an older APK is installed over a newer one, a "skip reward videos" owner loses the skip until the store answers. Offline that can be the whole session. The newer build's cache file is moved to `.bak` by the first save and deleted by the second. `RewardLedgerStore`, `ArenaSaveStore` and `ProfileStore` all treat a newer file as read-only; this store did not. | Certain (the path traced Load → Read → Refresh → Persist → Write). The impact waits for the real store and a downgrade. | **Fixed.** As the reward ledger does: a newer build's copy makes the cache read-only for the session, and nothing is written. Test: `ANewerBuildsEntitlementCacheIsKeptWhole` (it failed: the file was moved). |
| 2 | Save/ProfileSaveData.cs:8-10, 66-91; ProfileStore.cs:327-388 | After a downgrade and an upgrade back, the skill 2/3 toast shows again, and the placed chain's record (a development switch) returns to 0. An older build of the same `saveVersion` 6 drops the fields added within 6, and its next save writes the file without them. | Certain. The comment says keeping version 6 was deliberate. | **Not changed.** A known trade-off with cosmetic or development-only impact. The fix would be a version bump for each added field, which is the lead's call. |
| 3 | Monetisation/RewardOfferCoordinator.cs:393-404 (`CreditAndResolve`) | Storage full: the ledger records the bonus as credited, but the gold deposit's profile save fails. The gold lives only in `UnsavedProfile`, in memory, so a kill before a later save loses it, and the offer is not shown again that run. The player is told the save failed (`ProfileNoticeView.TellSaveFailed`). | Possible. The header ("loses the bonus, never doubles it") accepts this for a crash; a full disk is a second way in. | **Not changed.** Losing the bonus rather than doubling it is the design's own choice. Task 33's full-disk cases cover the store. |
| 4 | Core/ProfileGear.cs:297-299, fed by Save/ProfileGearSave.cs:51-52; Progression/Anvil.cs:228-229 | With a damaged or hand-edited file whose pending reroll lines are all invalid, "keep new" wipes the piece's lines. The restore checked the raw array's length, not the repaired lines. | Possible, and only with a damaged file; a normal save always writes valid lines. | **Fixed.** A pending reroll stands only when it comes back whole (as many good lines as the piece holds); otherwise it is dropped and the piece keeps its own. Test: `ADamagedPendingRerollNeverWipesAPiecesLines` (it failed: a pending reroll with no lines stood). |

**Checked and ruled out**, so the next reviewer does not repeat them:
- **Gold.** The gate's and the run end's deposits do not overlap: `DepositUpTo` deposits only the difference, and an ended
  run takes no more gold.
- **Loot.** Materials and boosters are counted per kind, and `Settle` is idempotent. A boss's or an elite's loot cannot be
  paid twice: each death is reported once.
- **The Anvil.** It checks the cost, then spends, changes and saves in one step, and refuses to melt an equipped item.
- **The save.** The tmp/bak rotation, the revision order after recovery, and the migrations 1→6 (each sets its new
  fields) hold.
- **The reward offer.** A credit is once per run id, and run ids are unique across launches.
- **The purchase.** A query answered while a purchase is open, and a pending purchase, are both handled.
- **Upgrade cards.** The offer is closed before its effects are applied, and the stack caps hold.
- **The thresholds.** No off-by-one in the XP formula or the Anvil's tables.

## (b) Analytics and Localisation

Nothing here is a bug a player sees on screen. The four findings are what the owner would read wrong in the closed test's telemetry, and one
latent Turkish text bug. All four files are compiled by `Tools/CombatChecks`.

| # | Where | What would be seen | How sure | How checked | Fix |
|---|---|---|---|---|---|
| b1 | `Analytics/FileTelemetryStore.cs` `Append` (the rotation in a batch), with `TelemetryLog.Flush` | A batch that crosses the 256 KB rotation and fails at it (a full disk: the old file filled, the rename done, the new file's write refused) had its first lines on disk in `events.1.jsonl`; the log retried the whole batch, so those lines were written again in `events.jsonl`. DevicePull drops repeated (session, seq) pairs, so its pages were right; raw counts and any other reader counted them twice | Sure: reproduced | `AFailedRotationDoesNotWriteItsBatchTwice`: a folder where the rotated file must go makes the move fail; A was in both files | The store keeps the bytes of the last append that failed part-way; a retry that begins with them skips them |
| b2 | `FileTelemetryStore.cs` `Append` (seeks to the end and writes) | A power cut or a killed write leaves the file without its last newline; the next launch's `session_start` was glued to the fragment, the merged line did not parse, and that launch had no `session_start` (app version, platform, launch ordinal) | Possible on a phone (no fsync); the effect is sure | `ATornLastLineDoesNotSwallowTheNextLaunchsFirst` | Once a store, before its first append, a file that does not end with a newline gets one: the fragment stays a broken line of its own |
| b3 | `Analytics/TelemetryLog.cs` `Enqueue` (a full buffer drops the oldest line), `TelemetrySession.Start`, RunTelemetry's firsts | `first_open` (and `first_death`, `first_basma`) are saved as taken before their line reaches the disk. While writes fail (another process holds the file, a full disk) and 512 more lines come, the buffer dropped its oldest line: the install's only `first_open`, so its cohort line was gone for good | Possible; reproduced with a small buffer | `AFirstIsNotTheLineTheFullBufferDrops` | A first is enqueued as kept: a full buffer drops the oldest other line |
| b4 | `Localisation/LocTable.cs` `Unquote` | Any cell that began and ended with `"` was read as a spreadsheet's quoting, so a Turkish line `"Ateş" ve "Buz"` would show `Ateş" ve "Buz`. No row has that shape today; `LocalisationChecks` compares the English column with the code, so only a Turkish cell would slip | Sure that it would; latent today | `QuotesThatAreTheTextStay` (a spreadsheet's `"Altın ""bol"""` still reads `Altın "bol"`) | A cell is unquoted only when no single quote stands inside it |

**Not fixed, said plainly:** b3 still loses a first when the app is killed before any write of it succeeds, since the counter was saved as taken.
Writing the first again on the next launch would trade a lost line for a doubled one. That is the owner's choice, and LifetimeTelemetry's comment
says "written twice, never lost", which is not quite true.

**Looked at and left out, each refuted:**
- Culture formatting: every number goes through the invariant culture, and keys are checked by character range.
- Days and the Istanbul day: the client computes none; `t` is UTC.
- Sequence numbers across launches: each launch has a new session id.
- The device clock: documented until the Android boot clock is on.
- Consent: the files are local only.
- Growth: capped at 3 × 256 KB and 512 lines.
- Turkish endings after a number: no Turkish cell has an apostrophe suffix after a placeholder.
- Turkish casing: `Loc.UpperFor` / `LowerFor` handle İ and ı.
- A language switch, the BOM, a tab inside a cell: each is handled and tested.

**What was read.**
- In full: every file of `Analytics/` and `Localisation/` but RunTelemetry and the interfaces, including their `Unity/` folders.
- About 250 of RunTelemetry's 2,040 lines: its begin, tick, pause, end, death and anvil events.
- Not read: the interfaces, RunTelemetryContext, the rest of RunTelemetry, and the scene list. Whether lines are lost when the app is backgrounded
  outside a gameplay scene is not known.

## (c) Combat's rules

**No rule gives the player a wrong number on the phone.** The rules below were read end to end. They clamp, guard against re-entry and a
second death, and match the simulation:
- damage, armour, ward and guard, crits;
- splash, pulse, splinter and kill burst;
- burn, bleed, slow and heat;
- cooldowns, cards, tomes, overlevels and evolutions;
- relics, the Warden's slam, the pit and the altars.

The two findings are the class the repository already met (FloorDanger, the stamina budget). A float product cast to an int is rounded at
double precision by the Unity Editor's Mono, and at float precision by the phone's IL2CPP and by .NET. The Editor and the phone then
disagree on the same seed.

| # | Where | What would be seen | How sure | How checked | Fix |
|---|---|---|---|---|---|
| c1 | `Combat/HordeDirector.cs` `HordeRule.EffectiveTarget`, both overloads | The horde's target crowd one enemy apart between the Editor and the phone. Examples: the horde state at 7 kills in 10 spawns is 14 on the phone, 13 in the Editor; the boss room at 5 in 6 is 9 against 8. FloorDanger's own target had the cast; its boss branch returns this one | Likely: modelled float32 against double over kills and spawns 0-80 | `HordeDirectorTests` pins the phone's 14 and 9 | `(int)(float)(...)`, as FloorDanger |
| c2 | `Combat/WeaponRuntime.cs` `RollsCritical` | One Precision tome (0.04) gives a threshold of 400 on the phone and 399 in the Editor. A draw of exactly 399 crits on one and not the other. From then on the bleed, the splinter and the Riftblade's crit-gated features follow different strikes. 96 reachable crit sums differ this way | Likely: every sum of up to 8 picks computed both ways | `CombatStateTests.ACritChancesThresholdIsTheFloatsProduct` pins 400, 1200, 600 and 1100 | `CritThreshold(chance) => (int)(float)(chance * 10000)` |

**The tests cannot fail on .NET, and that is said plainly.** On .NET the product is already a float, so they pass before and after the
fix. They pin the phone's value, and in Unity's Editor they fail until the fix is in. Unity is not run here, so the lead's EditMode run is
the first time they fail-then-pass.

**What ships does not move.** On .NET and IL2CPP the cast is a no-op. The gate (docs/69 12.4) is byte-identical; see the PR.

**Looked at and left out, each refuted:**
- The simulation's burn tick without `isTick`: the Mirror guard filters by source, so the two behave alike.
- The bleed's wound: both sides use `BleedRule.WoundOf`.
- The Sigil's heat and the Bloom's bark: both sides use the same bodies.
- `FloorScaling.Gold`'s double rounding: the same on every platform, and no shipped modifier meets a .5 edge.
- The horde's experience shares: never at a .5 edge.
- Second Wind and a lethal hit: plausibly meant.
- `SetMaximum`'s comment against its trim: no caller lowers the maximum.
- Skills 2 and 3's gear cooldown: CombatSetup shortens them.
- The slam clock keeping a boss's tuning: re-tuned for each boss.
- Every card, tome, relic and weapon number checked against Strings.txt matches.

**What was read.**
- In full: the rules named above, ModifiableStat, StatModifier, UpgradeService, HeroStats, EvolutionRule, Overlevel, WeaponCard,
  RelicRuntime, ForgeService and RunState.
- Skimmed: FloorDanger, HordeDirector's rule part, GearStats, the Beaconkeeper's kit, Targeting, WardenSlamService, and the simulation's
  burn, bleed, Mirror, Bloom, Sigil, pit and slam paths.
- Not read:
  - the floors 3-5 rules: Astronomer, Choirmaster, Bell, Bell Thrall, Husher, Lens Stalker, Void Moth, Regent, Myrr, Thornling, Pollen;
  - HallSurge, Outworks beyond its casts, the open phase and open map, AshTide, Swarm;
  - PackMotion, the hero's stamina, dash and jump, Ember Mines, the Searing Lance;
  - the controllers.

## (d) Core's services: where the scene and the simulation could part ways

### d1. The new floors' rule clock ran ahead of the scene's (sure on the code; its size below)

**The scene.** The bell, the ash tide, the Husher's due time and the Astronomer's called tide step on the floor's horde clock
(`EncounterController.FloorClockSeconds`, the horde director's `Seconds`):
- `BellService.StepFrame` and `AshTideService.StepFrame` run only while `encounter.IsHordeActive`.
- That clock stands still in the Forge, the descent's delay, the walk out of the gate, an open choice and the boss's reveal.

**The simulation.** `DescentSimulation.NewFloors.cs` `StepNewFloor` added a step to `_ruleClock` on every frame but the run's end, death, a
choice and the reveal. So it also ran through the Forge, the descent and the walk out of the gate. It disagreed even with the simulation's own
horde clock, which does stop there.

**What follows.**
- On floors 4 and 5, which are entered by a descent and have a Forge, the simulation's bell tolled about one second early after the descent, and
  about two after the Forge. A whole 2 s warning window.
- The ash's last minute no longer met the gate.
- The bell could still toll and strike, and the ash drain, during the walk out of the gate.
- Every placed-floor reading of the bell and the ash (tolls, struck, taken, tides, the Husher's spawns, and the deaths they cause) describes a
  slightly harsher floor than the scene plays.

**Fix, behind a lever.** `FoundryLevers.RuleClockFollowsHorde`, off by default: with it, the rule clock steps only on the frames the horde's clock
steps. It is a lever, not a change of the default, because turning it on moves the six-stage climb's numbers (the gate's `six` reading). docs/73
6.1 says what ships must not move without the lead. The size, lever off against on, is in the PR.

**Tests** (`Tools/CombatChecks/CodeReviewCoreTests.cs`):
- `TheBellsClockIsTheHordesWithTheLever` failed before the guard: rule 16.02 s against horde 15.03 s at the Choir's first toll, the descent's
  second. It passes after: within three frames.
- The two frames left are the horde's clock stepping on a frame or two the rule does not. This is not chased further.
- `WithoutTheLeverTheRuleClockRunsAhead` pins today's default, so taking the lever is a decision someone sees.

### d2. Four services have no script order against the weapons (possible, low)

AltarService, PitEruptionService, BellService and AshTideService carry no `DefaultExecutionOrder`. They share order 0 with AttackController,
where Unity leaves the order open. The simulation always steps them after the weapons.

On a frame where a pit or bell kill and a weapon's strike meet, the scene may apply them the other way round. An altar's choice freezes time
only from the next frame, so strikes land either way.

`TheScenesScriptOrderIsTheSimulations` pins these against -40/-39/-38 only, and not Bell or AshTide at all. This is scene-only code, which
`Tools/CombatChecks` does not compile, so **not fixed**. Giving them an order after AttackController, and an EditMode pin, is the lead's.

### Looked at and left out, each refuted
- **The ash's floor length:** 0 reads as the horde's target in the scene and as endless in the simulation. Unreachable: the placed floors set
  180 s.
- **OpenMapPilot's `(int)(x * Unit + .5f)`:** constants only, folded at compile time, the same everywhere.
- **DevelopmentAutopilot's copies of the pilot's constants:** equal, and pinned in `FoundrySimulationSceneValueTests`.
- **Myrr's plant timing:** both clocks pass through the reveal, neither through a choice.
- **The checkpoint's order** (secure gold, leave, clear mines, descend), **the floor-clear sweep**, **the pit's, altar's and Warden's guards**,
  **the Regent's and Myrr's levers**: equal on both sides.

### What was read
- **In full:** AltarService, PitEruptionService, MirrorGuardService, GloamService, RunState, RunPause, RunSeeds, WardenSlamService, and the code
  of BellService, AshTideService and NewFloorEnemyService.
- **Skimmed:**
  - scene: CombatSetup, DevelopmentAutopilot, OpenMapPilot, EncounterController's Update and TickHorde;
  - simulation: Foundry's frame, descent, horde, Forge and gate, and the new floors' and their enemies' steps.
- **Not read:** the profile and gear services, the perf probes, the footwork rules, the Outworks pilot, and the simulation's hero, weapon,
  finale and open-map partials.

## (e) The UI: leaks over a scene reload, events never unsubscribed, work each frame, text not from the string table

**No leak, double action or untranslated text could be proven.** The UI is defensive throughout.

**Subscriptions.** Every `+=` on a static or long-lived event has its `-=` in the right callback: `Loc.Changed`,
`MonetisationRuntime.Changed`, the burn and bleed statuses, `Camera.onPreCull` / `onPostRender`, `SceneManager.sceneLoaded`.
- The `+=` and `-=` of all 162 files were compared by script, then each pair's method was checked.
- Where the subscribe is in Initialize and the unsubscribe only in OnDestroy, the view is added to an already active object.
- The `Profile.Changed` subscription in `AnvilView.Open` is guarded, so it does not stack.

**Scene-lifetime events** (RunState, encounters, profile, upgrades) die with the scene on `RestartRun`, and the views die with them.

**Every way out of a screen** checks an input delay and `interactable`, and `RestartRun` refuses a second call. The handlers checked:
- RunResultView: restart and forge;
- RelicForgeView: start;
- MapChoiceView: choose, arena, hero, tier;
- CatchUpAutoPickView: auto-pick;
- SkipVideosButton: tap;
- RunChoiceView: choice;
- PauseView: resume.

**Text written each frame** is rewritten only when its value changes.

**Every `.text =`** goes through `Loc` or a definition that wraps it.

| # | Where | What would be seen | How sure | Done |
|---|---|---|---|---|
| e1 | `UI/Duel/ArenaText.cs` `Speed`, called every frame from `DuelPlaybackView.Render` (line ~680) | Nothing on screen. Two small strings every frame of a duel replay (about 120 a second), so pressure on the garbage collector; the label itself was only rewritten on change | Sure (the call chain read) | **Fixed.** The few speeds' strings are built once. Test: `CodeReviewUiTests.TheSpeedLabelIsBuiltOnce` failed first ("the same speed, the same string") and checks a thousand calls allocate nothing |
| e2 | `UI/Arena/OpenMapView.cs:104-105, 192`, labels from `Art/OpenMapGreybox.cs` `LabelOf` (838-853) | Developer letters ("E", "S", "A1", "P'", "#" and others) beside the open map's markers, not from the string table | Possible: only when the greybox plan carries labels, which the `Build(map, stone.IsComplete, !objects)` flag may turn off on painted floors (not checked). The file calls itself a greybox | **Not changed:** scene code, not compiled by `Tools/CombatChecks`. Hide the labels outside development builds, or give the letters keys; that is the lead's |

**The lead's check of e2 (2026-12-17):** not seen by players. `OpenMapView` passes `stone.IsComplete` as `painted`, and labels are
planned only when `painted` is false. Floors 4 and 5 are the only shipped open maps, and both have all three textures in
`PlatformMaterials.asset` (`_choirStone`, `_observatoryStone`: ChoirPaving/Masonry/CopingV1 and ObservatoryPaving/Masonry/CopingV1, all
tracked). The letters show only on an open map without its stone, which today means `development/open-map.txt` on floors 1-3. Left as it is.

**Looked at and left out:**
- **Loadout badges keep the old language after a mid-run switch:** by design; `LanguageToggleView` says a scene's text follows on the next
  load.
- **The catch-up summary's ": ", ", " and " x":** punctuation only.
- **The Anvil's "-" for an empty line:** a symbol.
- **`HallPropsView` searching each frame while it has no setup:** every build path makes it under a setup.

**What was read.**
- In full: RunResultView, its offer part, PauseView, ProfileNoticeView, BossRevealView, FloorClockView, RevealSkip, LocalisedLabel.
- The subscription, handler and per-frame parts of: AnvilView, ArenaScreen, DuelPlaybackView, MapChoiceView, CombatEffectsView,
  CatchUpAutoPickView, DangerReadoutView, SkipVideosButton, LanguageToggleView, LoadoutBadgesView, RelicForgeView, HeroChoiceView,
  RunChoiceView, AbilityButtonView, BleedMarksView, BossBarkView, BossFeelView, OpenMapView, HallPropsView and FoundrySurface. Also a sweep
  of every `+=`, `-=`, `.text =`, Update body, `AddListener` and static field in the 162 files.
- Not read beyond those sweeps: the region scenery generators and the character animators.
