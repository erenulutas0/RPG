# 72 - The new floors' own enemies: the Husher, the Bell Thrall, the Void Moth, the Lens Stalker (design, 2026-12-13)

Floors 4 and 5 (docs/66, docs/71; behind `development/floors-4-5.txt`) play the Gardens' creatures: the Pollen Wraith, the
Grunt and the Runner in the horde, the Cinder Bloom at the elite post. This gives each floor two of its own, from the
research (`docs/research/2026-12-06_yeni_haritalar_arastirma_TR.md` 3.1 and 4.1, docs/44's names). The owner's art for the
four is delivered (`ArtDirection/2026-12-12/new-floor-enemies-01`, 114 sprites; measured: the contract holds).

## 0. The short version

| | Floor | Takes the place of | What it does | What the player does |
|---|---|---|---|---|
| **Husher** | 4, horde | one Grunt at a time | stops by a pillar and puts out its shadow while he lives | kill him, or take another pillar |
| **Bell Thrall** | 4, elite (Clapper Post) | the Cinder Bloom | rings a ring of sound from 1.5 to 5 units round him | step in close, or stay far out |
| **Void Moth** | 5, horde and halls | the Pollen Wraith | flies straight over ledges | do not count on a ledge |
| **Lens Stalker** | 5, elite (Telescope Post) | the Cinder Bloom | burns the hero's spot from afar, leaps away once when reached | keep moving, climb to it |

**The bar (docs/56):** the climb's completion against today's floors 4-5 on the same seeds - careful, first-card and clumsy
at least -1.0 point, the 90 % bound at least -1.5; standing no easing past +1.0. The four are there for variety, not for
more difficulty: where a number is in doubt the gentler one starts.

## 1. What binds all four

- **One body for both sides.** Every rule is pure, in `Assets/_Project/Scripts/Combat/`, its float products in never-inlined
  bodies; the scene's service and the simulation step the same clocks (docs/21's lesson).
- **Nothing changes off floors 4 and 5.** Floors 1-3 and the finale, and a run without the switch, are the runs they were; the
  default batch stays byte-identical.
- **Every blow is told beforehand** for at least 1.0 s and can be walked out of at the hero's own pace from anywhere in it.
- **A clock holds whenever the encounter holds**: an open choice, the boss's reveal, the pause.
- **The hero pays a share of its maximum health** (as the Warden's slam, the bell), so the numbers hold at any level; the
  elites' weapons stay ordinary weapons, at the floor's tier.
- A jump does what it does against the Warden's slam today: nothing new is invented here.

## 2. The Bell Thrall (`BellThrallRule`, `BellThrallClock`)

He walks to the hero and rings. While the bell is drawn back and while the ring runs he is rooted and his weapon is held.

| | Start | Sweep |
|---|---|---|
| First ring after he walks in | 2.5 s | 2-4 |
| Period, from one ring's start of warning to the next's | 5 s | 4-7 |
| Warning (`ring-0`) | 1.0 s | 1.0-1.3 |
| The ring (`ring-1`): from, to, in | 1.5 to 5 units in 0.8 s | 4-5.5 |
| The hero pays | 12 % of maximum, once a ring | 7-12 % |
| He begins a warning only with the hero within | 7 units | - |
| Maul | the Bloom's: 2.16 every 1.8 s at reach 1.2 | - |
| Health | fitted: the elite fight's P50 within 15 % of the Bloom's on that floor, per cohort careful and standing | |
| Walk, gold, experience | 1.2, 20, 10 (the Bloom's) | |

**The hit.** At the ring's start a hero within the inner radius is read as inside and that ring never touches him. Any other
hero is struck on the first step on which the front has reached him (his distance at most the front), or goes free when the
ring ends at its outer radius before reaching him. The front is `inner + (outer - inner) * t / seconds`. The escape from the
worst spot: from 3.25 units either way, 1.75 units in 1.0 s, under half the hero's pace. Pillars do not stop it (it starts past
them as often as not); it is drawn as a ring on the floor, pale as the great bell's, its warning the two circles.

**With the great bell**: they may overlap. The pilot and the player answer whichever lands first. Measure how often both
strike within 1 s; over 0.1 a fight for the careful pilot, the Thrall holds his warning while the great bell swings.

## 3. The Husher (`HusherRule`, `HusherClock`)

One at a time, on the Choir only, never at the gate (Nine hushes his own pillar).

| | Start | Sweep |
|---|---|---|
| The first | 30 s into the floor's clock | 20-60 |
| The next | 20 s after the last one fell or left | 15-30 |
| He walks in as | the horde's next Grunt (role 1): its place, its tier, its health and reward; `HusherRule.IsDue` read at the spawn | health x0.6-1.5 |
| He stops | with the hero within 9 units and a pillar within 3.5 units of him (its face) | 2.5-5 |
| The hush (`hush-0`) | 0.8 s standing there, then the pillar's shadow is out (`hush-1`) | |
| It comes back | when he falls or leaves, or when he walks on: the hero is past 12 units | |
| His weapon | the Grunt's at half its damage, held while he hushes | |

The hushed pillar is the one nearest him as he stops (`BellHall`'s pillars, ties to the lower index) and stays it. To the
great bell that pillar gives no shadow, by the very path Nine's hush takes (`BellRule.ShelteringPillar(hall, x, y, skip)`,
`BellClock`'s reads). A pillar put out **after the great bell has begun to swing** counts only from the next toll: a hero
already standing in its shadow is never betrayed (the rule, not the view, holds this).

Not enough pillars to worry about: the Choir has several; with one out, the walk to the next must still fit inside the
warning from every spot the careful pilot stands on. The validator's R-rows for Nine's hush (docs/71 11.3) already prove it
for any one pillar; say so or re-run them.

## 4. The Void Moth (`VoidMothRule`)

The Pollen Wraith's body on floor 5 - in the horde's role 0, the three halls - with wings.

| | Start | Sweep |
|---|---|---|
| Health, damage, interval, reward | the Wraith's (15, 0.6, 1.5 s, 0 gold, 1 experience) | |
| Reach | 1.2 (the Wraith's 1.5) | |
| Walk | 2.4 | 2.2-2.6 |
| It flies | straight at its point round the hero: no pathfinding, no ledge, stair or solid cell stops it; it still keeps the pack's spacing and stops inside the map | |

`PackMotion.SetFlying(index, bool)` is the one change: a flying enemy's step skips the map's pursuit and its segment test.
A fresh enemy in the place walks again (Replace). It also skips the leash (nothing cuts it off). The boss's escort at The Dome
and the elite post's two small ones become moths as well if the bar holds with them (measure that as its own option).

## 5. The Lens Stalker (`LensStalkerRule`, `LensStalkerClock`)

| | Start | Sweep |
|---|---|---|
| He walks | toward the hero until within 7 units, then stands; on again past 9 | 6-8 |
| The spot | every 4.5 s, the first 2 s after he walks in, with the hero within 11 units: a circle of radius 1.2 where the hero stands, burning 1.0 s later | period 4-6, warning 1.0-1.2 |
| The hero pays | 10 % of maximum if inside when it burns | 7-12 % |
| While he focuses | rooted; his weapon held | |
| The leap | once, the first time the hero stands within 3 units of him and he is not focusing: 0.35 s crouched (`leap-0`), 0.45 s in the air (`leap-1`) | |
| ... to | the point 6 units from the hero, of 16 bearings, that he can stand on (the map's own test, with the pack's margin), on the highest level, then farthest from the hero, then the lowest bearing index; none: he stays and the leap is spent | 5-7 |
| Weapon (the kick) | the Bloom's maul at reach 1.2 | |
| Health | fitted as the Thrall's; start at 0.75 of his | |

In the air he can be struck as ever; his next spot waits 1.5 s after he lands. `PackMotion` gains the move itself
(`Place(index, x, y)`, refused on a spot the map does not let him stand on), stepped along the straight line by the clock's
share of the flight, so both sides stand him at the same points. The burning spot is the Astronomer's sun spot in small
(docs/71 3): the same circle, the same gold; the two never meet on a floor's clock because the post is done before the gate.

## 6. What the simulation must read

Against today's floors 4-5 (the placed, tiered climb with both bosses and the raised finale: what `floors-4-5.txt` plays),
paired by seed, four cohorts, typical hands, the release roster's two heroes:

1. Explore on seeds 1-200, each creature alone, then all four; then the chosen set on 1-2000 by docs/56's bar.
2. By creature: rings, spots and kicks a fight and how many struck, by cohort; the frame-perfect careful pilot's strikes by
   ring and spot (target at most 0.1 a fight); elite fight P50 beside the Bloom's; Hushers a floor, the seconds a pillar was
   out, how they ended; the great bell's strikes on the hero beside the baseline's; moth kills and their harm beside the
   Wraith's; floor times.
3. The rule felt: the clumsy pilot struck by the ring and the spot at least 0.5 a fight.
4. The default batch and the placed climb without the lever byte-identical.

The pilots answer as players would, with the habits and reactions the new floors' pilots have (`NewFloorHabits`): the ring by
the nearer way out, in or away, the spot by a side step, a hushed pillar by never choosing it.

## 7. The scene (after the simulation)

Definitions, prefabs on the Mirror Sentry's and the Pollen Wraith's pattern, the painted sets, `NewFloorEnemyService` stepping
the clocks at the point of the frame `GloamService` steps the Bloom's, the ring's, the spot's and the hushed pillar's views, the
two floor assets. Section 9 will say what was built.

## 8. E1 as built (2026-12-13)

Sections 2-6 on `new-floor-enemies-sim` (from `110b9e33`): the four rules, pure, and the four in the **simulation only**,
behind research levers that are off by default. No scene, prefab, asset or setting changed. Explored on docs/56's seeds
1-200, two candidates read once each on 1-2000; no confirmation block spent. Data outside the repository: `E:/agent-e1/out/`.

**Read 8.11 first**: the lead then took 8.6's candidate after its own read on 1-2000. The game plays a horde of moths with the
Astronomer's sextant at x1.5; "the chosen set" in 8.2-8.10 is the set without them.

**In short.** The chosen set **passes every row of the bar**: careful -0.23, first-card -0.25, clumsy -0.38, standing +0.18
points. It is the design with **one change: the Observatory's horde keeps its Pollen Wraiths**; the Void Moths fly in the
three halls, at the elite post and at the gate. The design's own horde of moths **fails one row**: it eases the standing
cohort past +1.0 (8.5). 8.6 has a way to have that horde, explored on 1-200 only.

### 8.1 What and where

| File | What |
|---|---|
| `Scripts/Combat/BellThrallRule.cs` (new) | `BellThrallRule`, `BellThrallLevers`, `BellThrallClock` (`Advance(dt, heroDistanceSquared, heldBack)`: `Warned` / `Rang` / `Struck` / `Ended`) |
| `Scripts/Combat/HusherRule.cs` (new) | `HusherRule` (`IsDue`, `PillarNear`, `Scaled`), `HusherLevers`, `HusherClock` (`Stopped` / `Hushed` / `Left`), `TollHush` (which pillar this toll skips) |
| `Scripts/Combat/VoidMothRule.cs` (new) | the moth's numbers |
| `Scripts/Combat/LensStalkerRule.cs` (new) | `LensStalkerRule` (`LeapTarget`, `InSpot`, `Along`), `LensStalkerLevers`, `LensStalkerClock` (`Focused` / `Burnt` / `Struck` / `Crouched` / `TookOff` / `Landed` / `LeapSpent`) |
| `Scripts/Combat/PackMotion.cs` | additive: `SetFlying`, `IsFlying`, `Place` |
| `Scripts/Combat/BellRule.cs` | additive: `BellClock.Strikes(ref lastToll, x, y, hushed)` |
| `Tests/Support/DescentSimulation.NewFloorEnemies.cs` (new) | the bodies, the levers (`NewFloorEnemies` for all; `NewFloorThrall`, `NewFloorHusher`, `NewFloorMoths`, `NewFloorStalker`; `NewFloorMothEscorts`, `MothEvery`), the clocks on the frame, the pilots, the counters |
| `Tests/Support/DescentSimulation.*.cs` | one-line hooks, each nothing without a lever |
| `Tests/Support/ChoirOfGearsValidator.cs` | `ValidateHusher`: Nine's R4-hush row at the floor's own swing |
| `Tools/CombatChecks/NewFloorEnemiesResearch.cs` (new, explicit) | `TheFourEnemies`, `TheTablesFromRows`, `OneClimbTraced` |
| `Tests/EditMode/NewFloorEnemyRuleTests.cs`, `NewFloorEnemiesSimulationTests.cs` (new) | the tests (8.8) |

### 8.2 The numbers chosen

Every number of sections 2-5 is its **starting value**. Those the design left open, or that moved:

| | Design | Chosen |
|---|---|---|
| Thrall's health | fitted | **370** before the floor's tier (the Bloom's is 196, behind its bark) |
| Stalker's health | 0.75 of the Thrall's to start | **360** |
| Void Moth | the horde's role 0 and the halls; escorts as an option | **the halls, the elite post's two small ones and the gate boss's escort; not the horde** |
| The Thrall waits for the great bell | if both strike within 1 s over 0.1 a fight | **no**: 0.000 a fight, every cohort |

### 8.3 Choices where the design left room

- **The leap's "farthest from the hero".** All sixteen points lie at the same 6 units, so it is read as the longest **walk** for
  the hero (the map's field), after the highest level and before the lowest bearing. A point cut off from the hero is never
  taken.
- **`Place` and the flight.** A walker is refused on a spot the map does not let it stand on; a flying body is not, or the leap
  would stop short of every wall it crosses. The leap flies (`SetFlying`) from its take-off to its landing.
- **A moth at rest.** It stops only over ground a walker could stand on. It may wait over a wall behind a neighbour.
- **"Never at the gate"** is from the moment the gate boss walks out. Through the wait for the gate (the clock to 3:00) the
  Husher still comes. If he stands as Nine takes the bell he lets his pillar go.
- **A hush that ends during the swing** gives the shadow back at once, for that toll too.
- **A death ends everything**: the Thrall's ring, the Stalker's spot and the Husher's pillar go with the body.
- **The pilots.** The ring and the spot are answered with `NewFloorHabits`' share and lateness (careful and standing all, first-card
  3 in 4, clumsy half and 0.5 s late), a mark's reaction after the warning; the hushed pillar is read as Nine's (`NineHushOf`).
  Every pilot walks up to the Stalker, to 2 units: he stands off, every weapon takes the nearest enemy, and with the horde
  between them one careful fight lasted 329 s before this.

### 8.4 The fit (seeds 1-200, human hands)

The elite fight's P50 in seconds, careful / standing. The Bloom: **7.6 / 7.2** on floor 4, **9.7 / 9.5** on floor 5.

| Thrall's health | 330 | **370** | 420 | 520 | 620 |
|---|---|---|---|---|---|
| Fight | 6.6 / 6.8 | **7.4 / 7.6** | 8.4 / 8.4 | 10.5 / 10.2 | 12.3 / 12.1 |

| Stalker's health | 250 | 330 | **360** | 420 | 520 |
|---|---|---|---|---|---|
| Fight | 6.8 / 6.5 | 9.0 / 8.7 | **9.5 / 9.3** | 11.0 / 10.5 | 13.6 / 13.2 |

### 8.5 The bar (seeds 1-2000, four cohorts, the Vanguard and Ilya, human hands; 16,000 climbs a variant)

Completion change against today's floors 4-5 on the same seeds, in points, with the seed-level 90 % interval (10,000 resamples).

| Cohort | Today | **Chosen** (horde of Wraiths) | | A horde of moths, at 30 health | |
|---|---|---|---|---|---|
| careful | 93.7 % | **-0.23** (-0.48 to +0.05) | pass | +0.18 (-0.10 to +0.45) | pass |
| first-card | 79.6 % | **-0.25** (-0.60 to +0.10) | pass | +0.55 (+0.18 to +0.95) | pass |
| clumsy | 47.8 % | **-0.38** (-0.70 to -0.05) | pass | +0.30 (0.00 to +0.60) | pass |
| standing (at most +1.0) | 83.2 % | **+0.18** (-0.23 to +0.58) | pass | **+1.23** (+0.80 to +1.65) | **fail** |

**Why a horde of moths eases floor 5.** The wings do it, not the numbers. On seeds 1-100 a moth that walks changed nothing
(standing -0.5), while a flying one with the Wraith's own reach and walk eased as much as the rule's (+3.0 against +3.5).
With moths the Grunts live longer under fire and still take less from the hero: 11.0 % of its maximum over the floor
against 17.5 % (standing). The reading that fits: a Wraith walks the Grunts' road in front of them and takes the shots for
them; a moth comes by its own way and leaves them bare. It is not the pack's spacing: a moth that blocks no walker eased
just as much (a scratch build, seeds 1-60).

**The levers tried** (standing, all four enemies, seeds 1-200; the fit's healths): every small one a moth +2.25, every second +1.75,
every third +1.75, none in the horde +0.75. The moth's health 22 / 30 / 35 / 40: +2.00 / +1.25 / +1.50 / +0.25, and at 35 and 40 the
careful row fails there (-1.00, -0.75 with its bound at -1.75). The walk at 2.2 (moths alone, 1-100): +2.5 against +3.5.

### 8.6 If the owner is to see moths in the horde

Of floor 5's 290 small ones the halls, the post and the gate hold 21; the horde is the rest, so the chosen set shows
little of the moth. What the horde eases can be given back at the gate, as N1b did for Nine: the Astronomer's sextant
(`Floor_AshenObservatory`'s gate weapon scale, 1 today). All four enemies with the moths in the horde, seeds 1-200:

| Moth's health, sextant | careful | standing | first-card | clumsy |
|---|---|---|---|---|
| 30, x1.25 | -0.50 | +0.25 | -0.50 | -0.25 |
| **15 (the design's), x1.5** | **+0.25** | **+0.50** | **+1.25** | **-0.25** |
| 30, x1.5 | -0.50 | -1.50 | -1.00 (fails) | -0.25 |

**Recommendation**: ship the chosen set, or open a second round for one candidate, the design's own moth with the sextant at
x1.5. It is the gentler moth and no pilot pays for it here. It moves a shipped boss and has not been read on 1-2000, so it
is the lead's call, not this step's.

### 8.7 The rows (seeds 1-2000, the chosen set; a fight met, or a floor reached)

**The Bell Thrall** (floor 4)

| Cohort | Fight P50 (x the Bloom's) | Rings | Struck | Inside as it starts | Went in / away | Mauls | Health lost, % (the Bloom's post) |
|---|---|---|---|---|---|---|---|
| careful | 7.4 s (0.97) | 1.32 | **0.007** | 1.29 | 1.42 / 0.03 | 0.71 | 1.0 (1.0) |
| standing | 7.6 s (1.04) | 1.35 | 0.007 | 1.34 | 1.48 / 0.00 | 2.36 | 1.7 (1.5) |
| first-card | 5.8 s (1.05) | 1.08 | 0.261 | 0.80 | 0.87 / 0.02 | 0.43 | 1.6 (0.8) |
| clumsy | 7.5 s (1.03) | 1.34 | **0.612** | 0.73 | 0.64 / 0.01 | 0.85 | 2.9 (0.8) |

**The Lens Stalker** (floor 5)

| Cohort | Fight P50 (x the Bloom's) | Spots | Struck | Leaps | Kicks | Health lost, % (the Bloom's post) |
|---|---|---|---|---|---|---|
| careful | 9.7 s (0.99) | 2.16 | **0.026** | 1.00 | 0.15 | 0.9 (1.5) |
| standing | 9.3 s (0.98) | 2.04 | 0.044 | 1.00 | 0.08 | 0.9 (2.5) |
| first-card | 9.1 s (0.95) | 2.03 | 0.357 | 1.00 | 0.15 | 2.2 (1.9) |
| clumsy | 8.3 s (0.88) | 1.88 | **0.884** | 1.00 | 0.69 | 3.2 (1.4) |

**The Husher and the great bell** (floor 4; the bell's tolls before Nine takes it)

| Cohort | Hushers | Hushes | A pillar out | Fell (hushing) / leashed / walked on | Tolls with a pillar out | Bell strikes (today) | ...in the hollow shadow |
|---|---|---|---|---|---|---|---|
| careful | 5.85 | 2.79 | 11.7 s | 5.34 (1.80) / 0.51 / 1.18 | 0.43 of 6.6 | 0.24 (0.24) | 0.000 |
| standing | 5.82 | 2.80 | 11.7 s | 5.33 (1.81) / 0.50 / 1.16 | 0.44 of 6.7 | 0.24 (0.24) | 0.000 |
| first-card | 6.03 | 2.49 | 9.4 s | 5.72 (1.64) / 0.30 / 1.06 | 0.34 of 7.1 | 1.89 (1.86) | 0.006 |
| clumsy | 5.93 | 2.56 | 10.1 s | 5.63 (1.68) / 0.29 / 1.05 | 0.38 of 7.5 | 4.22 (4.20) | 0.059 |

"Walked on" counts hushes let go as the hero passed 12 units; the Husher may hush again.

**The small ones and the floors' times**

| Cohort | Small ones felled, floor 5 (today) | They took, % of maximum (today) | Floor 4 P50 (today) | Floor 5 P50 (today) |
|---|---|---|---|---|
| careful | 293.9 (293.9) | 0.7 (0.9) | 246.7 s (246.4) | 242.7 s (242.7) |
| standing | 280.4 (281.0) | 0.6 (0.7) | 243.9 s (244.0) | 233.2 s (232.9) |
| first-card | 290.1 (290.5) | 0.7 (0.9) | 241.0 s (241.1) | 239.5 s (239.7) |
| clumsy | 290.7 (292.2) | 0.5 (0.6) | 229.1 s (229.2) | 241.0 s (241.4) |

With the horde of moths (30 health) they are 298.7 felled and 2.2 % taken, careful.

**Section 6's other targets**

| Row | Target | Read | |
|---|---|---|---|
| Frame-perfect careful struck by ring and spot | at most 0.1 a fight | **0.000 and 0.000** (none in 1,000 fights of each; seeds 1-500) | pass |
| The elite fights beside the Bloom's, careful and standing | within 15 % | 0.97-1.04 | pass |
| Clumsy struck by the ring, by the spot | at least 0.5 a fight each | **0.61, 0.88** | pass |
| The ring and the great bell within 1 s, careful | at most 0.1 a fight | **0.000** | pass |
| With any one pillar out, the walk to the next inside the swing | Nine's row: at most 20 hall cells past the race | **7-9 of 1,358** | pass |

The last row was re-run. Nine's own rows (docs/71 11.3) prove it at his 2.5 s breath, **not** at the floor's 2.0 s swing: there, by
the pillars alone, 30 cells a pillar are out of the race. On the floor the chapels and the passages shelter too, and with
them it is 7-9 cells, four of which are C1's on the dais's rim with nothing hushed.

### 8.8 The gate, tests and checks

**The gate** (docs/71 9.8's way): a binary built at `110b9e33` and one at `838b24ea`, each into its own folder.

| Report | Before / after |
|---|---|
| The default batch on 2 and on 4 floors (seeds 1-200, the cohorts, human hands): 13 csv and md files | byte-identical |
| `foundry-batch.md` on 2 and on 4 floors | identical but the date line and the `Wall s` column |
| The placed climb to the finale without the new levers (seeds 1-100, four cohorts): `TheObservatorysGate` with Nine on, the stand-in and the Astronomer; `TheGateBosses`, the stand-in and Nine: 4 files | byte-identical |

**Tests** (CombatChecks and EditMode): `NewFloorEnemyRuleTests` (22) - the Thrall's clock, the range and the hold, inside 1.5
never struck wherever the hero then walks, struck once where the front meets it, the outer radius reached and outrun; the
Husher's due time, the nearest face and its ties, the stop and the walk-on at 12, a hushed pillar sheltering nobody, a hush
during the swing counting only from the next toll, the Choir's row; the moth over a solid cell, at rest, in its spacing, a
fresh enemy walking; `Place` refused on a solid cell and off the map; the spot, the stand-off, the leap once and its target
by level, walk and bearing, the leap spent; null and NaN. `NewFloorEnemiesSimulationTests` (5) - without the levers the same
bodies and the same runs, each enemy where it belongs, floors 1-3 unchanged, the habits, a run that repeats.

`dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: **1,687 passed**, none failed (27 new).
`dotnet build Tools/UnityCompileCheck/UnityCompileCheck.csproj`: 0 errors, 0 warnings. Seven new `.meta` files, no GUID twice.

Unity's gate is the lead's:

    pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "Cryptforge.Tests.NewFloorEnemyRuleTests;Cryptforge.Tests.NewFloorEnemiesSimulationTests;Cryptforge.Tests.PackMotionTests;Cryptforge.Tests.BellRuleTests;Cryptforge.Tests.ChoirmasterRuleTests;Cryptforge.Tests.NewFloorsPlacedTests;Cryptforge.Tests.NineSimulationTests;Cryptforge.Tests.AstronomerSimulationTests"

The reads, for the record:

    FOUNDRY_SEEDS=2000 FOUNDRY_PARALLEL=8 ENEMIES_VARIANTS="base,all" \
      dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~NewFloorEnemiesResearch.TheFourEnemies"
    ENEMIES_VARIANTS="base,all:mevery=1:mhp=30" ...                        (the horde of moths)
    ENEMIES_VARIANTS="base,all:mevery=1:aweapon=1.5" FOUNDRY_SEEDS=200 ...   (8.6)
    FOUNDRY_REALISM=none ENEMIES_COHORTS=careful FOUNDRY_SEEDS=500 ...       (the frame-perfect row)

The two candidates were run with their numbers spelled out, before the constants took them, and in four blocks of 500 seeds joined
by `TheTablesFromRows`. `all` on the constants gives the same rows (200 runs on seeds 1-25, no field differs).

### 8.9 What the scene needs

**The order of a frame**, the simulation's:

1. The packs step and the waves and the horde spawn (`EncounterController`). At the horde's spawn of a Grunt, `HusherRule.IsDue`
   on the **floor's clock, the bell's** (held by a choice and by the reveal).
2. At `GloamService`'s point, after the Blooms: the Thrall's, the Stalker's and the Husher's clocks. Not on the frame a body
   walks in, and never while a choice is open or the reveal holds. Their walk shares and holds are read from here on.
3. The hero's attacks, then the enemies' (a held weapon neither ticks nor strikes).
4. The bell: `BellClock.Step`, then `TollHush.Read(bell, the living Husher's HushedPillar or -1)`, then `Strikes` with
   `TollHush.Pillar` for the hero and for every enemy.

**Edge cases**

- **The forge** freezes the horde: hold the Husher's clock there too. The bell runs on and his pillar stays out.
- **The Husher's end** is his fall **or** the horde's leash. Note the floor's clock at either for the next one's 20 s, and read his
  pillar as -1 from that frame, before the bell is asked.
- **Nine**: pass `quiet = bell.Conducted`. His waves go through `ReadConducted`, never through `TollHush`.
- **A moth**: `SetFlying(slot, true)` after every `Add` and every `Replace` (a pooled body too); `Replace` clears it.
- **The leap**: `SetFlying(true)` on `TookOff`, `Place(AirX, AirY)` each frame in the air, `SetFlying(false)` then `Place(ToX, ToY)` on `Landed`.
  `PackMotion` must not walk him meanwhile: `Speed` gives 0.
- **The blows** carry his body as their source, so the elite's accounts and the killing blow name him. They are shares of the
  hero's maximum, not scaled by the floor's tier; the maul and the kick are ordinary weapons at the tier.
- **`DevelopmentAutopilot`** needs the walk up to the Stalker (`StalkerReachGoal`, to 2 units) and the ring's and the spot's
  answers, or its run stalls at the Telescope Post.
- **Floor assets**: the Observatory's halls, its elite post's two small ones and its gate's escort take the moth; `_foundryHorde`
  keeps the Wraith.

### 8.10 Doubts

- **The leap never climbs.** The Telescope Post stands on the top terrace, so no landing is higher: 0 in every fight. "Climb to
  it" is not in the fight as placed; he leaps across the terrace.
- **The fights are short**: about 1.3 rings and 2.1 spots. A player may meet the Thrall and hear him once. Longer fights cost little
  (8.4) but leave section 6's 15 %.
- **The Husher is hardly felt.** He lives a few seconds, a pillar is out about 12 s a floor, and 0.4 of 6.6 tolls meet one. More health
  (x1.5) or a longer pillar reach (5) add 2-4 s and change no strike that matters.
- **The careful pilot steps in 98 % of the time**, because the Thrall walks up to it. A player who keeps away will use the outer edge more.
- **The Stalker's post is easier than the Bloom's** for careful and standing (0.9 % of health lost against 1.5 and 2.5 %) and harder
  for the clumsy.
- **Seeds 1-200 are a lucky block for the careful pilot**: there even the Husher alone, who changes no strike on it, read -0.75. The
  small differences in 8.5's levers and in 8.6 are inside that noise.
- **Not read**: the six-hero roster, slow hands, floor 1's greybox, a phone.

### 8.11 The lead's decision: the horde of moths, with the sextant at x1.5

8.6's candidate - the design's own moth at 15 health in the horde, the Astronomer's sextant at x1.5 - read once on seeds 1-2000
(16,000 climbs, `E:/agent-e1/out/F-new-floor-enemies.md`, beside 8.5's rows):

| Cohort | Change | |
|---|---|---|
| careful | +0.23 (-0.05 to +0.50) | pass |
| first-card | +0.85 (+0.48 to +1.25) | pass |
| clumsy | +0.65 (+0.33 to +0.98) | pass |
| standing (at most +1.0) | **+0.18** (-0.28 to +0.60) | pass |

Every row of 8.7 stands (the elite fights 0.95-1.04 of the Bloom's, the clumsy one's 0.88 as before; the spots' strikes within 0.02).
Floor 5 shows about 300 moths a run in place of 21. It is a little gentler for the first-card and the clumsy pilot, whom the
climb stops most, and the standing one pays at the gate: the Astronomer fells him 148 times against today's 146, the horde's
Grunts 38 against 57. **Taken**: `FoundryLevers.MothEvery` is 1 by default, `MothHordeSextantScale` 1.5, `Floor_AshenObservatory` the
same. 8.2's table changes in one row: the moth flies in the horde too.

## 9. E2 as built: the scene (2026-12-13)

Behind `development/floors-4-5.txt`, as everything on floors 4 and 5.

**The acts.** `NewFloorEnemyService` (execution order -37: after `GloamService`, before every weapon and the bell) steps one clock a
standing body - `BellThrall`, `LensStalker`, `Husher`, each an `ActingEnemy` on its prefab - roots it, holds its weapon, pays the
hero's blow with the body as its source and leaves the drawing the body shows. It follows section 8.9's order and edge cases: not on
the frame a body walks in, nothing while a choice is open or the reveal holds, the Husher's clock also held in the forge.

**The encounter.** A body whose definition `Flies` is set flying wherever it takes a slot; the horde's leash skips it. The Husher
walks in as the horde's next Grunt (`FloorDefinition.HordeHusher`, `HusherRule.IsDue`), one at a time. `BellService` reads
`TollHush` right after its clock.

**What is drawn.** `EnemyActView` lays the act's frame over the walk's, `VoidMothView` the wings' two frames and the hover,
`NewFloorEnemyView` the ring on the floor, the spot and the light from the lens, `BellView` the hushed pillar (its shadow gone, an
indigo mute). The hit flash takes the act's silhouette (`CombatantView.MatchFlash`), and the leap's arc lifts the body and its
health bar over the map's own height.

**The art.** 114 drawings of the owner's delivery packed to 182 sprites by `Tools/ArtReview/PackNewFloorEnemies.py`, about 5.9 MiB on
Android. The names are in `Strings.txt`: Susturucu, Çan Kölesi, Boşluk Güvesi, Mercek Avcısı.

**The development autopilot** walks up to the Stalker to 2 units and answers the ring and the spot as marks. It still does not read
the great bell or the ash tide, so its runs on floors 4 and 5 measure nothing yet.

**Held to the simulation** by `NewFloorsPlacedSceneTests` (every wave, horde role and number of both floors, the Husher against the
Grunt), `NineSceneTests` and `AstronomerSceneTests`; played by `NewFloorEnemiesFlowTests`; the drawings by `NewFloorEnemyArtSetTests`.
Stills: `Tools/ArtReview/Run-NewFloorBossProof.ps1 -Boss ChoirEnemies|ObservatoryEnemies`. No phone has played it.

## 10. The Choir's own crowd (2026-12-13)

Round the Husher and the Thrall still walked floor 1's lava creatures and floor 3's Wraith. Four creatures of the hall take their
places on floor 4. **A new look, no new rule**: each has the health, the weapon, the speed and the rewards of the one it replaces, so
the simulation plays the same bodies under their old names and nothing had to be fitted.

| Creature | In place of | Where |
|---|---|---|
| Tin Chorister (Teneke Korist), a wind-up tin singer | Pollen Wraith, Cinder Mite | the halls, the horde's role 0, the post's two, Nine's escort |
| Bellows Drudge (Körük Irgatı), a walking forge bellows | Grunt | the halls, the horde's role 1, the post |
| Ticker (Tiktak), a metronome that ran away | Runner | a hall, the horde's role 2 |
| Cog Penitent (Çark Çilekeşi), a clock's wheel on its back | Tank | Cog Aisle |

- The Husher is still the Grunt's body at `HusherRule`'s scales; it now walks in as the next Drudge.
- Art: the owner's Blender delivery (`ArtDirection/2026-12-13/new-floor-crowd-01/choir`), 104 drawings packed to 160 sprites by
  `Tools/ArtReview/PackNewFloorEnemies.py`, 2.4 MiB on Android. Walk cycles .9, .7, 1.0 and .6 units, the strike's beat the old one's.
- Floors 1-3 keep their creatures, and the Observatory has its own three since (section 11).
- Held by `NewFloorEnemyArtSetTests.TheNewFloorsCrowdIsWhatItReplacesInItsOwnLook`, `NewFloorsPlacedSceneTests` (no other creature is
  left on the floor) and `FoundrySimulationSceneValueTests.NewFloorCrowd`. The Turkish names are drafts for the owner.

## 11. The Observatory's own crowd (2026-12-13)

The same for floor 5, whose tiny one, the Void Moth, was already its own. **A new look, no new rule**, as in section 10.

| Creature | In place of | Where |
|---|---|---|
| Ash Scribe (Kül Kâtibi), an open book for a head | Grunt | the halls, the horde's role 1, the post |
| Arc Hound (Yay Tazısı), a brass arc that hunts | Runner | a hall, the horde's role 2 |
| Fallen Star (Düşen Yıldız), a meteorite in the rings of an orrery | Tank | one hall |

- Art: `ArtDirection/2026-12-13/new-floor-crowd-01/observatory`, 78 drawings packed to 120 sprites, 2.2 MiB on Android. Walk cycles
  .7, 1.0 and .6 units, the strike's beat the old one's.
- **The Bellows Drudge again** (`choir-fix-01`): its back board read as a black slot from behind, and thirty of them show it all the
  time. It is a broad walnut board now; the canvas, the pivot and the poses are the old ones.
- No floor 1-3 creature is left on floors 4 and 5. Held by the tests of section 10, which now cover both floors. The Turkish names
  are drafts for the owner.
