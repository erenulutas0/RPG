# 76 - The achievements' core (2026-12-15)

docs/73 task 28. docs/44 sections 4, 5 and 7 define 60 hero achievements (6 heroes × 10) and 18 general ones, and the
engine's contract. This page has five parts:
- **The mapping** (section 2): each of the 78 checked against what the game has. It works as written (W), works with a
  changed condition (C, which), or cannot work (X, why).
- **The engine** (section 1, `Scripts/Progression/Achievements/`, pure).
- **The events** the game must feed it (section 3).
- **The save section** (section 5), proposed, not wired.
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

**Tally: 37 W, 23 C, 18 X.** The 60 W and C are in `AchievementCatalogue`. Of them, the 30 for Nix, Orr and Tess can only be
earned in development builds today.

## 3. The events, and where the game has them

| Engine event | The game today |
|---|---|
| `run_started`, `floor_entered`, `floor_completed`, `run_ended` | Telemetry `run_start`, `room_start` / `floor_complete`, `run_end` |
| `altar_taken`, `chest_opened`, `forge_used`, `weapon_evolved` | Telemetry `altar_taken`, `chest_opened`, `forge_selected`; `run_end.evolutions` (needs one event each) |
| `boss_killed` (tags `by_burn`, `during_overclock`) | Telemetry `boss_end` (result defeated); the tags need the last hit's source |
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

## 4. When each is earned, by simulated players

`AchievementResearch.WhenEachIsEarned`: 40 simulated players for each hero (V Vanguard, I Ilya) and each of the careful, first-card and
clumsy cohorts. Each player plays 60 runs of today's climb in a row, typical hands, and the run's floor results are turned into the engine's
events.

How to read a cell:
- "40/40" is how many players earned it in their 60 runs.
- "run" is the median run it came in.
- "min" is the median simulated play time by then.
- A person's time is about 1.7 times that: the owner plays a floor in 7-9 minutes, the pilots in 4-5. So "the first hour" means 35 simulated
  minutes or less in every cell.

| Achievement | careful | first-card | clumsy | When |
|---|---|---|---|---|
| ach_a_better_bargain | I 40/40, run 1, 14 min; V 40/40, run 1, 14 min | I 40/40, run 1, 14 min; V 40/40, run 1, 14 min | I 40/40, run 1, 14 min; V 40/40, run 1, 4 min | the first hour |
| ach_a_quiet_bell | I 0/40, run -, - min; V 0/40, run -, - min | I 0/40, run -, - min; V 0/40, run -, - min | I 0/40, run -, - min; V 0/40, run -, - min | practically never |
| ach_another_tomorrow | I 40/40, run 1, 14 min; V 40/40, run 1, 14 min | I 40/40, run 1, 14 min; V 40/40, run 1, 14 min | I 40/40, run 1, 14 min; V 40/40, run 2, 18 min | the first hour |
| ach_first_footstep | I 40/40, run 1, 14 min; V 40/40, run 1, 14 min | I 40/40, run 1, 14 min; V 40/40, run 1, 14 min | I 40/40, run 1, 14 min; V 40/40, run 1, 4 min | the first hour |
| ach_found_not_bought | I 40/40, run 4, 57 min; V 40/40, run 3, 42 min | I 40/40, run 6, 84 min; V 40/40, run 4, 44 min | I 40/40, run 5, 59 min; V 40/40, run 6, 58 min | later |
| ach_no_more_waiting | I 40/40, run 1, 14 min; V 40/40, run 1, 14 min | I 40/40, run 1, 14 min; V 40/40, run 1, 14 min | I 40/40, run 1, 14 min; V 40/40, run 2, 15 min | the first hour |
| ach_one_more_page | I 40/40, run 1, 14 min; V 40/40, run 1, 14 min | I 40/40, run 1, 14 min; V 40/40, run 1, 14 min | I 40/40, run 1, 14 min; V 40/40, run 2, 15 min | the first hour |
| ach_upward_bound | I 40/40, run 1, 14 min; V 40/40, run 1, 14 min | I 40/40, run 1, 14 min; V 40/40, run 1, 14 min | I 40/40, run 1, 14 min; V 40/40, run 2, 15 min | the first hour |
| ach_vanguard_first_shift | V 40/40, run 1, 14 min | V 40/40, run 1, 14 min | V 40/40, run 1, 4 min | the first hour |
| ach_vanguard_no_easy_debt | V 0/40, run -, - min | V 0/40, run -, - min | V 0/40, run -, - min | practically never |
| ach_vanguard_the_unbroken_watch | V 40/40, run 2, 29 min | V 40/40, run 4, 50 min | V 40/40, run 8, 72 min | later |
| ach_what_could_go_wrong | I 40/40, run 1, 14 min; V 40/40, run 1, 14 min | I 40/40, run 1, 14 min; V 40/40, run 1, 14 min | I 40/40, run 1, 14 min; V 40/40, run 1, 4 min | the first hour |

**What the simulation can feed:** floors entered and cleared, altars, chests, the Warden's harm, evolutions, the finale's walk-out, deaths.
That covers the twelve above. The other 48 read hits, kills, statuses or inputs, which the simulation's results do not keep per event; they
wait for the scene's events (section 3).

**What the table says:**
- Nine of the twelve come in the first hour, mostly in the very first run.
- *Found, Not Bought* takes 3-6 runs.
- *The Unbroken Watch* takes 2-8 runs, by cohort.
- *A Quiet Bell* and *No Easy Debt* (a floor or the Foundry cleared with no altar) never come. The pilots take every altar. A person who
  leaves one earns them at once, so "practically never" is the pilots' habit, not the condition's difficulty.
- *One More Page* (a weapon evolved) comes in the first run for nearly everyone. That reads `FoundryResult.Evolutions` as the first-run
  simulation keeps it. If evolutions really come that early, its condition could ask for more, for example two in a run.


## 5. The save section (proposed; `ProfileSaveData`'s version is not raised)

`AchievementSave` (`version`, `granted[]`, `lifetime[]` of `{key, value}`) is in JsonUtility's shapes. The proposal:
- **Where it goes.** A field `achievements` of type `AchievementSave` on `ProfileSaveData`.
- **Version and migration.** The version becomes 7, and `ProfileMigration` gives a 6 → 7 step that sets
  `achievements = new AchievementSave()`, so an old profile reads as "nothing earned yet".
- **Reading.** A section of a newer version is not read (`IsReadable`), so nothing is granted twice when that build comes
  back.
- **An unreadable section is kept verbatim, never overwritten** (task 43). An older build that meets a newer section keeps it
  as it was and writes it back unchanged:
  - The profile must hold the section's **JSON text**, not the object. JsonUtility drops fields it does not know, so reading
    it into this build's `AchievementSave` and writing that back would lose the newer build's data.
  - The engine helps: built with an unreadable section, its `Save()` gives null. The profile writer reads null as "keep
    what is there".
  - Meanwhile that build grants nothing it can keep. Achievements earned on it are lost, not merged; the newer build has the
    true record.
- **What is not saved.** Run counters live only during the run. A run cut by a kill (docs/75) starts its counters again on
  resume; nothing is granted twice either way.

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
