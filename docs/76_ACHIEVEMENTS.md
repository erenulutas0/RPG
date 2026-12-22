# 76 - The achievements' core (2026-12-15)

docs/73 task 28. docs/44 sections 4, 5 and 7 define 60 hero achievements (6 heroes × 10) and 18 general ones, and the
engine's contract. This page has five parts:
- **The mapping** (section 2): each of the 78 checked against what the game has. It works as written (W), works with a
  changed condition (C, which), or cannot work (X, why).
- **The engine** (section 1, `Scripts/Progression/Achievements/`, pure).
- **The events** the game must feed it (section 3).
- **The save section** (section 5) and its own file.
- **When each is earned** by simulated players (section 4).

**No reward gives fighting power.** The engine only names what was earned. None of docs/44's reward types exist in the game
today: no portrait borders, VFX, skins, Codex, companions or titles. So the rewards are the owner's to build, or to swap for
what exists. Section 6 lists what exists, and marks every reward that would give fighting power (task 43).

## 1. The engine

`AchievementEngine` takes plain `AchievementEvent`s. Each event has a kind, its run, a sequence number in the run, game
time in ms, the hero and the floor, and, optionally:
- a subject (archetype, ability, weapon, hazard or boss);
- a target instance;
- a group (a cast, a proc chain's root, an eruption);
- a value and tags.

An `AchievementDefinition` is data:
- a **trigger** filter (kind, subject, tags);
- **counters**, each with a filter, a scope and an aggregation (count, sum, distinct targets or max), and optionally a sliding
  window of game time;
- **checks** on those counters (at least, at most, exactly), read in the trigger's own run, floor and group;
- **prerequisites.**

A counter's scope is one of:
- **run:** it ends at the next run's first event;
- **floor:** it ends at `floor_entered`;
- **group;**
- **lifetime:** it is saved.

Windows read game time, so a paused device does not run a window out (docs/44 7.3).

**What the constructor refuses** (task 43), so a definition that would read wrong never runs:
- **A window on a counter that is not a Count.** A window holds (time, amount) pairs and sums them. A windowed Distinct would
  count hits, not targets, and a windowed Max would add values up.
- **A lifetime Distinct counter, and a lifetime window.** The save keeps a lifetime counter as one number. A set of targets
  or a window's queue would be dropped at the first reload without a word. **Refused, not saved**, because:
  - a target is an instance of one run (`grunt#3`), so a set of them across runs means nothing;
  - none of the 60 needs one (the only lifetime counter is *The Furnace Remembers*' deaths, a Count);
  - a saved set grows without bound.

  If an achievement ever needs one (say, every floor boss felled once), it should get a bounded saved set of its own then.

**Granted once, whatever repeats.** An event is known by (run, sequence). An id is granted once and never again, also after
a reload from the save.

**A late event is dropped** (task 43). The engine never applies an event late. An event is dropped when:
- its run already had this sequence number or a later one (a retried, replayed or doubled delivery, or one overtaken by a
  later event);
- its run is one the engine has left. A new run's first event closes the last run. Reopening it would wipe the current
  run's counters.

So a reordered stream grants exactly what the events kept grant in order. The scene should hand events over in the order it
makes them: a dropped event that mattered (a chest that overtook the boss kill) is lost, not counted late.

**Progress** (docs/73 task 61). `TryProgress(id, out value, out threshold)` gives the first "at least" check's best in one run and what
it takes. A best counts only while the achievement's "none of" checks still hold (20 Sword kills after a skill are no
progress for *Proper Form*), and never falls. `GrantedInRun(id)` is the run that earned it.

**Tests** (`Tools/CombatChecks/AchievementTests`, 13):
- the catalogue holds the 60 that can work;
- docs/44 7.4's design tests: five hits on one enemy are not "five enemies"; one eruption felling six grants, and three
  and two in two eruptions do not;
- a window is game time;
- scopes end where they should;
- a newer build's section is not read, and is never written over (`Save` gives null);
- a window only on a Count; a lifetime counter is a count, a sum or a max, with no window;
- a late event is dropped, within its run and from a run already left;
- **the property:** over 200 random event streams (three runs of 400 events each, every shape the catalogue reads):
  - with repeats and late duplicates mixed in, nothing is ever granted twice and repeats never change what is granted;
  - **truly reordered** (neighbours in a run swapped, a run's last event swapped with the next run's first), the engine
    grants exactly what the events the rule keeps grant in order, and nothing twice;
  - a save-and-reload fed the same stream again grants nothing new.

## 2. The 78, mapped to the game

Facts behind the mapping (from the code):
- **The roster.** Serel (Sanguine) is not in the game. The sixth hero is the Beaconkeeper. Only the Vanguard and Ilya ship;
  Nix, Orr and Tess are development heroes behind switches.
- **Shrines are the altars** (`AltarRule`, two a floor, taken by standing on one). There is no refuse prompt.
- **Lava is the pit's eruption** (`PitEruptionRule`, Foundry-region maps).
- **Extract** is the gate's Extract choice. Walking out of the Final Swarm is a Victory.
- **One relic slot** (Counterweight or Second Wind).
- **Damage carries no weapon, skill or cast id** (`DamageContext`). Conditions on which weapon or skill struck, distinct
  targets per cast, or the last hit's source need a new signal (section 3).
- **Missing entirely:** Sever, a Shock status, a block or parry, interactable lore objects, the Codex, the hub,
  companions, enemy casts.

| # | Achievement | | Condition in the game (C: changed) or why not (X) |
|---|---|---|---|
| 1 | First Shift | W | 60 s alive as the Vanguard |
| 2 | Proper Form | W | 20 Sword kills before any skill cast (needs a kill-by-weapon tag) |
| 3 | Hammer Time | W | One Forge Burst strikes 5 distinct foes (needs the cast id on hits) |
| 4 | Hard as Iron | C | No armour stacks: the Iron Skin card at its 5 stacks |
| 5 | Hold the Door | C | 12 s within 3 floor units of 8 foes (the scene counts the seconds; the unit's scale against "meters" is unconfirmed) |
| 6 | No Easy Debt | W | The Foundry cleared with no altar taken |
| 7 | Iron Resolve | C | **40** prevented in one Iron Resolve (120 is more than a Vanguard takes in its 4 s) |
| 8 | A Second Door | W | Second Wind, then an elite kill in the run |
| 9 | The Unbroken Watch | W | The Warden felled with no damage from it |
| 10 | Wrong Side of the Door | X | No EXIT plate, no interactables |
| 11 | A Spark of Trouble | W | Burn on 10 distinct foes in a run |
| 12 | Ash to Ash | W | 3 burn kills within 4 s |
| 13 | A Little Venting | W | One Crucible Vent strikes 5 burning foes |
| 14 | Hot Footwork | C | Out of the pit's band before it spills, then 3 burn kills within 2 s (Foundry-region maps) |
| 15 | Kindling Chain | W | One spread reaches 4 foes |
| 16 | Too Hot to Hold | W | An elite felled during Flame Sigil |
| 17 | Against the Flame | W | The Warden felled by a burn tick |
| 18 | Controlled Combustion | C | Burn spreads one generation and Cinder Nova never chains, so ten in a chain cannot happen: one Crucible Vent fells 10 |
| 19 | No Fuel Wasted | W | A floor cleared with 5+ pit kills and no pit burn |
| 20 | The Voice in the Furnace | X | No music box or record |
| 21 | Keep Moving | C | 150 floor units without harm |
| 22 | First Cut | W | The stride's primed crit opens a bleed |
| 23 | Mind the Gap | W | A Warden slam turned by Phase Dash (`dash_slams_turned`) |
| 24 | Quick Delivery | C | A Runner felled within 3 s of its spawn (no "seeing") |
| 25 | Bleeding Edge | W | 5 bleeding foes felled within 6 s |
| 26 | Pinpoint | W | 10 crits on one elite |
| 27 | The Clean Escape | W | Extract under 25 % health |
| 28 | Never There | W | The Warden felled with no slam landing |
| 29 | Sever the Thread | X | Sever was never built (docs/46) |
| 30 | The Other Reflection | X | No ledgers or mirror |
| 31 | Built to Stay | W | 90 s alive as the Bastion |
| 32 | A Proper Shield | W | 100 prevented in a run (`armor_prevented`) |
| 33 | Not a Doorstop | C | Retaliation is Retort's flare: 5 kills by it |
| 34 | Ground Rules | C | No enemy casts: a Grunt Captain dazed by Groundbreak |
| 35 | A Wall with Feelings | C | Armour never stops everything: 8 s among 10 foes losing under a tenth of health |
| 36 | Reflected Heat | C | An elite's last hit a Retort flare (needs a last-hit source) |
| 37 | Someone to Protect | C | Molten Guard is armour, not a shield: 150 prevented within one Guard |
| 38 | Patient Stone | C | Orr has no dash, so the condition would be trivially met: the Foundry cleared without Molten Guard |
| 39 | The Whole Weight | C | No block: 3 Warden slams taken under Molten Guard, then the Warden felled |
| 40 | Please, Sit | X | No teacup, companions or cosmetics |
| 41 | Jump Start | C | "Shock" is an arc's (or the anchor's) hit: 5 distinct foes |
| 42 | A Closed Circuit | C | One shell's arcs reach 4 distinct foes (4 arcs only under Overclock) |
| 43 | Over My Head | W | 20 landings during one Overclock |
| 44 | Anchor Point | C | The anchor does not chain: one Coil Anchor strikes 3 foes |
| 45 | No Loose Ends | C | Conductive is not a status: 6 kills by arcs |
| 46 | Lightning Rod | W | An elite felled within 5 s of a Coil Anchor |
| 47 | Not in the Manual | C | No bounce items: one shell's blast and arcs strike 8 |
| 48 | All Circuits Live | W | The Warden felled during Overclock |
| 49 | Grounded | C | No charged hazard: any floor hazard escaped (pit, bell, lens) and none taken |
| 50 | The Missing Number | X | No ledger interactable |
| 51-60 | Serel's ten | X | Serel, Blood Pact, Crimson Recall and the Sickle are not in the game. Three are hero-agnostic and could move to another hero: Under a Quarter, The Price of Power, Not Today |
| 61 | First Footstep | W | The Foundry entered |
| 62 | The Furnace Remembers | C | No hub: the Anvil opened after the first death |
| 63 | A Better Bargain | W | An altar taken |
| 64 | Hot Potato | W | One eruption fells 5 |
| 65 | Open for Business | W | A Forge room used |
| 66 | What Could Go Wrong? | W | Both of a floor's altars |
| 67 | No More Waiting | W | The Warden felled |
| 68 | Upward Bound | W | The Vaults reached (decide whether a deeper start counts) |
| 69 | A Name Twice Written | X | No Duplicate Ledger |
| 70 | One More Page | W | A weapon evolved (Sword, Staff or Daggers) |
| 71 | Keep Your Receipt | C | One relic slot: extract with a relic equipped |
| 72 | Don't Blink | W | Out of a Warden mark in its last moment (needs the hero's exit time) |
| 73 | A Quiet Bell | W | A floor cleared with no altar |
| 74 | Another Tomorrow | C | Walking out of the Final Swarm after 45 s in it |
| 75 | Double or Nothing | W | 3 altars in a run, then extract |
| 76 | Found, Not Bought | W | A floor boss felled with no chest opened in the run |
| 77 | The Ninth Chime | X | No vault clock (a stand-in could be Choirmaster Nine's ninth toll survived) |
| 78 | The Unpaid Debt | W | No altar on floors 1-2, both cleared, then extract |

**Tally: 37 W, 23 C, 18 X.** The 60 W and C are in `AchievementCatalogue`. Of them, the 26 for Nix, Orr and Tess can only be
earned in development builds today.

## 3. The events, and where the game has them

| Engine event | The game today |
|---|---|
| `run_started`, `floor_entered`, `floor_completed`, `run_ended` | Telemetry `run_start`, `room_start` / `floor_complete`, `run_end` |
| `altar_taken`, `chest_opened`, `forge_used`, `weapon_evolved` | Telemetry `altar_taken`, `chest_opened`, `forge_selected`; `run_end.evolutions` (needs one event each) |
| `boss_killed` (tags `by_burn`, `during_overclock`, `harm_read`) | Telemetry `boss_end` (result defeated); the tags need the last hit's source; `harm_read` from `boss_end`'s `boss_harm` and `boss_slam_hits` (section 3.1) |
| `extract_completed` (`gate` or `swarm`, value seconds; tags `relic`, `under_quarter`) | Telemetry `extract_choice`, `swarm_exit` |
| `hazard_resolved` (pit; group the eruption, value its kills) | Telemetry `pit_eruption.enemies_killed` |
| `player_damaged` (tags `boss`, `hazard`; subject `pit`) | `Health.Damaged` (the source is there; needs a boss / hazard tag) |
| `damage_mitigated` (subject the guard's ability; group its cast) | `Health` `ArmourKept` (the Bastion's only today) |
| `ability_cast` | `AbilityController.SkillUsed` / telemetry `ability_used` |
| `enemy_killed` (tags `elite`, `by_burn`, `bleeding`, `by_retort`, `by_arc`, `by_vent`, `by_sword`, `during_sigil`, `within_3s`) | `EncounterController.EnemyDefeated`, `BurnStatus.BurnKill`, `BleedStatus.BleedKill`, `BastionKit` / `VoltwrightKit` kills; **the weapon and the cast are not on a kill today** |
| `enemy_hit` (subject the ability; target; group the cast or shell; tags `crit`, `elite`, `arc`, `shell`, `burning`, `during_overclock`) | `Health.Damaged` with `DamageContext.IsCritical`; **no cast or shell id on a hit today** |
| `status_applied` (burn / bleed / daze; tags `spread`, `primed`) | `BurnStatus.Ignite` / `Spread`, `BleedStatus.Wounded` |
| `slam_turned`, `slam_hit`, `slam_dodged` | `WardenSlamService.SlamTurned` / `Slammed(bool)`; **the dodge's last moment is not measured** |
| `relic_triggered`, `upgrade_selected`, `anvil_opened` | `RelicRuntime.Triggered`, telemetry `upgrade_selected`, the Anvil view's opening (no event today) |
| `survived`, `crowded`, `distance_unharmed`, `pit_dodged`, `hazard_escaped` | Need a small counter in the scene each (alive seconds exist as `active_sec`) |

**The new signals the scene needs**, in order of how many achievements they open:
1. The cast id, weapon id and last-hit source on a hit and a kill (16 achievements).
2. A per-enemy spawn time (1).
3. The proximity and harm-free distance counters (3).
4. The slam dodge's timing (1).

### 3.1 The adapter: the same counting from the phone and the simulation (docs/73 task 50)

**The shape.** One feed writes the engine's events, and two front-ends hand it a run's moments in the order they happened:
- **`AchievementRunFeed`** (`Scripts/Progression/Achievements`, pure): one method a moment (a floor entered, an altar, a chest,
  the Forge, a skill's use, a card and its stacks, a pit spill with its kills and whether it burnt the hero, a burn kill, the
  boss's blow or slam, the boss felled, the run's seconds, a floor cleared, the swarm's walk-out, the gate's Extract, an
  evolution, the end). It writes the kind, subject, tags, floor, the run's sequence number and game time, the same for both.
- **`AchievementTelemetry`** (the same folder, pure): the game's telemetry lines.
  - `Line.TryParse` reads a line as `TelemetryJson` writes it (a flat object; a cut line or a nested value does not parse).
  - `Reader` reads line by line: the phone, live or from its file.
  - `Events` and `Runs` read a whole log: a device pull, or the closed test's folders. Runs come in the order they began; a
    line two pulls share is read once.
- **`AchievementRecord`** (`Tools/CombatChecks`): the simulation's record of a run, `FoundryResult` floor by floor.

| Moment | Telemetry line | Simulation record |
|---|---|---|
| Floor entered, cleared; the run's seconds | `room_start`, `floor_complete` (`active_sec`), `run_end` | each floor's result, `FloorSeconds` |
| Altar, chest, the Forge | `altar_taken`, `chest_opened`, `forge_selected` | `AltarsTaken`, `ChestsOpened` (counts), a Forge room reached |
| A card and its stacks | `upgrade_selected` (`stacks`) | `Picks`, counted |
| A pit spill: its kills, the hero burnt | `pit_eruption` | `Eruptions`, `EruptionsOnHero`, the pit's kills grouped by frame |
| The gate boss felled | `boss_end` (defeated) | the floor cleared, its boss from `Data/Floors` |
| The boss's blows and slams on the hero | `boss_end` (`boss_harm`, `boss_slam_hits`; a fight the hero fell in too) | `TakenFromWarden`, `TakenFromSlams`, `SlamHits` (a fight that closed) |
| A burn kill at its second | **none** (`run_end.burn_kills` is a total) | `Kills` with `By` burn |
| A skill's use | `ability_used` | not fed (no achievement of the shipped heroes reads it) |
| The swarm's walk-out; the gate's Extract | `swarm_exit`; `run_end` extracted (`relic_id`, `hero_hp`) | `SwarmSeconds`; never (the pilots descend) |
| Evolutions; a death | `run_end` (`evolutions`, defeat) | `Evolutions`, `Died` |

The record's counts carry no moment within their floor, so it writes them at the floor's end, before the boss's fall. The
telemetry has them there too: `boss_end` is written as the boss's room closes, at the gate.

**What neither reads.** Hits, kills by weapon or cast, statuses, crowds, distances, slams turned or dodged, relics' triggers,
the Anvil: the other achievements wait for section 3's new signals.

**`harm_read` (a catalogue change).** *The Unbroken Watch* asks for no damage from the Warden, and *Never There* for no slam
landing. A boss kill read from a line that does not hold the boss's blows would grant both to everyone who fells the Warden.
Their trigger asks for the `harm_read` tag: a source that reads the blows sets it, and a source that does not leaves it off.

**The boss's harm on `boss_end` (2026-12-17, docs/73's follow-up to task 50).** A gate boss's `boss_end` now carries, after
every key it had (docs/10):
- `boss_harm`: the health the boss's own blows took off the hero through the fight. Its blows are the hero's damage whose source
  is the gate boss standing (`EncounterController.GateBoss`, the simulation's `foe.GateBoss`): its strikes and its slams. Each
  counts as it landed, after armour and a ward. A hit Phase Dash's guard turned away takes nothing and counts nothing, as in the
  simulation. The lethal blow counts its whole landing. Any harm under the line's three decimals is written as 0.001.
- `boss_slam_hits`: its slams that came down on the hero (`WardenSlamService.Slammed`: the Warden's, the Regent's lanes, Myrr's
  snare, Nine's downbeat, the Astronomer's sun spot), turned away or not, as the simulation's `SlamHits` counts them.

Written by `RunTelemetryBridge.WatchBossHarm` (the hero's `Damaged` and the slams) into `RunTelemetry`
(`ObserveGateBoss`, `RecordGateBossHarm`, `RecordGateBossSlam`). The telemetry front-end reads them as the record does: a
boss blow (`player_damaged` "boss") when `boss_harm` is above 0, one `slam_hit` per landing, then the fall with `harm_read`.

**Why `harm_read` stays.** The field makes the tag one every current line sets, but not unneeded: a `boss_end` without the
two keys still exists - every log older than them (the sample pulls, the closed test's first folders) and the hall arena's
boss, which the gate does not send out. Read as "unharmed", each would grant both achievements to everyone who felled that
boss. So the reader sets `harm_read` only on a line with both keys, and the catalogue keeps asking for it. What changed in
the catalogue is its comment, not its conditions: both achievements now come from the telemetry too.

The record feeds the boss's blows only for a fight that closed (cleared, or the hero fell in it), as `boss_end` is written
then: a run the simulation stops at its floor's limit mid-fight writes `run_interrupted`, which closes no boss room.

**A run killed and resumed** (docs/75 sections 12-13) is one run under one run id:
- `run_resume` goes on with the run: not a new run, not a second `run_start`, no second `RunStarted`.
- The resumed floor is entered again at its next `room_start`, as it is played again from its start.
- Read from a whole log (`Runs`), the play between the checkpoint and the kill is dropped, because that play was lost and
  played again. The run so far keeps its lines up to its checkpoint below the resumed floor (`extract_choice` "descend" at
  floor F-1), or, resumed there before and killed again before the next gate, up to that `run_resume`. Failing both, every line
  of floor F or deeper is dropped. The checkpoint may be an older gate's than the last resume's. A later launch's line under the run's id before that launch's `run_resume` (`reward_result` "left") is not
  the run's, as `DevicePull` reads it.
- The run's own session is its first part whatever the wall clock says (a phone's clock can go back before the resume); the
  resumed parts follow in the order their sessions began.
- The phone after a kill reads the resumed part alone: a feed under the run's id starts at `run_resume`, and its run counters
  start again (section 5). Such a feed is **partial** (`AchievementEvent.PartialRun`, 2026-12-22): it never saw the floors before
  the kill, so the engine refuses every "none" or "exactly" check on a run-scope counter of its events
  (`ach_found_not_bought`, `ach_the_unpaid_debt`). "At least" checks still hold when they hold on what was read, and a
  floor's own "none" stands, as the resumed floor is played from its start. The phone could rebuild the counters by feeding
  the run's kept lines from its own file first; then the feed is whole and judges both.

**Its game time is the session's clock**, not the run's active seconds: choices, pauses and time in the background run on in
it. No trigger fed from the telemetry has a window today. One that does needs active seconds first.

**Two things the game's own telemetry does, which the record mirrors:**
- **The spill that fells the hero is never logged.** The run ends inside it (`CombatSetup.OnHeroDied`), before
  `PitEruptionService.Erupted` reaches the recorder. So a *Hot Potato* on the hero's last spill is lost.
- **Seconds are read at the line's three decimals.** A clock of 1/60 s float steps lands a hair under a whole second
  (66.99997); a line writes 67.000.

**The proof** ("a run's telemetry and the simulation's record of the same seed earn the same"). The simulation cannot write
telemetry lines. Its trace (`RunFoundry`'s `trace`: each moment in the telemetry's names, at the run's active second) drives
the game's own recorder instead (`SimulationTelemetry`): `RunTelemetry` over the real `RunState`, Forge, checkpoint, choices
and pause, its session, log and JSON writer, with the trace's seconds between the lines. Two things are not the recorder's own
work there, as the harness does not replay the simulation's build:
- a level-up's pick is written through the session with the recorder's keys;
- the evolutions are set into the real `UpgradeService` by its resume restore, so `run_end` writes them.

Each seed's record goes through `AchievementRecord`, and its telemetry through `AchievementTelemetry`.

**The result.** Seeds 1-200 for both shipped heroes and the three cohorts: 1,200 runs, 3,861 floors cleared, typical hands.
- Every moment both front-ends feed is the same, floor by floor.
- Both earn the same achievements, and the telemetry never grants the one it cannot read (`AchievementRecord.RecordOnly`:
  *Ash to Ash*; until `boss_end`'s harm it was three).
- Earned from both: 14 (*First Footstep*, *A Better Bargain*, *What Could Go Wrong?*, *Open for Business*, *Hot Potato*,
  *No More Waiting*, *Upward Bound*, *One More Page*, *Another Tomorrow*, *Found, Not Bought*, *First Shift*, *Hard as Iron*,
  *No Fuel Wasted*, and since `boss_end`'s harm *The Unbroken Watch*). From the record alone: *Ash to Ash*.
- Run again on 2026-12-17 with `boss_end`'s harm (`ACH_PROOF_SEEDS=200`): 1,200 runs, 3,861 floors cleared, 0 differences,
  the boss's blows, its slams and `harm_read` among the moments compared. *Never There* is Nix's, whom the proof does not
  play; it reads the same keys (`ABossEndsHarmReadsTheBosssBlows`).
- The proof found the mirrors above before they were written: the lost spill (first in a clumsy Vanguard's seed 2), the
  swarm's second (6 runs in 600), and, with the harm, the lost slam (26 runs in 1,200): **the slam that fells the hero is never
  counted**. The run ends inside its blow (`CombatSetup.OnHeroDied`, then `run_end` closes the boss room) before
  `WardenSlamService.Slammed` reaches the recorder; its health is counted, as the hero's `Damaged` comes before `Died`. The
  record drops that one slam (`AchievementRecord.SlamKillers`). It grants nothing either way: no boss fell.

**Tests** (`Tools/CombatChecks/AchievementAdapterTests`, 7, and one explicit):
- the proof above on seeds 1-4 (24 runs); the explicit one reads `ACH_PROOF_SEEDS` seeds;
- a climb killed three times and resumed three times reads as the uncut climb, event for event. Its lost play held an altar or
  a chest, which counts once;
- a resumed part read alone goes on under its run id;
- the sample pulls (`DeviceSamples`) earn what their floors say, and no boss kill from them says the harm was read (they are
  older than `boss_end`'s harm);
- a line reads as `TelemetryJson` writes it;
- a harm-free boss kill needs `harm_read`;
- a boss_end's harm reads the boss's blows (`ABossEndsHarmReadsTheBosssBlows`): unhurt and never slammed grants both harm-free
  kills; a blow that took health takes *The Unbroken Watch*; a turned slam takes *Never There* alone; a `hero_died` line reads
  its harm but grants no kill; a line without the keys reads as harm not read.

Beside them, `RunTelemetryTests.AGateBossesBossEndSaysWhatItsOwnBlowsTook` (EditMode, also in CombatChecks) pins the keys, their
place and their counting, and `TelemetryFlowTests.AGateBossesBossEndCarriesWhatItsOwnBlowsTook` (PlayMode) plays the gate proof
floor: a blow from the gate boss counts, one with no attacker does not.

**The closed test's report counts them** (docs/73 task 65, 2026-12-22). `Tools/TelemetryReport` feeds each phone's lines through this
adapter and engine and sets what was earned on day 1, by D7 and in the first hour against section 4's table, which it reads
from this page at its build: keep that table's shape. On the two sample pulls (one phone, four whole runs) it finds the seven
achievements `AchievementAdapterTests` does. *A Quiet Bell* (3 of 4 runs) and *No Easy Debt* (2 of 3) come more often than the
simulated 0 %, as section 4 expects of a person who leaves an altar. The samples are trimmed, so their other shares say little.

### 3.2 The live feed (behind `development/achievements.txt`, 2026-12-22)

`Core/AchievementService` listens to the scene and hands `AchievementRunFeed` a run's moments as they happen (its live half,
`AchievementRunFeed.Live.cs`, has the ones no line or record holds). It only listens: the switch changes nothing in a fight.
The rules that need a clock or a count are pure (`AchievementLiveRules`) and tested without Unity.

| New signal | How the scene tells it |
|---|---|
| What felled an enemy | the burn tick, the cast or the swing its death falls inside (`BurnStatus.Ticking`, `AbilityController.Casting`, `AttackController.Striking`) |
| How many one Forge Burst or Crucible Vent reached | `AbilityController.LastReached` |
| An enemy set alight; one fall's spread | `BurnStatus.Lit`, `BurnStatus.Spread` |
| Seconds within reach of eight foes | counted four times a second within 3 floor units; fewer than eight starts the seconds over |
| Out of the pit's ring in its warning | inside at some moment of the warning, outside and unburnt at the spill |
| A slam left at the last moment | out of the mark in its last 0.3 s (docs/44's window) |
| Damage the armour kept off | `Health.ArmourKept`, asked for only while the hero has an achievement that reads it |

**Told: 45 of the 60.** All 34 of the shipped heroes and the general ones, and 11 of the development heroes' 26. The other 15
need a signal of their own (arcs, Retort's flares, distance, spawn times): they are not granted, and neither the page nor its
totals show them (`AchievementLive.Untold`). The page shows only the heroes the player can play; the Beaconkeeper has none.

**What the player sees** (`ArtDirection/2026-12-17/achievements-ui`, as built: `ArtDirection/2026-12-22/achievements-built`):
- **The notice** (`AchievementToastView`, `AchievementToastQueue`): under the floor clock, 3.15 s, at most one every 5 s of the run's own
  time; three or more waiting go as one ("+2"). It waits for the map choice and the boss's reveal; a card or a pause holds it.
  It gives way to a new player's hint and a boss's words, 15 s at the most, and a hint waits for it.
- **The result's card** (`RunResultView.Achievements.cs`): up to three badges and "+N", under the gold and the video offer. Where the
  screen is too short for it, one line of names. A tap opens the page.
- **The Relic Forge's plate** (`RelicForgeView.Achievements.cs`): the count, and a dot with how many are not looked at yet.
- **The page** (`AchievementsView`, `AchievementPage`): filters, bars ("Best run 26 / 40", from a threshold of 3 up), new ones first. An
  icon not earned yet is grey: a small copy made once over the GPU (`AchievementGreyIcons`), as the interface's own material can only
  darken and a shader for it would be one more variant.
- **The badge** is the reward, and the only one.

Eight general ones have no icon of their own yet and show the forge's stud (`AchievementIcons`).

## 4. When each is earned, by simulated players

`AchievementResearch.WhenEachIsEarned` (task 28; again from the adapter by task 50, 2026-12-17): 40 simulated players for each
hero (V Vanguard, I Ilya) and each of the careful, first-card and clumsy cohorts. Each player plays 60 runs of today's climb in a
row, typical hands, seeds 1-2400. Each run's record goes through the adapter's record front-end (section 3.1): the same feed the
telemetry goes through, so the phone would count a run as this table does.

How to read a cell ("40/40, run 1, 14 min, 100 %"):
- "40/40" is how many players earned it in their 60 runs.
- "run" is the median run it came in.
- "min" is the median simulated play time by then.
- "%" (new) is the share of single runs whose own events grant it, each run in a fresh engine: how often one run meets the
  condition.
- A person's time is about 1.7 times the simulated one: the owner plays a floor in 7-9 minutes, the pilots in 4-5. So "the first
  hour" means 35 simulated minutes or less in every cell.

| Achievement | careful | first-card | clumsy | When |
|---|---|---|---|---|
| ach_first_footstep | I 40/40, run 1, 14 min, 100 %; V 40/40, run 1, 14 min, 100 % | I 40/40, run 1, 14 min, 100 %; V 40/40, run 1, 14 min, 100 % | I 40/40, run 1, 14 min, 100 %; V 40/40, run 1, 4 min, 100 % | every run |
| ach_a_better_bargain | I 40/40, run 1, 14 min, 100 %; V 40/40, run 1, 14 min, 100 % | I 40/40, run 1, 14 min, 100 %; V 40/40, run 1, 14 min, 100 % | I 40/40, run 1, 14 min, 100 %; V 40/40, run 1, 4 min, 100 % | every run |
| ach_what_could_go_wrong | I 40/40, run 1, 14 min, 100 %; V 40/40, run 1, 14 min, 100 % | I 40/40, run 1, 14 min, 100 %; V 40/40, run 1, 14 min, 100 % | I 40/40, run 1, 14 min, 100 %; V 40/40, run 1, 4 min, 100 % | every run |
| ach_open_for_business | I 40/40, run 1, 14 min, 100 %; V 40/40, run 1, 14 min, 100 % | I 40/40, run 1, 14 min, 100 %; V 40/40, run 1, 14 min, 92.1 % | I 40/40, run 1, 14 min, 96.8 %; V 40/40, run 1, 8 min, 76.5 % | nearly every run |
| ach_vanguard_first_shift | V 40/40, run 1, 14 min, 100 % | V 40/40, run 1, 14 min, 100 % | V 40/40, run 1, 4 min, 99.9 % | nearly every run |
| ach_one_more_page | I 40/40, run 1, 14 min, 99.8 %; V 40/40, run 1, 14 min, 99 % | I 40/40, run 1, 14 min, 91.8 %; V 40/40, run 1, 14 min, 77.6 % | I 40/40, run 1, 14 min, 86.3 %; V 40/40, run 2, 15 min, 58.5 % | the first hour |
| ach_no_more_waiting | I 40/40, run 1, 14 min, 99.3 %; V 40/40, run 1, 14 min, 96.3 % | I 40/40, run 1, 14 min, 99.2 %; V 40/40, run 1, 14 min, 84.1 % | I 40/40, run 1, 14 min, 77.8 %; V 40/40, run 2, 15 min, 49 % | the first hour |
| ach_upward_bound | I 40/40, run 1, 14 min, 99.3 %; V 40/40, run 1, 14 min, 96.3 % | I 40/40, run 1, 14 min, 99.2 %; V 40/40, run 1, 14 min, 84.1 % | I 40/40, run 1, 14 min, 77.8 %; V 40/40, run 2, 15 min, 49 % | the first hour |
| ach_another_tomorrow | I 40/40, run 1, 14 min, 98.8 %; V 40/40, run 1, 14 min, 93.2 % | I 40/40, run 1, 14 min, 95.8 %; V 40/40, run 1, 14 min, 74.2 % | I 40/40, run 1, 14 min, 65.6 %; V 40/40, run 2, 18 min, 36.7 % | the first hour |
| ach_vanguard_hard_as_iron | V 40/40, run 1, 14 min, 66.9 % | V 40/40, run 2, 15 min, 38.4 % | V 40/40, run 3, 19 min, 28.2 % | the first hour |
| ach_ilya_no_fuel_wasted | I 40/40, run 2, 29 min, 37.8 % | I 40/40, run 2, 28 min, 37.7 % | I 1/40, run 13, 132 min, 0 % | the second run; the clumsy once in 40 |
| ach_found_not_bought | I 40/40, run 4, 57 min, 16.5 %; V 40/40, run 3, 42 min, 21.9 % | I 40/40, run 6, 84 min, 16.2 %; V 40/40, run 4, 44 min, 18.1 % | I 40/40, run 5, 59 min, 13.6 %; V 40/40, run 6, 58 min, 9.7 % | later (run 3-6) |
| ach_hot_potato | I 40/40, run 6, 84 min, 15.8 %; V 40/40, run 4, 58 min, 19.5 % | I 40/40, run 5, 65 min, 15.9 %; V 40/40, run 3, 42 min, 15.8 % | I 40/40, run 8, 98 min, 11.8 %; V 40/40, run 5, 35 min, 12.7 % | later (run 3-8) |
| ach_vanguard_the_unbroken_watch | V 40/40, run 5, 71 min, 9.9 % | V 40/40, run 6, 71 min, 9.1 % | V 35/40, run 18, 146 min, 3.5 % | later (run 5-18); from both since `boss_end`'s harm |
| ach_ilya_ash_to_ash | I 40/40, run 7, 99 min, 12.2 % | I 40/40, run 9, 122 min, 7.8 % | I 40/40, run 7, 90 min, 8.3 % | later (run 7-9); record only |
| ach_a_quiet_bell | I 0/40, run -, - min, 0 %; V 1/40, run 29, 383 min, 0 % | I 0/40, run -, - min, 0 %; V 0/40, run -, - min, 0 % | I 0/40, run -, - min, 0 %; V 1/40, run 51, 445 min, 0 % | practically never |
| ach_vanguard_no_easy_debt | V 0/40, run -, - min, 0 % | V 0/40, run -, - min, 0 % | V 0/40, run -, - min, 0 % | never by the pilots |

**What changed against task 28's table** (the same seeds, hands and cohorts):
- **17 measured, up from 12:**
  - *Hard as Iron*, from the cards' stacks;
  - *Open for Business*, from the Forge room;
  - *Hot Potato* and *No Fuel Wasted*, from the pit's spills;
  - *Ash to Ash*, from the burn's kills (the record alone: no telemetry line holds a kill).
- **The Unbroken Watch now counts the Warden's slams as harm.** Task 28 read its strikes only. It now comes at run 5-6, not 2-4,
  and the clumsy cohort's at run 18 (35 of 40), not 8.
- **The Final Swarm's walk-out clears its floor**, as the game writes it (`floor_complete` before `run_end`; task 28 left it out).
  The finale has the court's altars, and 2 players of 240 left one there: *A Quiet Bell*, which task 28 never saw.
- The other ten are the same numbers.

**What the table says:**
- **Earned too often.** Four come in every run, from the first: *First Footstep*, *A Better Bargain*, *What Could Go Wrong?*
  (the pilots take every altar) and *Open for Business* (every floor has a Forge room). *First Shift* comes in every run too.
  These are first-run achievements by nature. But two read as harder than they are:
  - *One More Page* (a weapon evolved) comes in 58-100 % of runs. Two evolutions in a run would make it a goal.
  - *Hard as Iron* (Iron Skin at five stacks) comes in 28-67 % of the Vanguard's runs, the careful pilots' armour habit.
- **Later, and worth having:** *Found, Not Bought* (run 3-6, 10-22 % of runs), *Hot Potato* (run 3-8, 12-20 %), *Ash to Ash*
  (Ilya, run 7-9, 8-12 %) and *The Unbroken Watch* (run 5-6; the clumsy run 18). *No Fuel Wasted* comes in Ilya's second run,
  but the clumsy cohort earns it once in 40 players: its pilots stand in the spill.
- **Never by the pilots:** *No Easy Debt*, and *A Quiet Bell* (2 of 240 players). The pilots take every altar; a person who
  leaves one earns them at once, so "never" is the pilots' habit, not the condition's difficulty.
- **Not measured:**
  - the gate's Extract three (*Double or Nothing*, *The Unpaid Debt*, *Keep Your Receipt*): the record feeds them, but the
    pilots always descend;
  - 14 of the Vanguard's, Ilya's and the general ones, which read hits, kills by weapon or cast, statuses, crowds, the slam's
    dodge or the Anvil: they wait for the scene's events (section 3);
  - the 26 of Nix, Orr and Tess, development heroes this table does not play.

**For the lead (task 50):**
- **`harm_read`** (section 3.1) is a catalogue change. The better fix it waited for is in: `boss_end` carries `boss_harm`
  and `boss_slam_hits` (2026-12-17), so the telemetry reads *The Unbroken Watch* and *Never There* as the record does. The tag
  stays, for the lines without those keys.
- **One More Page and Hard as Iron are near free** (above). Asking for two evolutions in a run, or more Iron Skin, is the
  owner's call.
- **Wiring.** Done behind a switch, from the scene itself rather than from the telemetry lines (section 3.2).
- **A resumed run on the phone** goes on with the counters its last gate kept (section 5). The telemetry's own readers, which have
  only the lines, still treat a resumed part read alone as partial (section 3.1).

## 5. The save section and its file (2026-12-22)

`AchievementSave`, **version 3**, in JsonUtility's shapes. `ProfileSaveData`'s version is **not** raised: that waits for the owner.

| Field | Since | What |
|---|---|---|
| `granted[]` | 1 | the ids earned |
| `lifetime[]` | 1 | the lifetime counters |
| `seen[]` | 2 | the earned ones the page has shown |
| `bests[]` | 3 | each achievement's best in one run, for its bar; it never falls |
| `grantRuns[]` | 3 | the number of the run that earned each |
| `runs`, `lastRun` | 3 | how many runs the engine has seen begin, and the last one's id |
| `kept[]` | 3 | the last run's counters as they stood at its last gate (below) |

Versions 1 and 2 read with nothing lost: what they did not hold is "not known" (a grant without a run says "Earned", without a
number). A newer version's section is never read and never written over.

- **Where it goes today.** Behind `development/achievements.txt`: `achievements.json` beside the profile (`Save/AchievementStore`), with
  the profile's own safe write, backup and seal (`SmallSaveFile`, `SaveCheck`). The profile does not know of it, so a build
  without the switch neither reads nor loses it, and a test profile stays as it was.
- **When it is written.** At a floor's end, the gate, the run's end, the app leaving and a page looked at. Never at the grant itself:
  that is mid-fight, and a safe write is flushed to the disk. A run killed in between loses the grants since then, and plays
  that floor again.
- **When the owner says yes:** a field `achievements` on `ProfileSaveData`, version 7, and a 6 -> 7 step that takes in the file. The
  profile must then hold a newer section's **JSON text**, as JsonUtility drops the fields it does not know.
- **A run killed and resumed** (docs/75). At the gate the run's counters are kept (`KeepRun`, only the numbers: a window or a set
  of targets starts again), and the resumed climb takes them up (`ResumeRun`). So a run-wide "none of X" is judged on the whole
  run. Beside the counters stand the floor below that gate (`floor`) and, for a run already joined on its way, a mark that it was
  (`part`). The run goes on as partial, as the telemetry's (section 3.1), in two cases: with that mark, whose counters are still
  taken up; and with no set kept at this very gate (a climb from before this version, or the checkpoint and `achievements.json`
  a gate apart), whose counters are not (docs/80 section (g)).

## 6. For the lead

- **Rewards.** docs/44's rewards do not exist. What does exist: forge gold, the two relics, gear (materials, boosters, the
  Anvil and Efsun), hero unlocks by feat, map starts, tiers and skill slots. Whether achievements give any of these, or
  only a badge, is the owner's call. The engine does not care. Below, every reward is marked for fighting power.

### 6.1 Rewards that give fighting power (task 43)

docs/44 4.7: no core power unlock only behind a flawless boss kill. docs/44 7.5: rewards mostly cosmetic or Codex, never a
power upgrade that breaks a build. Against both, **every achievement reward with fighting power is marked POWER** here, and it is
the owner's to allow.

**The rewards that exist in the game, if achievements gave them:**

| Reward | Fighting power |
|---|---|
| Forge gold | POWER: it buys relics at the Relic Forge |
| A relic (Counterweight, Second Wind) | POWER |
| Gear: materials, boosters, an Anvil or Efsun step | POWER: stats on every run after |
| Tiers, skill slots | POWER |
| A hero unlock | POWER: a new kit, a side-step rather than a raise; docs/44 section 6 already gives heroes by feat |
| A map start (a deeper floor) | no fighting power, but it skips the floors that build a run; the owner's call |
| A badge, a title, a profile line | no |

**docs/44's own rewards for the 60 in the catalogue.** By docs/44's words none gives fighting power:
- **cosmetic** (a border, an icon, a badge, a title, a tint, a colour, a skin, a charm, VFX, a trail, a glow);
- **Codex** (a C-number: lore text);
- or *No More Waiting*'s **F2 access**, which the game already gives for the Warden's fall.

But **14 are names with no kind**. Built as cosmetics they give none. Built as gear with stats, each would be POWER:

| # | Achievement | Reward | Fighting power |
|---|---|---|---|
| 6 | No Easy Debt | Unbranded Buckle | POWER if gear |
| 7 | Iron Resolve | Rustproof Visor | POWER if gear |
| 14 | Hot Footwork | Cooling Boots | POWER if gear |
| 17 | Against the Flame | Cinder Mantle | POWER if gear |
| 26 | Pinpoint | Silver Iris | POWER if gear |
| 27 | The Clean Escape | Courier Cloak | POWER if gear |
| 36 | Reflected Heat | Molten Trim armor | POWER if gear |
| 38 | Patient Stone | Stillwater Plating | POWER if gear |
| 43 | Over My Head | Copper Goggles | POWER if gear |
| 47 | Not in the Manual | Copper Crown | POWER if gear |
| 70 | One More Page | Gilded Bookmark | POWER if gear |
| 71 | Keep Your Receipt | Stamped Receipt | POWER if gear |
| 75 | Double or Nothing | Gilt Scales | POWER if gear |
| 76 | Found, Not Bought | Sealed Satchel | POWER if gear |

The two flawless boss kills, *The Unbroken Watch* (9, Warden's Crest shield skin) and *Never There* (28, Afterimage effect),
must stay cosmetic under 4.7. They are.

**The owner decides:** the reward types; whether the 14 are cosmetics (then no achievement gives fighting power) or gear;
and whether any POWER reward from the first table is wanted at all.
- **Thresholds I lowered or translated** (all C rows) are my choice, written in the catalogue next to each. The easier one
  to undo is to drop a C row from the catalogue.
- **Achievements for the Beaconkeeper** do not exist in docs/44 (it wrote Serel). Writing ten is the owner's.
