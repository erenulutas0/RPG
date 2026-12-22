# 75 - Leave a climb and come back (2026-12-15)

docs/73 task 27. Six stages take a person 40-50 minutes (docs/71 section 5). A phone game must survive a call, a locked screen
and the system killing the app.

**The rule.**
- **Written at each gate.** A checkpoint is written when the player goes down a gate. It stays until the next gate replaces it
  or the run ends.
- **A killed app restarts the floor.** An app killed inside a floor starts that floor again from its beginning, with the same
  seed and everything the run carried down the gate.
- **Death ends it.** So does the finale's walk-out, or an extract at a gate.
- **Banked once.** The run's loot and gold are banked once, whatever is retried.
- **Dropped with a reason.** A checkpoint from another build, or a damaged one, is dropped with a clear reason, and nothing
  in the profile is lost.

This page has three parts:
- **The state.** Every piece of state a run carries over a gate, found in the code, each with the class that owns it
  (section 2).
- **What is built.** The checkpoint's envelope and store (`Scripts/Save/RunCheckpoint.cs`, `RunCheckpointStore.cs`), and the
  simulation's proof that a cut climb ends as the uncut one (section 3).
- **What the scene must do**, file by file, for the lead (section 6).

## 1. What the gate already does

The whole climb runs in one scene; nothing is reloaded between floors. `CombatSetup.OnFloorCleared` (Scripts/Core/CombatSetup.cs:1557):
1. sweeps the ground drops;
2. records the clear in the profile, which saves it;
3. rolls the floor-clear loot;
4. opens the gate panel (`CheckpointService`: Extract or Descend).

On Descend, `OnCheckpointChosen` (:1604):
1. `Run.SecureGold()`: `RunBank` deposits the secured gold into the profile, which saves.
2. `Loot.Secure()`: the secured materials and boosters go into the profile, which saves.
3. `_ability.LeaveFloor()` and `_attack.ClearMines()`.
4. `EncounterController.DescendToNextFloor()` (Combat/EncounterController.cs:499).

**So when the next floor starts, the profile on disk already holds everything the gate banks.** The checkpoint must be
written after those deposits, and a resume must never deposit them again. The checkpoint says where the climb stood. It is
never a second copy of what the profile holds.

## 2. What a run carries over a gate (the game)

None of these classes is `[Serializable]`. All are plain objects or MonoBehaviour fields built in `CombatSetup.Awake` (:211 on)
unless noted. "Carries" means nothing resets it at the gate.

| State | Owner (file:line) | What the checkpoint holds |
|---|---|---|
| The run's seed | `RunState.Seed`, Core/RunState.cs:15 (made at CombatSetup.cs:273-274) | the seed (the envelope's `Seed`) |
| XP, level, bonus and applied upgrades | `RunState.Experience`, `Level`, `BonusUpgrades`, `UpgradesApplied` (:12-17) | the four integers. Normally no upgrade is pending at Descend, because the offers come before the gate panel (RunChoices.cs:49) |
| Gold | `RunState.Gold`, `SecuredGold` (:25-29) | both. At Descend they are equal, since everything was just secured |
| Floor, start floor, tier | `EncounterController.FloorNumber`, `StartFloorNumber`, `Tier` (:172-179) | the floor to start (the envelope's `Floor`), the start floor and the tier |
| Earlier floors' rooms and halls | `_roomsClearedOnEarlierFloors` :112, `_hallsOnEarlierFloors` :114 | both: the halls count decides where the next floor's halls open |
| The run's floor kinds (open map, Outworks, new floors) | `DecideNewFloor`, `DecideOpenMap`, `DecideOutworks` in `Initialize` (:359-361) | the three decisions. They are made on floor 1 only, so a resume must not make them again |
| Hero, weapon, tier | `CombatSetup.Hero` :248, `HeroWeapon` :253, `Tier` :249 | their ids (the envelope's `HeroId` and `TierId`) |
| Health | `HealthState.Current` and `Maximum` (Combat/HealthState.cs:9) | both. **There is no heal at the gate**; Ward and Guarded are momentary |
| Stamina | `HeroStamina.Current` (Combat/HeroStamina.cs:35) | the value |
| The stat sheet | `HeroStats` (Progression/HeroStats.cs:20-25): `ModifiableStat`'s flat, percent and factor sums | **the pick log in order**, replayed through the same services (section 6). `ModifiableStat` cannot set its sums from outside, and the sums depend on order |
| Weapons and their levels | `WeaponLoadout._slots` (Combat/WeaponLoadout.cs:39) | each slot's weapon id and level |
| Each weapon's clocks and counters | `WeaponRuntime._cooldown` (:54), `AttacksMade` (:156, the crit stream's index), `Seed` (:126); the pulse, splinter, kill-burst and mine counters | all of them. `AttacksMade` is a random stream's index |
| Cards | `UpgradeService._stacks`, `_offersCreated` (:54, the offers' stream index), `_tomeLevels`, `_evolved`, `_overlevels`, `BooksGranted`, `EvolutionsTaken`, `OverlevelsTaken` (:53-110) | all of them |
| Skills 1-3 | `AbilityController._slots` (:60): `AbilityRuntime.Remaining`, `ActiveLeft`, `UsesMade`, `Cooldown` | each slot's remaining cooldown and uses. **Cooldowns carry over the gate**; `LeaveFloor` (:863) ends only the Sigil and the Coil Anchor |
| The relic and its second wind | `RelicRuntime._secondWindSpent`, `Triggers` (Progression/RelicRuntime.cs:10-13) | both. This is the game's only second chance |
| Hero passives | `MomentumState.Walked`, `SinceSpent`, `Spent` (Combat/MomentumRule.cs:44-47); the `HeroKit` counters (Combat/HeroKits.cs:49-273); `RiposteTurned` | the values, for the heroes that have them |
| Chests | `ChestSpawner._chestIndex` (Combat/ChestSpawner.cs:40), `ChestsOpened`, `BooksTaken` | all three. The chest index is a random stream's index |
| The loot satchel | `RunLoot._securedMaterials`, `_securedBoosters`, `_itemDrops`, `_giftOwed`, `_moments` (Economy/RunLoot.cs:41-48) | the secured arrays and `_moments` (the loot stream's index). The unsecured arrays are empty at Descend |
| The bank's ledger | `RunBank.Deposited`, `_materialsDeposited`, `_boostersDeposited`, `ItemDeposits` (Economy/RunBank.cs:18-24) | all of them, **so the run's end does not deposit twice** |
| The pit's eruption clock | `PitEruptionService._clock.Seconds` (Combat/PitEruptionRule.cs:42; made once a run) | the seconds. It carries over the gate |
| The hero's position | the hero's transform | where the hero stood, on the same map. On another map the hero stands at the entry (`OnFloorMapChanged`) |
| The depth record at the start | `CombatSetup.DeepestFloorClearedAtStart` (:242) | the run's own value. The gate has already raised the profile's |
| Run telemetry | `RunTelemetry` (Analytics/RunTelemetry.cs:88-216): `_runId`, kills, floors, rooms, run times, `_lifetimeRun` | the run id and the counters. A resume writes a continue event, not a new `run_start` |
| Gear worn | `CombatSetup.Gear` (:360), read from the profile at `Awake` | nothing: the gear is read again from the profile. Section 7 asks whether the Anvil may be visited before a resume |

**Not carried (rebuilt each floor):** the floor's progress, rooms and wave ordinal; the altars (their effects on Difficulty and
BonusUpgrades are in the stat sheet and `RunState`); the floor and horde clocks; the kill-reward guard; the gate panel.
Nothing is offered mid-run, so no reward-video offer carries either.

## 3. What is built, and the proof

### The envelope and the store (`Scripts/Save/`, pure)

- **`RunCheckpoint`** holds:
  - the game version that wrote it;
  - the seed, the hero, the tier and the floor to start;
  - the state, as bytes the scene fills (section 2's list).
- **`RunCheckpointText`** writes one field a line, with the state in base64 and a SHA-256 of everything before it last.
  - `TryRead` never throws.
  - It answers `Resumed`, `AnotherBuild`, `NewerFormat` or `Damaged`, each a reason the panel can show.
- **`RunCheckpointStore`** keeps its own file, `climb-checkpoint.txt`, beside the profile and never inside it.
  - It writes through `SmallSaveFile`, as the other small saves do: a temporary copy flushed to disk, with the last good copy
    kept as a backup.
  - **`Load` takes the good copy furthest down.** A kill between writing the new gate's temporary copy and moving it in leaves
    the last gate's file beside it. Going back a gate would replay a floor whose gate already banked into the profile.
  - Without a good copy, `Load` gives the reason and removes every copy. The profile is never touched.
  - `Clear` is for the run's end.

**Tests** (`Tools/CombatChecks/ClimbCheckpointTests`): every cut of a checkpoint's text and every changed character
is dropped and never thrown. Another build's or a newer envelope is dropped with its reason, and a file beside it is
untouched. A kill at each step of the write leaves the furthest good copy:
- the old file with the new temporary;
- the old file with a half-written temporary;
- the backup with the temporary;
- damage only.

### The simulation's proof

`DescentSimulation.ClimbToGate` plays a climb exactly as `Play` does (the floors up to a gate, then the gate's `Descend`).
`GraphSnapshot` then writes the whole climb to bytes:
- every instance field of every object it reaches, floats by their bits;
- shared references kept shared;
- a delegate as its methods and their targets, so a lambda's closure is the copy's;
- hashed collections hashed again for their new keys, every entry kept in its slot.

`ResumeClimb` reads the bytes back into new objects and plays on. The floors below the gate are compared value by value,
floats by their bits, with the uncut climb's.

It took three findings to make the copy exact. Each is a trap the scene's restore must avoid as well:
1. **Dictionaries keyed by objects that hash by identity** (`UpgradeService`'s options). A restored key is a new object, so
   the stored hash codes no longer match and the dictionary loses its entries. The scene must rebuild such dictionaries from
   ids, never copy them.
2. **Objects compared by reference with what a static field holds** (shared patterns, catalogues). A copy is not the static,
   so behaviour changed: the next floor ran a few seconds longer. The scene must restore references to definitions by id,
   from the build's own objects.
3. **Lambdas that capture the run.** A delegate kept as the original object called into the old run's state. The scene's
   restored objects must wire their callbacks afresh, not reuse ones made before.

**Result:** six heroes, all five gates, every climb that reached the gate. `AClimbCutAtAnyGateEndsAsTheUncutOne` covers 2
seeds a hero, careful hands. `CheckpointResearch` covers 200 seeds a hero, careful and clumsy hands, with a human's
dice running on across the gates; its result is below.

`CheckpointResearch.TwoHundredSeedsSixHeroesEveryGate` (seeds 1-200, about 30 minutes on 9 threads):

| Hands | Vanguard | Ilya | Nix | Orr | Tess | Sable |
|---|---|---|---|---|---|---|
| careful: cuts compared (differing) | 939 (0) | 971 (0) | 877 (0) | 997 (0) | 981 (0) | 909 (0) |
| clumsy: cuts compared (differing) | 346 (0) | 621 (0) | 279 (0) | 918 (0) | 627 (0) | 199 (0) |

**8,664 cuts, none differing.** A cut is a climb that reached that gate; the clumsy hands reach fewer gates.

## 4. State outside the run: the game's mutable statics

A checkpoint of the run cannot carry what lives in static fields. `ClimbCheckpointTests.TheGamesMutableStaticsAreKnown` pins
the list, for the scripts Tools/CombatChecks compiles, so a new one is seen:

| Static | What a resume must do |
|---|---|
| `Art.FoundryMap.OutworksChannelOpen` | **Never set on a resume** (section 14). The Outworks' phase opens and shuts it, so it is `false` at every gate; a checkpoint that says `true` is refused. Pursuit reads it (`FoundryPursuit`). |
| `Core.PrivacyPolicy.UrlOverride` | Nothing: a test's stand-in for the policy's address (docs/59 section 7). |
| `Core.RunStartRequest._floor`, `_heroId`, `_tier`, `_trial` | A resume goes through this hand-off across a scene load (section 6) and must clear it after use, as a fresh start does. |
| `Localisation.Loc._chosen`, `_override`, `_table`, `Warn` | Nothing: the language is the profile's and the device's, not the run's. |
| `Save.AchievementStore._unsavedDirectory`, `_unsavedText` | Nothing: the achievements' unsaved copy, their own file's (docs/76 section 5). |
| `Save.ArenaSaveStore._unsavedDirectory`, `_unsavedText` | Nothing: the arena's unsaved copy, not the run's. |
| `Save.TrialStore._unsavedDirectory`, `_unsavedText` | Nothing: the trial stamps' unsaved copy, their own file's (docs/89). The run's own part of a trial is in the checkpoint (`ClimbStateData.trial`). |
| `Save.UnsavedProfile._directory`, `_json`, `_revision` | Nothing: the profile a save could not write, held for the next scene. A kill loses it; section 16 gives the climb's part of it back. |

One readonly set beside them, which the list does not show: `RunCheckpointStore.Refused`, the checkpoints whose restore failed
in this session (section 16).

The MonoBehaviour scripts the checks do not compile have one of their own: `TrialService.Clock`, a test's stand-in for the phone's
clock (docs/89). A resumed trial does not read it: it keeps the day it began on.

The list holds the fields that can be assigned. A read-only field can still hold an array or a list that a run writes, and so can
the simulation's own statics (`Tests/Support`). `ParallelClimbTests.AClimbWritesNothingItsThreadsShare` (2026-12-22, docs/73 task
56) reads everything all of them reach before and after climbs and finds nothing written, `OutworksChannelOpen` included: only the
scene opens the channel.

## 5. Randomness

- **One generator.** All of the game's randomness is `RunRandom` (Progression/RunRandom.cs:223): a stream from (seed,
  purpose, index). There is no `System.Random` and no `UnityEngine.Random` in Scripts.
- **Streams read per draw keep their index as a counter over the whole run, and the counter carries over the gate.** The
  counters are:
  - the offers (`_offersCreated`);
  - the books and chests (the chest index);
  - the crits (`AttacksMade` per weapon);
  - the weapon seeds (per slot);
  - the loot (`_moments`).

  Saving the counter restores the stream exactly.
- **Re-derived each floor:** the horde (`HordeDirector` seeded with `Run.Seed + FloorNumber`, EncounterController.cs:2040) and
  the simulation's new floors' habit dice.
- **Made on floor 1 only:** the open map's layout, so a resume must keep the decision (section 2).
- **The one stream that runs on across gates is the simulation's** human-hands `PilotDice`. The game has no such stream. The
  whole-graph snapshot carries it.
- **The game cannot replay a floor bit for bit.** It steps on a variable `Time.deltaTime`. A resumed floor gets the same
  seed-driven content (the horde's floor stream, the offers, the chests, the loot by index), not the same frames. The
  simulation is fixed-step and can show bit for bit; the game cannot, and needs not.

## 6. What the scene must do, file by file (for the lead)

This is the plan as it was made. Sections 9-16 are what was built; section 16 changed two of its rules, when the checkpoint is
cleared and what a failed write leaves.

Order: write at Descend after the deposits; at start, read before anything is built, then build the run and apply the state.

| File | What to add |
|---|---|
| `Core/CombatSetup.cs` | In `OnCheckpointChosen`, after `Run.SecureGold()` and `Loot.Secure()`, before `DescendToNextFloor`: write `RunCheckpointStore.Save` with section 2's state. **A failed save is caught and `Clear()`s**, so an earlier gate's checkpoint cannot be resumed past a gate the profile has banked; the climb goes on without one. **`Clear()` comes before every `Run.End`** (the death at :961, the walk-out at :1581, the Extract at :1608): the run-end and extract deposits happen inside `Run.End`, so a kill after them must find no checkpoint. In `Awake`: if `RunStartRequest` says "resume", load; when the load is not `Resumed`, show the reason and start a fresh run. On a resume, build `RunBank` with **`resumedClimb: true`** (section 8). |
| `Core/RunStartRequest.cs` | A resume flag beside the floor, hero and tier, and the seed. Today it does not carry the seed. |
| `Core/RunState.cs` | A constructor or `Restore(...)` for Experience, Level, BonusUpgrades, UpgradesApplied, Gold and SecuredGold. |
| `Combat/EncounterController.cs` | `Initialize` at the checkpoint's floor, with the earlier floors' rooms and halls and the run's three floor-kind decisions, without deciding them again. The deeper-start path (`DescentFloor`, `hallsBefore`) is most of this. |
| `Progression/UpgradeService.cs`, `HeroStats` | Replay the pick log in order: cards, books by chest index, evolutions, forge picks, altars. Then set `_offersCreated` and the counters. The sums come out bit for bit because they are the same operations in the same order. |
| `Combat/WeaponLoadout.cs`, `WeaponRuntime.cs` | Each slot's weapon and level, then `_cooldown`, `AttacksMade` and the counters. |
| `Combat/AbilityController.cs` | Each slot's `Remaining`, `UsesMade` and `Cooldown`. |
| `Combat/HealthState.cs`, `HeroStamina.cs` | The current values after the maximums are built. |
| `Progression/RelicRuntime.cs`, `Combat/MomentumRule.cs`, `Combat/HeroKits.cs` | Their counters. |
| `Combat/ChestSpawner.cs`, `Economy/RunLoot.cs`, `Economy/RunBank.cs` | The chest index and counts; the secured arrays, gift owed and the moments (`RunLoot.Moments` to save, `RestoreMoments` before anything drops); the bank's ledger (`RunBank.Deposited`, `MaterialDeposited`, `BoosterDeposited` to save, `RestoreLedger` **before** `RunState`'s gold is restored). **Nothing deposited again** (section 8). |
| `Combat/PitEruptionService.cs` | The clock's seconds. |
| `Art/FoundryMap.cs` | `OutworksChannelOpen` from the checkpoint (section 4). |
| `Analytics/RunTelemetry.cs` | Keep the run id and the counters; write a continue event, not `run_start`. |

The state's bytes are the scene's to lay out. I suggest a `JsonUtility` object per row of section 2, which the version line of
the envelope guards. The pure envelope does not care.

## 7. For the lead

- **A file of its own, not `ProfileSaveData`.** I chose a separate file because it is easier to undo: the profile's version
  does not move, and a damaged checkpoint cannot cost a profile. If the profile should hold it instead, the envelope moves in
  as a string field.
- **The gear between the kill and the resume.** Section 2 reads the gear from the profile again. If the player can visit the
  Anvil before resuming, the gear may differ from the floor's. Either the resume panel comes before the menu, or the
  checkpoint keeps the gear's ids. I did not decide this; it is a design question.
- **Today a killed app loses the floor's unsecured gold and materials entirely**, not the defeat's half. No `run_end` is
  written, and `Dispose` writes `run_interrupted` only on a scene unload. With the checkpoint, the floor restarts and that
  unsecured part is simply not there yet: it was not secured at the gate.

## Found by task 38's attack (2026-12-15)

1. **Resuming a floor can copy its items (high): fixed by task 40, section 8.**
   - **The cause:** `RunBank.OnItemDropped` puts an item into the profile the moment it drops. A floor resumed from its gate plays the same
     loot stream again (the checkpoint keeps the stream's index at the gate), so a boss that dropped an item before the kill drops the same
     item again, and it is deposited twice. Anyone could repeat it to farm items.
   - **The fix is in `Economy/`,** outside this task's files. Two ways, proposed:
     - give each dropped item a run-and-moment id and have the bank refuse an id the profile already holds;
     - or keep the loot stream's index of the last deposit in the profile with the deposit, and start the resumed floor's stream past it.
     The second also covers gold and materials if they ever move to deposit-on-drop.
   - ~~Until then the scene must not resume a floor on which an item dropped.~~ Lifted by section 8: the lead chose neither proposal
     (the first lets a melted or sold item come back; a stream started past the deposit rerolls every item after a kill, a farm), but
     a counter of the moments banked.
2. **The store read the furthest-down copy of any run: fixed.** An older run's checkpoint left in the backup could be resumed after a new
   run's first gate. The store now takes the run of the newest good copy (the temporary, then the file, then the backup) and that run's
   furthest-down copy. Test: `TheNewestRunsCheckpointIsReadNotAnOlderRunsFurtherDown`. The scene must also **`Clear` at a fresh run's start
   and when the player declines a resume**; section 6 is extended by this.
3. **A copy that could not be opened was cleared with the bad ones: fixed.** Nothing is removed when a copy failed to open. On Windows a
   locked file cannot be deleted anyway, so the test `ACopyThatCouldNotBeOpenedIsKept` guards it but did not fail before.
4. **A kill between the gate's deposit and the checkpoint's write** leaves the previous gate's checkpoint, and that gate banks again on the
   replayed floor. **Proposed:** write the checkpoint first, then deposit. A kill between them then resumes at the new gate with its
   deposit made by the resume's first step: the deposit is idempotent by the gate's floor number, kept in the profile.
   **Fixed by task 40 (section 8), keeping today's order** (deposit, then write): the profile keeps the deepest gate banked, and the
   replayed floor's gate is marked deposited without depositing. No reordering is needed.

## 8. The loot ledger (docs/73 task 40, 2026-12-17)

**The rule.** A climb's loot moment is banked once, and so is its gate, whatever is replayed.

- **The ledger is three integers in the profile** (`ProfileGear.ClimbSeed`, `ClimbLootMoments`, `ClimbGateFloor`; saved as
  `climbSeed`, `climbLootMoments`, `climbGateFloor` within version 6, 0 in older files).
- **A fresh climb starts it.** `RunBank` made without `resumedClimb` calls `BeginClimb(seed)`: a new climb on a seed banked
  before banks again.
- **Each item is banked by its moment.** `RunLoot.ItemDropped` carries the loot moment it dropped at. The bank asks
  `TryBankLootMoment(seed, moment)`: a moment below the ledger's count is refused, and the item is not deposited. A moment at or
  past it banks and moves the count past it. The replayed floor draws the same items at the same moments (the stream is by index),
  so what dropped before the kill is not banked again, and what drops past the cut banks as in an uncut climb.
- **Each gate is banked by its floor.** A gate's first deposit (its gold or its loot) asks `TryBankGate(seed, floor)`, the floor
  being `RunLoot.LastFloorCleared`. A floor at or below the ledger's is marked deposited in the bank, not deposited. Without a
  floor cleared, or without loot, the bank deposits as before.
- **Another climb's ledger, or none**, starts over at the climb asked about: an older profile banks everything, as its build did.
- **Saved with the deposit itself.** The bank moves the ledger just before the `DepositLoot` or `Deposit` it guards, whose save
  carries both. `BeginClimb` needs no save of its own: the profile saves at every floor's clear (section 1), before the first
  checkpoint can exist.

**What the scene adds** (section 6): `resumedClimb: true`, `RestoreMoments` and `RestoreLedger` on a resume; `Clear()` before every
`Run.End`; a failed checkpoint save caught and cleared.

**Tests** (`Tools/CombatChecks/LootLedgerTests`), each run first against a wrong ledger (`/e/server-tmp/t40-variants.txt`):

| Test | Fails without |
|---|---|
| `AResumedFloorsElitesNeverBankTwice` | the ledger (today's main) |
| `DropsPastTheCutBankAsInAnUncutClimb` | the ledger; a ledger refusing a resumed climb's every moment |
| `AFreshClimbOnTheSameSeedBanksAgain` | `BeginClimb` on a fresh climb |
| `AnOlderProfileBanksEverything` | another climb's ledger refused instead of started over |
| `AGateBankedBeforeAKillDoesNotBankAgain` | the ledger (task 38's finding 4) |
| `TheLedgerTravelsWithTheSave` | the ledger; the save's three fields |
| `ARestoredLedgerDepositsOnlyWhatCameAfter` | `RestoreLedger` (since section 16, `RestoreClimb`'s gates) |

## 9. The scene, step 1: the checkpoint is written (the lead, 2026-12-17)

Behind `development/resume.txt` (`DevelopmentStart.Resume`; any text but "off", the Editor and development builds only), so a
release build writes nothing and plays as before.

- **Written at every Descend.** `CombatSetup.WriteClimbCheckpoint` runs after `Bank.SecureGate()` (section 14; it was
  `Run.SecureGold()` and `Loot.Secure()`) and `DescendToNextFloor()`, so it names the floor below and that floor's earlier rooms and halls. A kill between the deposits and
  the write replays the floor above, and the ledger (section 8) keeps its gate from banking twice.
- **Dropped as a run starts and as any run ends.** A fresh run clears the store in `Awake`. A death, the walk-out and an
  Extract all clear it once their deposit is saved (section 16; until then `Run.Ending` did, before the deposit).
- **A failed write leaves the last gate's** (section 16; until then it cleared the store). `ClimbCheckpoints.Write` catches,
  and the scene logs a warning.
- **The state** is `Core/ClimbStateData` as JSON in the envelope's `State`. It holds (at step 1):
  - `RunState`'s six numbers;
  - the start floor, the earlier floors' rooms and halls, and `FoundryMap.OutworksChannelOpen`;
  - health, maximum health and stamina;
  - each loadout slot's weapon id and level;
  - the loot stream's index and the secured materials and boosters;
  - the bank's ledger;
  - the depth record at the start and the run id.
- **Not yet in it:**
  - the pick log (cards, books, evolutions, forge picks, altars) and `UpgradeService`'s counters;
  - each weapon's clocks and `AttacksMade`;
  - the skills' cooldowns and uses;
  - the relic's second wind;
  - the hero passives' counters;
  - the chest index;
  - the pit's clock;
  - the three floor-kind decisions;
  - the hero's position.

  Each needs a getter, and a restore, in its owner's file. They come with step 2.
- **Test:** `ClimbCheckpointFlowTests` (PlayMode).
  - A Descend writes floor 2 with the run's seed, hero and state.
  - A death then leaves no copy.
  - An older run's file is dropped as a run starts.
  - Without the switch, nothing is written.

**Step 2, the resume**, is section 6's table read the other way. Its order:
1. `RunStartRequest` carries "resume" and the seed.
2. `Awake` loads the checkpoint before anything is built.
3. The run is built at the checkpoint's floor with `RunBank(resumedClimb: true)`.
4. `RestoreLedger`, then `RestoreMoments`, then `RunState`'s numbers.
5. The pick log replayed through `UpgradeService`.
6. The counters.

Section 7's open question decides where the offer to resume is shown: before the menu, or with the gear's ids kept in the
checkpoint. Until the owner answers it, step 2 stays behind the same switch.

## 10. Step 2a: the state restored, not replayed (2026-12-17)

**The decision (the lead's, replacing section 6's pick log).** A resume sets the run's state back as it stood at the gate. It does
not replay the picks.
- **Exact sums.** `ModifiableStat`'s three sums (`_flat`, `_percent`, `_factor`) are kept by their bits and set back. The value is
  recomputed through the one body `AddModifier` uses (`Recompute`, never inlined), so it rounds alike in every assembly
  (the Mono float lesson). Nothing depends on the order the picks came in.
- **No replay of offers.** The offers' stream index (`_offersCreated`) is set back, never re-drawn. A replay would have to draw
  every offer and book again in its order, with the hero's level and luck as they were at each.
- **Floats by their bits.** Every float is an `int` of its bits (`ClimbBits`), so JsonUtility's text cannot round it.
- **Definitions by id.** Cards, tomes, weapons, evolutions and the relic are found by id among the build's own objects
  (section 3's three traps: no identity-keyed dictionary is copied, no definition is copied, every callback is the fresh
  build's).

### The classes and what each keeps

Each class has a `Resume.cs` file of its own (`partial`), with an `internal` `CaptureClimb` and `RestoreClimb`. The data is
`Core/ClimbStateData` (version 2 then; 4 since section 13): public fields, nested `[Serializable]` classes and arrays only.

| Class (file) | What it keeps |
|---|---|
| `RunState` | the six numbers (step 1's fields). Silent: no event, since a pending-upgrades event would draw an offer |
| `ModifiableStat` | the three sums, by their bits |
| `HeroStats` | each stat's sums and the guard's armour. Raises `Changed` once, so the binding sets the maximums |
| `UpgradeService` | each card's stacks and each tome's level by id; the evolutions by weapon id; `_offersCreated`; books, evolutions and overlevels taken; the hold and the sitting; the crowd-only flag. It puts the weapons back first (below). An offer open at the gate is drawn again at its index (`offerOpen`) |
| `WeaponLoadout` | each slot's id and level, the tomes' global record (replayed onto a weapon picked up later), the gear's share factor |
| `WeaponRuntime` | each of the eight stats' sums, `_cooldown`, both shares, `Seed`, `AttacksMade`, the pulse, splinter, kill-burst and mine counters, the last strike's facts |
| `HealthState` | the maximum and the health held, armour's share, a ward, Phase Dash's guard, the healing factor |
| `HeroStamina` | the bar's length and what it holds |
| `HeroMotion` | where the hero stands, and its walk |
| `AbilityRuntime` | the cooldown (as the gear left it), what is left of it, the effect's seconds, the uses; the kind is checked |
| `RelicRuntime` | the second wind spent and the triggers; the relic is checked by id |
| `MomentumState` | the stride walked, its clock, the crits spent |
| `HeroDash` | the travel and guard left, the guard's frame, the heading, the dashes |
| `RetortState` | the halo's bank, all it banked, the flares |
| `KindleState` | the stacks and the kindled shots. Its target is an enemy of the floor above, gone; the next shot starts again, as it would have |
| `PitEruptionClock` | the seconds |
| `EmberMineField` | the mines laid, expired and replaced. **Found by the proof, not in section 2's list:** the count laid is the next spot's turn (`EmberMineRule.Spot`), so a field begun again lays the resumed floor's mines elsewhere |
| `GroundDrops` | the next drop's serial, the magnet's first serial, both reaches. Also not in section 2 |
| `EncounterProgress` | the encounters begun over the climb, the last one's clock, hits and wait. Also not in section 2 |
| `RunLoot` | the stream's index (`RestoreMoments`), the secured arrays, the gift owed, the floor last cleared (the gate the bank's ledger knows), the items dropped |
| `RunBank` | the ledger, through `RestoreLedger` (since section 16 each gate's own deposit, and the items stored and melted) |

**Weapons picked up are put back by id.** `UpgradeService.RestoreClimb` makes each weapon past the starting one from its own
card, adds it to the loadout and raises `WeaponAcquired`, so whoever drives or shows a weapon wires it afresh. Only then does
`WeaponLoadout.RestoreClimb` set the levels, the global record and each runtime's state over whatever the wiring did.

**The order** (the simulation's `RestoreClimb`, and the scene's in step 2b):
1. `RunBank.RestoreClimb` (the ledger), then `RunLoot.RestoreClimb`, before anything drops or is secured.
2. `RunState.RestoreClimb`.
3. `HeroStats.RestoreClimb`: the binding sets the maximum health, the walk and the bar.
4. `UpgradeService.RestoreClimb`: the weapons, the loadout, the cards.
5. `HealthState`, `HeroStamina`, `HeroMotion`: what the binding cannot set.
6. The skills, the relic, the stride, the dashes, the halo, the kindling, the pit, the drops, the encounters, the mines.

### Left out, and why

- **`UpgradeService.LastSelected`:** the offer the last pick came from. Telemetry and `RunFeedbackView` read it only as a pick
  is answered.
- **`RunBank.ItemDeposits`:** the result screen's list of the items stored and melted. They are `ItemInstance`s with the
  profile's uids. (Done in section 16: found again in the bag, no uid kept.)
- **`RunBank._gateFloor`, `_gateBanks`:** the gate's decision, made again at the next gate's first deposit from the profile's
  ledger.
- **What the floor above leaves:** its enemies and packs, a strike's scratch (`WeaponRuntime._felled`), the kill reward's guard
  over dead enemies (`RewardService._rewarded`), the kindling's target, a mine's empty slots. The floor below is built anew.
- **The MonoBehaviours' own state, listed, not faked** (the simulation carries its stand-ins, below):
  - `ChestSpawner._chestIndex`, `ChestsOpened`, `BooksTaken`;
  - `HeroMovementInput`'s last heading (Phase Dash's heading without a stick);
  - the `HeroKit` counters (`PassiveKills`, `ArmourPrevented`, `RetortDealt`, `ArcJumps`, `ArcDealt`, `OverclockSeconds`,
    `KindleDealt`, `Marks`, `MarkDealt`, `MarkedKills`) and the Beaconkeeper's mark;
  - `RunTelemetry`'s counters;
  - `EncounterController`'s rooms on earlier floors and the floor-kind decisions.

  Only their pure parts (`RetortState`, `KindleState`, `HeroDash`, `EncounterProgress`, `EmberMineField`) are covered here.
  `HeroKits.cs` and `ChestSpawner.cs` are not in the checks.

### The proof (`Tools/CombatChecks/ClimbRestoreTests`, `DescentSimulation.Restore.cs`)

The simulation's part of the proof lives in `Tools/CombatChecks`, not in `Tests/Support`: the restores are `internal` to
Project.Gameplay, and only the checks compile everything as one assembly.

**Each cut:**
1. A climb is played to a gate exactly as `ClimbToGate` plays it (`CutAtGate`).
2. Its state is captured through the classes' `CaptureClimb` alone (`CaptureState`), then written to text and read back.
   The checks cannot call JsonUtility, so System.Text.Json stands in, over the same public fields. `ClimbStateData`'s sections
   hold no dictionary, property or float, so both write the same fields.
3. **A fresh run** is built the way a resume builds it: the same seed, hero, tier and levers, and the floors above walked
   through without a frame played (`BuildBelowGate`: the Descends' structure, the deeper start). It checks that it opened the
   checkpoint's `hallsOnEarlierFloors`.
4. The state is restored into it in the order above.
5. The simulation's own part is carried (below), and the floor's start is noted again with the hero where it stood
   (`NoteFloorStart`).
6. The run plays on. The floors below are compared value by value, floats by their bits, with the uncut climb's, exactly as
   `ClimbCheckpointTests` compares them.

**The simulation's own part.** `CarrySimulation` copies every value field of `FoundryRun` that the fresh build did not make
alike, plus the pilot's dice and the research clocks. It never copies a field holding a game object. These fields are the
simulation's stand-in for the scene, not the game's state:
- its fixed-step clock (`_seconds`, `_frame`, the floor's, room's and wave's start times);
- the pilot's hands (`_dice`, lapses, aims);
- the chest (`_chestIndex` and the chest's spot and reward);
- the walk step's heading.

`WhatTheSimulationCarries` leaves each out in turn (table below).

**The graph.** `ARestoredRunIsTheCutButTheFloorAbovesLeftovers` walks the restored run and the cut side by side (`GraphDiff`:
every field, floats by bits, collections in order, shared definitions by reference) before the first frame. Every
difference must be a listed leftover of the floor above (the `Leftover` pattern). This catches state that the floors below
happened not to read.

**Results:**

| Test | Hands, seeds | Cuts | Differing |
|---|---|---|---|
| `AClimbRestoredAtAnyGateEndsAsTheUncutOne` (default batch) | careful, 1-2, six heroes, every gate | 56 | 0 |
| `ARestoredRunIsTheCutButTheFloorAbovesLeftovers` (default batch) | clumsy, 1-2 | 21 | 0 |
| `ClimbRestoreResearch.TwoHundredSeedsSixHeroesEveryGate` | careful and clumsy, 1-200 | 8,664 | 0 |

`ClimbRestoreResearch.TwoHundredSeedsSixHeroesEveryGate` (seeds 1-200, about 30 minutes on 9 threads) reaches the same cuts as
section 3's whole-graph copy:

| Hands | Vanguard | Ilya | Nix | Orr | Tess | Sable |
|---|---|---|---|---|---|---|
| careful: cuts compared (differing) | 939 (0) | 971 (0) | 877 (0) | 997 (0) | 981 (0) | 909 (0) |
| clumsy: cuts compared (differing) | 346 (0) | 621 (0) | 279 (0) | 918 (0) | 627 (0) | 199 (0) |

**8,664 cuts, none differing,** now through the explicit restore alone, with no reflective copy of the game's objects.

Unit tests restore what the six-stage climb never holds at a gate:
- the legacy engine with an offer open and a book taken, on new option objects (`TheLegacyEngineIsRestoredWithItsOpenOffer`);
- a spent second wind (`ASpentSecondWindStaysSpent`);
- the satchel and the bank, with the run's end depositing what the uncut climb's does (`TheSatchelAndTheBankAreRestored`);
- a live movement budget, the magnet's serials and a ward (`ABudgetTheMagnetAndAWardAreRestored`);
- the floats' bits through the text: negative zero, NaN, the extremes (`TheStateSurvivesItsTextExactly`).

### Fails without

`ClimbRestoreResearch.EachRestoreIsNeeded` checks each piece in turn. A whole restore is left out, or a piece of the captured
state is spoilt to what a fresh run below the gate holds. It runs both proofs:
- the floors below: careful hands, seeds 1-2, six heroes, 12 climbs;
- the graph: careful and clumsy hands.

A class the climb never exercises is answered by its unit test, with the restore commented out.

| Piece left out (restore commented out, or its data spoilt to a fresh run's) | Floors below differ (careful, 12 climbs) | Graph differs (clumsy, 12 climbs) | Unit test that fails |
|---|---|---|---|
| `RunState` | 12 | 6 | |
| `HeroStats` (whole) / its sums | 12 / 12 | 6 / 6 | |
| `UpgradeService` (whole) | 12 | 6 | |
| - stacks / `_offersCreated` / tome levels | 12 / 12 / 12 | 6 / 6 / 6 | |
| - evolutions taken (`_evolved`) / `EvolutionsTaken` | 2 / 12 | 1 / 5 | |
| - `BooksGranted` | 0 | 3 | |
| - an offer open at the gate drawn again | | | `TheLegacyEngineIsRestoredWithItsOpenOffer` |
| - the legacy engine's one weapon | | | `TheLegacyEngineIsRestoredWithItsOpenOffer` |
| `WeaponLoadout`: levels / global record | 12 / 0 | 6 / 6 | |
| `WeaponRuntime`: stat sums / `AttacksMade` | 12 / 8 | 6 / 6 | `AWeaponMidCooldownIsRestored` (`AttacksMade`) |
| - `_cooldown` | 0 | 0 | `AWeaponMidCooldownIsRestored` |
| - fired counters / last strike | 0 / 0 | 4 / 6 | |
| `HealthState` (whole) / the health held | 12 / 12 | 6 / 6 | |
| - the ward | | | `ABudgetTheMagnetAndAWardAreRestored` |
| `HeroStamina` | 0 | 0 (24*) | `ABudgetTheMagnetAndAWardAreRestored` |
| `HeroMotion` (whole) / the position | 12 / 12 | 6 / 6 | |
| `AbilityRuntime` (whole) / `Remaining` / `UsesMade` | 1 / 1 / 0 | 6 / 3 / 6 | |
| `MomentumState` | 2 | 1 | |
| `HeroDash` | 0 | 3 of 24* | |
| `RetortState` | 1 | 2 | |
| `KindleState` | 0 | 2 of 24* | |
| `PitEruptionClock` | 12 | 6 | |
| `EmberMineField` (whole) / the count laid | 6 / 6 | 3 / 3 | |
| `GroundDrops` (whole) / the serial | 0 / 0 | 6 / 6 | `ABudgetTheMagnetAndAWardAreRestored` (the magnet's first serial) |
| `EncounterProgress` (whole) / the number | 0 / 0 | 6 / 6 | |
| `RelicRuntime` | | | `ASpentSecondWindStaysSpent` |
| `RunLoot`: moments / secured / gift owed / last floor cleared / items | | | `TheSatchelAndTheBankAreRestored`, each |
| `RunBank`: the ledger | | | `TheSatchelAndTheBankAreRestored` |

How to read it:
- A climb counts once, however many of its gates differ. A climb that reached no gate cannot fail: clumsy hands reach a gate
  in 6 of the 12 climbs.
- \* These rows were run again with the graph over careful and clumsy hands (24 climbs). Clumsy hands alone never brought
  a Beaconkeeper or a Riftblade dash to a gate.
- **Every piece fails at least one proof.** A 0 in the floors column means the six-stage climb happens not to read that piece
  on the floors below:
  - counters (only a report reads them);
  - the global record (it matters only to a weapon picked up after the gate, and these climbs hold three by then);
  - the drops' serial (the magnet is off as shipped);
  - the cooldowns (every weapon is ready again at a gate);
  - the budget (off as shipped).
- **`Seed` and the shares are not left out on their own.** `WeaponLoadout.TryAdd` derives the seed again (`SeedFor`) and
  `HandShares` derives the shares, so their restore sets back the same value. They are kept so the checkpoint is exact on
  its own.

### What the simulation carries itself

`ClimbRestoreResearch.WhatTheSimulationCarries` leaves each carried field out in turn. It runs careful and clumsy hands,
seeds 1-3, six heroes and every gate: 36 climbs. The fields were found in cuts at gates 1-3. Fields that only a floor 4 or 5
rule sets (`_ruleClock`, `_ashTideCounted`) were carried but not left out.

| Field | Climbs that differ without it | What it stands for in the game |
|---|---|---|
| `_seconds`, `_floorStartedAt` | 27 of 36 (without `_seconds` the floor's clock runs backwards and the simulation throws) | the simulation's fixed-step clock. The game's floor clock starts again on the resumed floor and needs nothing |
| `_dice`, `_lapseUntil`, `_nextLapseAt` | 27 of 36 each | the pilot's human hands, whose dice run on across gates (section 5). The game has none |
| `_chestIndex` | 14 of 36 | **`ChestSpawner._chestIndex`**, the chests' stream index (section 2). The scene must carry it |
| `_chestY` | 16 of 36 | **A chest left closed at the gate.** It stays where it stood until the floor below's first wave places the next one, and the hero can still open it. The scene's `ChestSpawner` keeps it the same way. The scene must carry it (spot, reward, open), or the lead decides a resume drops it |
| the other 35 (aims, marks, the floor above's rule and gate positions, the wait's tallies, `_frame`, the walk step's heading, `_lastHeroHit`, `_lastStrike`, the chest's other fields) | 0 of 36 each | leftovers of the floor above, or read only after the floor below sets them again |

The walk step's heading (`_dashHeadingX/Y`, `_lastHeadingX/Y`, `HeroMovementInput`'s in the scene) never changed a climb here.
It is listed so the scene can decide.

### What is left for the scene (step 2b)

1. **`RunStartRequest`** carries "resume" and the seed (today it carries neither).
2. **`CombatSetup.Awake`** loads the checkpoint before anything is built and drops it with its reason when it is not `Resumed`.
   On a resume it then:
   - builds the run with the checkpoint's seed, hero and tier;
   - builds `RunBank` with **`resumedClimb: true`**;
   - never calls `CatchUpToStartFloor` (a deeper start's catch-up levels): the restore replaces them.
3. **`EncounterController.Initialize`** at the checkpoint's floor. Today `DescentStart.IsStart` allows only the map choice's
   floors, so a resume at floors 4-6 needs its own path. It needs:
   - `StartFloorNumber` set to the checkpoint's `startFloor`, not to the floor resumed;
   - `_roomsClearedOnEarlierFloors` from the checkpoint;
   - `_hallsOnEarlierFloors` from `DescentFloor`, checked against the checkpoint's, as the simulation checks it;
   - its `EncounterProgress` handed to `RestoreClimb` (it is private today).
4. **The restores, in section 10's order, before the first wave forms.** The first wave forms round the hero, so
   `HeroMotion.RestoreClimb` must come first, then the hero's transform from it.
   - The listeners must be wired before `UpgradeService.RestoreClimb` raises `WeaponAcquired` for each weapon picked up:
     `AttackController`'s and the Riftblade's Daggers' reach (`RiftbladeReachRule.Extend`).
   - The listeners must be wired before `HeroStats.RestoreClimb` raises `Changed`: `HeroStatsBinding`.
   - `AbilityController`'s slots in order (skill 1, then 2 and 3) take `abilities`.
   - The Ember Mines' field is `AttackController`'s. It must exist with the checkpoint's count before the first lay.
5. **Filling the sections at the write.** `WriteClimbCheckpoint` fills only step 1's fields. Each section is one call:
   `Run.CaptureClimb(state)`, `Upgrades.CaptureClimb(state)`, `HeroStats.CaptureClimb()`, and so on. The scene's objects that
   hold them are named in the table above.
6. **The views refreshed** after the restore: `RunState` raises nothing, and the HUD, the XP bar, the weapon cards and the
   skill buttons read the state afresh.
7. **The scene's own state** listed under "Left out", carried by fields of the checkpoint the scene adds.
8. **`FoundryMap.OutworksChannelOpen`** set from the checkpoint (section 4).
9. **Telemetry's continue event.**

### For the lead to decide

1. **Step 1's flat fields:** `health`, `maximumHealth`, `stamina`, `weaponIds`, `weaponLevels` are written as floats and ids.
   Step 2a's restore reads the sections (`healthState`, `staminaState`, `loadout`) instead. Drop the flat ones in step 2b,
   or keep them for a reader of the file.
2. **The result screen's item deposits** across a resume (see "Left out").
3. **An offer open at the gate** is drawn again at its index from the restored state. It is the same offer unless something
   changed the eligible cards between its draw and the gate. The game opens no offer after a floor's sweep, so this should
   never happen; the restore throws if the offer cannot be drawn.
4. **The floor-kind decisions** (open map, Outworks, new floors on floor 1): the six-stage climb plays none of them, so the
   proof does not cover them. They decide floor 1 only, which a resume (floor 2 or deeper) never replays.
5. **The gear at resume (section 7):** `AbilityRuntime.Cooldown`, the shares and the reaches are restored as the gear left
   them at the gate. Gear changed at the Anvil between the kill and the resume would not apply to them, while the binding's
   maximums would follow the new gear. Decide with section 7.
6. **A chest left closed at the gate** stays on the floor below in the scene and in the simulation, and it can still be opened
   there. A resume carries it (`ChestSpawner`'s spot, reward and open flag, beside `_chestIndex`) or drops it.
7. **The proof's own scope.** `CarrySimulation` copies the simulation's value fields that the fresh build left apart. That
   is the simulation's stand-in for the scene and its pilot, listed above. The game's objects come only through
   `ClimbStateData`, and the graph test holds every difference to the listed leftovers.

## 11. Step 2b: the scene resumes (2026-12-17)

Behind `development/resume.txt` only, as step 1. Without the file nothing changes: `_climb` stays null, `IsResumedClimb` is
false, and every new branch in `CombatSetup` is keyed on one of the two. A release build reads, writes and deletes nothing.

### When

`CombatSetup.Awake` reads the checkpoint right after the profile and the map choice's request, before the hero is chosen
(`LoadClimb`).
- **A map the player chose** (`RunStartRequest` pending: a deeper map, another hero or tier, a language reload) is a new run.
  The checkpoint is cleared unread.
- **No checkpoint:** a fresh run, silent.
- **A checkpoint that cannot be resumed:** one warning, `[Climb] the checkpoint was not resumed (<why>): a fresh run starts.`,
  and it is cleared. The reasons (`ResumeProblem`), in order:
  - the read itself (`Damaged`, `AnotherBuild`, `NewerFormat`);
  - the state does not parse, or is another `ClimbStateData` version;
  - the tier is not open, or the hero is not playable, by id;
  - **the profile's climb ledger is another climb's** (`ProfileGear.ClimbSeed` is not the checkpoint's seed). Section 8's
    ledger starts over for another climb, so resuming then would bank the resumed floors' loot again;
  - the chain of floors changed (`floors-4-5.txt`, the new `placesNewFloors` field);
  - the floor is not on the chain, or the halls above it differ from the checkpoint's (as the simulation checks them);
  - the first weapon is not the run's (`start-weapon.txt` changed);
  - the Outworks' channel was open (section 14).
- **Otherwise the climb resumes at once,** with no panel. Where the offer is shown is the owner's (section 7).

### What the resumed run is built with

- The checkpoint's hero, tier and seed. No map choice, no catch-up (`CatchUpToStartFloor` never runs), no gate arrival.
- `RunBank(resumedClimb: true)`.
- `DeepestFloorClearedAtStart` and the run id from the state. `CombatSetup.RunId` falls back to the checkpoint's, so the
  result screen's offer keeps the run's id.
- **The gear from the profile, as today.** Section 7's question stays open.
- `EncounterController.Initialize` at the checkpoint's floor, as a deeper start enters it (`DescentFloor`, the halls above
  it), its first encounter deferred. `DescentStart.IsStart` is not on this path (only the map choice reads it), so floors 4-6
  resume the same way.

### The order

1. **In `Awake`, after the kits and the shared weapons, before any view** (`RestoreClimbState`), section 10's order:
   1. `RunBank` (the ledger), then `RunLoot`.
   2. `RunState` (silent).
   3. `HeroStats`: its `Changed` reaches the binding, which sets the maximum health, the walk and the bar.
   4. `UpgradeService`: each weapon picked up is announced, and the listeners are already wired: `AttackController.AddWeapon`,
      the Riftblade's reach, the Beaconkeeper's mark and the kit's signature.
   5. `HealthState`, `HeroStamina`.
   6. The skills by slot (1-3), the relic, the stride, the dash, the Retort, the kindling, `GroundDrops`, and the Ember Mines'
      field with its count (`AttackController.RestoreMines`).

   A run and a checkpoint that disagree on what they hold (a skill, a relic, a dash, a kit) throw.
2. **Last in `Awake`** (`FinishResume`), after `Initialize` and every service:
   1. `EncounterController.RestoreClimb`: the floor the climb began on, the rooms on earlier floors, `EncounterProgress`; the
      halls are checked again.
   2. The hero's walk and transform (`HeroMovementInput.RestoreClimb`), then the camera. The first wave forms round the hero.
   3. The pit's clock, the chests. (`FoundryMap.OutworksChannelOpen` is no longer restored: a checkpoint with the
      channel open is refused, section 14.)
   4. The first encounter begins, or waits for an offer the gate left open.
3. **The views.** `RunState` restores silently. The HUD, the XP bar, the weapon badges and the danger readout read the run
   in `Start`, after `Awake`, so they see the restored run. The views made in `Awake` are made after the restore too.
   `HeroFeelView` and `RunFeedbackView` do not hear the restored weapons arrive (on purpose: nothing is celebrated).

**A restore that throws** (a card, a skill or a relic this build or profile does not have): one warning, `[Climb] the
checkpoint for floor N could not be restored (...)`, the checkpoint cleared, and the scene loads again for a fresh run.

**The smallest API added:**
- `EncounterController.ClimbResume.cs`: `HallsBefore`, `CaptureProgress`, `RestoreClimb`.
- `ChestSpawner.ClimbResume.cs`: the chests' index and counters.
- `AttackController.RestoreMines` and `HeroMovementInput.RestoreClimb`.

These two files are named `ClimbResume.cs`, not `Resume.cs`: `Tools/CombatChecks` compiles `Combat/*.Resume.cs`, and these are
MonoBehaviours.

### The write

`WriteClimbCheckpoint` fills every section by its owner's `CaptureClimb` (`CaptureClimbState`). A capture that throws clears
and warns, as a failed write does.

`ClimbStateData` is version 3:
- step 1's flat `health`, `maximumHealth`, `stamina`, `weaponIds` and `weaponLevels` are dropped (nothing read them; section
  10's decision 1);
- `placesNewFloors` and `chest` (the chests' index, opened, books) are added.

### Telemetry

A resumed run writes no `run_start`, and its recorder is not begun, so the resumed part writes no events and no `run_end`. The
killed scene's `run_interrupted` is the last line of the run in the log. A continue event needs `TelemetrySession.BeginRun` to
take an existing run id, and a schema line. **Left for later.** (Done in section 12: `run_resume`.)

### Still not carried, and why

- **A chest left closed at the gate** (section 10's decision 6) is dropped. The resumed floor enters without the descent's
  one-second wait, and its first room places its own chest at once; the uncut climb's does so a second later. The index is
  kept, so every later chest holds what the uncut climb's would.
- **Counters only a report reads:**
  - the kit counters (`PassiveKills`, `ArmourPrevented`, `RetortDealt`, `ArcJumps`, `ArcDealt`, `OverclockSeconds`,
    `KindleDealt`, `Marks`, `MarkDealt`, `MarkedKills`);
  - `RiposteTurned`, `RunTelemetry`'s counters (the telemetry's: done in sections 12-13).

  The resumed part writes no telemetry. (Done in sections 12-13.)
- **The unlock feats' counts** (`SlamsTaken`, `ThreeKillStrikes`, `SwiftElites`) start again at 0. A hero whose feat is
  checked at a later floor's clear needs the floors above counted again. (Done in section 16.)
- **Leftovers of the floor above:** the Beaconkeeper's mark, the walk step's heading (it never changed a climb, section 10).
- **As section 10:** `LastSelected`; `RunBank.ItemDeposits` (done in section 16).
- **The floor-kind decisions are not stored.** They are floor 1's, and a deeper start decides none.
  - A climb whose floor 1 played M1's new floor (`PlaysNewFloor`) resumes without the Bell's and the ash's services. They
    stand idle off that map anyway.
  - `PlacesNewFloors` is checked, not carried.

### For the owner

- Where the offer to resume is shown, and whether the player may decline it (section 7). Today it resumes at once.
- The gear between the kill and the resume (section 7, section 10's decision 5). The maximums follow the profile's gear at the
  resume, while the shares, the cooldowns and the reaches are the gate's.

### For the lead to check in Unity

- **The PlayMode tests** (`ClimbCheckpointFlowTests`):
  - `ADescendWritesTheFloorBelowAndTheRunsEndDropsIt` (changed: the sections, and the warning for the old file);
  - `WithoutTheFileNothingIsWritten` (unchanged);
  - `AKilledClimbGoesOnAtItsCheckpointsFloor` (new): floor 1 to its gate, Descend, the scene unloaded and the process's
    statics cleared, the scene loaded again. The run equals the record:
    - level, experience, gold, secured gold, the bank, upgrades applied;
    - health and its maximum, each hero stat;
    - the weapons' ids, levels and stats;
    - the floor, the rooms and halls above it, the start floor, the run id.

    The profile's gold does not move, and the checkpoint stays;
  - `ADamagedCheckpointStartsAFreshRunWithOneWarning` (new);
  - `WithoutTheFileACheckpointIsNeitherResumedNorTouched` (new). Without the switch the file is left alone and not resumed.
    The fresh climb then moves the profile's ledger, so the ledger check refuses that checkpoint if the switch comes back.
- **The tests play the hall arena** (legacy engine, one weapon, no pit). A foundry climb's resume is not proven in a scene:
  - two or three weapons announced and wired;
  - the tomes;
  - the pit's clock;
  - a Riftblade or a kit hero.

  The calls are the ones the simulation proves. Worth one foundry run by hand with `resume.txt`: kill the app on floor 2 and
  check the weapon badges, the skill buttons, the XP bar and the camera.

## 12. Step 2c: the foundry resume and its telemetry (2026-12-17)

Behind `development/resume.txt` only, as steps 1 and 2b.

### The foundry resume in a scene

`FoundryClimbResumeFlowTests.AKilledFoundryClimbGoesOnWithItsWeaponsTomesAndPit` (PlayMode) plays what section 11's tests
did not: a foundry climb, built by category, with more than one weapon.

- **The floor is the shipped one,** not a development floor. A start-floor file (`Resources/Development`) is a chain of its
  own: `EncounterController.ResolveStartFloor` answers 1 for any floor but the scene's, so `ResumeProblem` refuses its
  checkpoint ("floor 2 is not on this run's chain"). The test plays `Gameplay.unity`'s floor 1 (`floor_ember_halls`, seven
  rooms, the pit) with `FoundryRunDriver`'s seed, its clock started at 215 s so the gate does not wait (as
  `FoundryDescentFlowTests.TheShippedClimbPlaysThroughToTheEndOfTheFinalSwarm` starts it).
- **The build.** Before the first room it asks bonus offers (`RunState.GrantBonusUpgrade`, the forge's Temper's own grant)
  and takes a new weapon's card, then a new tome's, until the run holds two weapons and a tome. Every other offer takes its
  first card, as the driver does.
- **The gate.** Floor 1 driven to its gate, the gate's wave felled, the gate walked out of, Descend. The run is read in the
  Descend's frame. The app is killed as section 11's test kills it (the scene unloaded, the statics a new process loses
  cleared), and the scene loaded again.
- **What must equal the record** as the load returns:
  - each loadout slot's weapon id and level, and its runtime's damage, interval, range and crit chance;
  - every tome's level and the tomes held;
  - the stat sheet's seven stats, the health and its maximum;
  - the level, experience, gold, secured gold, the bank's deposits, the upgrades applied and the bonus upgrades;
  - the hero, the tier, the seed, the floor and the run id;
  - the pit's clock, within two frames (the resumed floor's first wave may run it as the load returns).
- **The weapons the hero swings.** The hero's `AttackController` fires every slot, and each is the loadout's own runtime
  (`AttackController.WeaponAt`, a new internal accessor for tests). Checked at the gate and after the resume.
- **The HUD.** `LoadoutBadgesView` (the top panel's weapon and tome badges) is built in `RunHud.Start`, after the restore in
  `Awake`. It shows every restored weapon with the same name and level as at the gate, and every tome at its level. **No
  view needed a fix.** One difference stays: the tomes' badges are drawn in the order they were taken, which the checkpoint
  does not keep, so after a resume they stand in the catalogue's order. The test compares them as a set.
- **The profile** holds the gate's gold on disk, unchanged by the resume.

### The resumed run's telemetry: `run_resume`

Section 11 left the resumed part unlogged. Now:

- **`TelemetrySession.ResumeRun(runId)`** sets the session's run id to a run an earlier launch began. It does not count
  `RunOrdinal`.
- **`RunTelemetry.Resume(runId, floor)`** begins the recorder under that id. It writes **`run_resume`** in place of
  `run_start`, with `floor_index` (the floor it goes on at), `start_floor`, `hero_id`, `seed`, `tier` (always, Forged too:
  the event is new) and `run_level`.
  - No `lifetime_run` is counted: the install's run count stays the first launch's.
  - `first_kill` and the floors above are never reported again: `_lastFloorCompleted` starts at the floor above.
  - Every later line is written as after `run_start`, through to `run_end` or the next `run_interrupted`.
  - Once only, and `Begin` does nothing after it. A null or empty id, or a floor number below 2, throws.
- **`RunTelemetryBridge.Resume`** forwards it.
- **`CombatSetup.BeginRun`** calls `Resume(RunId, checkpoint floor)` on a resumed climb instead of `Begin`. `RunId` reads the
  checkpoint's id (`_fallbackRunId`) until the recorder holds one, so the run keeps one id over any number of resumes. A
  restore that failed in `Awake` writes nothing (the scene loads again for a fresh run).
- **The schema stays 2.** As every addition since 2026-11-25, `run_resume` is a new event. `docs/10` lists it.

A resumed climb's log is now:
1. The first launch: `run_start` ... `extract_choice` (descend) ... `run_interrupted`.
2. The next launch, in its own session: `run_resume` under the first launch's run id, then floor 2's lines, through to
   `run_end`.

**`run_end`'s counters are the resumed part's:** `floors_completed`, `rooms_completed`, `kills`, `horde_kills`, the times and
the skills' uses. The run's own numbers are whole: level, gold, banked, the build. A reader joins the two parts by run id.

### Tests

- `RunTelemetryTests.AClimbResumedInALaterLaunchGoesOnUnderItsRunIdWithRunResume` (EditMode and CombatChecks). A first
  launch descends and is killed. A second launch's session resumes under `s1-1`. Checked:
  - `run_resume`'s keys and values;
  - no `run_start` and no `first_kill`, and a late floor 1 clear not reported;
  - no second install run;
  - `run_end` with the resumed part's counts and the run's own gold;
  - the arguments refused, the resume taken once;
  - Forged writes `tier` too.

  `AssertLogShape` now lets `run_resume` open a run.
- `TelemetrySessionTests.AResumedRunGoesOnUnderItsOwnIdWithoutCountingARun` (EditMode and CombatChecks).
- The PlayMode test above reads the telemetry file (`TelemetryFlowTests.ReadLog`) after a second kill on floor 2. It checks:
  - one `run_start` for the run id, two `run_interrupted` (one per kill), one `run_resume` after the first;
  - `run_resume`'s floor 2, start floor 1, hero, seed, tier and level;
  - every line from `run_resume` to the second `run_interrupted` under the run's id, floor 2's `room_start` among them.

  In the test both scenes share one session: `TelemetryRuntime`'s session is a static the kill does not clear, as section
  11's test kills. On a phone the resume is a new session.

### Without `resume.txt`

Nothing changes. `IsResumedClimb` is false, so `BeginRun` calls `Begin` as before. `Resume` and `ResumeRun` are reached from
no other path. `AttackController.WeaponAt` is read only by the test. The EditMode suite's existing telemetry tests pass
unchanged, `AssertLogShape` included.

### Still not carried, or not read

- **The readers of the log** do not join the two parts yet:
  - `DevicePull` reads a run from its own session's lines (`IsOwnRun`). The killed part is an interrupted run; the resumed
    part's lines (a later session, an earlier session's run id) are left out, as `reward_result` "left" is.
  - `Pull-DeviceEvidence.ps1` counts the killed part's `run_interrupted` and the resumed part's `run_end` as two ends.

  Reading a resumed climb as one run is for when the resume ships. (Done in section 13.)
- **`run_end`'s counters** are the resumed part's (above). `RunTelemetry`'s counters are not in the checkpoint (section 10).
  (Done in section 13.)
- **`first_death`'s `lifetime_run`** is null for a resumed run that falls: the run was counted by the launch that began it.
  (Done in section 13.)
- **An offer open at the gate** is drawn again by the restore (section 10). The resumed recorder logs it as
  `upgrade_offered`, so it may appear twice under the run id. The game opens none after a floor's sweep. (Done in section 13.)
- **A restore that fails in `FinishResume`** (after `BeginRun`) writes `run_resume`, then the reload's `run_interrupted`.
- **The tomes' badge order** (above).
- As section 11 for the rest: the chest left at the gate, the kit counters, the unlock feats' counts, `ItemDeposits`,
  `LastSelected`.

### For the lead to check in Unity

- **PlayMode:** `FoundryClimbResumeFlowTests.AKilledFoundryClimbGoesOnWithItsWeaponsTomesAndPit` (new, aimed at under 120 s; its
  timeout is 180 s). If it fails on the build, the 60 bonus offers did not bring a weapon or a tome; if it fails on
  "floor 2's first room", the resumed floor's first encounter did not begin within 10 s.
- **PlayMode, unchanged but touched by `CombatSetup.BeginRun`:** `ClimbCheckpointFlowTests` (all five), `TelemetryFlowTests`,
  `SkillTelemetryFlowTests`.
- **EditMode:** `RunTelemetryTests` (one new test, and `AssertLogShape`), `TelemetrySessionTests` (one new test).
- **By hand,** as section 11 asks: a foundry run with `resume.txt`, the app killed on floor 2, and the skill buttons, the XP
  bar and the camera checked. The test covers the weapon badges.

## 13. Step 2d: the run's telemetry carried (2026-12-17)

Behind `development/resume.txt` only, as steps 1 to 2c. Section 12's list of what the log's readers could not join is the brief.

### The counters ride in the checkpoint

`ClimbStateData` is version 4. Its new section `telemetry` (`ClimbStateData.TelemetryData`) holds `RunTelemetry`'s per-run
counters at the gate:
- `kills`, `floorsCompleted`, `roomsCompleted`, `hordeKills`, and the floor's rooms since its last `floor_complete`;
- the run's active, choice, pause and background seconds, and the floor's active, choice and pause seconds since its last
  `floor_complete` (the gate's checkpoint panel counts for the floor below, as in an uncut climb);
- the burn's, the bleed's and the dash's counts and the dash's hold;
- each skill slot's uses;
- the install's run number (`lifetime_run`, with whether it was known);
- the index of the open offer whose `upgrade_offered` was already written (-1 for none).

Times are doubles kept by their bits as a `long` (`ClimbBits.OfDouble`, `ClimbBits.Double`), so the text round trip is exact,
as the floats' (`ClimbRestoreTests.TheStateSurvivesItsTextExactly` now checks the doubles too).

**The code:**
- `Analytics/RunTelemetry.Resume.cs` (new, `partial`): `internal CaptureClimb()`, not held when nothing is recorded (before
  `Begin`, after the run's end).
- `RunTelemetry.Resume(runId, floor, carried)` (internal overload): sets the counters back before `run_resume` is written.
  Counters no run can hold (a negative count, a time that is NaN, infinite or negative, more than three skill slots) throw
  `ArgumentOutOfRangeException` before anything is written. Null or not held: the resumed part's counters, as
  `Resume(runId, floor)` (section 12), which is unchanged.
- `RunTelemetryBridge.CaptureClimb` and `Resume(runId, floor, carried)` forward them.
- `CombatSetup.CaptureClimbState` fills `state.telemetry` from the bridge.
- `CombatSetup.BeginRun` calls the overload with `_resume.telemetry` through `RestoreClimbStep`. A section that throws fails
  the resume as any other section does: one warning, the checkpoint cleared, the scene loaded again for a fresh run, and no
  `run_resume` written.

**Result:** a resumed run's `run_end` reports the whole climb's floors, rooms, kills, horde kills, skill uses and times, as
an uncut run's would. The resumed floor's `floor_complete` reads the gate's panel seconds as an uncut climb's floor 2 does.
`pulses`, `momentum_crits` and the build were already whole (the weapons' and the stride's own counters are restored, section
10).

### What the times mean across a kill

**The run's clock stops at the checkpoint (the gate's Descend) and goes on at the resume.**
- The wall-clock gap between the kill and the next launch counts nowhere, not as background either.
- The play between the Descend and the kill is not counted either. That floor is played again from its start, as the run's
  state is. Only the killed part's `run_interrupted` holds those seconds, and its kills are not in `run_end`.
- So `run_end.active_sec` is the gate's active seconds plus the resumed part's, and `run_end.active_sec` less the floors'
  `floor_complete.active_sec` is still the floor it ended on (the identity `DevicePull` reads a death's floor by).
- A second kill and resume carries the same way: the resumed recorder's counters are captured at the next gate.

### `first_death` and the duplicate offer

- **`lifetime_run`** is carried, so a resumed run that falls as the install's first death writes `first_death` with the
  run's own number (the launch that began it counted it). Without install counters at the gate it stays null.
- **The offer left open at the gate** is not logged twice. The capture keeps the open offer's index when its
  `upgrade_offered` was written. `ReportUpgradeOfferIfNew` takes an offer at that index as reported. This is safe: offer
  indices only rise within a run (`UpgradeService._offersCreated`), the restore draws the open offer again at its own index,
  and the field is -1 on every run that was not resumed with counters, so nothing else ever matches it. Its pick is logged
  as usual (`upgrade_selected` with that `offer_index`).

### `DevicePull` reads a resumed climb as one run

A run's lines are those under its run id across sessions:
- its own session's (`IsOwnRun`, as before);
- and, from a later session, every line from that session's first `run_resume` under the id on.

A later session's line under an earlier id with no `run_resume` before it in that session (`reward_result` "left") is still
nobody's.

**The parts.** The run's own session comes first, then each resumed part in the order it began; within a part, by `seq`.
At each `run_resume`:
- `Resumes` is counted;
- the part before is no end: the result, cause and seconds are cleared and the run's end moves to its last line;
- the floor resumed and any below it are dropped from the floors cleared, and the finale with them if it was there. That
  floor is played again from its start, and `run_end.floors_completed` (now the whole climb's) counts it once.

**The gaps.** The time from the part before's last line to the resumed part's opening (its first wave and a second, or its
first five seconds) is out of play. A long frame or a `[Perf]` window there (the app dead, then loading the resume) is not
judged.

**The report.** `DeviceEvidence.ResumedRuns` and `Resumes` count the owner's resumed runs. The floor row's basis says
"N runs of them killed and resumed (M resumes), each read as one run" when there are any. Nothing changes without one.

### `Pull-DeviceEvidence.ps1` counts a run once

The run lines (`run_start`, `run_resume`, `run_interrupted`, `run_end`) are grouped by run id and put in order: the run's own
session first, then the later sessions as they began, each by `seq`, whatever order the files are read in. A run is interrupted
when the last of them is `run_interrupted`. (Until 2026-12-22 it was the `run_interrupted` lines less the `run_resume` lines, which
hid a run resumed after a hard kill, which writes no `run_interrupted`, and interrupted again.)
Resumes get a line of their own, only when there are any. There are no tests of the repo's .ps1 scripts, so the script was
run with `-FromFolder` on a small fixture:
- a Vanguard climb killed on floor 2, resumed, won;
- an Ilya climb killed on floor 3, resumed, killed again, resumed, died;
- a third run killed on floor 1 and never resumed.

Before (`HEAD`'s script):

```
    4 sessions; runs begun: hero_cinder_arcanist 1, hero_vanguard 2; ended: defeat 1, interrupted 4, victory 1; floors cleared: floor 1 2, floor 2 2, floor 3 1
    deaths by run_end's cause: killed_by:pit_eruption 1
```

After:

```
    4 sessions; runs begun: hero_cinder_arcanist 1, hero_vanguard 2; ended: defeat 1, interrupted 1, victory 1; floors cleared: floor 1 2, floor 2 2, floor 3 1
    resumed after a kill (docs/75, development/resume.txt): 2 runs, 3 resumes; each begun and ended once above, a run_interrupted counted as an end only where nothing of the run follows it
    deaths by run_end's cause: killed_by:pit_eruption 1
```

On the sample pull `Tools/CombatChecks/DeviceSamples/device-20261112-182500` (no resume) both scripts print the same lines
(diffed). "floors cleared" stays a count of `floor_complete` lines by eye: a floor cleared before a kill at its gate and again
after the resume is counted twice there. The batch report (`DevicePull`) reads it once.

### Tests

- **EditMode and CombatChecks:**
  - `RunTelemetryTests.AResumedClimbCarriesItsCountersTimesAndInstallRunThroughTheCheckpoint` (new). A first launch clears
    floor 1, waits 3 s at the gate, descends with an offer open, and the counters are captured. It then plays on and is
    killed. A second launch draws the offer again and resumes with the counters. Checked:
    - no second `upgrade_offered`, its pick logged;
    - floor 2's `floor_complete` with the gate's 3 choice seconds;
    - `run_end`'s floors 2, rooms 2, kills 3, `active_sec` 16 (10 before the Descend, 6 after the resume; the killed
      launch's 5 s on floor 2 left out), skill 1's uses 2;
    - `first_death`'s `lifetime_run` 1;
    - nothing carried reads as section 12;
    - counters no run holds are refused before anything is written.
  - `RunTelemetryTests.AClimbResumedInALaterLaunchGoesOnUnderItsRunIdWithRunResume` (section 12's) is unchanged: it resumes
    without counters.
- **CombatChecks only:**
  - `DevicePullTests.AKilledAndResumedClimbIsReadAsOneRunWithItsResumes` (new): the two climbs above (one resumed once, one
    twice, with a floor cleared before a kill at its gate). Two runs with 1 and 2 resumes; each floor once; the death on
    floor 3 at 600 - 515 = 85 s; the Descent's 618 s; the report's sentence. Four long frames: two in play (before the kill,
    after the resume's opening) and two out of it (the app dead, the resume loading).
  - `ClimbRestoreTests.TheStateSurvivesItsTextExactly` (extended): the doubles' bits.
- **PlayMode:** `FoundryClimbResumeFlowTests.AKilledFoundryClimbGoesOnWithItsWeaponsTomesAndPit` (extended):
  - In the Descend's frame the recorder holds floor 1's floor, rooms, kills and active time, and the checkpoint's
    `telemetry` equals them.
  - As the resumed load returns, the recorder holds the same counts, skill uses and `lifetime_run`. Its active seconds are
    the gate's, or at most two frames more. Choice, pause and the floor's choice seconds are not below the gate's.
  - The second kill's `run_interrupted` reads at least the gate's active seconds.

### Without `resume.txt`

Nothing changes:
- `_climb` is null, so `WriteClimbCheckpoint` returns before `CaptureClimbState`, and `CaptureClimb` has no other caller.
- `IsResumedClimb` is false, so `BeginRun` calls `Begin` as before.
- `_offerReportedBeforeResume` stays -1 and no offer has a negative index, so `ReportUpgradeOfferIfNew` reports as before.
- `DevicePull` and the script read a log without `run_resume` exactly as before: every existing `DevicePullTests` test passes
  unchanged, and the script's output on the sample pull is the same line for line.
- The full CombatChecks suite passes, the EditMode telemetry tests among them.

### Still not carried, or not read

- **The kit counters** (`HeroKitKeys`: the retort's, the arcs', the beacon's, the shared weapons' `run_end` keys) are the
  `HeroKit`s' own, not the recorder's: still the resumed part's (section 11).
- **The skills' rate on the device.** `DevicePull` counts the killed part's skill uses after the Descend, whose seconds the
  whole climb's `active_sec` leaves out: a slight overcount, only on resumed runs. (Fixed in section 16.)
- **A version 3 checkpoint** (written by an earlier build) is refused with section 11's warning and cleared, as any other
  version is; the envelope's game version already drops another build's checkpoint.
- As section 12 for the rest: a restore that fails in `FinishResume` after `run_resume`, the chest left at the gate,
  `LastSelected`, the tomes' badge order. (The unlock feats' counts and `ItemDeposits`: done in section 16.)

### For the lead to check in Unity

- **EditMode:** `RunTelemetryTests` (one new test; `ReportUpgradeOfferIfNew` changed, so all of them).
- **PlayMode:**
  - `FoundryClimbResumeFlowTests.AKilledFoundryClimbGoesOnWithItsWeaponsTomesAndPit` (extended);
  - `ClimbCheckpointFlowTests` (all five: `CurrentVersion` is 4, and `BeginRun`'s resume goes through `RestoreClimbStep`);
  - `TelemetryFlowTests`, `SkillTelemetryFlowTests` (touched by `BeginRun` and the recorder).

## 14. The review's fixes (2026-12-17)

A read-only review of sections 8-13 found three faults. Each is fixed below, and each fix has a test that failed first.

### 1. A gate is one deposit, and a run's end banks no more than the gate it replays (medium)

**The faults.** The gate ledger (section 8) guarded only the Descend:
- **Scenario A.** A kill after gate N's deposits, before the new checkpoint, replays floor N from gate N-1's checkpoint. An
  Extract at gate N then deposited all of floor N again through `OnRunEnded`. A death on the replayed floor deposited its
  kept share again in the same way.
- **Scenario B.** The gate's gold and its loot were two deposits and two saves (`Run.SecureGold`, then `Loot.Secure`). A kill
  between them left the gate's gold and its ledger mark saved, and its loot not. The replay's Descend found the gate banked
  and only marked the loot: it was lost.

**The fix, (i): one deposit, one save.**
- `RunBank.SecureGate()` is the scene's Descend (`CombatSetup.OnCheckpointChosen`). It secures the run's gold and the
  satchel and holds back the bank's own handlers of those two events. It then decides the gate once (`TryBankGate`), and
  makes one `PlayerProfile.DepositSecured(gold, materials, boosters)`.
- `DepositSecured` adds all three and raises `Changed` once, so one `CombatSetup.SaveProfile` carries the gate's gold, its
  loot and the ledger's gate.
- A gate with nothing to deposit still moves the ledger (in memory, saved with the next change). The deposit has nothing to
  lose, and the bank needs to know its last gate (below).
- Called alone, `Run.SecureGold` and `Loot.Secure` still bank through the events as before. The economy tests use them.

**The fix, (ii): the rule at the run's end.**
- What a run has not secured belongs to the floor past its last gate. The bank keeps that gate in `_gateFloor`: the gate it
  last banked or marked. A resumed bank takes it from its checkpoint (`RunBank.RestoreClimb`: `lootLastFloorCleared`, the
  gate banked before the checkpoint was written).
- If the profile's ledger holds a later gate of this climb (`ProfileGear.GateBankedPast(seed, _gateFloor)`), that gate was
  banked before a kill, and the floor in play is its replay. Its part is in the profile already. So the end deposits only
  secured gold and loot not yet in the profile (none, after a gate), and marks the rest deposited.
  - An Extract at that gate deposits nothing more.
  - A death on the way deposits nothing of the floor's part.
- Past the replayed gate (marked, not banked) `_gateFloor` catches up with the ledger, and the climb banks as an uncut one.
- The run's end is one deposit too: banked gold, secured loot not yet deposited and the kept share, in one
  `DepositSecured`.

**The rule is exact.** In a fresh climb the ledger moves only through `GateBanks`, which sets `_gateFloor` to the same floor.
So the ledger is never past `_gateFloor` and the end banks as before. The ledger can be at most one gate past a resumed
bank's `_gateFloor`: checkpoint N is written after gate N-1's deposit and before gate N's.

### 2. An ended climb's checkpoint is refused (low)

`RunCheckpointStore.Clear` swallows a failed delete, so an ended run's checkpoint could stay on disk with the ledger's seed.

**The fix.** The run's end marks the climb ended in the ledger, in the same three integers:
- `ProfileGear.EndClimb(seed)` sets `ClimbLootMoments` and `ClimbGateFloor` to `int.MaxValue`: every moment and gate of the
  climb banked. `ClimbEnded` reads it.
- The bank sets the mark just before the end's one deposit, so its save carries both. `CombatSetup.SaveResult` saves after
  it anyway.
- `CombatSetup.ResumeProblem` refuses such a checkpoint ("the profile's climb ledger says the climb ended").
- No save version changes. `Restore` keeps the value (`Math.Max(0, …)`), and a fresh climb's `BeginClimb` starts over.
- An older build reads the mark as a ledger past every moment and gate of that seed. It starts over at any other climb, and
  that build has no resume.

### 3. The Outworks' channel is not set on a resume (low)

`FinishResume` set the static `FoundryMap.OutworksChannelOpen` from the checkpoint without its owner
(`EncounterController._channelOpenedBy`). Had it ever been true, no later run would have shut it. At a real gate it is
always false: the phase opens and shuts it.

**The fix.**
- The resume no longer writes the static.
- `ResumeProblem` refuses a checkpoint with `outworksChannelOpen` true ("the Outworks' channel was open at its gate").
- The field stays: the capture writes it and the refusal reads it, so `CurrentVersion` stays 4.
- Section 4's table says so.

### Tests

- **CombatChecks** (`LootLedgerTests`, new, seven new tests; the climb is played as the scene plays it: `SecureGate`, and the checkpoint's
  text restored into a resumed bank):

| Test | Fails without |
|---|---|
| `AGatesGoldAndLootAreOneSaveSoAKillAtItLosesNothing` | (i): the gate as two saves (a kill at the first loses the loot) |
| `AnExtractAtAGateBankedBeforeAKillBanksNothingAgain` | (ii) |
| `ADeathOnAFloorWhoseGateWasBankedBeforeAKillBanksNothingAgain` | (ii) |
| `PastTheReplayedGateTheClimbBanksAsUncut` | an over-wide rule; the uncut climb is the reference |
| `ADeathOnAResumedFloorWhoseGateWasNotBankedKeepsItsShare` | the resumed bank's gate from its checkpoint |
| `TheRunsEndMarksTheClimbEndedInTheSaveOfItsDeposit` | `EndClimb` (finding 2); the end as one save |
| `AFreshClimbBanksExactlyAsTheTwoEventsDid` | (i) as two saves; the rule with `>=` |

  Each was run against those wrong variants first.
- **PlayMode** (`ClimbCheckpointFlowTests`, new):
  - `ADescendBanksTheGatesGoldAndLootInOneSave`: the profile changes once in the Descend, with the gate's gold, its
    materials and the ledger's gate. The save on disk matches.
  - `AnEndedClimbsCheckpointLeftOnDiskIsNotResumed`: a death after a Descend, then the checkpoint's files put back. One
    warning, a fresh run on floor 1, the checkpoint dropped.
  - `ACheckpointWithTheChannelOpenIsNotResumed`: the gate's checkpoint rewritten with the channel open. One warning, a fresh
    run, the static still false.

### Without `resume.txt`

The amounts banked are those of before:
- No bank is made with `resumedClimb`, so `_gateFloor` follows the ledger, and `GateBankedPast` is always false (the rule
  above).
- `SecureGate` deposits what `SecureGold` then `Secure` deposited alone:
  - `AFreshClimbBanksExactlyAsTheTwoEventsDid` compares both over 150 seeds and three ends, gate by gate;
  - it also checks the end against the run's own numbers: `GoldBanked`, secured plus kept materials and boosters.
- The economy tests that pin the deposits use the events and the end, and pass unchanged:
  - `RelicForgeTests.RunBankDepositsSecuredGoldAtTheCheckpointAndTheRestAtTheEnd` keeps its exact list of saves;
  - `RunLootTests`, `MutantsEconomyTests`, `ClimbRestoreTests.TheSatchelAndTheBankAreRestored`.
- What changes is the number of saves: one per gate instead of up to two, and one at the end instead of up to three.
- The ledger's end mark is written in every build's profile. It is read only by `ResumeProblem` and the bank.

### Still not, or not read (both done in section 16)

- **Telemetry's `run_bank` lines** report the run's own numbers (`GoldBanked`, secured plus kept). On a replayed floor's end
  the ledger holds that part back, and the lines still count it. This happens on resumed runs alone.
- **The result screen** lists the replayed floor's loot as banked. It is in the profile, from the gate banked before the kill.

### For the lead to check in Unity

- **EditMode:** `RunLootTests`, `RelicForgeTests`, `RunTelemetryTests` (the bank's end deposit changed).
- **PlayMode:** `ClimbCheckpointFlowTests` (all eight, three new), `FoundryClimbResumeFlowTests` (the Descend and the
  resume changed).

## 15. The resume offer (2026-12-22)

Behind the same `development/resume.txt`, a start that finds a kept climb now asks first. This is option A of
`ArtDirection/2026-12-17/resume-offer/README.md`, the recommended one, built so the owner can try it. The owner has not chosen
between A, B and C, nor approved the words (docs/83 section 2). Without the file nothing here runs.

### What the player sees

- **The offer**, before the map choice: "Your climb was kept: floor N", the floor's picture and the hero's, the tier, a pip a
  floor. Resume is large at the foot; New run is small above it, under a line saying it ends the kept climb.
- **The question** New run opens: what is lost, what stays, and End climb inside the plate. Resume has not moved. The back
  button returns to the offer; it does nothing on the other screens.
- **The notice**, over the map choice, when a checkpoint is there and cannot be resumed: one reason (another version, a newer
  version, damaged, or the game changed) and one button.

### Where it opens

Where the map choice would (`DevelopmentStart.OffersMapChoice`), never after a map was chosen. A start that a development file
decides (`map-choice.txt` "off", a start floor, the autopilot) resumes at once and only logs a refusal, as sections 11-14 say:
the existing resume tests are that path and are unchanged.

A checkpoint the ledger says ended (section 14, finding 2) is dropped without a notice: the player ended that climb.

### How it is built

| File | What |
|---|---|
| `Core/ResumeOffer.cs` | The rules, pure: which screen, what a press, a double tap and the back button do. |
| `UI/ResumeOfferLayout.cs`, `UI/ResumeOfferText.cs` | The rects and the words, pure. |
| `UI/ResumeOfferView.cs` | The screen, from the screens' set and the choice cards' wells. |
| `Core/CombatSetup.ResumeOffer.cs` | The scene's part: the hold and the answers. |

- **The climb is restored in Awake whatever the answer**, and stands frozen under the offer (`RunPause.SetHeld`). Its telemetry,
  its first wave and the screen's stay-awake begin with Resume, which needs no second load.
- **End climb** marks the climb ended in the ledger and saves, then clears the checkpoint, then loads the scene. The mark comes
  first: if the deletion fails, the next start refuses the checkpoint (section 14) instead of offering it again. The fresh scene
  is any fresh run's. What the gates banked stays.
- **A restore that throws** shows the notice over the frozen, half-restored scene; its button loads a fresh one.
- **Double taps:** every screen, and the map choice or a card offer under a closed one, takes no press for .35 s or its own
  delay; a return to the app starts the offer's again. End climb is not where New run was.
- **A kill on the offer** keeps the checkpoint: only an answer changes anything.

### Tests

- `ResumeOfferTests` (EditMode and `Tools/CombatChecks`): the rules, the words, and the layout on four safe areas.
  `RunPauseTests` has the hold.
- `ResumeOfferFlowTests` (PlayMode): the offer to Resume; New run through the question to a fresh start, with the checkpoint and
  the ledger; a restore that fails; a damaged and another build's checkpoint; no checkpoint. **Written with Unity down: compiled,
  not run.**
- `ArtDirection/2026-12-22/resume-offer-built/` holds drawings from the code's rects and the game's atlases, not captures.

### Not done

- No telemetry line says a climb was declined. A `run_declined` event would need the schema and the server; it is worth it only
  if the offer ships.

### For the lead to check in Unity

- **PlayMode:** `ResumeOfferFlowTests`, then `ClimbCheckpointFlowTests`, `FoundryClimbResumeFlowTests`, `MapChoiceFlowTests` and
  the pause's and the level-up panel's flow tests (`RunPause`, `CombatSetup` and two views changed).
- **On the phone:** the back button on all three screens, and the offer's first frames.

## 16. Under fire, and the loose ends (docs/73 tasks 60 and 62, 2026-12-22): as built

Everything here is behind `development/resume.txt`, as sections 9-14. `ClimbStateData.CurrentVersion` is 5; an older
checkpoint is refused with section 11's warning and cleared. The profile's version did not move.

### What the checkpoint carries now

- **The unlock feats' counts** (`Core/UnlockFeats`: the slams taken, the three-kill strikes, the swift elites), so a hero whose
  feat is checked at a later floor's clear unlocks as in an uncut climb.
- **The kits', the skills' and the shared weapons' counts** and `RiposteTurned`, so `run_end`'s are the whole climb's.
- **Each gate's own deposit** (floor, gold, materials, boosters), in place of the three sums. The bank lists what the profile
  took. What a replayed gate held back is not counted, so telemetry's `run_bank` lines say what was really banked.
- **Each item's loot moment, and which items a full bag melted.** On a resume the bank lists the earlier floors' items again: a
  stored one by the piece in the bag, a melted one by its worth. The result screen is then the uncut climb's.
- **The profile's revision and its unlocked heroes** (below).

### The faults found under fire

`ResumeUnderFireTests` plays the bank, the satchel, the run, `ProfileStore` and `ClimbCheckpoints` together over four floors,
in the scene's order. It takes the folder as a kill leaves it at every step of every write: the temporary empty, half
written, whole; the backup deleted; the file moved; each file of a clear deleted. From each it launches again and plays to the end.
The holdings (gold, depth, heroes, materials, boosters, bag) must be the uncut climb's. Each fault below failed first.

1. **The end's kill lost the climb and its end.** `Run.Ending` dropped the checkpoint before the end's deposit was saved. Now
   `Run.Ended` drops it, after `SaveResult`, and only if that save landed. A kill between the two finds a checkpoint the
   ledger refuses: the climb is marked ended in the deposit's own save (section 14).
2. **A profile older than its checkpoint.** With a full phone every save of a climb can fail while its checkpoint, written later
   or smaller, lands. The profile on disk then names the climb before, and the resume was refused as "another climb's". The same
   holds when the profile's file is damaged and its backup is behind. Now:
   - the checkpoint keeps the revision of the profile it saw (`ProfileStore.RevisionInHand`);
   - `ClimbResumeRule.LedgerProblem` lets a climb go on over a profile with a lower one;
   - `RunBank.RestoreClimb` banks the gates and items that profile lacks, each once, by the ledger;
   - `ClimbResumeRule.RestoreProfile` gives it the depth and the heroes those gates unlocked, and the tiers below the climb's;
     since the review (docs/80 i1, i3) on every resume, and before the hero and the tier are checked;
   - the saves that follow are numbered past the checkpoint's (`ProfileStore.RaiseRevision`, docs/80 i2), so the profile is
     never older than it again.
3. **A failed checkpoint write lost the last good one.** It cleared the store (section 9) to keep a gate from banking twice. The
   ledger does that since section 8, so the last gate's checkpoint now stays, and its floors are played again.
4. **A restore that always fails could load the scene for ever,** if the checkpoint's file could not be deleted. Now
   `RunCheckpointStore.Refuse` marks the checkpoint for the session by its folder and text, and `Load` passes over it
   (`CheckpointRead.Refused`). Its files go too, unless no save of the session has landed (docs/80 i4). `RestoreClimbStep` does so for any exception, not two kinds. Each copy is tried at most once a
   session; a later launch may try again.

5. **A start dropped the only copy of a climb.** With no save landing, the checkpoint is all the disk has of what the gates
   banked. The next fresh run, and End climb on the offer, deleted it, and a kill then lost the climb's gold, heroes and items.
   Now `ClimbCheckpoints.Clear` leaves it while a profile waits in memory (`UnsavedProfile`). The profile in hand knows the climb
   is over, so it is neither offered nor told of in that session. Once a save lands, the ledger refuses it and a start drops it.
6. **Two kills wrote over the only copy.** A kill between writing a climb's first checkpoint and moving it into place leaves it in
   the temporary file. The next launch read it there, and its own next write began by writing that file over; a second kill then
   lost the climb. `ProfileStore` had the same fault and lost the last save. Now a load that takes the temporary finishes the
   move first (`SmallSaveFile.FinishWrite`, `ProfileStore.MoveIntoPlace`; a damaged main profile goes aside, not over the
   backup: docs/80 i5). The profile's part of this is not behind the switch:
   it changes which file holds the profile after a kill, and nothing a player sees. The other small saves keep the old order:
   there two such kills lose one save, never the file.

| Test (`Tools/CombatChecks`) | What it holds |
|---|---|
| `ResumeUnderFireTests.AKillAtAnyStepOfAClimbLosesNothingAndBanksNothingTwice` | a kill at every step, an Extract and a death |
| `ASecondKillInTheResumedClimbLosesNothingEither` | a second kill in the resumed climb (`EveryPairOfKillsInOneClimb`, explicit, takes every pair) |
| `TheCopyALaunchReadOutlivesItsNextWrite` | fault 6, both stores |
| `ASaveThatFailsLosesNothingTheCheckpointHolds` | each save failing, or every save from one on |
| `AFloorPlayedAgainOtherwiseBanksEachGateOnce` | a replayed floor that goes otherwise: its gate is the first one's |
| `ADamagedCopyIsSkippedAndTheClimbGoesOnFromTheOthers` | every byte changed and every cut of the profile, the checkpoint and their backups, read in memory; a sample played on |
| `AGateWhoseCheckpointCouldNotBeWrittenKeepsTheLastOne` | fault 3 |
| `AnEndedClimbIsNeverPlayedAgain`, `AnEndedClimbTheDiskDoesNotKnowOfIsNotPlayedAgainInItsSession` | an ended climb, its checkpoint undeletable, its end saved or held in memory |
| `EndingAKeptClimbIsAllOrNothing` | End climb on the offer (section 15): offered again, or over; fault 5 |
| `AFreshRunKeepsTheOnlyCopyOfAClimbTheDiskDoesNotHold` | fault 5 |
| `TheAchievementsCountOneGateOrNothing` | a kill between the checkpoint and `achievements.json` (below) |
| `ACheckpointWhoseRestoreFailedIsNotReadAgainThisSession` | fault 4 |
| `LootLedgerTests`: `TheResultScreenTellsTheWholeClimbsItems`, `TheRunBankLinesSayWhatTheProfileTook`, `WhatTheProfilesFileLostIsBankedOnTheResume` | the lists and lines above |
| `ClimbRestoreTests.TheUnlocksFeatsAreRestored` | the feats |

`EveryDamagedByteAndEveryCutPlayedOn` (explicit) plays the damaged bytes and cuts on; what was run is below. In Unity, written
and not run (the editor's license had lapsed): `ResumeOfferFlowTests.ARestoreThatFailsIsToldAndAFreshRunStarts`, now with a file
that cannot be deleted too; `ClimbCheckpointFlowTests.ACheckpointThatCanBeNeitherRestoredNorDeletedIsTriedOnce`,
`AnEndThatCouldNotBeSavedKeepsTheCheckpoint`, `AGateTheProfilesFileLostIsBankedAsTheClimbGoesOn`; the feats and the skills'
counts in `FoundryClimbResumeFlowTests`; `NewHeroKitTests.EveryCountOfTheKitsSkillsAndSharedWeaponsGoesThroughACheckpoint`.

### A climb killed at every gate of one climb

Section 3's proof cuts a climb once. `ClimbRestoreResearch.EveryGateOfOneClimbInParts` kills one climb at every gate it reaches
and resumes it each time from the state as text, over the five gates of the six-stage chain; the end must be the uncut climb's, field for
field. `AClimbKilledAtEveryGateEndsAsTheUncutOne` is its default sample.

**It covers seeds 1-162, not the 2,000 asked for.** 2,751 climbs of the six heroes were killed 10,691 times, and all ended as
their uncut climbs, field for field: careful hands whole to seed 174, clumsy to 162, and some seeds beyond, to 320. The machine
was shared that night and the parts ran at idle priority. The rest is 24,000 climbs less these. Four parts side by side made 25
to 45 climbs a minute at best, so 8 to 14 hours more. The first 2,491 ran on the build of 541c48ae and the others on
42bf09e6; no simulation rule changed between them.

The files under fire, over two seeds of `ResumeUnderFireTests`' four-floor climb:

| Run | Launches | Wrong |
|---|---|---|
| Every pair of kills, an Extract and a death (`EveryPairOfKillsInOneClimb`) | 14,579 | 0 (3 before fault 6 was fixed) |
| Every eighth byte changed, and every eighth cut (seed 3 twice, from byte 0 and 4; seed 11 once), played on | 25,124 | 0 |

The default test reads every byte and every cut; playing on all of them, not every eighth, was not run.

### One home for each count

| Count | Where it is kept | Why there |
|---|---|---|
| The unlock feats; `run_end`'s counters | The checkpoint only | They mean nothing outside this climb |
| The achievements' run counters | `achievements.json` only, with the floor below their gate (`AchievementEngine.KeepRun`) | The engine that reads them saves them, and its grants, in that file |
| What a gate banked | The profile; the checkpoint's list only where the profile's ledger lacks that gate | The ledger is saved with the deposit |

No count is in two places, so none has to win. The two files can stand a gate apart, and **the checkpoint's floor decides**:
achievement counters kept at another floor are not taken. The run then counts as seen in part and is granted no run-wide "none
of X". It can miss an achievement and cannot be given a false one.

### What else reads a resume

- **The telemetry's readers.** A climb can go on from an older gate than its last resume's: the newer checkpoint damaged, or not
  written (fault 3). `AchievementTelemetry` and `DevicePull` cut each part by itself and counted the floor between twice. They now
  cut the run so far. (The other points of docs/73 section 8.8 are in docs/76 section 3.1.)
- **The resume offer** (section 15). A restore that failed is told once. The fresh start after it, finding the same undeletable
  file (`Refused`), says nothing more. A checkpoint of a climb that another one followed is a leftover like an ended climb's, and
  is not told of either.

### Decided here, for the lead to know

- **A replayed gate gives what it gave the first time,** also when the floor goes better the second time (section 8's rule).
- **While the end cannot be saved, the climb is not over.** A kill then loses the end and leaves the last gate's checkpoint: the
  player replays the last floor. The other choice loses the climb.
- **The feats are read as the gate left them,** so an older profile's heroes come from the checkpoint's list and are not judged again.

### Still not

- **Two climbs on a phone where no profile save lands.** The second climb's first gate writes its checkpoint over the first
  climb's, and a kill then loses the first. The player has been told in each scene that saving fails.
- **A crash in the resume itself, launch after launch.** The mark of fault 4 lives in memory. A checkpoint that crashes the
  process (not an exception: a native crash, out of memory) would crash the next launch too. It needs a count of tries on
  disk, written before the restore and cleared after it. Not built: no such crash is known, and the file is one more to keep.
- The chest left at the gate, `LastSelected`, the tomes' badge order, as section 13.
