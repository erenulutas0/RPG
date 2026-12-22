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
| b1 | `Analytics/FileTelemetryStore.cs` `Append` (the rotation in a batch), with `TelemetryLog.Flush` | A batch that crosses the 256 KB rotation and fails at it (a full disk: the old file filled, the rename done, the new file's write refused) had its first lines on disk in `events.1.jsonl`; the log retried the whole batch, so those lines were written again in `events.jsonl`. DevicePull drops repeated (session, seq) pairs, so its pages were right; raw counts and any other reader counted them twice | Sure: reproduced | `AFailedRotationDoesNotWriteItsBatchTwice`: a folder where the rotated file must go makes the move fail; A was in both files | The store keeps the bytes of the last append that failed part-way; a retry that begins with them skips them. **Replaced (2026-12-17, the long failure below):** the store says on the failure how many of the batch's first lines it wrote (`TelemetryAppendFailure`, in the exception's `Data`), and the log takes them off its buffer and counts them written; the store keeps nothing between appends. Tests `ALongFailureNeitherDropsNorRewritesWhatTheRotationWrote` and `ARetryThatCannotOpenTheFileDoesNotForgetWhatWasWritten` (both failed before) |
| b2 | `FileTelemetryStore.cs` `Append` (seeks to the end and writes) | A power cut or a killed write leaves the file without its last newline; the next launch's `session_start` was glued to the fragment, the merged line did not parse, and that launch had no `session_start` (app version, platform, launch ordinal) | Possible on a phone (no fsync); the effect is sure | `ATornLastLineDoesNotSwallowTheNextLaunchsFirst` | Once a store, before its first append, a file that does not end with a newline gets one: the fragment stays a broken line of its own |
| b3 | `Analytics/TelemetryLog.cs` `Enqueue` (a full buffer drops the oldest line), `TelemetrySession.Start`, RunTelemetry's firsts | `first_open` (and `first_death`, `first_basma`) are saved as taken before their line reaches the disk. While writes fail (another process holds the file, a full disk) and 512 more lines come, the buffer dropped its oldest line: the install's only `first_open`, so its cohort line was gone for good | Possible; reproduced with a small buffer | `AFirstIsNotTheLineTheFullBufferDrops` | A first is enqueued as kept: a full buffer drops the oldest other line |
| b4 | `Localisation/LocTable.cs` `Unquote` | Any cell that began and ended with `"` was read as a spreadsheet's quoting, so a Turkish line `"Ateş" ve "Buz"` would show `Ateş" ve "Buz`. No row has that shape today; `LocalisationChecks` compares the English column with the code, so only a Turkish cell would slip | Sure that it would; latent today | `QuotesThatAreTheTextStay` (a spreadsheet's `"Altın ""bol"""` still reads `Altın "bol"`) | A cell is unquoted only when no single quote stands inside it |

**b1's edge, said plainly (task 46):** the skip holds only while the retried batch still begins with the bytes the failed append wrote.
Between the two the log keeps taking lines, and a failure stops only the count trigger (`FlushIfDue` retries every 10 s, and the scene's own
flushes still come). If the disk stays full long enough for 512 lines to wait, `Enqueue` drops the oldest line that is not a first: the
batch's first line, which is already on disk. The retry then no longer starts with the kept bytes, `Append` forgets them, and the rest of
that prefix is written a second time once the disk has room. The dropped line is also counted in `Dropped` (and `telemetry_dropped`) though
it is in `events.1.jsonl`. The same happens when a retry fails in `Open` before its first write: the kept bytes were forgotten just before.
So b1 is fixed for a short failure, not for a long one; DevicePull still drops the repeated (session, seq) pairs. Not changed.
**Fixed (2026-12-17):** the lines already on disk leave the log's buffer at the failure itself, so no later overflow can drop
them and no later retry can carry them, however long the disk stays full and whatever fails next (`Open` included). Tests
`ALongFailureNeitherDropsNorRewritesWhatTheRotationWrote` (a buffer of three drops A and writes C twice before the fix) and
`ARetryThatCannotOpenTheFileDoesNotForgetWhatWasWritten` (A written twice before), in `Tools/CombatChecks`.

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

**Taken (docs/73 task 49, 2026-12-17):** the lever is on by default. The six-stage readings before and after are docs/71 section 18.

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

**Fixed 2026-12-22 (docs/73 task 69; the Unity tests not run, the editor was down).** The rest of the simulation's frame after the
strikes has a place of its own in the scene, in `DescentSimulation.Foundry`'s `Frame` order:

| Simulation | Scene | Order |
|---|---|---|
| HeroAttacks, TickSkills, EnemyAttacks, TickBurns, TickBleeds | AttackController, AbilityController, BurnStatus, BleedStatus | 0 |
| StepAltars | AltarService | 10 |
| StepPit | PitEruptionService | 11 |
| StepNewFloor: StepBell or StepAsh, never both on a floor | BellService, AshTideService | 12, 13 |
| StepChest | ChestSpawner | 14 |
| Pilot | DevelopmentAutopilot | 15 |

- **ChestSpawner and DevelopmentAutopilot moved with them.** At 0 they would now always run before the pit, the bell and the ash, the
  reverse of the simulation: a chest would mend a hero whom the same frame's blow fells first in the simulation. The chest's Awake and
  OnEnable also follow the default scripts' now; its OnEnable already caught up with a first wave that spawned before it.
- **`TheScenesScriptOrderIsTheSimulations`** pins the whole row, and NewFloorEnemyService (-37) after the Blooms.
- **Looked at and left at 0:** AbilityController, BurnStatus, BleedStatus and SlowStatus against the weapons. The simulation ticks the
  skills between the hero's and the enemies' strikes, which one AttackController order cannot say, and a status is added in the middle
  of a frame: whether a later order would tick it in the frame it was added (the simulation does not: `BurnFresh`, `BleedFresh`) has to
  be read in the editor first. RunTelemetryBridge stays at 0: it only reads the encounter's clock, which ran at -50.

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
| e2 | `UI/Arena/OpenMapView.cs:74-75, 104-105`, labels from `Art/OpenMapGreybox.cs` `PlanMarkers` (825-826) and `LabelOf` | Developer letters ("E", "S", "A1", "P'", "#" and others) beside the open map's markers, not from the string table | **Not seen by players** (downgraded 2026-12-17, task 46): `Build(map, stone.IsComplete, !objects)` passes `stone.IsComplete` as `painted`, and a label is planned only `if (!painted)`. The letters show only when `stone.IsComplete` is false; the lead's check below says when that is | **Left as it is.** Scene code, not compiled by `Tools/CombatChecks`. Should an open map ever ship without its stone, hide the labels outside development builds or give the letters keys |

**The lead's check of e2 (2026-12-17):** not seen by players. `OpenMapView` passes `stone.IsComplete` as `painted`, and labels are
planned only when `painted` is false. Floors 4 and 5 are the only built open maps (behind `development/floors-4-5.txt`, not shipped), and both have all three textures in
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

## (f) A second UI review: the screens one by one (docs/73 task 54, 2026-12-17)

**Sahibe özet:** Ekranlar tek tek, baştan sona okundu. Oyuncunun gerçekten görebileceği tek şey: duraklatmada "Devam"a çift
dokunulursa ikinci dokunuş alttaki 2. yetenek ya da zıplama düğmesine düşüyor ve yeteneği boşa harcatıyor. Geri kalanlar yalnız
geliştirme anahtarlarının (arena.txt, resume.txt) ya da henüz kapalı öğelerin arkasında (stamina yazısı "HAREKET" kutusuna
sığmıyor). Hiçbiri `Tools/CombatChecks`'in derlediği bir dosyada değil; kod değişmedi, düzeltmeler lead'e önerildi.
**2026-12-17:** f1'i lead düzeltti; f2-f5 de düzeltildi, her biri bir PlayMode testiyle (tablonun Done sütunu). f6'ya
oyuncu ulaşamıyor: boyut 17 kaldı, test yok (bdd6a168). Bölüm (b)'deki
b1'in uzun arıza durumu da kapandı.

Section (e) swept every file for subscriptions and handlers. This one reads the screens one by one:
- the forge and its tabs (the relics, the skills, the Anvil, Efsun and the Bag);
- the map choice;
- the run's HUD: the loadout badges, the skill buttons, the floor clock, the danger readout;
- the result screen and its offer;
- the arena's pages;
- the settings (the pause overlay's language toggle and skip entry);
- the pause.

Each screen was put to the same four questions:
1. Does anything outlive a scene reload?
2. What does a second tap do, in the same frame or as the screen closes?
3. What happens when the screen opens during a pause or over another screen?
4. Does any Turkish text overflow?

The fifth question was a resumed climb (docs/75 sections 11-12).

Taps are placed on the 1080-wide canvas (1080×1920, width matched), measured from the bottom of the safe area. Every finding
was refuted first, and what is below survived.

| # | Where | What would be seen | How sure | Done |
|---|---|---|---|---|
| f1 | `UI/PauseView.cs:163-169` (Resume), with `:96` (the overlay hidden in the tap's own frame); `UI/AbilityButtonView.cs:39-40, 94-104, 260`; `UI/JumpButtonView.cs:26, 171`; `Gameplay.unity` "Resume Button" (:2248) | **A double tap on Resume spends a skill or jumps.** Resume spans x 64-1016, y 300-560. Under its right part stand three things: skill 2 (x 814-990, y 341-517), the top of skill 3 (x 598-774, y 300-336), and, on the open-map floors, the jump button (about x 655-805, y 340-490). Resume closes the overlay at once, and nothing holds the HUD's input after it. The second tap therefore fires skill 2 (a dash in the stick's last heading, the slow or the glyph) or jumps, because the jump acts on pointer down. `AbilityController.TryUse` and `TryJump` check neither the pause nor a delay. Both canvases anchor these to the bottom of the same safe area, so every phone shape meets it. **Less often, the same thing** happens after the lowest card of a level-up on a 16:9 screen. A three-card offer stacks its third card at y 407-597, and picking a card closes the panel in the tap's frame | Sure on the geometry and on the missing guard. Likely for a player who double taps | **Fixed by the lead (2026-12-17):** for `CombatSetup.ThawHoldSeconds` (0.3 s) after the run thaws (a pause resumed, a choice closed), skill taps and jump presses are dropped; test `SkillButtonsFlowTests.TheTapAfterResumeDoesNotSpendASkill` |
| f2 | `UI/DangerReadoutView.cs:69, 86-89` (the first `Refresh` in `Initialize`), made in `UI/RunHud.cs:157` | **Resume only** (`development/resume.txt`). A climb resumed after an evolution or an altar has `HeroStats.Difficulty` above 1. As the floor loads, its danger readout swells once (0.6 s, ember to flare), as if the danger had just risen. On a fresh run the first `Refresh` reads 0, and nothing pulses. docs/75 section 11's "nothing is celebrated" covers HeroFeelView and RunFeedbackView, not this view | Sure (the code read). Cosmetic | **Fixed (2026-12-17):** `Initialize`'s first reading (`Show(false)`) sets `_shownPercent` and the text without arming the pulse; a later rise still swells. PlayMode test `DangerReadoutTests.TheDangerAFloorLoadsWithDoesNotSwell` |
| f3 | `UI/Duel/ArenaDevelopmentEntry.cs:64-80` | **Development only** (`development/arena.txt`). The entry opens the arena a frame after every gameplay load, including loads with no map choice holding the run: the reload after another hero, tier or language on floor 1; a resumed climb; a gate arrival; a start floor. There the run has begun, and `ArenaScreen` neither pauses nor freezes, so the horde fights the hero unseen under the arena's backdrop | Likely | **Fixed (2026-12-17):** `OnSceneLoaded` and `OpenNextFrame` both require `setup.IsChoosingMap`. PlayMode test `MapChoiceArenaEntryTests.TheDevelopmentEntryOpensNothingOverAStartedRun` |
| f4 | `ArenaDevelopmentEntry.cs:79` (`ArenaScreen.Open(setup, null, arena)`), with `UI/MapChoiceView.cs:385-396` | **Development only.** This path passes no close callback, so `MapChoiceView.OnArenaClosed` never restarts the panel's input delay. The arena's Close sits over the map choice's Arena button, so a double tap on Close opens the arena again. A slightly different spot reaches another map-choice control | Likely | **Fixed (2026-12-17), the first way:** the entry opens through `MapChoiceView.OpenArenaOver(mode)`, the Arena button's open without its input delay, so `OnArenaClosed` is wired. PlayMode test `MapChoiceArenaEntryTests.TheDevelopmentEntrysArenaClosesLikeTheButtons` |
| f5 | `Gameplay.unity` "Movement Label" (:9073), bound in `UI/HeroStaminaView.cs:55` to `hud.stamina_label` | **Turkish, latent.** "HAREKET" measures 106 px in a 94×28 box (22 bold, no best fit, wrap and truncate). The word breaks, and its tail is cut. English "MOVE" is 65 px. Today the bar and its word are hidden: `HeroStamina.CurrentRulesEnabled` is false, and `ArtHudFlowTests` pins the label's absence | Sure on the measure (Arial's widths, the built-in font's) | **Fixed (2026-12-17), in code:** `HeroStaminaView.FitWord` turns best fit on as the view binds the word, from the authored 22 down to 16 (the scene unchanged, English at 22; "HAREKET" fits at about 19, 92 units). PlayMode test `TurkishScreensTests.TheStaminaWordFitsItsBoxInTurkish` (it also pins the finding on the authored box) |
| f6 | `UI/HeroChoiceView.cs:93-98, 164`, `prototype.hero_choice_format` (`{0}\n<size=20>{1}</size>`) | **Turkish, development roster only.** The forge's hero chooser shows the first locked hero's unlock hint at a fixed `<size=20>`. Bastion's Turkish hint wraps to five lines in the box of about 213×124. That is about 136 px even at the smallest size, so the last line is cut. In English it takes three lines. The shipped roster's locked hero, the Cinder Arcanist, fits in both languages | Likely. Whether best fit scales a `<size>` tag needs Unity | **Size 17 kept (the lead, 2026-12-17); not reachable today:** the chooser names a hint only for a hero that cannot be played (`HeroChoiceView` and `IsHeroPlayable`), and a development build opens every hero (`DevelopmentStart.AllHeroesOpen`) while a release build has no Bastion. Its PlayMode test could not be built and was dropped; check it when a locked hero with a long Turkish hint ships |

**Looked at and left out, each refuted:**
- **A pause over another screen.**
  - `CanPause` is false while a choice is open, before the run (the map choice and the arena over it) and after the end.
    Leaving the app goes through `TryPause` too.
  - The canvases stand in this order, from the bottom: HUD 0, choice 10, result and forge 20, pause 30, Anvil 90, map
    choice 100, arena 110. The notice is at 120 and does not take taps.
  - A pause tapped in the frame a choice opens can leave both open. The overlay then stands above the choice, and either
    can be closed first.
- **`Time.timeScale`.** Only CombatSetup writes it: `ApplyPause`, `RestartRun` and `OnDestroy`. A run that ends with a choice
  open leaves 0 under the result screen and the forge. Everything there runs on unscaled time: the delays, the offer, the
  Anvil's hold-to-strike and the moment's fade.
- **Taps as a screen closes.**
  - **The result screen's Forge, double tapped.** It lies over the forge's skills card (y 390-514 against 403-620). The
    forge's 0.25 s delay holds it, and the card only opens the Skills tab.
  - **The Anvil's Forge tab, double tapped.** It lands on the forge's status line and headers.
  - **The map choice's Foundry card, double tapped.** It lands on the open floor: a step of the hero at most.
  - **The map choice's language toggle.** It lies over the HUD's pause button, but the toggle does not close the panel, and
    the button is hidden while the run awaits its start.
- **Every forge, Anvil, Efsun, Bag and Skills control is gated:** by `Ready()`, by `interactable`, or by `Profile.Changed`
  re-arming the forge's delay. `HeroChoiceView.Cycle` has no delay of its own, but its button is in the forge's
  `SetInteractable`.
- **The result's offer.** `RedrawOffer` may re-enable the ways out while the forge is open, but they lie under the forge
  panel's full-screen raycast target.
- **Lifetimes.** Each screen's subscriptions were read again, and each is removed: MapChoiceView, AnvilView, HeroChoiceView,
  RunHud, FloorClockView, DangerReadoutView, RelicForgeView and the offer.
  - The arena: `ArenaScreen.Current` is cleared, and `sceneLoaded` is removed before it is added.
  - Nothing on these screens is asynchronous.
- **A resumed climb.** `FinishResume` is the last step of `Awake`, and these all read the run after it:
  - RunHud and the XP bar, LoadoutBadgesView, FloorClockView and PauseView, in `Start`;
  - skills 2 and 3's buttons, made in the slot-1 button's `Update` from the restored runtimes.

  The tome badges' order is known (docs/75 section 12). A restore that fails in `FinishResume` reloads from `Awake`, and the
  views' `Start` then run once on a half-restored scene before the reload. Development only, and not chased.
- **A language switch mid-run.** The HUD follows: RunHud, the floor clock, the danger readout, the altar's line (read each
  frame) and every `LocalisedLabel`. The loadout badges' abbreviations do not, by design (section (e)). RunChoiceView's cards
  do not listen, but no choice can be open while the overlay's toggle is reachable.
- **Turkish that shrinks but fits:**
  - the Anvil's "Yetenekler" tab (36 to 28);
  - the floor clock's "Kapının açılmasına 1:23" (44 to about 35);
  - the duel's round banner (96 to 58; English 78);
  - the tier "Su Verilmiş" (36 to 34).

  Every other label on these screens fits in both languages.
- **Three-line weapon descriptions cut in a three-card offer** (RunChoiceView's restack: the Gravity Anvil, the Ember Mines,
  the Searing Lance): English too, and those weapons are docs/70's research only.
- **The gate arrival reads raw touches:** a development start, and skipping it on a pause is meant.

**What was read.**
- **In full:** PauseView, RunPause, LanguageToggleView, MapChoiceView, RunHud, LoadoutBadgesView, AbilityButtonView,
  FloorClockView, DangerReadoutView, RunResultView and its offer, RelicForgeView, HeroChoiceView, JumpButtonView and
  GateArrivalView.
- **In part:**
  - AnvilView: its open, close and build, every handler, `Update` and `OnDestroy`, and the Skills page (not the painters or
    the page layouts);
  - RunChoiceView: show, lay out and choose;
  - CombatSetup: `StartOnMap`, `BeginRun`, the pause, `RestartRun` and `FinishResume`.
- **The arena, in full:** ArenaScreen, ArenaUi, ArenaText, DuelPlaybackView, DuelPlayback, ArenaDevelopmentEntry, DuelFigure,
  DuelLaneBackdrop, ArenaSaveStore and LocalisedLabel. ArenaLadder and ProfileNoticeView were skimmed.
- **The Turkish fit:**
  - every Text in `Gameplay.unity`, and every Text these screens build in code;
  - each element's longest tr and en, from `Resources/Localisation/Strings.txt`;
  - measured with Arial's advance widths, the built-in LegacyRuntime font's, word-wrapped with best fit at 1080×1920.
- **docs/75 sections 11 and 12.** Section 12 was read from the lead's 0bb45525; this branch ends at 11. Read through
  section 12; 13-14 came later and were not read.
- **Not read beyond their pause checks:** SkillToastView, CatchUpAutoPickView (section (e) read it), BossRevealView,
  BossBarkView, OutworksView and OpenMapObjectivesView.

**For the lead to check in Unity:**
- **f1, by hand.** With skill 2 forged, pause, then double tap Resume on its right half. On floor 4 or 5, do the same over
  the jump button.
- **f6.** Check whether best fit scales a `<size>` tag: the Bastion line in Turkish, with the development roster. The fix (17)
  does not depend on it. **Later:** f6 was dropped (bdd6a168: not reachable, size 17 kept), so
  `RelicForgeFlowTests.TheChoosersLockedHintFitsItsBoxInTurkish` was never added and does not exist.

## (g) The achievements, the first-run guidance and the UI branches together (docs/73 task 63 c, 2026-12-22)

**Sahibe özet:** O gece yazılan başarımlar, ilk oyun rehberi ve arayüz işleri, hepsi anahtarların arkasında, bir arada okundu. Bulunan
dört hatanın üçü aynı yerdeydi: yarıda kesilip devam edilen bir tırmanışta "hiç sandık açmadan" gibi bir başarım haksız yere
verilebiliyor ya da hak edildiği hâlde verilmiyordu. Dördüncüsü: belleği dolu bir telefona ilk kez kuran oyuncuya harita ve
kahraman seçimi hiç açılmıyordu. Dördü de düzeltildi. Hiçbiri Unity'de çalıştırılmadı (lisans kapalı).

Unity was down: the pure tests ran, the scene's tests were only compiled.

| # | Where | What would be seen | How sure | Done |
|---|---|---|---|---|
| g1 | `AchievementEngine.KeepRun`, `ResumeRun` | **A false grant.** A climb the achievements joined on its way (the switch turned on mid-climb, `achievements.json` lost) is not judged on "none of X". Its next gate kept its counters like any other's, so a second kill and resume took it for seen whole, and `ach_found_not_bought` or `ach_the_unpaid_debt` could be granted over a chest or an altar never told | Sure | **Fixed:** the gate keeps that the run is partial. `AchievementSaveTests.ARunJoinedOnItsWayStaysSoOverTheNextGate` |
| g2 | `ResumeRun` (`_kept.Count > 0`) | **A refused grant.** With every other run counter's achievement earned and no chest opened, a gate keeps no counter at all. The resumed climb then read as unknown, and the one still owed was refused | Sure | **Fixed:** the floor is kept beside the counters, so an empty set is a set. `AGateWithNothingCountedIsStillKnown` |
| g3 | `ResumeRun`; `CombatSetup.OnCheckpointChosen` | **Both, by files a gate apart.** The counters and the checkpoint are two files, written one after the other. A kill between them, a damaged checkpoint read from its backup, or one write that failed sets a gate's counters under another gate's floor: that floor's altars are counted twice (`ach_double_or_nothing`), or a chest between the two gates is forgotten | Sure of the rule; rare | **Fixed:** counters kept at another gate are not taken, and the run is partial. `TheCountersOfALaterGateAreNotTaken`, `TheCountersOfAnEarlierGateAreNotTaken` |
| g4 | `CombatSetup.Awake`, `FirstRunStore` | **A new install on a full phone** never gets the map choice: neither the profile nor `first-run.json` can be written, so every reload reads "new" again, skips the choice and repeats the hints | Sure (read) | **Fixed:** `ProfileStore.IsFirstLaunch` is false once a save of this session failed. EditMode test `ProfileStoreTests.AFullPhonesSecondLoadIsNoFirstLaunch`, not run |
| g5 | `CombatSetup.BeginRun` | A resume whose telemetry section fails to restore still began the achievements on the scene about to be loaded again; the floor's entry was counted | Sure; harmless today | **Fixed:** not begun. No test |

**Left as it is, for the lead or the owner:**
- ~~**The first run's first second** shows the "First Footstep" notice at the top while the hint at the bottom asks the player to walk.
  They do not overlap, but it is two things to read at once.~~ Done later that night: the notice waits for the hint (15 s at the
  most) and a hint for the notice. `AchievementLiveTests.ANoticeGivesWayToANewPlayersHint`
- ~~**A boss's last words** (`BossBarkView`, over the HUD) can cover the notice of its fall when it dies high on the screen. Both are
  gone in three seconds.~~ Done: the notice waits while a boss speaks (1.8 s)
- **`FirstRunRecord` writes its file as a hint is shown or learned**, in the fight and flushed: a handful of writes once in a
  profile's life, meant so by its author. Worth a look in the frame probe.
- **A refused checkpoint is told only over the map choice.** With `first-run.txt` "new 1" on a played phone the choice is skipped,
  and so is the word. Development only.

**Looked at and left out, each refuted:**
- **The run's end.** The service subscribes before the scene's own reactions, so the last kill and the last floor count before the
  run ends on them. A swarm walked out of ends as a victory and is not counted as a gate's extract. Nothing is told after the end.
- **The boss's harm.** A blow a ward or a guard takes whole raises no `Damaged`, so the live scene and the telemetry agree.
- **A bleed or a burn over a pooled body's next life.** `EncounterController.RemoveBody` takes both off, and the shelf looks again.
- **The notice** waits out the reveal, stands still in a pause or a choice (it runs on the run's time), clears at the end, and hangs
  under the clock with and without a boss's bar. The guidance's hint and the forged skill's toast hold each other.
- **The page.** 34 of the 45 told belong to the shipped heroes and the general list; it counts only heroes that can be played.
- **`achievements.json`:** damaged, newer, older, missing and unwritable each read as their comments say, and what could not be
  written is held over a reload.
- **The risk line** says what `RunBank` does: a gate secures the gold and the loot, a death takes half of what came after it, items
  stay, an extract risks nothing.
- **The first result's pointer** names a step only on the same conditions the Forge and the Anvil check.
- **The result with everything on it:** 1,370 units, the offer's 180, the card's 306 and 48 between them come to 1,904 of 1,920; on
  1,760 the card is one line of 106 and fits.
- **The Forge's header beside the plate, under `hud-clear.txt`:** at 34 bold the Turkish line ends at 558, the English at 462, and the
  plate begins at 590 (Arial's widths, on paper).

**The new test:** `AllSwitchesFlowTests` turns the five switches on for one new player: floor 1 through its gate, a death on floor 2, the
result, the Forge and the page, once straight through and once killed at the gate and resumed. Compiled, not run: run it first
when Unity is back.

## (h) The faster simulation, the rule clock and the arena under attack (docs/73 task 63 b and d, 2026-12-22)

The lead's own work of 2026-12-16/17 that nobody else had read: task 48's broad phase, task 49's rule clock, the arena's
rules v4, the log codec's version 3 and the local ladder. Fixes here move no pin and no default. A defect whose fix would
move one is left open, with an `[Explicit]` test that fails until it is taken.

| # | Finding | Evidence | State |
|---|---|---|---|
| h1 | The simulation's rule clock (the bell, the ash) loses a frame at every level-up: the horde's clock has moved when the choice opens, and the rule skips that frame. The scene's bell reads the clock and does not. | Seeds 1-12, careful and clumsy, floor 4: about 7 frames behind on average, 8 at most (0.13 s of the bell's 16 s); floor 5 none. What it does to the climb's clears was not measured. `CodeReviewSpeedTests.TheRuleClockStepsOnTheFrameAChoiceOpens` | **Fixed behind a lever**, `RuleClockToTheFrame`, off: it moves the six-stage climb's readings (docs/71 section 18, docs/82), the lead's to take. With it off nothing moves: the default batch (10 seeds, 4 floors) and the six-stage climb (144 climbs) match the base byte for byte but for the date and the timings. |
| h2 | A changed arena save could break the arena. A fight count or a rating near an int's end threw in the ladder; wins and the revision counted on into the negatives; a text of open brackets overflowed the stack, which no catch holds. | `CodeReviewArenaTests.AnExtremeNumberInTheSaveStillPlays`, `ADeepTextIsRefused`: four and one failed first. Low: the file's own check already refuses a changed copy (task 33), so this needs a file without one. | **Fixed** in `ArenaSaveJson`: ratings within a million, counts within 500 million, 64 deep. An honest save reads to the letter. |
| h3 | A rival whose stored build is the other arena's was offered, and its fight threw. | `ARivalOfTheOtherArenaHoldsNoPlace`, failed first | **Fixed**: it holds no place, as a rival with no build. |
| h4 | **The lane's Bleed is not the game's.** Docs/74 section 2 says "the same", and in the game a pooled bleed keeps its clock (`BleedState.Wound`). `DuelCore.Wound` sets it back at every wound, so quick crits put the payments off: 921 of 1,082 came late. | `APooledBleedKeepsItsClock` (explicit). With the clock kept, a careful or bold Nix with Daggers wins 56.4 % for 41.8 % (v3, 1,680 matches) and 56.5 % for 41.0 % (v4, 5,280). | **Fixed** in v3 and v4 the same night (docs/74 section 14): the pooled clock is kept, Nix is calibrated again and both tables are pinned again. |
| h5 | A strike turned away (Phase Dash, Mirror Riposte) still lights Ember Memory's stack: it is lit as the strike is queued. Since task 41 a turned blow neither pins, nor dazes, nor slows in v4. | `ATurnedStrikeLightsNoEmber` (explicit): 101 of 114 ticks. Worth 0.4 points to Ilya in v4. | **Fixed** in v3 and v4: the stack rides on the blow (`Blow.Ember`) and lights where it lands. |
| h6 | **The open offers' cards miss three lines.** The power index is damage times health; the lane also reads burn damage, ability cooldown and move speed. | `TheOffersCardCountsEveryLineTheLaneReads` (explicit): a Vanguard whose +0 gear holds only those three lines wins 66.8 % where the cards say 44.1 % (1,200 fights); Ilya 84.0 %. The table is version 2, the one the phone plays. | **Fixed in a new table, version 5** (`ArenaRules.FullIndex`, docs/55 10.10), which nothing asks for yet; version 2 stands bit for bit. Measured there: only two lines matter, cooldown for the Vanguard and burn for Ilya; move speed is worth nothing. |
| h7 | The "why" gives shorter cooldowns too little for the six heroes: `DuelCredits` takes their share of the two shipped heroes' skills only. | Read; words only, never in a fingerprint | **Open**, low |

**Attacked and held.**
- **The broad phase is exact.** `TheBroadPhaseIsExactUnderAttack` puts fifteen million queries to it and to the full test, and
  none differs: ends on every edge of every box, moved by the margin, by the offsets it decides at and by a few ulps; points;
  lines along an edge; corners; the channel open and shut; ends far out; NaN, infinities and denormals; every margin. It
  runs in seconds.
  - The test can see: with `BroadRelief` set wrong by 1e-5 past the edge it finds 14,000 differences a part, and the older
    `FoundryMapTests.TheBroadPhaseNeverChangesAnAnswer` finds none.
  - Outside the tests, twenty million more gave the same answers against the code from before task 48, and against a copy in
    doubles, which stands in for the Editor's wide arithmetic.
- **The bell under slow frames and holds.** `TheBellTollsAndReadsAlikeHoweverTheFramesFall`: 300 cuttings of the time, frames up
  to the engine's 0.3333 s. The tolls fall within a frame of their time and each walker is read once a toll.
- **The codec.** `Server/tests/ReviewEventLogTests` cuts a log at every byte, flips every bit and gives it every version byte: a
  refusal, or the same events, never another duel or another exception. A log is far under the 20,000 events (3,586 at most).
- **Replays.** Every match of a wide batch in v2, v3 and v4, ranked and open, replayed from its log to the same winner, health
  and places. The arena holds no float at all, so Mono and .NET cannot round apart. The side a fighter stands on gives
  nothing (v2: 7,974 to 8,008; v3: 15,911 to 16,062; v4 was not counted).
- **The queue of blows** holds 16 and takes 12 at most. **A save across the six-hero switch** holds (docs/74 section 12).

**Notes, no defect.** The save's comment says a fight kept in the history can be re-run; the player's own build is not kept, so
only its record can be read. A player can keep a weak past hero at their own rating and beat it for rating: the ladder is
local and pays nothing.

**What was read.** In full: FoundryMap, BellService, all of Scripts/Arena, ArenaSaveStore, EventLogCodec, BleedRule and the
simulation's new floors. In part: AshTideService, EncounterController's update, ArenaScreen. Nothing here was run in Unity.

## (i) The saved progress and the resumed climb under attack (docs/73 task 63 a, 2026-12-22)

**Sahibe özet:** Oyunun ilerlemeyi kaydetme biçimi ve yarıda kalan tırmanışa dönüş, başka bir gözle kırılmaya çalışıldı. Altı hata
bulundu, altısı da düzeltildi. Bugünkü oyuncuyu ilgilendiren tek bir tanesiydi: kayıt dosyası bozulmuş ve son kayıt yarıda kesilmişken,
oyun açılışta sağlam yedeği de siliyordu; bir hasar daha olsa bütün ilerleme giderdi. Ötekiler `resume.txt` anahtarının arkasında:
en önemlisi, eski bir kayıtla devam edilip bitirilen bir tırmanışın kazancı ikinci kez ödenebiliyordu. Hiçbiri Unity'de
çalıştırılmadı (lisans kapalı); kurallar ve dosyalar saf testlerle denendi.

The code of `bdc4097a..2b7a002e`, read in full. Unity was down: the pure tests ran, the scene's were compiled. The tests are
`ResumeUnderFireTests` unless said otherwise, and each fails without its fix.

| # | Finding | Evidence | State |
|---|---|---|---|
| i1 | **A kill inside the resume lost heroes for good.** Over a profile older than its checkpoint, the bank's deposits were saved first and the heroes and the depth given last, only to a profile with a lower revision. Those saves had raised it: killed between, the next launch gave nothing. | `AKillAsTheResumeBanksWhatTheFileLostLosesNothing`: 77 of 98 kills ended without `hero_of_floor_2` or `_3` | **Fixed**: given on every resume, before the bank's saves. A profile that has them takes nothing. |
| i2 | **A climb paid twice.** After a resume the profile still counted from its old, low revision. Once another climb had begun, the first one's checkpoint read as newer than the profile again and was taken back. Three ways in: every copy of the profile damaged on a phone where no save lands; a newer build's profile (read only, revision 0; in memory alone); an old profile put back by hand, and the checkpoint after its climb ended. | `AClimbEndedOverAProfileFarBehindItIsNotOfferedAgain` (two cases: 161 gold for 101), `ACheckpointPutBackAfterItsClimbEndedOverAnOldProfileIsRefused` (206 for 106, every material and item twice) | **Fixed**: `ProfileStore.RaiseRevision`, from the checkpoint, before anything is saved; a read-only store keeps it over a reload. |
| i3 | **An older profile's climb was refused for what it began with.** The tier and the hero were checked before the checkpoint gave them back. A hero or a tier unlocked in saves that never landed, then a climb with it: "hero is not playable", the checkpoint dropped, its gates lost. | `AnOlderProfileIsGivenTheHeroAndTheTierTheClimbBeganWith`; the scene's order in `ClimbCheckpointFlowTests.AClimbOfAHeroAndATierTheProfileLostGoesOn`, **compiled, not run** | **Fixed**: `ResumeProblem` restores the profile first. A climb on a tier proves the ones below it completed. |
| i4 | **A failed restore deleted the only copy.** No save lands, the bank is restored in memory, then the restore throws (a relic or a skill bought in the same lost saves). `Refuse` deleted the checkpoint, which section 16's fault 5 keeps everywhere else. | `ARestoreThatFailsKeepsTheOnlyCopyOfWhatTheGatesBanked` | **Fixed**: refused for the session, its files kept while a profile waits in memory. The backup may then be tried once too, with its own notice. |
| i5 | **Live, no switch. A load threw a good backup away.** Main damaged, the temporary whole, the backup good: the load put the damaged file over the backup. One more damaged copy, or a kill in the next write on a file that cannot be moved, and nothing was left. The code before kept the backup. | `ALoadThatFinishesAMoveKeepsTheGoodBackup` (0 gold for 20); side by side below | **Fixed**: the damaged file goes to `profile.json.unreadable`. Also, where that copy cannot be written for lack of permission, the load no longer throws. |
| i6 | A replayed floor whose kills come in another order can show an item the killed part never had. The bank rightly keeps the first part's, but the result screen listed the new one as melted, with gold nobody got. | `AnItemOfAReplayedFloorIsNotToldAsMeltedWhileTheBagHasRoom` | **Fixed** while the bag has room. With a full bag it can still be told so: words only. |

**`ProfileStore.Load`, the old code and the new side by side.** Both ran on the same folders, and what each left was read back. The
harness is not kept in the repo.

- **Folders:** main, temporary and backup each missing, empty, cut, valid (three revisions), with a wrong check, a newer build's, or an
  older build's without a check. **Faults:** none, or one file locked against moving, locked against reading, or read-only.
- **Then:** a second load; a kill; a save under the fault; the next save killed at each step.
- **6,129 folders on `2b7a002e`: none worse.** 2,493 readings were better, nearly all the next save killed as it writes over the
  temporary: the reason for the change.
- **847 of them (the faults on the main file only) with a further damaged copy, and a kill in a write under the fault, added:** 80 readings worse. That is i5. After the
  fix none is worse, and 332 are better.
- **A newer build's file:** nothing is moved, as before. **The older build** reads what the new load left no worse than the folder
  as it stood.
- **The load's own move, killed at each step,** reads the same profile.
- **A full disk** was not filled. A move that fails stands for it, and the copy to `.unreadable` failing is caught.

**Attacked and held.**
- **The bank over any faults.** `AnyClimbOverAnyFaultsEndsAsTheUncutOne`: 30 climbs with floors of different kills and a bag with room
  for 4 items at most, so that some melt; runs of saves and single checkpoints fail; up to three kills a climb, at any step. Each
  ends with the uncut climb's gold, depth, heroes, materials, boosters and bag. A first run of 60 climbs with 951 resumes was
  clean too.
- **Telemetry's `run_bank` lines without a resume:** in the same test the bank's own counts equal the run's gold and the satchel's
  secured and kept loot, the numbers the lines had before.
- **The scene against the author's copy of it,** line by line: the load, the bank, `Ended` (the deposit, the result's save, the clear),
  the gate and its checkpoint stand in the same order. The copy had no walk out of the finale; the kill test plays one now (the
  walk-out's loot and the completed tier). Telemetry's `run_end` and `achievements.json` are written after the clear, so a kill
  there loses them, as it does without the switch.
- **The offer's screen** (read, with `ResumeOfferTests`): New run twice opens the question and stops there; End climb and the restart
  answer once; the back button and a return from the background only restart the delay; another build's climb is told once.
- **Without `resume.txt`** (read): no checkpoint object, no clear, no restore. What changed for every player is
  `ProfileStore.Load`, and the bank keeping a list nobody reads.

**Left as it is.**
- **A profile file the app may not open** (permission denied, not locked) still throws out of `ProfileStore.Load`, as before this work.
  Catching it would start a new profile over a file that may be good. No case is known.
- **A checkpoint refused for its build or its chain** over a profile that lacks its gates loses those gates: only the resume banks
  them. It needs saves that fail and an update between.
- **`SmallSaveFile.FinishWrite`** still puts a damaged checkpoint over its backup (i5's shape, behind the switch). It costs a climb
  only after two damaged copies.
- **An item at a moment the killed part banked** is the first part's, also when the replay's is better: section 8's rule.

## (j) The settings page, "Delete my data" and the sound layer (docs/73 task 63 b, 2026-12-22)

**Sahibe özet:** Ayarlar sayfası, "Verilerimi sil" ve ses katmanı başka bir gözle kırılmaya çalışıldı. Silmeden sonra eski oyundan
geri gelen bir şey bulunamadı. Sekiz hata bulundu, sekizi de düzeltildi; hiçbiri bugünkü oyuncuyu etkilemiyor, çünkü hepsi kapalı
anahtarların arkasında ya da yalnızca Editor'de. En önemlisi: "Ses: kapalı" katın fon sesini kapatmıyordu. İkincisi: silme sorusunda
bekleme süresi dolmadan basılan bir parmak, süre dolunca kalkarsa silmeyi onaylıyordu. Unity lisansı kapalı olduğu için sahne
testleri yalnızca derlendi, çalıştırılmadı.

The code of `ae25bb1f..lead-n-settings` and of `7b2f98f2`, `dcfe0321`, `1ab634b5`, read in full. Unity was down: the pure tests ran, the
scene's were compiled, with the Audio module and without. **j4 to j7 rest on reading**: no run has shown them failing or fixed.

| # | Finding | Evidence | State |
|---|---|---|---|
| j1 | **"Sound: off" left the floor's loop playing.** `SoundPlayer.ChangeAmbient` forgot, each time it began, which loop was on, so asked for silence it had nothing to do. The coroutine that ended at once was then kept as if it still ran, and no loop could change again: the next floors kept the old one. | `SoundPlayer.cs` itself compiled against a stand-in for the engine (not kept in the repo): off, on, the next floor and a floor without a loop wrong, and 413 of 2,000 random orders. The scene's: `TheAudioSourcesPlayWhatTheDirectorAllows`, **compiled, not run** | **Fixed**: the loop that is on is a field. The same runs: 0 of 2,000 wrong. |
| j2 | **A tell begun while the run stood kept the others down too long.** Sound turned on in the pause during a pit's warning: the thaw added the whole pause to a tell that began near its end. After a pause of a minute the crowd stayed 9 dB down for up to a minute. | `SoundDirectorTests.ATellBegunWhileTheRunStandsLastsItsOwnLength` | **Fixed**: it begins on the run's clock, as it plays. |
| j3 | **A lesser fanfare under a choice took a waiting tell's room.** The tell's duck read as over, the fanfare's -5 dB replaced it, and the tell went on over a loud crowd. A fault of the rule: no place was found where the game gives a level while the run stands. | `SoundDirectorTests.ALesserFanfareUnderAChoiceLeavesTheWaitingTellItsRoom` (gain 1.0 for 0.35) | **Fixed** |
| j4 | **Turned on again, it told what was over.** With the sound off `SoundStage` read nothing, so its last readings stood: a boss fallen, a bell rung or a gate opened meanwhile sounded at the moment of turning on. | `SoundFlowTests.TurnedOnAgainItTellsNothingThatIsOver`, **compiled, not run** | **Fixed**: it reads on and says nothing. |
| j5 | **The ash's tell outlived its boss and the run.** The pit's, the bell's and the marks' are taken back; the ash's was not. | `SoundFlowTests.TheAshsTellEndsWithTheRun`, **compiled, not run** | **Fixed** |
| j6 | **The heartbeat was spent under the resume offer.** A climb restored under 30 % health sounded it at once, over a run that stood still, and not again when play began. | `SoundFlowTests.TheHeartbeatWaitsForTheRun`, **compiled, not run** | **Fixed**: the hero is not read while the run stands. |
| j7 | **A press begun inside the question's delay could delete everything.** uGUI keeps a press on a button that takes none yet, and asks again only as the finger lifts. Delete tapped, a second finger down on the middle at 0.30 s and up at 0.40 s: deleted. | `StandaloneInputModule` and `Button.OnPointerClick` read; `SettingsFlowTests`, the deletion's test, **compiled, not run** | **Fixed**: until the delay is over a finger does not find the yes. |
| j8 | Editor only, no domain reload: an unsaved `achievements.json` of one Play session went into the next. `UnsavedProfile` dropped the profile's and the arena's alone. | `SavedDataTests.ANewLaunchHoldsNoUnsavedSaveOfTheLast` | **Fixed** |

**Attacked and held.** By reading, unless a test is named.
- **Nothing comes back.** Every store that writes asks the fence: the profile, the arena, achievements, the first run's mark, the
  checkpoint, the reward ledger, the entitlement, telemetry and its lifetime counters. The held saves are dropped, and nothing in the
  old scene holds one again. A runtime made anew in the old scene starts from the empty folder.
- **The app killed at any file:** `AKillAtAnyFileLeavesTheProfileWholeOrGone`. The climb goes first and the profile's main file last, so
  the old profile is whole until the last one. A kill after that, before the preferences, leaves the language and the volume.
- **The fence after its purpose.** Its number only rises and a new store takes the current one, so the scene after the deletion saves,
  also in an Editor that keeps its statics. A deletion that failed leads to another try or to a loaded scene, never back to the old one.
- **Two deliberate presses.** The second tap of a double tap lands on "Keep my data". The back button never deletes. A return from the
  background starts the delay again. The question opens over the map choice alone, never over a run.
- **Without `settings.txt`** the pause overlay, the map choice and the achievements page build the same parts in the same places.
- **The page's layout:** `SettingsPageTests` places every set of entries at heights from 1300 to 2158. No button is under 117 px, none
  covers another. The drawn pictures in both languages at 1080 x 1920 show no cut word (two of them looked at).
- **Without `sound.txt`** nothing subscribes, allocates or loads. With the module off and the file on: one warning a scene, no row.
- **A reload** leaves no subscription, the static one included, and `AudioListener.pause` is put back.
- **PlayerPrefs** are written on a tap and never in a frame.

**Left as it is.**
- **Only the checkpoint cannot be deleted** (locked): the rest is gone, the page says it failed, and "Go back" offers the old climb, which
  brings its heroes and gold with it. The player was told and has another try; hiding the climb would hide that a file is left.
- **`SoundStage` and `SoundPlayer` took the first `ChestSpawner` and `AudioListener` they found,** in any scene. `AchievementService` looks
  in its own scene only, because the last one's may still stand while a restart loads. Closed by the lead when merging: both look in their
  own scene now, and the listener stands on the player's own object. Compiled only; listen to a chest after a restart on the first run
  with the module.
- **The clips ship without the switch:** they are under `Resources`, so they go into every build, 1.21 MB as docs/85 reckons it. Nothing loads them.
