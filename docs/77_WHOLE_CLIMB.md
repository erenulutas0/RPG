# 77 - The whole game, read once (2026-12-15)

docs/73 task 29.

> **The lead's reading (2026-12-16), before the rest.** The runs are sound (re-run on seeds 1-400: byte for byte), but four of the
> conclusions below do not hold as written. (1) "Every boss fight is short" is mostly the hero mix: by hero, the Vanguard, Ilya and Nix
> are in band on floors 2-5 (careful 44-54 s), and the three docs/69 heroes are under it everywhere (34-43 s) - docs/70 section 7 found
> this, and its g3h shares are the candidate, not a new lever. (2) The floor-1 Warden at health x1.3 **fails docs/56** on these seeds
> (clumsy -3.17 points, 90 % CI -3.66 to -2.72; standing -1.51); it is not proposed. (3) The pit's deaths are bound to the boss fights
> (1,269 of 2,148 fall inside the floor 1-2 boss fights, 90 % of them clumsy), so any longer fight raises them. (4) The heroes' clumsy
> spread (Orr 92 %, the Vanguard 36 %) is the designed order (docs/70 section 0), not out of band. Also: the Retort lever leaves
> Groundbreak's share untouched, so "Retort is not why the Bastion forgives" is not shown; and the Anvil's edge is not survivorship
> (among clumsy climbs that reached floor 3, the Vanguard with it finished 93.4 % against 54.4 % without; the Lance's gap is the
> survivorship one). docs/73 section 7 has the follow-up reads.

**Until now each part was measured alone.** This is the six-stage climb with everything built and switched on together
(`WholeClimbResearch`):
- six heroes, the Riftblade and docs/69's three on the roster, so the shared weapons join the pool;
- skills 1-3;
- docs/71's placed, tiered floors with their own bosses and the Astronomer;
- docs/72's crowds on floors 4 and 5.

It was played by four cohorts with typical human hands on seeds 1-2000: 48,000 climbs in 78 minutes.

    WHOLE_SEEDS=2000 FOUNDRY_PARALLEL=9 dotnet test Tools/CombatChecks -c Release --filter "FullyQualifiedName~WholeClimbResearch"

## 1. The reading (seeds 1-2000, today's game)

#### Completion (the finale cleared)

| Hero | careful | standing | first-card | clumsy | all |
|---|---|---|---|---|---|
| hero_vanguard | 96.7 % | 85.1 % | 78.2 % | 36.4 % | 74.1 % |
| hero_cinder_arcanist | 99.9 % | 94.7 % | 97.6 % | 77.7 % | 92.5 % |
| hero_riftblade | 94.7 % | 82.6 % | 66.6 % | 36.8 % | 70.2 % |
| hero_bastion | 100.0 % | 99.9 % | 99.8 % | 92.1 % | 97.9 % |
| hero_voltwright | 99.9 % | 98.4 % | 98.5 % | 73.3 % | 92.5 % |
| hero_beaconkeeper | 96.5 % | 82.7 % | 65.2 % | 35.0 % | 69.8 % |

#### Where the climbs end: deaths by floor, of all climbs

| Cohort | floor 1 | floor 2 | floor 3 | floor 4 | floor 5 | floor 6 | timed out or stopped | done |
|---|---|---|---|---|---|---|---|---|
| careful | 0.9 % | 0.6 % | 0.1 % | 0.0 % | 0.5 % | 0.0 % | 0.0 % | 97.9 % |
| standing | 3.3 % | 2.5 % | 0.4 % | 0.4 % | 2.9 % | 0.0 % | 0.0 % | 90.5 % |
| first-card | 10.0 % | 3.4 % | 1.0 % | 0.1 % | 1.2 % | 0.0 % | 0.0 % | 84.3 % |
| clumsy | 29.4 % | 9.5 % | 1.2 % | 0.5 % | 0.8 % | 0.0 % | 0.0 % | 58.5 % |

#### The ten deadliest killers (all deaths)

| Killer | Deaths | Share | Floors |
|---|---|---|---|
| pit | 2,148 | 26.1 % | 1: 1417, 2: 650, 3: 81 |
| horde Grunt | 2,056 | 24.9 % | 1: 1267, 2: 467, 3: 120, 4: 29, 5: 173 |
| Forge Warden | 637 | 7.7 % | 1: 637 |
| Warden slam | 635 | 7.7 % | 1: 509, 2: 105, 3: 21 |
| wave Tank | 525 | 6.4 % | 1: 454, 2: 39, 3: 9, 4: 10, 5: 13 |
| horde Runner | 477 | 5.8 % | 1: 345, 2: 75, 3: 14, 4: 3, 5: 40 |
| Starved Astronomer | 356 | 4.3 % | 5: 356 |
| Glass Regent | 346 | 4.2 % | 2: 346 |
| wave Grunt | 314 | 3.8 % | 1: 156, 2: 125, 3: 2, 4: 12, 5: 19 |
| horde Cinder Mite | 305 | 3.7 % | 1: 217, 2: 74, 3: 10, 4: 4 |

#### Lengths: floors (cleared) and boss fights, P50 / P90

| Floor | Floor P50 / P90 | Boss P50 / P90 | Cleared |
|---|---|---|---|
| 1 | 4:23 / 4:32 | 0:38 / 0:48 | 42,780 |
| 2 | 4:26 / 4:37 | 0:42 / 0:54 | 40,862 |
| 3 | 3:54 / 4:05 | 0:40 / 0:52 | 40,534 |
| 4 | 3:51 / 4:10 | 0:40 / 0:56 | 40,407 |
| 5 | 3:51 / 4:10 | 0:44 / 1:04 | 39,760 |
| 6 | 1:07 / 1:08 | - / - | 39,755 |

The whole climb, done ones: P50 21:34, P90 22:29.

#### Weapons and tomes held at the end, and winning

| Held | Climbs holding it | Their completion | Climbs without | Their completion | Gap |
|---|---|---|---|---|---|
| weapon cinder_saw | 8,000 | 97.9 % | 40,000 | 79.8 % | +18.1 |
| weapon daggers | 8,000 | 70.2 % | 40,000 | 85.4 % | -15.2 |
| weapon ember_mines | 32,353 | 83.9 % | 15,647 | 80.6 % | +3.3 |
| weapon forge_bow | 8,000 | 69.8 % | 40,000 | 85.4 % | -15.6 |
| weapon gravity_anvil | 32,236 | 91.9 % | 15,764 | 64.3 % | +27.6 |
| weapon magma_mortar | 8,000 | 92.5 % | 40,000 | 80.9 % | +11.6 |
| weapon searing_lance | 25,408 | 89.5 % | 22,592 | 75.3 % | +14.2 |
| weapon staff | 8,000 | 92.5 % | 40,000 | 80.9 % | +11.6 |
| weapon sword | 8,000 | 74.1 % | 40,000 | 84.6 % | -10.5 |
| tome force | 27,469 | 85.3 % | 20,531 | 79.5 % | +5.8 |
| tome precision | 27,115 | 80.6 % | 20,885 | 85.7 % | -5.1 |
| tome reach | 27,651 | 85.3 % | 20,349 | 79.5 % | +5.8 |
| tome tempo | 27,180 | 86.2 % | 20,820 | 78.4 % | +7.7 |
| tome vitality | 32,382 | 83.3 % | 15,618 | 81.9 % | +1.4 |


## 2. What is out of band, ranked

The bands are the repository's own:
- the gate's boss fights 45-65 s (docs/54 section 21, docs/63);
- the finale 45-90 s (docs/40 15.2);
- six stages taking a person 40-50 minutes (docs/71 section 5; a person plays a floor about 1.7 times as long as the pilots);
- the cohorts' completion, read against the heroes' spread.

1. **Every boss fight is short.**
   - P50 is 38-44 s against the 45-65 s band, on all five floors.
   - Every P90 is in the band; only the P50s (38-44 s) are short. Floor 5's Astronomer's P50 reaches 44 s.
2. **The heroes forgive the clumsy very unevenly.**
   - Clumsy completion is 92 % with the Bastion, 78 % with Ilya and 73 % with the Voltwright, against 35-37 % with the Vanguard, the
     Riftblade and the Beaconkeeper.
   - Careful players are within 94.7-100 % on every hero.
3. **The pit is the deadliest killer.**
   - 26 % of all deaths, 2,148, of which 1,417 on floor 1.
   - With the horde's Grunts (25 %), it is why 29 % of clumsy climbs end on floor 1.
4. **The Gravity Anvil looks like a must-pick.**
   - Climbs holding it at the end finish 91.9 %, those without 64.3 % (+27.6 points). The Searing Lance shows +14.2.
   - The hero-fixed weapons (Daggers, Bow, Sword) read negative only because they are the weakest heroes' own.
5. **The climb is short of docs/71's 40-50 minutes.**
   - P50 21:34 for the pilots is about 37 minutes for a person.
   - The finale (1:07) is in its band.

Inside the bands: the floors' lengths (3:51-4:26 each, P90 within 20 s), deaths on floors 4-5 (0.0-2.9 % a cohort), and the tomes (gaps
-5.1 to +7.7, none a must-pick).

## 3. The worst five, a lever each (proposed, not applied)

Each lever was tried on seeds 1-400, against today on the same seeds (`WHOLE_LEVER`, `WholeClimbResearch.ApplyLever` and `HeroLever`). The one
that moved its number was then read on 1-2000.

| # | Lever | Seeds 1-400: what moved | Verdict |
|---|---|---|---|
| 1 | `warden-health`: the floor-1 Warden's health share x1.3 (`WardenHealthShare`) | Floor 1's boss P50 38 s to **45 s**, P90 48 to 56 s. Completion 0-3 points lower a hero, clumsy Ilya 77.5 to 70.5 %. The other floors' bosses do not move | **Works for floor 1** (withdrawn, see the lead's note); read on 1-2000 below. Floors 2-5 would each need their own share (`GateHealthShare`, `MyrrHealthShare`, `AstronomerHealthShare`); the same x1.3 is the proposal |
| 2 | `retort`: the Bastion's Retort share x0.7 (the kit's `RetortShare`, read at the flare) | **Nothing**: the Bastion's completion 98.0 to 98.1 %, clumsy 92.8 to 92.8 % | **Retort is not why the Bastion forgives.** Its health (130) and plate do it. A lever on those needs the hero's definition; proposal only: the Bastion's plate or health, read the same way |
| 3 | The pit | - | **No lever in the simulation** (its numbers are `PitEruptionRule`'s constants). Proposal: a softer floor-1 eruption (a longer warning, or less harm on floor 1 only), measured once a lever exists |
| 4 | `anvil-daze`: the Gravity Anvil's daze halved (`AnvilDazeSeconds`) | **Nothing**: the gap +25.0 to +24.7; completion within a point | (Withdrawn, see the lead's note.) **The Anvil's "must-pick" is mostly survivorship.** A weapon held at the end needs a run long enough to pick it, so late picks read as winners. The honest read is completion by the weapon offered and taken *early*. Proposal: measure that before touching the Anvil |
| 5 | The climb's length | - | **No lever proposed:** lengthening floors to reach 40 minutes would change everything above. It is the owner's call whether 37 minutes is wrong |

### The warden-health lever on seeds 1-2000

Seeds 1-2000, 48,000 climbs, against today's reading in section 1:

| Hero | careful | standing | first-card | clumsy | all (today) |
|---|---|---|---|---|---|
| Vanguard | 96.6 % | 82.3 % | 76.8 % | 33.3 % | 72.2 % (74.1) |
| Ilya | 99.9 % | 94.0 % | 97.2 % | 73.3 % | 91.1 % (92.5) |
| Nix | 93.7 % | 80.0 % | 65.5 % | 34.5 % | 68.4 % (70.2) |
| Orr | 100.0 % | 99.9 % | 99.8 % | 90.2 % | 97.4 % (97.9) |
| Tess | 99.6 % | 97.7 % | 98.2 % | 68.4 % | 91.0 % (92.5) |
| Sable | 96.0 % | 80.4 % | 63.5 % | 32.6 % | 68.1 % (69.8) |

- **The fight.** Floor 1's boss is **0:45 P50, 0:56 P90**, in the 45-65 s band; today's is 0:38 / 0:48. The other floors' bosses do not move.
- **The cost.** Completion falls 0.5-1.9 points a hero overall. Floor-1 deaths rise most for the clumsy (29.4 % to 34.1 % of their climbs),
  and the clumsy lose 1.9-4.9 points a hero. The climb grows 6 s (P50 21:40).
- **Proposed, not applied (withdrawn, see the lead's note):** the floor-1 Warden's health share x1.3 (`WardenHealthShare` 10 to 13). If the clumsy cost is too much, x1.2
  would put the P50 near 42-43 s, just under the band; that was not tried. Floors 2-5 would each take the same step on their own shares.

## 4. The other findings, a switch each (2026-12-22)

docs/73 task 58: rows 2-4 of section 3's table, read again under docs/56's bar. Nothing here changes the game: each switch is a word of
`WHOLE_LEVER`, as built by default.

> 2026-12-23: `pit1=harm:0.05` is built into the game on `lead-n-softboss` with docs/82's softer gate bosses, waiting for the
> confirmation (docs/82 section 9.7). There `none` is that game, and the one read here is `gates-before`.

### 4.1 The levers, and why (written before any of them was read)

| Finding | Word | What the player should feel |
|---|---|---|
| (a) The pit | `pit1=warning:2.5` (as built 1.5 s) | Floor 1 teaches the pit. A new player sees the glow, understands it, and still has time to walk out. The spill hurts as much as ever if they stay, and the pack stays held in the band for the longer glow, so walking out is also rewarded more |
| (a) The pit | `pit1=harm:0.05` (as built 0.1 of the maximum) | The first spills sting and are survived, so the lesson costs health and not the run. Nothing about reading the glow gets easier; floor 2 charges the full price |
| (b) The Anvil | `decline=gravity_anvil` | No change for the player: a measuring switch. The pilot passes over every Anvil card and takes its next choice. The same seeds with and without it say what the weapon is worth, and no climb is counted for having lived long enough to be offered one |
| (c) The Bastion | `orr=plate:0` (as built 11) | Orr's mercy is earned: Molten Guard's timing keeps blows off, not simply being Orr. His halo then fills from the guard alone |
| (c) The Bastion | `orr=health:100` (as built 130) | Orr stands no deeper than the Vanguard, and each red mark ignored costs him what it costs the Vanguard. Plate, halo and guard stay his |

- Two candidates at most for each finding (docs/56 rule 4). docs/69 5.7 already saw that health 120 or 140 barely moves Orr and that the plate
  does (it was 25 then), so health is tried at a long step.
- (b) is also read without a switch, as the task asks: completion by the weapon offered and taken before floor 2's gate hall, against offered
  and passed over. The cohorts that score cards pass over a new weapon for a reason (low health, full hands), so their two groups differ
  before the Anvil does anything. The first-card cohort takes whatever lies first, so its groups are close to a coin's toss.
- **Recommendation rule, set beforehand.** The pit: a candidate is worth a confirmation if the clumsy cohort's floor-1 pit deaths fall by a
  quarter or more and no other cohort falls under docs/56's bar. The Bastion: worth the owner's look if his clumsy completion falls by 5
  points or more while careful stays inside the bar; he is meant to be the kindest hero, so a fall is not by itself better.

### 4.2 How it was read

- **Pairs.** Every read has `clock-ahead` (the rule clock as docs/77 read it), so section 1's own runs are today's side. They were not
  replayed whole: 2,600 climbs of today played again with this code (first-card 1-400, the clumsy Vanguard 1-200) are section 1's rows,
  every column the same.
- **Seeds.** 1-400 first, then 1-2000 for what moved, in the cohort where it moved. No seed past 2000 was read. No climb threw.
- **The CSV** gains, after docs/82's columns, the pit's spills, hits and harm on floors 1-3, and each shared weapon's first offer and its
  pick with the floor ("weapon_gravity_anvil 1"; "2g" is floor 2's gate hall or later).
- **The default batch is unchanged**: 60 seeds, 2 and 4 floors, against e55cbf9f. All 13 CSVs and reports are byte-identical; the two
  `foundry-batch.md` differ in their clock and wall-time cells only.

      WHOLE_LEVER="clock-ahead+pit1=harm:0.05" WHOLE_TAG=harm- WHOLE_COHORTS=clumsy WHOLE_SEEDS=400 FOUNDRY_PARALLEL=8 FOUNDRY_OUT=<out>/harm \
        dotnet test Tools/CombatChecks -c Release --filter "FullyQualifiedName~WholeClimbResearch"
      python Tools/BalanceRule/whole_climb_levers.py <folder of today's whole-climb.csv> <out>/harm        (files named whole-climb.csv)
      python Tools/BalanceRule/whole_climb_levers.py --offers <folder of today's, with the offer columns> [--heroes hero_vanguard]

**Not read:** `pit1=harm:0.05` past seed 400 for careful, standing and first-card; `pit1=warning:2.5` past seed 200 for the same three (it
had already failed the clumsy cohort); `decline=searing_lance` and `decline=ember_mines` for careful and standing. The first command above
finishes them with those words and cohorts, `WHOLE_FIRST` at the next seed and `WHOLE_SEEDS` the rest.

### 4.3 (a) The pit: less harm works, a longer warning fails the clumsy pilot

Completion today -> lever, change in points (90 % CI):

| Cohort | Hero | Seeds | `harm:0.05` | Floor-1 deaths to the pit | Seeds | `warning:2.5` | Floor-1 deaths to the pit |
|---|---|---|---|---|---|---|---|
| clumsy | **all six** | 2,000 | 58.5 -> 70.0 %, +11.5 (+10.9 to +12.1) | 10.8 -> 2.8 % | 400 | 59.5 -> 57.5 %, -2.0 (-3.5 to -0.5) | 10.5 -> 12.0 % |
| clumsy | Vanguard | 2,000 | 36.4 -> 49.9 %, +13.5 (+12.0 to +14.9) | 14.6 -> 4.2 % | 400 | 35.8 -> 38.8 %, +3.0 (-0.8 to +6.8) | 15.0 -> 14.0 % |
| clumsy | Ilya | 2,000 | 77.7 -> 87.3 %, +9.7 (+8.3 to +10.9) | 4.5 -> 0.5 % | 400 | 77.5 -> 73.0 %, -4.5 (-8.2 to -0.8) | 4.0 -> 6.8 % |
| clumsy | Nix | 2,000 | 36.8 -> 50.0 %, +13.2 (+11.8 to +14.8) | 17.4 -> 4.8 % | 400 | 41.8 -> 35.0 %, -6.8 (-10.8 to -2.8) | 14.8 -> 19.5 % |
| clumsy | Orr | 2,000 | 92.1 -> 95.8 %, +3.8 (+2.8 to +4.7) | 1.2 -> 0.1 % | 400 | 92.8 -> 90.2 %, -2.5 (-5.0 to +0.2) | 1.5 -> 2.0 % |
| clumsy | Tess | 2,000 | 73.3 -> 86.0 %, +12.7 (+11.3 to +14.1) | 8.1 -> 1.3 % | 400 | 71.8 -> 71.8 %, +0.0 (-4.0 to +4.0) | 8.8 -> 7.5 % |
| clumsy | Sable | 2,000 | 35.0 -> 51.1 %, +16.2 (+14.8 to +17.7) | 18.9 -> 5.7 % | 400 | 37.2 -> 36.2 %, -1.0 (-5.0 to +3.0) | 19.2 -> 22.0 % |
| first-card | **all six** | 400 | 84.7 -> 86.0 %, +1.3 (+1.0 to +1.8) | 0.6 -> 0.3 % | 200 | 86.7 -> 88.1 %, +1.4 (+0.1 to +2.8) | 0.4 -> 0.3 % |
| first-card | Vanguard | 400 | 79.2 -> 79.8 %, +0.5 (+0.0 to +1.2) | 0.5 -> 0.5 % | 200 | 80.5 -> 82.5 %, +2.0 (-2.5 to +6.5) | 0.5 -> 0.5 % |
| first-card | Ilya | 400 | 97.8 -> 98.0 %, +0.2 (+0.0 to +0.8) | 0.0 -> 0.0 % | 200 | 98.5 -> 98.5 %, +0.0 (-1.5 to +1.5) | 0.0 -> 0.0 % |
| first-card | Nix | 400 | 66.0 -> 68.2 %, +2.2 (+1.0 to +3.8) | 1.2 -> 0.5 % | 200 | 70.5 -> 71.5 %, +1.0 (-3.5 to +5.5) | 1.0 -> 0.5 % |
| first-card | Orr | 400 | 99.8 -> 99.8 %, +0.0 (+0.0 to +0.0) | 0.0 -> 0.0 % | 200 | 100.0 -> 100.0 %, +0.0 (+0.0 to +0.0) | 0.0 -> 0.0 % |
| first-card | Tess | 400 | 98.2 -> 98.2 %, +0.0 (+0.0 to +0.0) | 0.5 -> 0.0 % | 200 | 100.0 -> 100.0 %, +0.0 (+0.0 to +0.0) | 0.0 -> 0.0 % |
| first-card | Sable | 400 | 67.2 -> 72.2 %, +5.0 (+3.2 to +6.8) | 1.2 -> 0.8 % | 200 | 70.5 -> 76.0 %, +5.5 (+0.5 to +10.5) | 1.0 -> 1.0 % |
| standing | **all six** | 400 | 90.2 -> 91.0 %, +0.8 (+0.4 to +1.2) | 0.2 -> 0.1 % | 200 | 89.6 -> 90.8 %, +1.2 (-0.2 to +2.5) | 0.1 -> 0.0 % |
| standing | Vanguard | 400 | 83.5 -> 85.8 %, +2.2 (+0.8 to +3.8) | 0.0 -> 0.0 % | 200 | 83.5 -> 82.5 %, -1.0 (-6.0 to +4.0) | 0.0 -> 0.0 % |
| standing | Ilya | 400 | 93.8 -> 94.2 %, +0.5 (+0.0 to +1.2) | 0.0 -> 0.0 % | 200 | 93.5 -> 91.5 %, -2.0 (-5.0 to +1.0) | 0.0 -> 0.0 % |
| standing | Nix | 400 | 82.5 -> 82.8 %, +0.2 (-0.8 to +1.2) | 0.5 -> 0.0 % | 200 | 79.5 -> 81.5 %, +2.0 (-2.0 to +6.0) | 0.0 -> 0.0 % |
| standing | Orr | 400 | 99.8 -> 99.8 %, +0.0 (+0.0 to +0.0) | 0.0 -> 0.0 % | 200 | 100.0 -> 100.0 %, +0.0 (+0.0 to +0.0) | 0.0 -> 0.0 % |
| standing | Tess | 400 | 97.8 -> 97.8 %, +0.0 (+0.0 to +0.0) | 0.0 -> 0.0 % | 200 | 98.0 -> 98.5 %, +0.5 (-1.0 to +2.0) | 0.0 -> 0.0 % |
| standing | Sable | 400 | 84.2 -> 85.8 %, +1.5 (+0.2 to +2.8) | 0.5 -> 0.5 % | 200 | 83.0 -> 90.5 %, +7.5 (+3.0 to +12.0) | 0.5 -> 0.0 % |
| careful | **all six** | 400 | 98.0 -> 98.0 %, +0.1 (-0.1 to +0.3) | 0.0 -> 0.0 % | 200 | 97.8 -> 98.6 %, +0.8 (+0.0 to +1.6) | 0.1 -> 0.1 % |
| careful | Vanguard | 400 | 96.5 -> 97.2 %, +0.8 (+0.2 to +1.5) | 0.2 -> 0.0 % | 200 | 97.0 -> 98.0 %, +1.0 (-1.0 to +3.0) | 0.5 -> 0.0 % |
| careful | Ilya | 400 | 99.8 -> 99.8 %, +0.0 (+0.0 to +0.0) | 0.0 -> 0.0 % | 200 | 99.5 -> 100.0 %, +0.5 (+0.0 to +1.5) | 0.0 -> 0.0 % |
| careful | Nix | 400 | 96.0 -> 95.8 %, -0.2 (-1.2 to +0.5) | 0.0 -> 0.0 % | 200 | 96.0 -> 97.0 %, +1.0 (-1.5 to +3.5) | 0.0 -> 0.0 % |
| careful | Orr | 400 | 99.8 -> 99.8 %, +0.0 (+0.0 to +0.0) | 0.0 -> 0.0 % | 200 | 100.0 -> 100.0 %, +0.0 (+0.0 to +0.0) | 0.0 -> 0.0 % |
| careful | Tess | 400 | 99.8 -> 99.8 %, +0.0 (+0.0 to +0.0) | 0.0 -> 0.0 % | 200 | 99.5 -> 99.5 %, +0.0 (-1.0 to +1.0) | 0.0 -> 0.0 % |
| careful | Sable | 400 | 96.0 -> 96.0 %, +0.0 (-0.5 to +0.5) | 0.0 -> 0.0 % | 200 | 95.0 -> 97.0 %, +2.0 (-0.5 to +4.5) | 0.0 -> 0.5 % |

- **Less harm.** The clumsy cohort's floor-1 pit deaths fall by three quarters (1,296 to 330 of 12,000 climbs),
  inside the boss's fight and before it alike (829 to 229, and 467 to 101). Half of all its floor-1 deaths go with them:
  the pit wears a hero down for other killers too. Floor 2's pit deaths rise a little (564 to 632), as more heroes get there.
- **Nobody pays.** Careful does not move, first-card and standing gain about a point: an easing by docs/56, which reports it and does not
  fail it. It narrows the clumsy heroes' spread from below; Orr, then Ilya and Tess, then the other three stays the order.
- **A longer warning.** The clumsy cohort falls under docs/56's bar, Ilya and Nix most, and its floor-1 pit deaths do not fall. The likely
  reason is the pilot, not the glow: it leaves the band when it sees the glow, then its kite and its lure to the rim walk it back in
  while the band still glows (`AutopilotCohort.Clumsy` lacks `KeepsOutOfTheGlow`). More glow is more time to walk back. The three
  cohorts that do keep out of it gain about a point (first-card +1.4, careful +0.8). **So this read cannot say what a longer warning
  does for a person who reads the glow late**; only a playtest can.
- **Recommendation:** take `harm:0.05` for floor 1 to a confirmation (`PitEruptionRule.FloorOne`, one line, which the scene and the
  simulation both read), and leave the warning at 1.5 s. It passes the rule set in 4.1.
- **It touches the players docs/82's candidate C touches.** g3h's longer floor-1 fight raised the clumsy cohort's pit deaths in it from 829
  to 1,079, and C costs clumsy Sable about two points. The two were not read together. If C is confirmed first, this lever's before is C's
  game and needs its own read; it must not use 32001-35200.

### 4.4 (b) The Anvil: not survivorship, and only for three heroes

**When it is picked.** Of the 2,400 first-card climbs 2,320 were offered the Anvil, all of them on floor 1 before its boss, and 1,611 of the
1,617 picks before floor 2's gate were made there too. A pick that early cannot be a reward for living long.

**Offered and taken by floor 2's gate, against offered and passed over** (the first-card cohort, seeds 1-400):

| Weapon | Heroes | Taken: climbs, completion | Passed over: climbs, completion | Gap (90 % CI) | Among climbs that reached floor 3 |
|---|---|---|---|---|---|
| Gravity Anvil | all six | 1,617, 92.8 % | 703, 66.0 % | +26.8 (+22.7 to +30.9) | +8.1 (+5.6 to +10.8) |
| | Vanguard, Nix, Sable | 833, 86.2 % | 357, 36.4 % | **+49.8 (+44.0 to +55.5)** | +22.3 (+16.1 to +28.9) |
| | Ilya, Orr, Tess | 784, 99.9 % | 346, 96.5 % | +3.3 (+1.7 to +5.2) | +1.2 (+0.3 to +2.5) |
| Searing Lance | all six | 1,374, 85.4 % | 741, 91.2 % | -5.9 (-8.7 to -3.0) | -3.5 (-4.9 to -2.2) |
| Ember Mines | all six | 1,627, 85.6 % | 716, 83.0 % | +2.6 (-1.1 to +6.3) | -3.6 (-4.8 to -2.5) |

The clumsy cohort was recorded for the Vanguard only (seeds 1-200): Anvil taken 42.9 % of 105, passed over 24.2 % of 95, +18.6 (+7.4 to
+29.3). Careful and standing were not recorded; the switch below reads them.

**The same seeds with a weapon passed over everywhere** (`decline=`, change in points, 90 % CI):

| Passed over | Cohort | Seeds | Vanguard | Ilya | Nix | Orr | Tess | Sable | all |
|---|---|---|---|---|---|---|---|---|---|
| Anvil | first-card | 400 | -36.5 (-40.8 to -32.2) | -2.5 (-4.0 to -1.2) | -37.2 (-41.2 to -33.2) | -0.2 (-0.8 to +0.0) | -2.2 (-3.5 to -1.0) | -37.2 (-41.5 to -33.2) | -19.3 (-21.0 to -17.7) |
| Anvil | clumsy | 400 | -18.2 (-21.8 to -14.8) | -5.8 (-8.0 to -3.5) | -21.0 (-24.8 to -17.2) | -1.5 (-2.8 to -0.2) | -7.5 (-10.2 to -4.8) | -21.5 (-25.2 to -17.8) | -12.6 (-14.1 to -11.1) |
| Anvil | standing | 200 | -34.0 (-40.0 to -28.0) | -4.0 (-7.5 to -1.0) | -23.5 (-29.0 to -18.0) | -1.0 (-2.0 to +0.0) | -3.0 (-5.5 to -1.0) | -32.0 (-38.0 to -26.0) | -16.2 (-18.8 to -13.8) |
| Anvil | careful | 200 | -10.0 (-13.5 to -6.5) | +0.0 (+0.0 to +0.0) | -16.5 (-21.0 to -12.0) | +0.0 (+0.0 to +0.0) | +0.0 (+0.0 to +0.0) | -15.0 (-19.5 to -11.0) | -6.9 (-8.4 to -5.4) |
| Lance | first-card | 200 | +9.0 (+5.5 to +13.0) | +1.0 (-0.5 to +2.5) | +9.5 (+5.0 to +14.0) | +0.0 (+0.0 to +0.0) | -1.5 (-3.0 to -0.5) | +6.5 (+2.5 to +10.5) | +4.1 (+2.5 to +5.8) |
| Lance | clumsy | 200 | +0.5 (+0.0 to +1.5) | +1.0 (-2.5 to +4.5) | +1.0 (+0.0 to +2.5) | +1.0 (-1.5 to +3.5) | +4.0 (+0.5 to +8.0) | +1.5 (+0.5 to +3.0) | +1.5 (+0.3 to +2.7) |
| Mines | first-card | 200 | -4.0 (-9.0 to +1.0) | +1.5 (+0.5 to +3.0) | -5.5 (-11.0 to +0.0) | +0.0 (+0.0 to +0.0) | -0.5 (-1.5 to +0.0) | -9.0 (-14.0 to -4.0) | -2.9 (-4.9 to -0.9) |
| Mines | clumsy | 200 | +11.0 (+7.0 to +15.5) | +1.5 (-2.0 to +5.0) | +5.0 (+0.5 to +9.5) | -3.0 (-5.0 to -1.0) | +2.5 (-1.5 to +6.5) | +11.0 (+6.0 to +16.0) | +4.7 (+2.8 to +6.7) |

- **The gap is the weapon's.** Taking the Anvil away costs the Vanguard, Nix and Sable about 37 points in first-card hands, 18-22 in
  clumsy ones and 10-17 even in careful ones. The crowd heroes miss it far less (0-8).
- **It is the only one of the three like that.** Without the Lance nobody loses. Without the Mines first-card players finish a
  little less, and clumsy ones more often (+4.7, the Vanguard and Sable +11): they then get the Anvil as their crowd weapon every time.
- **Why:** the three heroes' own weapons hold no crowd (docs/70 section 1). Without the Anvil more of them die on floor 1 (the
  first-card Vanguard 27.2 % against 8.8 %): the Mines, the pool's other crowd weapon, do not stand in for it.
- **Recommendation: leave the Anvil alone.** Weakening it would cost the three heroes who finish least. The next read should lift the **Ember Mines** for them, so that a run without the Anvil is not a lost one. That is a new lever, not built here.

### 4.5 (c) The Bastion: both halves carry a little, neither explains it

Clumsy completion, seeds 1-2000, with the other five heroes as they are today:

| Orr today | `plate:0` | `health:100` | Ilya | Tess | Nix | Vanguard | Sable |
|---|---|---|---|---|---|---|---|
| 92.1 % | 87.2 %, -4.95 (-6.15 to -3.80) | 87.8 %, -4.30 (-5.50 to -3.15) | 77.7 % | 73.3 % | 36.8 % | 36.4 % | 35.0 % |

| Orr's other cohorts, seeds 1-400 | careful | standing | first-card |
|---|---|---|---|
| `plate:0` | +0.00 (-0.50 to +0.50) | -0.25 (-0.75 to +0.00) | -0.50 (-1.25 to +0.00) |
| `health:100` | +0.00 (-0.50 to +0.50) | -0.25 (-0.75 to +0.00) | -0.75 (-1.50 to -0.25) |

- With no plate at all, or no more health than the Vanguard, Orr still finishes about 87 % of clumsy climbs, ten points above the next hero.
  His mercy is not in either number alone. What is left is the Saw round him, Molten Guard and holding his ground; none was read here, nor
  plate and health together.
- **Recommendation: change nothing.** Both fall just short of the 5 points set in 4.1, and he is meant to be the kindest hero (docs/70
  section 0). If the owner wants him less forgiving, `plate:0` is the better feel for the same cost, because the guard then earns the halo.

**The pit was then read together with the boss band's candidate C** (docs/82 section 9.6): +13.5 points for the clumsy, and C's cost to
Sable is gone. The two are confirmed as one.

### 4.6 For the owner (Turkish)

> Üç şeye baktım; oyunda henüz hiçbir şey değişmedi. **Lav çukuru:** birinci katta patlamanın verdiği hasarı yarıya indirirsek, dikkatsiz
> oynayan biri oyunu 100 denemede 59 yerine 70 kez bitiriyor; dikkatli oyuncu için bir şey değişmiyor. Bunu öneriyorum, önce bir
> doğrulama gerekiyor. Uyarı süresini uzatmak simülasyonda işe yaramadı, ama bunu ancak gerçek oyuncularla anlayabiliriz. **Çekim Örsü:**
> Vanguard, Nix ve Sable için gerçekten çok önemli; onsuz çok daha az bitiriyorlar. Örsü zayıflatmayı önermiyorum; onun yerine Kor Mayınları
> bu üç kahraman için güçlendirmeyi deneyelim. **Orr:** zırhını ya da fazla canını alsak bile en affedici kahraman olarak kalıyor. Zaten
> öyle tasarlandığı için dokunmamayı öneriyorum.

## For the lead
- **The fights' band and the hero spread are the two real findings** (withdrawn, see the lead's note). The pit is close behind.
- **Two of my levers moved nothing.** That is a finding too: the Bastion's forgiveness and the Anvil's gap are not where the obvious lever
  is.
- **Nothing is applied.** The levers are research switches in `WholeClimbResearch`; the game is unchanged.
