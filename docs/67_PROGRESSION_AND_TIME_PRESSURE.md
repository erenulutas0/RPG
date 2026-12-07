# 67 - Progression and time pressure (2026-12-06)

The owner's phone session of 2026-12-06 found the run's growth stopping a third of the way from its end and the time
pressure hidden and forced. This round builds the redesign behind one research lever - `FoundryLevers.Progression` in the
simulation, `development/progression.txt` in the scene - measures it on the exploration seeds 1-2000 against today's
game, and proposes its defaults. Nothing the game ships changed: without the file or the lever every run is today's to
the byte (section 9).

## 0. The short version

- **The diagnosis.** Past the floor's clock (5:00) the horde paid nothing (`HordeClock.PaysExperience`) and hardened in
  hidden 15 s steps (x1.16 health, x1.1 damage); weapons and tomes stopped at level 8 and the general cards ran out, so
  late offers showed one card, then none. A slow floor was four minutes without a level.
- **The design** (`ProgressionLever`, off by default; `development/progression.txt` in the scene): the horde always pays;
  past 5:00 a continuous danger curve (`FloorDanger`) - health and damage climbing a little more each 15 s, the crowd and
  its fill ramping to the cap, champions (x3 health, x5 experience, bigger) rising 4 % a minute to 20 % - that the HUD
  shows as "DANGER n" and that stops where the gate opens; and an overlevel that fills any offer the authored cards leave
  short of three with a weapon's or tome's level past 8 at half a card ("Overlevel 8 -> 9").
- **Today's pace is untouched.** On seeds 1-2000 the four gated cohorts and the auto-farmer complete exactly as today
  (careful 96.25 %, standing 90.53 %, first-card 84.85 %, clumsy 51.35 % -> 51.33 %: one run in 20,000); their floors 1-3
  differ in 47 runs of 20,000.
- **Staying pays, then kills.** The slow human (the owner's 7-8 minute floors) completes 3.4 % today and 72.6 % under the
  lever, its longest drought P90 58 s against 144 s. A farmer staying 1 / 2 / 3 / 4 minutes past 5:00 on every floor
  completes 95.8 / 89.2 / 69.2 / 59.2 % (today 38.8 / 12.1 / 10.8 / 10.8 %) and gains 3.7-5.3 levels a minute past 5:00;
  one staying down to 30 % health dies (5.8 %).
- **No single-card or empty offers, any pilot; skipping the drops still fails** (no-pickup 29.2 % against careful 95.3 %,
  as today); the bosses' fights at a normal pace are today's.
- **The magnet (2026-12-07, section 14)**: while the gate boss stands, the drops that fall drift to the hero from 3
  units; the careful pilot's floors with a drought over 60 s fall from 12.8 % to 0.4 % (P90 62 -> 47 s) at the same
  completion, the no-pickup pilot still fails (36.7 % -> 31.5 %), the clumsy cohort -2.5 points at the noise's edge.
- **Proposed defaults**: section 7. **docs/56**: no block spent; nothing ships by this round; a confirmation if the owner
  wants it as the default is section 8's command on 32001-35200. **Without the lever** the default batch is
  byte-identical (section 9).


## 1. The owner's session and words

One victorious run as Nix (the weapon roster on), from the phone's telemetry:

- **Run level 62, 4,873 kills, 65 upgrades.** By about level 50 - the start of floor 3, some 17 minutes in - all three
  weapons (Daggers, Cinder Saw, Forge Bow) and all three tomes (Force, Tempo, Vitality) stood at level 8, the cap. After
  that only general cards came (health, armour, luck, move speed); from level ~55 a single card ("upgrade_health_evolved",
  Ironblood); from 58 to 62 nothing at all. Growth stopped for the last third of the run.
- **Floors of 449 / 418 / 544 active seconds** (the simulation's pilots take ~270-290). Past the floor's clock (5:00) the
  horde paid no experience and kept hardening, so the owner went 230 s on floor 2 and 280 s on floor 3 without a
  level-up, and levelled in bursts at the floors' ends, as the gate swept the drops he had left.
- **Bosses fell fast**: the Forge Warden in 34 s, the Glass Regent in 49 s, Rootmother Myrr in 81 s; the Final Swarm was
  left after 6 s.

The owner's words (Turkish, translated): "Progression gets limited after a while, XP gets limited. All that's left is the
world getting harder, and that is forced; a player who doesn't even take the XP can finish easily." And: "After time
passes the swarm comes, but killing it gives no XP. I actually want the player to be able to stay there as long as they
can and farm XP, with the difficulty rising as time passes, like Megabonk."

## 2. The diagnosis, in the code

| What the owner felt | Where it comes from |
|---|---|
| No experience past 5:00 | `HordeClock.PaysExperience` (`Scripts/Combat/HordeDirector.cs`): false once `HordeClock.IsOvertime` (300 s, `TargetSeconds`). The scene's `EncounterController.CreateEnemy` and the simulation's `SpawnHordeFoe` give an overrun walker 0 experience (docs/21, 2026-10-26's anti-farm rule: a farmer reached level 34-52 on a paying overrun). The Outworks' Bell swarm reads the same rule (`EncounterController.Outworks.cs`). |
| The world "getting harder" in hidden jumps | `HordeClock`'s overtime: every `OvertimeStepSeconds` (15 s) a walker has `OvertimeHealthStep` (1.16) times the health and `OvertimeDamageStep` (1.1) times the damage of the step before - x1.81 / x1.46 a minute - in whole steps; the crowd's target jumps to the scene's cap (40) at 5:00 and fills at `OvertimeRate` (8 a second). The HUD said "OVERRUN +m:ss" in red; nothing said how hard. (The brief's "1.1x every 8 s" reads `OvertimeDamageStep` beside `OvertimeRate`; the step is every 15 s.) |
| The run stops growing at ~level 50 | `WeaponLoadout.MaxLevel` and `UpgradeService.MaxTomeLevel` (8): `UpgradeService.LinesOpen` and `TomeOpen` close a weapon's or tome's card at 8; `OfferWeights` hands the closed categories' weight to the rest; the general cards (`Eligible`) are capped (Vital Surge 5, Iron Skin 5, Swift Boots 3, Fortune 3, Ironblood 3 after Vital Surge is full). Once they are full `CreateCategoryOffer` draws one or two cards, then `FindOpen` fails and no offer opens: the level is never answered (the owner's 58-62). |
| Levels in bursts at the floor's end | `GroundDrops.CollectAll` at `CombatSetup.OnFloorCleared` (the simulation's `TickGateExit`): every drop still lying flies to the hero as the gate is held. A hero who leaves its drops still gets them all, a floor late. |
| "A player who doesn't even take the XP can finish easily" | Partly the sweep above; partly that the late game asks nothing XP can buy - past the cap a level is worth nothing, so the only thing between the hero and the gate is the overrun's danger. Section 6 measures what skipping the drops actually costs. |
| The boss's arrival | Not the clock alone: the gate boss walks out when the hall before the gate is cleared and the clock reads `GateNotBeforeSeconds` (210 s on floors 1-2, 180 s on floor 3). A player who wants to stay simply does not enter the last hall; the boss comes when they do. |

## 3. The design: one lever, four parts

`ProgressionLever` (`Scripts/Progression/ProgressionLever.cs`) holds it: `Danger` (a `FloorDanger`), `OverlevelShare` and
`SweepExperienceShare`. `ProgressionLever.Proposed()` is section 7's proposal; the scene plays it behind
`development/progression.txt`, the simulation behind `FoundryLevers.Progression`. Null is today's game.

### 3.1 Experience never stops

The horde pays its experience at every second of the floor (`FloorDanger.Pays`): the scene's `EncounterController`
(`HordePaysNow`, in `CreateEnemy` and the Outworks' Bell swarm) and the simulation's `SpawnHordeFoe` read the one rule.
The anti-farm safety moves from "no pay" to "rising danger" (3.2): staying is a choice the player can make while they
survive it.

### 3.2 Time makes the world harder, smoothly and visibly

`FloorDanger` (`Scripts/Combat/FloorDanger.cs`) is the floor clock's curve, read by `HordeDirector` in `HordeClock`'s
place when it is given one (`HordeDirector(cap, roles, seed, clocked, danger)`; null, as every shipped floor, is
`HordeClock`):

- **Inside the knee** (`KneeSeconds`, 300 s, the overrun's moment) it is `HordeClock`'s own, number for number: health
  +100 %, damage +50 %, the crowd's target +50 % and the fill rate +100 % by the knee, linearly from the floor's first
  second. A floor played at today's pace meets today's horde (`InsideTheKneeTheCurveIsTheClocksOwn`).
- **Past it, without a seam**: every `StepSeconds` (15 s) health and damage climb by a factor that itself rises - the
  k-th step's is `HealthStep + HealthStepRise x k` (`DamageStep + DamageStepRise x k`) - interpolated inside the step, so no
  second is a jump. Gentle first minutes make a short stay a real choice; the rising factor makes a long one fatal.
- **Density**: past the knee the crowd's target climbs from the knee's to the scene's cap (40) and the fill rate to 8 a
  second over `CrowdSeconds` (180 s), where today's overrun jumps to both at 5:00.
- **Champions (the elite share)**: past the knee a share of the walkers - `ChampionPermillePerMinute` more a thousand
  each minute, at most `ChampionPermilleCap` - walk in as champions: `ChampionHealth` x the health, `ChampionDamage` x the
  damage, `ChampionExperience` x the experience, and a body 1.3 times the size in the scene (`ChampionBodyScale`). Which
  walker is a champion is its spawn ordinal hashed to a place in a thousand (`FloorDanger.Place`), not a draw, so the
  director's own stream - every role it draws - is the one it draws without them.
- **The gate holds it.** When the gate boss walks out (`HordeDirector.SetState(Boss)`) the curve stops at the later of
  that moment and the knee (`HordeDirector.DangerSeconds`, `FloorDanger.HoldsAtGate`): the boss is fought at the danger
  the player chose to leave the floor at - the stay's price is paid before the gate, not twice - and a gate opened inside
  the knee climbs on to the knee, as today's clock does.
- **Shown**: the HUD's floor clock (`FloorClockView`) counts down to the knee as today; past it it says the danger's rank
  in place of OVERRUN - "DANGER 5 +1:12" / "TEHLİKE 5 +1:12" (`progression.danger_format`) - in a red that deepens towards
  violet with the rank, and stops as the gate opens. The rank (`FloorDanger.Level`) is a quarter of the knee a rank inside
  it (0-3), 4 at the knee and one more a minute after. A champion stands bigger.

### 3.3 No hard progression cap: the overlevel fills the offer

`UpgradeService` with an `overlevelShare` above 0 (category mode; `ProgressionLever.OverlevelShare`): **while an offer
shows fewer than three cards, each empty place takes an overlevel card** - a held weapon at its last level (one of its
lines, drawn) or a held tome at its last - never two of one weapon or tome, never one the offer already shows a card of.
An overlevel card is the line or tome card itself (its id, name, words and icon) at `OverlevelShare` of each tier's
magnitude (`Overlevel.Of`): a gold overlevel is still twice a green one. Taking it raises the weapon's or tome's level past
8 (`WeaponLoadout.TryLevelUp(id, overlevel)`, up to 999), and the card's kind line says "Overlevel 8 -> 9" / "Üst seviye 8
-> 9" in violet (`progression.card_overlevel_format`, `RunChoiceView`).

The authored draws are today's word for word; the fill draws after them, from the same stream, and only when there is a
place to fill. So **an offer that had three cards is the offer it always was**, and one that had fewer - or none, the
owner's levels 58-62 - now has three while anything stands at its last level. docs/63's three fixed slots and the
full-slot rule stand: no slot is added, a new weapon is never a fill, and an offer shows one card a weapon or tome. A
chest's book stays within the cap (`TryGrantCategoryBook` is untouched).

The first build (2026-12-06, section 5) kept a capped weapon's and tome's card open in every offer instead. It crowded
the health and armour cards out of the careful pilot's late offers - the pilot scores a half-value level above a common
Vital Surge - and cost it 13 points of completion on seeds 1-30 (95.0 % -> 81.7 %, both heroes). The fill keeps the
choice and gives the cap's dead levels their power.

### 3.4 Skipping the drops: the sweep's share

`ProgressionLever.SweepExperienceShare` (1, off, in the proposal): the floor's end sweeps every drop's gold whole but only
this share of the experience still lying (`GroundDrops.CollectAll(share)`, `DropRule.SweptExperience`, rounded once).
Section 6 reads why the proposal leaves it at 1.

### 3.5 What does not change

The cohorts' habits, the floors, the bosses, the halls and their waves, the gates' clocks (`GateNotBeforeSeconds`), the
finale, the offer weights, the general cards, the evolutions, the chests' books and gold. With the lever off every one of
the changed bodies takes today's path (section 9).

## 4. The pilots

docs/67's pilots (`DescentSimulation.ProgressionPilot`, research; the scene's autopilot keeps the cohorts) walk on top of a
cohort's habits:

| Pilot | Cohort | Habit |
|---|---|---|
| `farmer` | careful | At the last marked hall before the gate it stays - fighting the horde where it stands, gathering every drop within 8 units - while its health holds half its maximum; then it walks to the hall, and the gate after it. While it stays it keeps out of the hall's circle (modelled as the circle not answering; a player steers round it). |
| `farm-N` | careful | The farmer, leaving too once the floor's clock reads 5:00 + N minutes: the power a minute buys against its risk. |
| `no-pickup` | first-card | It walks to no drop: no detour on the way to a hall, no walk to a drop in sight. It picks up what lies where its feet pass (the kite, the walk) and what the gate sweeps. docs/67's rusher. |
| `slow` | careful | At every marked hall it lingers - fighting, gathering - before walking there, 360 s a floor shared among the floor's marked halls (90 s at floor 1's four, 120 s at a later floor's three): the owner's 7-9 minute floors. |

## 5. How the design got here: three probes (seeds 1-30 / 1-40, the Vanguard and Ilya)

`ProgressionResearch.TheProgressionProbe` (`Tools/CombatChecks/ProgressionResearch.cs`), typical hands, the whole climb.
Completion of the climb (the finale walked out of), both heroes pooled:

| Pilot | Probe 2 (seeds 1-30): the overlevel always open, steps x1.16 / x1.10 flat, champions 5 % a minute to 25 %, crowd ramp 120 s, the gate holds at its moment | Probe 3 (1-30): the overlevel fills, steps (1.06 + 0.005 k) / (1.04 + 0.004 k) | Probe 4 (1-40): steps (1.05 + 0.005 k) / (1.03 + 0.004 k), champions 4 % a minute to 20 %, crowd ramp 180 s, the gate holds at the later of its moment and the knee |
|---|---|---|---|
| careful | 95.0 % -> **81.7 %** | 95.0 % -> 96.7 % | 95.0 % -> 95.0 % |
| clumsy | 48.3 % -> 41.7 % | 48.3 % -> 51.7 % | 48.8 % -> 48.8 % |
| first-card | 86.7 % -> 86.7 % | 86.7 % -> 93.3 % | 86.2 % -> 86.2 % |
| no-pickup | 38.3 % -> 36.7 % | 38.3 % -> 40.0 % | 40.0 % -> 40.0 % |
| slow | 85.0 % -> 78.3 % (60 s a hall, slow hands) | 0.0 % -> 63.3 % (100 s a hall, slow hands) | 40.0 % -> **91.2 %** (300 s a floor, typical hands) |
| farmer (leaves under 50 % health) | 8.3 % -> 15.0 % | 8.3 % -> 36.7 % | 10.0 % -> 46.2 % |
| farm-1 | 25.0 % -> 56.7 % (leaving under 25 %) | 28.3 % -> 91.7 % (under 40 %) | 40.0 % -> **95.0 %** (under 50 %) |
| farm-2 | - | 0.0 % -> 55.0 % | 11.2 % -> **88.8 %** |
| farm-3 | 0.0 % -> 0.0 % | 0.0 % -> 31.7 % | 10.0 % -> **67.5 %** |
| farm-4 | - | 0.0 % -> 16.7 % | 10.0 % -> 55.0 % |
| farm-5 | - | - | 10.0 % -> 46.2 % |

Each cell is today's game -> the lever, the same seeds and pilot (a pilot's own definition changed between probes, as
noted).

- **Probe 2** showed the first overlevel's harm (3.3) and that today's steps, paid or not, kill a farmer a minute past the
  clock: nearly every farmer death was at the boss, the boss room's horde still climbing through the fight.
- **Probe 3** made the overlevel a fill and the steps gentle at first and steeper each step: the cohorts back at today's
  completion, a minute's farm safe (91.7 %), and each further minute dearer.
- **Probe 4** softened the first minutes again and held the danger for the boss fight at the later of the gate's moment
  and the knee, so a floor at today's pace has today's boss room to the second. The gated cohorts and the no-pickup
  pilot completed or failed as today on every one of the 40 seeds. (The read's slow human lingers 360 s a floor, not
  probe 4's 300, to come nearer the owner's floors.)

Probe 4 also read two variants beside `lever`, the same seeds (both heroes pooled, completion of the climb):

| Pilot | `shipped` | `lever` | `lever~champ=0` (no champions) | `lever~sweep=.5` (half the swept experience) |
|---|---|---|---|---|
| careful | 95.0 % | 95.0 % | 95.0 % | 95.0 % |
| clumsy | 48.8 % | 48.8 % | 48.8 % | **42.5 %** (-6.25, CI -11.25 to -1.25) |
| first-card | 86.2 % | 86.2 % | 86.2 % | 83.8 % |
| no-pickup | 40.0 % | 40.0 % | 40.0 % | 35.0 % |
| slow | 40.0 % | 91.2 % | 92.5 % | 91.2 % |
| farmer | 10.0 % | 46.2 % | 62.5 % | 53.8 % |
| farm-2 | 11.2 % | 88.8 % | 96.2 % | 87.5 % |
| farm-3 | 10.0 % | 67.5 % | 88.8 % | 70.0 % |
| farm-4 | 10.0 % | 55.0 % | 78.8 % | 63.8 % |
| farm-5 | 10.0 % | 46.2 % | 71.2 % | 53.8 % |

- **The champions are what makes a long stay fatal.** Without them a farmer of five extra minutes still completes 71 %;
  with them 46 %, while one or two minutes cost almost nothing (95.0 / 88.8 % against 97.5 / 96.2 %). They stay in the
  proposal.
- **Halving the sweep hurts the wrong players.** It costs the no-pickup pilot 5 points, but the clumsy cohort 6.25 (its
  CI wholly below zero) and first-card 2.5: a clumsy player leaves drops behind too. The proposal keeps the whole sweep.


## 6. The measurement (exploration seeds)

`ProgressionResearch` from one binary (this branch's code, `E:/progression-67-a133/bin-read`), typical hands, the whole
climb, `shipped` against `lever` on the same seeds: the gated cohorts and the auto-farmer on **seeds 1-2000** (the
Vanguard and Ilya, 40,000 runs), Nix's cohorts and the new pilots on **seeds 1-300** (the three heroes), the farm-N
series on **seeds 1-120** (the Vanguard and Ilya). The machine was shared with other agents' batches through the read,
so the smaller reads are smaller for time, not for any other reason; each is the same seeds for both options. The data:
`E:/progression-67-a133/out/read` (`cohorts`) and `out/read2` (`nix`, `pilots`, `farm`), `progression.csv` and `.md` each,
and `scripts/summarize.py`, which wrote the tables below from them.

### 6.1 The cohorts: the harm bar and the clumsy ceiling

Completion of the climb, the Vanguard and Ilya pooled, and the paired change (`paired_bootstrap.py`'s method, 10,000
resamples of seeds, both heroes of a seed together; `summarize.py` computes it, and `paired_bootstrap.py` reads
`progression.csv` too). A run "differs" when any played column of the CSV does (the accounting's columns aside):

| Cohort | `shipped` | `lever` | Change, points (90 % CI) | Runs that differ at all | Overlevels taken |
|---|---|---|---|---|---|
| careful | 96.25 % | 96.25 % | +0.00 (+0.00 to +0.00) | 2,209 of 4,000 | 5,811 |
| standing (reported) | 90.53 % | 90.53 % | +0.00 (+0.00 to +0.00) | 1,681 | 4,092 |
| first-card | 84.85 % | 84.85 % | +0.00 (+0.00 to +0.00) | 17 | 26 |
| clumsy | 51.35 % | 51.33 % | -0.03 (-0.07 to +0.00) | 1,288 | 3,573 |
| auto-farmer (reported) | 3.75 % | 3.75 % | +0.00 (+0.00 to +0.00) | 10 | 0 |

`shipped` here is the game docs/63 19.4 read: its four gated cohorts complete exactly its merged numbers (clumsy
51.35 %, careful 96.25 %, first-card 84.85 %, standing 90.53 %). **The lever does not move the cohorts**: their floors 1-3
are today's in all but 47 of 20,000 runs (floor 1: none; floor 2: 15; floor 3: 32) - a cohort at today's pace never meets
the curve past the knee, and its offers rarely run short - and the finale differs in 5,193 runs, where the swarm's levels
run past the cap and the overlevel fills offers today's left with one or two cards. One completion of 20,000 flipped.
Every gated cohort's point is inside docs/56's bar (above -1.0, the lower bound above -1.5); the clumsy cohort stays
under docs/57 13.8's ceiling (60 %) at 51.33 %.

**Nix** (seeds 1-300, its Daggers and the roster's shared weapons, as `nix.txt` plays it): careful 82.0 %, standing 74.0 %,
first-card 55.3 %, clumsy 21.3 %, auto-farmer 2.3 % - each the same under the lever, no completion flipped; floors 1-3
differ in 29 of 1,500 runs, the finale in 355 (1,148 overlevels taken). In the simulation's hands Nix completes less than the
other two (careful 82.0 % against the Vanguard's 93.7 % and Ilya's 98.8 % on seeds 1-2000).

### 6.2 The targets, today against the lever

Every pilot and both options; the heroes pooled (the cohorts' Vanguard and Ilya on seeds 1-2000 with Nix's 1-300; the new
pilots' three heroes on 1-300). A drought is the longest stretch of a floor without a level-up in which the hero killed
at 0.5 a second or more; the offers are every level-up offer of the climb by its cards; a level left unoffered is one
no offer answered while the run went on; an overtime death is one with the floor's clock at 5:00 or past.

| Pilot (heroes) | Option | Done | Floor s P50, 1 / 2 / 3 | Drought P50 / P90 s (floors 1-3 pooled) | Floors with a drought > 60 s | Offers of 1 card / 2 cards | Runs with a level left unoffered | Boss s P50, 1 / 2 / 3 | Overtime deaths | Died at 5:00+ by minute: 5-6 / 6-7 / 7-8 / 8+ |
|---|---|---|---|---|---|---|---|---|---|---|
| careful (Vanguard+Ilya+Nix) | `shipped` | 95.3 % | 268 / 272 / 240 | 46 / 62 | 12.7 % | 0.67 % / 2.78 % | 0.0 % | 44 / 49 / 47 | 0.0 % | 1 / 0 / 1 / 0 |
| careful (Vanguard+Ilya+Nix) | `lever` | 95.3 % | 268 / 272 / 240 | 46 / 62 | 12.7 % | 0.00 % / 0.00 % | 0.0 % | 44 / 49 / 47 | 0.0 % | 0 / 0 / 0 / 0 |
| standing (Vanguard+Ilya+Nix) | `shipped` | 89.4 % | 263 / 265 / 238 | 47 / 62 | 13.6 % | 0.42 % / 2.23 % | 0.0 % | 39 / 41 / 43 | 0.0 % | 0 / 0 / 0 / 0 |
| standing (Vanguard+Ilya+Nix) | `lever` | 89.4 % | 263 / 265 / 238 | 47 / 62 | 13.6 % | 0.00 % / 0.00 % | 0.0 % | 39 / 41 / 43 | 0.0 % | 0 / 0 / 0 / 0 |
| first-card (Vanguard+Ilya+Nix) | `shipped` | 82.8 % | 266 / 269 / 236 | 44 / 59 | 8.9 % | 1.65 % / 3.63 % | 0.0 % | 44 / 48 / 44 | 0.0 % | 0 / 0 / 0 / 0 |
| first-card (Vanguard+Ilya+Nix) | `lever` | 82.8 % | 266 / 269 / 236 | 44 / 59 | 8.9 % | 0.00 % / 0.00 % | 0.0 % | 44 / 48 / 44 | 0.0 % | 0 / 0 / 0 / 0 |
| clumsy (Vanguard+Ilya+Nix) | `shipped` | 49.3 % | 262 / 271 / 237 | 42 / 57 | 5.9 % | 0.76 % / 2.00 % | 0.0 % | 46 / 50 / 44 | 0.0 % | 0 / 0 / 0 / 0 |
| clumsy (Vanguard+Ilya+Nix) | `lever` | 49.2 % | 262 / 271 / 237 | 42 / 57 | 5.9 % | 0.00 % / 0.00 % | 0.0 % | 46 / 50 / 44 | 0.0 % | 0 / 0 / 0 / 0 |
| auto-farmer (Vanguard+Ilya+Nix) | `shipped` | 3.7 % | 232 / 261 / 224 | 28 / 49 | 4.0 % | 0.13 % / 0.29 % | 0.0 % | 32 / 42 / 35 | 0.2 % | 4 / 6 / 0 / 0 |
| auto-farmer (Vanguard+Ilya+Nix) | `lever` | 3.7 % | 232 / 261 / 224 | 28 / 49 | 4.0 % | 0.00 % / 0.00 % | 0.0 % | 32 / 42 / 35 | 0.2 % | 4 / 6 / 0 / 0 |
| no-pickup (Vanguard+Ilya+Nix) | `shipped` | 29.2 % | 238 / 273 / 239 | 127 / 190 | 83.8 % | 1.13 % / 2.74 % | 0.0 % | 49 / 50 / 47 | 0.0 % | 0 / 0 / 0 / 0 |
| no-pickup (Vanguard+Ilya+Nix) | `lever` | 29.2 % | 238 / 273 / 239 | 127 / 190 | 83.8 % | 0.00 % / 0.00 % | 0.0 % | 49 / 50 / 47 | 0.0 % | 0 / 0 / 0 / 0 |
| slow (Vanguard+Ilya+Nix) | `shipped` | 3.4 % | 415 / 457 / 454 | 92 / 144 | 79.9 % | 0.56 % / 0.79 % | 3.4 % | 34 / 45 / 46 | 94.0 % | 99 / 385 / 351 / 11 |
| slow (Vanguard+Ilya+Nix) | `lever` | 72.6 % | 489 / 468 / 473 | 43 / 58 | 6.9 % | 0.00 % / 0.00 % | 0.0 % | 35 / 51 / 45 | 23.8 % | 9 / 69 / 98 / 38 |
| farmer (Vanguard+Ilya+Nix) | `shipped` | 10.4 % | 436 / 434 / 411 | 107 / 157 | 81.9 % | 0.85 % / 1.41 % | 7.1 % | 42 / 47 / 58 | 82.6 % | 26 / 262 / 398 / 57 |
| farmer (Vanguard+Ilya+Nix) | `lever` | 50.9 % | 546 / 518 / 499 | 41 / 61 | 11.3 % | 0.00 % / 0.00 % | 0.0 % | 39 / 49 / 45 | 43.1 % | 5 / 6 / 29 / 348 |

Read against the brief's targets:

| Target | Today | The lever | Verdict |
|---|---|---|---|
| No drought over ~60 s while enemies die | the careful pilot's P90 62 s, 12.7 % of its floors over 60 s; the slow human's P90 144 s (80 % of floors), the farmer's 157 s (82 %) - the owner's 230-280 s | the cohorts as today; the slow human P90 58 s (6.9 %), the farmer 61 s (11.3 %) | **met past the knee**; inside it today's cohorts' droughts stay (12.7 % of the careful pilot's floors over 60 s, P90 62 s): they are drops left lying through the gate's wait and the boss fight (floors 2-3, starting at the wait), not the clock (section 6.5) |
| No single-choice or no-choice offers before the run's end | 0.1-1.7 % of offers one card, 0.3-3.6 % two; the slow human and the farmer leave levels unoffered in 3-7 % of runs | none of one card or two, no level left unoffered, any pilot | **met** |
| The farmer's extra minutes worth it for 2-4 minutes, then lethal | every stay past 5:00 pays ~0.5 levels a minute (drops gathered before); farm-1 completes 38.8 %, farm-2 12.1 % | 3.7-5.3 levels a minute; farm-1 95.8 %, farm-2 89.2 %, farm-3 69.2 %, farm-4 59.2 %, farm-6 50.0 %; a farmer staying to 30 % health 5.8 % (6.4) | **met** |
| The no-pickup pilot's completion far below the careful pilot's | 29.2 % against 95.3 % | the same, run for run | **met, as today** (6.3) |
| The careful and clumsy cohorts near today's (docs/56's bar, the clumsy ceiling) | - | +0.00 and -0.03 points; clumsy 51.33 % under 60 % | **met** (6.1) |
| Bosses not melted (the careful pilot at a normal pace inside the band) | the Warden 44, the Regent 49, Myrr 47 s P50 | the same | **met**: unchanged; a farmer's bosses fall faster (39 / 49 / 45 s) - the stay's reward - and none under 30 s at P50 |

### 6.3 The new pilots

Seeds 1-300, both options, the Vanguard / Ilya / Nix (completion):

| Pilot | `shipped` | `lever` | Paired change, the Vanguard and Ilya (90 % CI) |
|---|---|---|---|
| no-pickup | 20.3 / 53.0 / 14.3 % | 20.3 / 53.0 / 14.3 % | +0.00 (+0.00 to +0.00): run for run |
| slow | 1.3 / 7.7 / 1.3 % | 64.7 / 90.0 / 63.0 % | +72.83 (+69.83 to +75.83) |
| farmer | 11.3 / 6.0 / 14.0 % | 55.0 / 43.3 / 54.3 % | +40.50 (+36.83 to +44.33) |

- **The no-pickup pilot** fails the climb today and under the lever alike: it meets the Forge Warden at level 9-10
  against the careful pilot's 25 and dies there (Warden slam, the pit); a floor's sweep hands it its levels a floor late.
  Skipping the drops already does not work - the brief's "the base curve outpaces a hero that does not level" holds
  inside the knee, where the lever leaves the curve as it is. What the owner saw ("a player who doesn't even take the XP
  can finish easily") was the late game's dead levels: past the cap a level was worth nothing, so taking the experience
  or not changed little. The overlevel gives those levels their worth back. Halving the sweep would cost it more but
  costs the clumsy cohort too (section 5's `lever~sweep=.5`).
- **The slow human** (360 s a floor of lingering; floors of 415 / 457 / 454 s today, close to the owner's 449 / 418 / 544)
  dies today in 94 % of runs to the overrun's horde (the walk between halls, minutes 6-8), the owner's experience minus
  his luck. Under the lever its levels keep coming (P90 drought 58 s against 144 s; level 86-87 at Myrr against 61-62)
  and it completes 64.7 / 90.0 / 63.0 %; its floors stretch to 489 / 468 / 473 s because it lives through them.
- **The farmer** (stays at the last hall while its health holds half its maximum) stays 114-200 s past 5:00 (P50 of a
  farmed floor) under the lever against 43-105 s today, gains 5.0-5.4 levels a minute past 5:00 against 0.5, and meets
  Myrr at level 89-105 against 61-62. It still dies in about half the runs, at the boss after the farm (the boss room's
  horde at the danger it left at) or on the walk to the hall.

### 6.4 The farmer: power a minute against its risk

The farmer leaving at 5:00 + N minutes or under half its health, seeds 1-120, the Vanguard and Ilya, today -> the lever:

| Stay | Done | Levels gained a minute past 5:00 | Level at Myrr (P50, Vanguard / Ilya) | Died on a farmed floor |
|---|---|---|---|---|
| farm-0 (leaves at 5:00) | 82.9 % -> 97.1 % | - | 62 / 62 -> 65 / 66 | 16.7 % -> 2.9 % |
| farm-1 | 38.8 % -> **95.8 %** | 0.5 -> 3.7-3.8 | 62 / 62 -> 76 / 76 | 60.4 % -> 4.2 % |
| farm-2 | 12.1 % -> **89.2 %** | 0.5 -> 4.1-4.2 | 62 / 62 -> 88 / 89 | 85.8 % -> 10.8 % |
| farm-3 | 10.8 % -> **69.2 %** | 0.5 -> 4.5-4.7 | 62 / 62 -> 96 / 104 | 87.5 % -> 30.8 % |
| farm-4 | 10.8 % -> 59.2 % | 0.5 -> 4.9 | 62 / 62 -> 95 / 111 | 87.5 % -> 40.8 % |
| farm-6 | 10.8 % -> 50.0 % | 0.5 -> 5.0-5.3 | 62 / 62 -> 95 / 106 | 87.5 % -> 50.0 % |
| farmer to 30 % health | 0.0 % -> **5.8 %** | 0.5 -> 6.2 | 62 / - -> 98 / 119 | 99.6 % -> 93.8 % |

Each row farms all three floors. One or two minutes past the clock are nearly free (95.8 / 89.2 % against 97.1 % for
leaving at 5:00) and buy 11-23 levels by Myrr over leaving at 5:00; the third and fourth cost a quarter to a third of the climbs (each farmed
floor a little over 10 % at three minutes); past four minutes the farmer's own health ends the stay (farm-4 and farm-6
stay 150-215 s P50, about as long as the unbounded farmer) and half the climbs; staying down to 30 % health is death
(5.8 %). Today's overrun kills any stay: the boss room's horde keeps climbing through the fight, and leaving at 5:00
already loses one climb in six (the horde past 5:00 during the boss fight; the lever holds it at the knee).

### 6.5 The cohorts' droughts inside the knee

The careful pilot's long droughts (12.7 % of its floors) fall on floors 2 and 3 (13 % and 25 % of them; floor 1 0.3 %),
begin at the gate's wait (P50 208 s and 176 s, the floors' gate clocks) and run into the boss fight, with the hero
killing at 2.6-2.9 a second throughout: the experience lies on the floor while the pilot holds the gate and fights the
boss, and comes with the floor's sweep. They are today's and the lever's alike - nothing inside the knee changed - and a
pickup's reach (docs/54's gear line, or a magnet at the gate) would be their answer, not this lever's. Section 14
(2026-12-07) adds that magnet to the lever.

## 7. The proposed defaults

`ProgressionLever.Proposed()` - the numbers section 6 read, the ones `development/progression.txt` plays:

| Part | Number | Where |
|---|---|---|
| Pay | the horde pays its share at every second (`FloorDanger.Pays`) | `FloorDanger` |
| The knee | 300 s, `HordeClock.TargetSeconds`; inside it `HordeClock`'s own growth (health +1, damage +0.5, crowd +0.5, rate +1 by the knee) | `KneeSeconds`, `HealthGrowth` ... `RateGrowth` |
| Past the knee | every 15 s, health x(1.05 + 0.005 k), damage x(1.03 + 0.004 k) at the k-th step, continuous: health x1.25 / 1.69 / 2.45 / 3.81 / 6.38 / 11.5 and damage x1.15 / 1.41 / 1.84 / 2.53 / 3.71 / 5.75 on the knee's at 1-6 minutes past it, against today's x1.81 / 3.28 / 5.94 / 10.7 / 19.5 / 35.2 and x1.46 / 2.14 / 3.14 / 4.59 / 6.73 / 9.85 (in whole 15 s steps) | `StepSeconds`, `HealthStep`, `HealthStepRise`, `DamageStep`, `DamageStepRise` |
| Density | the crowd's target to the cap (40) and the fill rate to 8/s over 180 s past the knee | `CrowdSeconds`, `FillRate` |
| Champions | 4 % a minute past the knee, at most 20 %: x3 health, x1.5 damage, x5 experience, a body 1.3x | `ChampionPermillePerMinute`, `ChampionPermilleCap`, `ChampionHealth`, `ChampionDamage`, `ChampionExperience`, `EncounterController.ChampionBodyScale` |
| The gate | holds the curve at the later of its opening and the knee | `HoldsAtGate` |
| The HUD | rank = a quarter of the knee a rank inside it, 4 at the knee, +1 a minute | `InTimeLevels`, `LevelSeconds` |
| Overlevel | fills the offer at half a card | `ProgressionLever.OverlevelShare`, `Overlevel.Share` |
| Sweep | the whole experience, as today | `ProgressionLever.SweepExperienceShare` = 1 |
| Magnet (section 14) | while the gate boss stands, the drops that fall are picked up from 3 units and drift to the hero | `DropRule.MagnetRadius`, `ProgressionLever.MagnetRadius`, `GroundDropView.MagnetDriftSpeed` |


## 8. docs/56: what a confirmation would need

No block was read: every number here is on the exploration seeds 1-2000 (docs/56 rule 1); docs/56 section 10 gets no row
and the next fresh block is still **32001**.

This round does not ship the lever, so docs/56 asks nothing of it yet. If the owner wants it as the default, it is a
change on from floor 1 (its overlevel can fill a floor-1 offer; its curve and pay reach every floor past 5:00), so docs/56
reads the floor-2 count, **3,200 seeds**, both heroes, the four gated cohorts, typical hands, against `shipped` beside
the A/A from floor 1, one candidate:

```text
PROGRESSION_CONFIRM=32001-35200 FOUNDRY_FIRST_SEED=32001 FOUNDRY_SEEDS=3200 PROGRESSION_OPTIONS=shipped,aa-f1,lever   PROGRESSION_PILOTS=careful,standing,first-card,clumsy PROGRESSION_HEROES=vanguard,ilya FOUNDRY_REALISM=typical   FOUNDRY_OUT=<folder>/progression dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false   --filter "FullyQualifiedName~ProgressionResearch"
python Tools/BalanceRule/paired_bootstrap.py <folder> 32001 35200
```

Its rows: "docs/67: `lever` vs `shipped` (the overrun as shipped)" and the A/A `aa-f1`; docs/56 section 10 would then record
32001-35200 and the next fresh block 35201. The exploration read (section 6) puts the gated cohorts' change well inside
the bar, so the read is expected to pass as "no measurable change": the lever's harm bar is near-trivially met, and its
real test is the owner's hands on the phone.

## 9. The gate: without the lever nothing changes

Checked as docs/65 section 2.5 did: docs/62 12.6's command (`FOUNDRY_SEEDS=200 FOUNDRY_LEVERS=0 FOUNDRY_COHORTS=1
FOUNDRY_REALISM=typical`, `FOUNDRY_PARALLEL=6`, `FOUNDRY_EDITOR` an empty folder, filter
`FullyQualifiedName~FoundryBatchReport.TheFoundryFloorOverASeedBatch`) on 2 floors and on 4, and P0a's Outworks probe
(`FOUNDRY_SEEDS=40 OUTWORKS_VARIANTS=p0a FOUNDRY_REALISM=typical FOUNDRY_FLOORS=4`, `OutworksResearch.TheOutworksProbe`),
each from a binary built in its own folder - `lead-integrate-39`'s tip (`ed163323`) and this branch's code (`23d39ede`, the scene's commit; the docs add no code) -
with a `FOUNDRY_OUT` of its own (`E:/progression-67-a133/bin-before`, `bin-after`, `out/gate-*`):

| Report | Before / after |
|---|---|
| 2 floors: `foundry-batch.csv` (1,096,948 bytes), `foundry-batch-floor2.csv` (137,739), `foundry-cohorts-floor2.csv` (533,288), `foundry-cohorts.md` (8,116), `foundry-gate.md` (11,947) | byte-identical |
| 4 floors: the same five, `foundry-cohorts-floor3.csv` (501,424), `foundry-finale.csv` (361,145), `foundry-finale.md` (8,036) | byte-identical |
| `foundry-batch.md`, 2 and 4 floors | identical but its date line and the batch table's `Wall s` column (wall-clock seconds), as docs/62 12.6 and docs/65 2.5 found |
| `outworks-p0a.csv` (111,946 bytes) and `outworks-p0a.md` (7,554) | byte-identical |

15 of 17 files byte-identical, the other two differing only in time. A first build (the overlevel always open, no hold at
the gate) gave the same 15 of 17. In the scene,
`ProgressionFlowTests.WithoutTheFileTheOverrunIsTodays` reads the overrun as shipped, and `DevelopmentSwitchTests` holds a
release build to `Progression()` false.

## 10. Tests, checks, and what Unity must run

- `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: **Başarılı (1492)**, none failed - the 1,476 before and
  `ProgressionRuleTests`' 16: the curve inside the knee is `HordeClock`'s; past it it climbs without a seam, steeper each
  step, and meets `HordeClock`'s steps at every whole step with no rise; the crowd and the rate ramp to the cap, the boss
  room keeps its target; champions by ordinal, at their share; the HUD's ranks; the director reads the curve only when
  given one; the gate holds it at the later of its moment and the knee; with the overlevel every level-up keeps three
  cards, the slots and tomes stay three, and an overlevel card is its line at the share; the overlevel only fills - an
  offer that had three cards is today's, tier for tier; today's offers without it; the loadout's overlevel; the sweep's
  share; counting changes nothing played; the farmer's minutes past the clock pay under the lever and not today; the
  no-pickup pilot gathers less.
- `dotnet build Tools/UnityCompileCheck/UnityCompileCheck.csproj -p:UnityLibrary=E:/MobileGame/Library -p:NuGetAudit=false`:
  0 errors, 0 warnings.
- Five new files with fresh GUIDs (`FloorDanger.cs`, `ProgressionLever.cs`, `DescentSimulation.Progression.cs`,
  `ProgressionRuleTests.cs`, `ProgressionFlowTests.cs`); `git ls-files -z '*.meta' | xargs -0 grep -h '^guid:' | sort | uniq -d`
  prints nothing.
- Parity: every product a spawn reads is one non-inlined body for both assemblies (`FloorDanger.HealthMultiplier`,
  `DamageMultiplier`, `EffectiveTarget`, `SpawnRate`, `ChampionPermille`; a champion through `FloorScaling.Tiered`;
  `Overlevel.ScaledAmount`; `DropRule.SweptExperience`), every float made an integer is cast to float first, and a
  champion is a hash of the spawn's ordinal, not a draw.
- The research's `shipped` is the game `WeaponRosterResearch` reads, run for run: on seeds 1-2000 its four gated cohorts
  complete exactly docs/63 19.4's merged numbers (clumsy 51.35 %, careful 96.25 %, first-card 84.85 %, standing 90.53 %).

**Shared files this round edits** (another agent builds the new floors' scene in parallel): `EncounterController.cs`
(the horde's block of properties - `Progression`, the danger's readouts, `HordePaysNow`, `ChampionBodyScale` -, one line in
`CreateEnemy`, `BeginHorde`'s director, `SpawnHordeEnemy`'s champion), `EncounterController.Outworks.cs` (the Bell swarm's
pay, one line), `CombatSetup.cs` (the lever, the `UpgradeService` argument, `_encounters.Progression`, `OnFloorCleared`'s
sweep), `DevelopmentStart.cs` (the switch, after the Riftblade's), `FloorClockView.cs`, `RunChoiceView.cs`, `Strings.txt`
(two rows at the end), `DevelopmentSwitchTests.cs`; and `HordeDirector.cs`, `UpgradeService.cs`, `WeaponLoadout.cs`,
`GroundDrops.cs`, `DescentSimulation.Foundry.cs` (hooks that take today's path without the lever),
`DescentSimulation.Outworks.cs` (one line), `CombatChecks.csproj`, `paired_bootstrap.py`.

**What Unity must run** (not run here: no Unity in a worktree):

```text
pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "ProgressionRuleTests;DevelopmentSwitchTests;HordeDirectorTests;OfferEngineTests;OfferCategoryTests;FullSlotRuleTests;CategoryBookTests;WeaponLoadoutTests;WeaponEvolutionTests;UpgradeTests;GroundDropsTests;LocalisationTableTests;LocalisationAssetTests;LocalisationTests;FoundrySimulationTests;FoundrySimulationSceneValueTests;FoundryCohortTests;OutworksSimulationTests;RunTelemetryTests"
pwsh -File Tools/Run-UnityTests.ps1 -Platform PlayMode -SkipApk -Filter "ProgressionFlowTests;HordeFlowTests;HordeBodyPoolTests;UpgradeFlowTests;ChoiceCardsFlowTests;PaintedChoiceCardFlowTests;WeaponLoadoutFlowTests;LoadoutHudFlowTests;FloorFlowTests;FoundryDescentFlowTests;GateBossFlowTests;GateHoldFlowTests;OutworksFlowTests;TurkishScreensTests;RunHudProgressTests;CombatSceneTests"
```

`ProgressionFlowTests` (3) plays the switch: past the knee the clock says "DANGER 4 +0:0x", a newcomer pays, the crowd
climbs short of the cap; four minutes past it the rank is 8 and a champion walks in bigger and pays five times; without
the file "OVERRUN" and the cap as today. `HordeBodyPoolTests` hangs when run alone (docs/21, 2026-12-05); keep it behind
fixtures that load Gameplay. What only Unity shows: the clock's colour, a champion's size on the phone, the overlevel
card's violet line.

## 11. Turning it on on the phone

A development APK (docs/23's runbook), then, from a folder holding the file:

    echo on> progression.txt
    adb shell "mkdir -p /sdcard/Android/data/com.cryptforge.prototype/files/development"
    adb push progression.txt /sdcard/Android/data/com.cryptforge.prototype/files/development/

Any text but `off` turns it on; an empty file or `off` leaves today's game. The file is read as the scene loads (each
run's start), so restart the app or start a new run after pushing it. It plays on any foundry run, with any hero (with
`nix.txt` for Nix, as the owner's session). To try a late floor at once, `echo 420> floor-clock.txt` pushed the same way
starts every floor's clock at 7:00 (DANGER 6). To take it away:
`adb shell rm /sdcard/Android/data/com.cryptforge.prototype/files/development/progression.txt` (or write `off` in it). A
release build ignores it (`DevelopmentSwitchTests`).

What to look at: the floor clock past 5:00 ("DANGER 4 +0:12", the red deepening each minute, standing still once the
boss walks out); the horde still paying past 5:00 (the level bar keeps filling); bigger champions from 6:00; and late in
the run the level-up cards saying "Overlevel 8 -> 9" in violet where today's offers ran dry.

## 12. Questions for the owner

1. **Calling the boss.** Today the gate boss walks out as you step into the last hall (and the clock passes 3:30 / 3:00).
   Staying means not entering it. Megabonk lets the player summon the boss whenever they choose; a "ring the gate" button
   in the last hall's place would make the choice explicit. Worth building after this round?
2. **The overlevel's worth.** Half a level (proposed: "Overlevel 8 -> 9", +1 damage where a level gives +2) or a whole
   one? A whole one makes a long farm stronger; the measurements say a half already turns the farm's minutes into power.
3. **Leaving the drops.** The proposal keeps today's whole sweep at the gate. Halving it (`sweep=.5`, measured in section
   6) makes skipping the drops cost more; the measurements say skipping them already fails the climb.
4. **Champions.** A bigger body is all the scene shows today. A glow or a crown would read better on a phone.
5. **The words.** "DANGER 5" / "TEHLİKE 5" for the rank, "Overlevel" / "Üst seviye" on the card: right?
6. **The Final Swarm.** It keeps its own rules (no clock, no horde). Should it pay and grow like the floors?

## 13. What the owner will feel

- Past 5:00 the level bar keeps filling: killing the swarm is worth it again, and a slow floor no longer goes four
  minutes without a level.
- The clock stops saying OVERRUN and starts counting the danger - DANGER 4, 5, 6 - its red deepening each minute, so you
  can see how much harder it is getting and decide when to go.
- The first minute or two past 5:00 feel close to today's 5:00; from the third minute the crowd fills to the cap,
  bigger champions walk in, and the hits start to hurt; by the fifth or sixth minute staying is a gamble you mostly lose.
- When you step into the last hall the danger stops climbing: the boss is fought at the danger you left at, not a worse
  one.
- Late in the run, where the cards used to run out (one Ironblood card, then nothing), every level-up still shows three
  cards: "Overlevel 8 -> 9" on a weapon or tome, half a level's worth.
- A slow, exploring floor of seven or eight minutes is now usually survivable and pays for itself in levels; a fast
  floor plays exactly as today.
- Leaving the drops on the floor still costs you the boss fights, as it does today.

## 14. The magnet (2026-12-07)

Section 6.5 left one gap: 12.8 % of the careful pilot's floors (seeds 1-300, the Vanguard and Ilya) still had a drought
over 60 s - 13.2 % of floor 2, 25.0 % of floor 3. Each began as the gate boss walked out (P50 208 s and 176 s, the gate
clocks) and ran through the boss fight and the walk to the gate, about the fight plus 10 s, with 140-240 kills inside it:
the pilot fights the boss and never steps off for a drop (`fighting` in `PilotGoal`), the boss room's horde dies a unit or
two out, past the hero's reach (1, docs/37), and its drops lie until the floor's sweep. The gate's wait before it is not
dry: with no wave standing the pilot walks to every drop in sight.

### 14.1 The rule

**While the gate boss stands - from its walk out of the gate to the floor's sweep - the drops that fall are picked up
from 3 units (`DropRule.MagnetRadius`) and drift to the hero; the drops already lying as it walks out, the halls and the
gate's wait keep the hero's own reach.** `ProgressionLever.MagnetRadius` (3 in the proposal, 0 none) carries it;
`GroundDrops.SetMagnet` turns it on in `EncounterController.SpawnWave` (the simulation's `GateMagnet`) for the gate's wave
and off for any other, and `CombatSetup.OnFloorCleared` (the simulation's `SweepDrops`) takes it away before the sweep.
`GroundDrops.CollectNear` is the one body both engines pick up through: a drop carries the ordinal it fell at
(`Drop.Serial`), `IsPulled` is the magnet on and the drop fallen since it came on, `ReachOf` the wider of the hero's own
reach and the magnet's (`DropRule.MagnetReach`, never inlined) for a pulled drop, and the distance is `DropRule.IsWithinReach`
as before. No float becomes an integer. Without the lever the magnet is 0 and `CollectNear` reads `PickupRadius` alone,
its old path to the branch.

**In the scene** a pulled drop pays as it is picked up and its pile flies to the hero through `GroundDropView.Fly` - the
sweep's flight - at `GroundDropView.MagnetDriftSpeed` (4 units a second, never quicker than a distant pickup's 0.42 s:
0.75 s from the magnet's edge), so it reads as a pull, not a pickup. Nothing new is drawn, and nothing changes without
`development/progression.txt`.

### 14.2 How it got here (seeds 1-60, the Vanguard and Ilya, typical hands, against docs/67's lever)

| Candidate | Careful floors > 60 s | Careful done | Clumsy done | No-pickup done |
|---|---|---|---|---|
| docs/67's lever (`lever~magnet=0`) | 11.6 % (P90 62 s) | 95.8 % | 51.7 % | 44.2 % |
| Every drop lying in reach while the boss stands, 2 / 3 / 4 / 6 units | 1.4 / 0.3 / 0.3 / 0.6 % | 96.7 / 95.8 / 94.2 / 92.5 % | 46.7 / 50.0 / 50.8 / 45.8 % | 36.7 / **59.2 / 71.7 / 69.2 %** |
| The boss's reveal pulls every drop lying (`reveal=1`, no magnet) | 10.4 % | 96.7 % | 55.0 % | **86.7 %** |
| **The drops fallen since the boss walked out**, 2 / 3 / 4 units | 1.7 / **0.3** / 0.3 % | 95.0 / **95.8** / 94.2 % | 43.3 / 43.3 / 45.8 % | 35.8 / 35.8 / 34.2 % |

- **Pulling what already lies pays the pilot that skipped it.** The no-pickup pilot waits out the gate's clock where the
  boss will walk out, fighting and gathering nothing; a magnet on every lying drop hands it that floor at the fight's
  start (+15 to +27.5 points at 3-6 units), and a pull at the reveal hands it the whole floor (44 % -> 87 %). Both are
  rejected: the magnet takes only what falls after the boss walks out.
- **3 units** closes the droughts (2 leaves 1.7 %, 4 adds nothing): the boss room's walkers die about where they strike
  from, and the kite carries the hero a stride or two from them.
- Not built: the reach growing while no enemy is near (the drought is the boss fight, where enemies always are), and a
  magnet in the halls (docs/37: at two units a standing hero gathers four drops in five, so any magnet of 2+ in the halls
  pays the hero who does not walk to its drops).

### 14.3 The measurement (seeds 1-300, the Vanguard and Ilya)

`ProgressionResearch` from one binary (`551d04bc`), typical hands, the whole climb, `lever~magnet=0` (docs/67's lever,
which completes exactly section 6.3's numbers on these seeds: no-pickup 36.7 %, slow 77.3 %, farmer 49.2 %) against
`lever` (the magnet), the same seeds, 600 runs a cell; the paired change with the seeds resampled 4,000 times, both
heroes of a seed together. A drought as section 6.2 counts it, floors 1-3 pooled:

| Pilot | Drought P50 / P90 s, before -> after | Floors with a drought > 60 s (all / floor 2 / floor 3), before -> after | Done, before -> after | Change, points (90 % CI) |
|---|---|---|---|---|
| careful | 46 / 62 -> **34 / 47** | 12.8 / 13.2 / 25.0 % -> **0.4 / 0.0 / 1.2 %** | 96.2 % -> 96.2 % | +0.00 (-1.00 to +1.00) |
| clumsy | 42 / 58 -> 29 / 45 | 7.3 / 10.8 / 16.6 % -> 0.3 / 0.0 / 1.3 % | 50.7 % -> 48.2 % | **-2.50 (-5.00 to +0.00)** |
| slow human | 43 / 57 -> 40 / 56 | 6.6 / 1.5 / 19.4 % -> 6.0 / 0.7 / 18.3 % | 77.3 % -> 78.5 % | +1.17 (-0.33 to +2.67) |
| no-pickup | 133 / 191 -> 129 / 189 | 93.2 / 99.6 / 100 % -> 92.2 / 97.1 / 99.0 % | 36.7 % -> **31.5 %** | -5.17 (-8.17 to -2.17) |
| farmer | 41 / 62 -> 37 / 58 | 12.0 / 9.9 / 35.0 % -> 8.1 / 6.1 / 24.1 % | 49.2 % -> 50.2 % | +1.00 (-2.00 to +4.00) |

- **The careful pilot's gap is closed**: 0.4 % of its floors over 60 s (P90 47 s against 62), its completion the same
  (8 climbs lost, 8 won, all at the bosses). The clumsy cohort's droughts close alike (0.3 %).
- **The no-pickup pilot still fails the climb, a little more** (31.5 % against careful 96.2 %): it meets the Warden at
  level 9 as before, and the boss room's drops reach it only through the fight.
- **The clumsy cohort's -2.5 points** sit at the edge of the noise (the interval's top at 0.00; 50 climbs lost and 35
  won, 22 and 19 of them at the Warden): outside docs/56's bar (-1.0) if a confirmation read it. The likely cost is the
  levels themselves arriving mid-fight: each opens a card, and the realistic hand reads the floor again after it (0.5 s
  with the stick let go, `PilotRealism.CardLapseSeconds`) - the price of a level-up during a boss fight that today's
  sweep paid at the gate. The no-pickup pilot's -5 is the same price on a hero levelling fastest at level 9.
- **The slow human and the farmer** lose little: their long droughts are their own lingering (floor 3's 18-24 %), not
  the gate's; both complete as before within the noise (+1.2, +1.0).

The data: `out/read/progression.csv` and `.md` in the agent's scratch folder (`.../scratchpad/magnet`), `summarize.py`
beside them; the probes in `out/probe1` (every drop) and `out/probe2` (the drops fallen since).

### 14.4 The gate: without the lever nothing changes

docs/62 12.6's command on 2 and 4 floors and P0a's Outworks probe, as section 9, from a binary built at `eca76630`
(`lead-integrate-41`) and one at `551d04bc` (the magnet's code), each in its own folder with its own `FOUNDRY_OUT`:
`foundry-batch.csv` (1,096,948 bytes), `foundry-batch-floor2.csv` (137,739), `foundry-cohorts-floor2.csv` (533,288),
`foundry-cohorts.md` (8,116 and 18,918), `foundry-gate.md` (11,947), `foundry-cohorts-floor3.csv` (501,424),
`foundry-finale.csv` (361,145), `foundry-finale.md` (8,036), `outworks-p0a.csv` (111,946) and `outworks-p0a.md` (7,554)
byte-identical; `foundry-batch.md` on 2 and 4 floors identical but its date line and the `Wall s` column. 15 of 17, the
other two differing only in time.

### 14.5 Tests, and what Unity must run

- `ProgressionRuleTests` (CombatChecks and EditMode), three more: `TheMagnetPullsTheDropsThatFallWhileItIsOn` (the
  radius, the edge, oldest first, a drop lying before it keeps the hero's reach, off and on again, a wider gear reach),
  `TheProposalCarriesTheGatesMagnet`, `TheGatesMagnetGathersTheBossRoomsDropsAndNothingBefore` (seeds 1-3: the floor is
  docs/67's to the gate boss's walk-out, and fewer drops lie for the sweep).
- `ProgressionFlowTests` (PlayMode), two more on `Floor_GateBossProof`: `WithTheGateBossOutADropDriftsToTheHero` (no
  magnet before the boss; with it out, a drop two units off is gathered, pays, and its pile drifts nearer the hero each
  frame) and `WithoutTheFileTheGateBossBringsNoMagnet` (the same drop lies).

```text
pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "ProgressionRuleTests;GroundDropsTests;GearApplyTests;DevelopmentSwitchTests;FoundrySimulationTests;FoundryCohortTests;OutworksSimulationTests"
pwsh -File Tools/Run-UnityTests.ps1 -Platform PlayMode -SkipApk -Filter "ProgressionFlowTests;GroundDropPresentationTests;GateBossFlowTests;GateHoldFlowTests;FloorFlowTests;GearRunStartTests"
```

What only Unity shows: the drift's feel on the phone (`MagnetDriftSpeed`). **For the owner**: is a level-up card in the
middle of a boss fight welcome (the drought closed), or would he rather the boss room's drops waited for the gate as
today? The magnet's one number, 3 units, is `development/progression.txt`'s with the rest of the lever.
