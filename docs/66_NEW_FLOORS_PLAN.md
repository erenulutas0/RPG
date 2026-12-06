# 66 - Two new floors: the Choir of Gears and the Ashen Observatory (plan, 2026-12-06)

The owner asked for two more maps that feel truly different from the three floors, which all play the one court
(`FoundryMap.Court`). The research and the owner's corrections are in
`docs/research/2026-12-06_yeni_haritalar_arastirma_TR.md` (sections 3.1, 3.2, 7 and 8). The approved drawings are
`docs/research/images/2026-12-06_carklar_korosu_plan.webp` and `..._kul_gozlemevi_plan.webp`, on the lead's template
`docs/research/images/2026-12-06_yeni_haritalar_sablon.png` (one scale, 5 units a grid square, a phone's view 9 x 28).

## 1. What the owner fixed

- **Court-sized and court-like in play** (the owner: "oynanış ve genişlik bağlamında bizim map'e benzesin"). Each map is
  a wide open floor about the court's area. You kite a crowd round a central feature, with hall districts at the edges,
  the Forge near the entry and the gate in the north.
- **The difference is the shape and one rule a floor.** The new floors are enclosed indoor halls; the court is an open,
  floating platform.
- The fixed angled portrait camera stays. There is no jump on these floors (the owner's dungeon rule).

## 2. The two maps (first numbers; the simulation fits them)

| | The Choir of Gears | The Ashen Observatory |
|---|---|---|
| Shape | One regular octagon about 42 x 42 units | One rectangle about 44 wide x 40 deep |
| Layout | A central bell on a round dais (impassable, like the court's pit), radius about 5.5. A ring of 8 pillars at radius about 13, each about 2.6 square. Four chapels (W, NW, NE, E). Forge in the SW. Gate N. A short entry passage S | Three full-width terraces: south (the ash basin) about 11 deep, middle about 17, north about 12, each one level up (0.8, as OpenMap's levels). Three stairways at each break (left, centre, right). Brass telescopes as obstacles. A closed dome in the north centre (the boss's door). Forge on the middle terrace's west side. Entry S |
| The floor's rule | **The bell** tolls every 12 s, with a 1.5 s warning. A ring wave runs from the bell to the walls at 12 units/s. It costs the hero 10 % of its maximum health and enemies 40 %. A pillar blocks it: the strip behind a pillar, radially outward to the wall and the pillar's width, is safe | **The ash tide** floods the south terrace for 15 s about every 40 s, then ebbs. A dashed line on the floor shows where the next tide stops. In the ash the hero loses 6 % a second and walks at 60 %. In the floor's last minute the tide also covers the middle terrace's southern band. It pushes; it does not kill outright |
| Halls, Forge, elite, gate | Four chapels as the hall districts; Forge SW; elite and gate as on the court's floor order | Hall districts on the middle and north terraces; Forge on the middle terrace; gate at the dome |
| Boss (later) | The Warden as stand-in for the greybox; Choirmaster Nine later | The Warden as stand-in; the Starved Astronomer later |
| Enemies (later) | Today's horde for the greybox; the Husher and the Bell Thrall later | Today's horde; the Void Moth and the Lens Stalker later |

## 3. Steps

| Step | Work | Needs | Done when |
|---|---|---|---|
| **M0** | **Sites on any map.** The court's site statics (hall districts, altars, the gate and its landing, the boss's spot, the Forge, the hazard at the centre, the entry, the horde's ring) behind a map-agnostic interface that the court implements to the bit and an `OpenMap` layout can author. `IFloorMap` stays the walk's seam (docs/65 3.7). A floor's definition names its map. | docs/65 B0-B2 | Default batch byte-identical on 2 and 4 floors; a test floor plays its rooms on an `OpenMap` in the simulation |
| **C1** | **The Choir, pure.** The octagon as an `OpenMap` grid from the drawing: the pillars solid, the dais solid, the chapels, the entry. `BellRule`: the clock, the warning, the wave's front, a pillar's occlusion by angle, the pay. The validator's rules plus the bell's: every chapel reachable, a safe strip behind every pillar, and each spot's walk to its nearest shadow inside the warning at the hero's pace | docs/65 B1-B2 | CombatChecks tests green; a PNG of the grid |
| **O1** | **The Observatory, pure.** The three terraces as an `OpenMap` grid with levels and stairways. `AshTideRule`: the cycle, the line, the band, the hero's drain and slow, the last minute's reach. Its validator rules: no dead end inside a tide; every stairway reachable; the forge and the halls never under ash | docs/65 B1-B2 | CombatChecks tests green; a PNG of the grid |
| **M1** | **The scene, greybox.** `development/new-floor.txt` set to `choir` or `observatory` makes floor 1 of the foundry play that map: OpenMap's greybox renderer, the floor's rooms at the map's sites, the rule's view (the bell's ring and the shadow strips; the ash and its line), and the Warden as boss. Without the file nothing changes | M0, C1, O1 | PlayMode flows; the owner plays both on the S23 |
| **M2** | **The simulation and the fit.** Both floors in `DescentSimulation` behind a lever; seeds 1-2000 (docs/56); the rule's numbers fitted to the floor-1 targets (picks, health at the boss, floor time, the clumsy cohort) | M0, C1, O1 | The probe's table; the stop rule as docs/65 7.2 |
| **M3** | **Placement.** Floors 4 and 5 above the Gardens, the map choice to five floors, the Final Swarm at the top (the report's recommendation, to confirm with the owner after M1) | M1, M2, the owner | - |
| **Later** | The art (the drawings), the new enemies, the two bosses | M3 | - |

## 4. Rules for every step

- A development switch or a research lever. Without it, the game and the default batch are as shipped (the
  byte-identical gate of docs/65 2.5).
- Scene/simulation parity through one non-inlined body for every rule. A float product rounded to int is written
  `(int)((float)(a * b) + .5f)` (Unity's Mono reckons floats wider than .NET).
- Code, docs and commits in English; the owner's reports in Turkish.

## 6. O1 as built (2026-12-06)

Step O1 on `lead-integrate-38` (3c882991): the Ashen Observatory as a pure `OpenMap` layout with its sites in M0's
markers (section 5.2), its ash tide as a pure rule, the Observatory's validator, the tests and a drawing. Pure code:
nothing in the game reads any of it (the layout is not one of `OpenMapLayouts.All`, so no seed draws it, and no scene
builds it); no scene, prefab, asset or setting changed, and the default batch is untouched. (Numbered 6 after M0's
section 5; both append to this file, so the lead's merge keeps both.)

**Files.** `Scripts/Art/AshenObservatoryLayout.cs` (the layout, its site mapping and its named dress),
`Scripts/Combat/AshTideRule.cs` (`AshTideRule`, `AshTideLevers`, `AshTide`, `AshTideReading`, `AshExposure`),
`Tests/Support/AshenObservatoryValidator.cs`, `Tests/EditMode/AshenObservatoryTests.cs` and `AshTideRuleTests.cs`,
`Tools/CombatChecks/AshenObservatoryDrawing.cs` (explicit) and the drawing
`docs/research/images/2026-12-06_observatory_grid.png`. Shared files, kept small:
`Tools/CombatChecks/CombatChecks.csproj` (the rule, the validator, the two test classes, the drawing);
`Tools/OpenMap/draw_open_map.py` (a dump may name its own
image and carry a title, site names, rings, bands of ash, labels, a legend and notes; the Outworks' drawings come out
pixel for pixel as before); and M0's four site kinds - `OpenMapSiteKind`'s `HallDistrict`, `Forge`, `Gate`, `Altar`,
`OpenMapLayout.KindOf`'s D, F, G, Y and their colours and letters in the drawing script - copied byte for byte from M0's
branch (`worktree-agent-a98128728c97aa35a` at 40a5d440), so the layout builds here and the two branches merge clean.
`OpenMapLayouts` and `OpenMapValidator` are untouched.

**Checked against M0.** In a merge of M0's branch into this one, made and discarded for the check: only this file
conflicts (both append a section); `new OpenMapSites(AshenObservatoryLayout.Layout.Build(), FloorHazard.None)` builds -
the entry (-0.5, 18.5), D1-D4, F, Y1-Y2 and G (-0.5, 41.3) at the stands in 6.2, `PlaceAtGate` fits six bodies on the
gate's row (x -4.4 to 2.1, y 41.3), the chest's four spots (`ChestRule.SpotFor` on `OpenMapSites.Geometry()`, round
(0, 28)) stand - and M0's `FloorSitesTests` pass beside this step's.

### 6.1 The grid

42 x 56 cells of one unit, the format of docs/65 4.1 (`.` `1` `2` the levels, `R` a stairway, `#` solid, the site
letters), row 1 north. The template's z is floor y - 28.

- **The hall**, 42 wide (x -21..21) and 40 deep (y 8..48); the map's west and east edges are its walls. The plan asks
  about 44: `OpenMap`'s cap is 42 columns (docs/65 2.2), so the hall is one unit narrower each side. Raising
  `OpenMap.MaxColumns` to 44 is a one-line change (with `OpenMapTests`' "42 x 96 at most" assertion) if the lead wants
  the template's width.
- **Below and above it**: the entry passage, 6 wide and 8 long below the basin's south wall (x -3..3, y 0..8), and 8
  rows of solid north of the north wall (y 48..56: the wall and the dome's body, which the drawing stands mostly behind
  the wall). So the map's middle row, `OriginY + Rows / 2`, is the hall's centre, y 28 (the template's origin): the room
  chest's ring (`ChestRule.SpotFor`, 1.8 round (0, 28), M0's 5.2) lies on the middle terrace, its south spot's pickup
  reach 2.45 north of the last minute's band (0.45 at the band's sweep top).
- **The terraces**, full width: the ash basin at level 0, 11 deep (y 8..19); the middle terrace at level 1, 17 deep
  (y 19..36); the north terrace at level 2, 12 deep (y 36..48). A terrace meets the next along a straight retaining
  wall (a ledge, its high side up the screen, so it hides nothing).
- **The stairways**: three at each break, west, centre and east (x -17..-11, -3..3, 11..17), 6 wide and 3 deep, rising
  straight north, with a solid post on each side (the drawing's posts). They are cut into the terrace above, not built
  out into the one below as the drawing shows them: built out, they leave bays beside them in the basin, and a bay whose
  only way out leads away from the stairway it climbs is a dead end under the last minute's tide, which the validator
  refuses (`TheValidatorCatchesWhatItGuardsAgainst` builds one in the west corner; a bay facing the dry entry passage
  passes, its walk out leading toward dry ground). Cut in, the basin's north edge is one straight wall with three
  openings. No lip, no pad: there is no jump on this floor.
- **The dress** (`AshenObservatoryLayout.Features`): the dome in the north centre against the north wall, 12 wide and 6
  deep with its porch (x -6..6); the Forge's hearth against the middle terrace's west wall (x -21..-17, y 26..32); two
  armillaries on the middle terrace, 2 x 2, centred (-8, 28) and (13, 31) - the template's two brass pieces there; two
  telescopes in the north terrace's corners, 2 x 2, centred (-18, 45) and (18, 45) - the drawing's. None stands within 3
  units of a stairway's foot or top, nor at the ash's line at any sweep.

```text
##########################################
##########################################
##########################################
##########################################
##########################################
##########################################
##########################################
##########################################
222222222222222############222222222222222
222222222222222############222222222222222
22##22222222222############22222222222##22
22##22222222222############22222222222##22
2222222222222222##########2222222222222222
H22222Y22222222222######22222222222Y222222
22222222222D22222222G222222222D22222222222
22222222222222222222222222222222222222222H
222222222222222222222222222222222222222222
222#RRRRRR#222222#RRRRRR#222222#RRRRRR#222
222#RRRRRR#222222#RRRRRR#222222#RRRRRR#222
222#RRRRRR#222222#RRRRRR#222222#RRRRRR#222
111111111111111111111111111111111111111111
H11111111111111111111111111111111111111111
111111111111111111111111111111111111111111
11111111111D111111111111111111111111111111
####11111111111111111111111111111##1111111
####11111111111111111111111111111##1111111
####11111111111111111111111111111111111111
####1F111111##1111111111111111111111111111
####11111111##1111111111111111D11111111111
####1111111111111111111111111111111111111H
111111111111111111111111111111111111111111
111111111111111111111111111111111111111111
111111111111111111111111111111111111111111
111111111111111111111111111111111111111111
111#RRRRRR#111111#RRRRRR#111111#RRRRRR#111
111#RRRRRR#111111#RRRRRR#111111#RRRRRR#111
111#RRRRRR#111111#RRRRRR#111111#RRRRRR#111
....................E.....................
..........................................
..........................................
..........................................
..........................................
..........................................
..........................................
..........................................
..........................................
..........................................
..........................................
##################......##################
##################......##################
##################......##################
##################......##################
##################......##################
##################......##################
##################......##################
##################......##################
```

### 6.2 The sites

In M0's markers (5.2), each a glyph and a table row at its marker's level; `AshenObservatoryLayout` names each kind and
has `Entry(map)`, `Gate(map)`, `Forge(map)`, `Hall(map, k)` (Dk), `Altar(map, k)` (Yk) and `Mouth(map, k)`. The route
climbs: the first hall on the basin's dry strip, halls 2 and 3 on the middle terrace, the Forge beside the west
stairway, the Captain's post and its copy on the north terrace, the boss at the dome's door.

| Site | Marker | Owner (x; y) | Stand (floor x, y) | Level | Where |
|---|---|---|---|---|---|
| The entry, the first hall | `E` | (21; 38) | (-0.5, 18.5) | 0 | The basin's dry strip at the centre stairway's foot |
| Hall 2 | `D1` | (31; 29) | (9.5, 27.5) | 1 | Middle terrace, east: the nearest to the ash, its ring 2.9 north of the band |
| Hall 3 | `D2` | (12; 24) | (-9.5, 32.5) | 1 | Middle terrace, west |
| The Captain's post | `D3` | (12; 15) | (-9.5, 41.5) | 2 | North terrace, west of the dome |
| Its copy | `D4` | (31; 15) | (9.5, 41.5) | 2 | North terrace, east of the dome |
| The Forge | `F` | (6; 28) | (-15.5, 28.5) | 1 | Before its hearth, the middle terrace's west side, beside D2 and the west stairway |
| The gate | `G` | (21; 15) | (-0.5, 41.3) | 2 | Before the dome's door, on the porch's south face; the north terrace's floor round it and south of it the escort's apron |
| Altar 1 | `Y1` | (7; 14) | (-14.5, 42.5) | 2 | The drawing's west brass disc |
| Altar 2 | `Y2` | (36; 14) | (14.5, 42.5) | 2 | The drawing's east brass disc |
| H1-H4 | `H` (Mouth 1-4) | (1; 22), (1; 14), (42; 30), (42; 16) | x -20.3 or 20.3 | 1, 2, 1, 2 | The side walls, two a side on the middle and north terraces, none in the basin: the horde never walks in from under the ash |

- **The entry, the choice M0 asked for.** E stands in the basin, on its dry strip below the retaining wall at the centre
  stairway's foot: its 1.6 ring lies 0.9 north of a tide's line (y 16), so no tide but the last minute's band ever
  reaches the first hall, however long it is fought (the first tide sets out at 0:40). The validator gates it (T1); a
  tide over the whole basin (`TideReach` at its sweep top, 11) would reach it, and the validator says so. The passage
  below the basin stays as the drawing's entry, a dry corridor nothing needs.
- **The halls** follow the template (two on the middle terrace, one on the north as drawn, a fourth to match the court's
  four), numbered in the route's order. The research's section 8 left the altars to the greybox: the drawing's two flat
  brass discs on the north terrace are a proposal. The boss walks out from G (the dome is solid; its room is the swap's
  as M0 and docs/65 play it).

### 6.3 The rule and its numbers

`AshTide(levers, basinSouthY 8, breakY 19)`: every answer is a function of the floor's clock and the floor's length the
caller passes (infinity has no last minute). "Is this point in the ash now" is `AshTide.InAsh`, one body never inlined,
through `AshTide.FrontY`; every float product is cast to float before use, and nothing rounds to an int.

| Number | Value | Sweep | Source |
|---|---|---|---|
| `FirstTideSeconds` | 40 | 20-60 | Not in this plan: one cycle of dry floor first |
| `CycleSeconds` | 40 | 30-55 | This plan |
| `FloodSeconds` (the rise and the hold) | 15 | 10-20 | This plan |
| `RiseUnitsPerSecond` | 2 | 1.5-3 | Not in this plan: about the slowed hero's 2.1, so a hero who walks out as it rises stays at its edge; a tide rises in 4 s, the last minute's in 7.5 s |
| `EbbUnitsPerSecond` | 4 | 2-8 | Not in this plan: a tide ebbs in 2 s |
| `WarningSeconds` | 2 | 1-3 | The report: "the ash's edge swells 2 s before the rise" |
| `TideReach` (north of the basin's south wall) | 8 | 6-11 | The drawing's dashed line: a tide stops at y 16 (z -12) and leaves a dry strip of 3 below the retaining wall |
| `BandDepth` | 4 | 3-6 | This plan: the last minute's tides stop at y 23 (z -5), over the whole basin and its stairways |
| `LastMinuteSeconds` | 60 | 45-90 | This plan |
| `DrainPerSecond` (of the hero's maximum) | 0.06 | 0.04-0.09 | This plan |
| `DrainTickSeconds` | 0.5 | 0.25-1 | `BurnRule.TickSeconds`: paid in whole ticks of exposure (`AshExposure`), which add up across dips |
| `HeroPaceShare` | 0.6 | 0.5-0.75 | This plan |
| `EnemyPaceShare` | 1 | 0.6-1 | The proposal below |
| `EnemyDrainPerSecond` | 0 | 0-0.06 | The proposal below |
| `FloodsEntry` | off | - | Not in this plan: the entry passage stays dry |

- **The cycle.** Tide k sets out at 40 + 40k s. Its front walks north from the basin's south wall to its line, holds
  until 15 s after it set out, then ebbs; a normal tide puts ash on the floor 17 s of every 40 (4 rising, 11 held, 2
  ebbing). `AshTideReading` gives the phase (dry, warning, rising, holding, ebbing), the front, the line, whether the
  line is the band's, the seconds to the rise and whether the floor's clock is in its last minute.
- **The line, known in advance.** A tide's line is fixed when it sets out: a tide that sets out inside the floor's last
  minute stops at the band. The floor's dashed mark is `AshTideReading.StopY`, the line of the tide on the floor or of
  the next one, so it moves to the band as soon as the tide before has ebbed (on a 200 s floor at 137 s: 3 s before the
  minute and 23 s before that tide sets out). A tide that set out before the minute keeps its own line through it.
  Every tide after the floor's length reaches the band.
- **The checks.** `AshTideLevers.Check` refuses a time, speed or reach that is not positive, a pace share outside
  (0, 1], a negative drain, and a flood and warning that do not fit the cycle. `AshTide` also refuses a reach outside
  the basin, and a last minute's tide that cannot rise to its line inside the flood or ebb before the next warning (the
  sweeps' corner of 1.5 a second over a 10 s flood with the band at 6 does not play).
- **The enemies (this plan's question).** Not hurt and not slowed, as proposed: the ash is the hero's hazard alone and
  the crowd walks it at its own pace. Hurting them would pay a hero for luring the horde into the basin from the dry
  strip (docs/65 B5's standing farmer again); slowing them would turn the basin into a refuge. Both stay levers for M2.
- **What the caller does** (M1, M2): pass the floor's clock and its length (the clock the gate opens at, or the floor's
  planned length) to every call; step an `AshExposure` for the hero and deal `AshTide.HeroTickDamage` a tick; walk the
  hero at `AshTide.HeroPace(pace, inAsh)`; draw the front and the dashed mark from `Read`; skip a floor spawn in the
  basin while `InAsh` holds at its spot (the mouths are all dry).

### 6.4 The validator's findings

`AshenObservatoryValidator.Validate()`: the rule at its defaults on the layout, the walkers' margin of 0.6, the hero's
3.5 units a second (2.5 at `FoundryPace` 1.4), 2.1 in the ash.

| Rule | Reading |
|---|---|
| C, the counts | pass: E, G, F, D1-D4, Y1-Y2, 4 mouths; 6 stairways; no lip, no pad; 42 x 56 cells |
| G1, no cell enclosed | pass: 1,588 of 1,588 walkable cells by linked neighbours, 1,381 of 1,381 walker nodes from the entry |
| G2, the Forge, the halls, the gate and every stairway on foot | pass: 13 of 13 sites, 12 of 12 stairway ends; the entry to the gate walked 22.80 (up the centre stairways), to the Forge 18.89 |
| G3, the ground | pass: no east-west ledge, both raised terraces have stairways, nothing hidden behind a ledge, nothing too narrow; 36 cell edges of retaining wall (the two breaks less their stairways and posts) |
| G4, no dress within 3 units of a stairway | pass |
| G5, the gate's apron (M0's escort) | pass: the four escort spots 1.3 and 2.6 either side of G along x, and the spot 1.3 south, stand in a straight walk from G (M0's own `PlaceAtGate` fits six, 6 above) |
| T1, no hall, Forge or gate under the ash; the first hall out of every tide | pass: the farthest reach is y 23 (25 at the band's sweep top of 6); the least clearance of a hall's, the Forge's or the gate's 1.6 ring is D1's, 2.9 (0.9 at the sweep top); the Forge's 3.9; every mouth 3.5 or more; the entry's ring 0.9 north of a tide's line (-2.1 at the reach's sweep top, reported) |
| K, the room chest's ring (M0's 5.2) | pass: `ChestRule.SpotFor` round (0, 28) - (1.8, 28), (0, 29.8), (-1.8, 28), (0, 26.2) - stands on the middle terrace; the south spot's pickup reach 2.45 north of the farthest reach (0.45 at the band's sweep top) |
| T2, the escape is short (at most half the hero's health) | pass: a tide covers 292 walker nodes, the worst 7.0 units from dry ground - 3.33 s at the slowed pace, 20 % of the hero's health; the last minute's covers 517, the worst 15.6 units, from the basin's south-west corner up the west stairway - 7.43 s, 45 % |
| T3, no dead end in a tide's area | pass: no walk out leads away from the dry ground it reaches, by line, farther than where it set out (0.00 for a tide and for the last minute's; the slack is half a unit) |
| B, docs/65 V4's balcony (reported) | none: from no walker node do 12 or more nodes within the Bow's 5 units lie 14 longer to walk; the largest patch is 3 nodes, below the first break between two stairways |
| V11, the same map and fields | pass: cells `4a12f113`, the entry's field `4deb3afe`, the gate's `a7e68c8d` |

Read beside it: the last minute's worst escape, 45 % of the hero's health, sits near the rule's limit. The band at its
sweep top (17.6 units, 8.38 s, 50.3 %), the slow at its bottom (8.91 s, 53 %) or the drain at its top (67 %) each passes
half, which M2 should weigh. A normal tide over the whole basin (`TideReach` 11) passes every rule but the entry's (its
first hall would be fought in the ash from 0:40), its worst walk out 11.6 units, 5.52 s, 33 %. T3 holds at each of those
edges. The west armillary stands 2 units north of the band's sweep top, so no sweep puts dress at the ash's line. The
dry entry passage is a corridor whose only way out during a tide is through the ash, a trap more than a refuge;
`FloodsEntry` floods it.

### 6.5 The drawing

`docs/research/images/2026-12-06_observatory_grid.png`, from the pure map's bytes: the terraces, the stairways and their
posts, the dress, the sites in M0's markers with their rings (the rooms', the altars', the room chest's four spots), a
tide's ash with its dashed line at y 16 and the last minute's band to y 23, the worst walk out of each and the entry's
walk to the gate. Beside the owner's drawing it keeps the drawing's layout: three full-width terraces, three stairways
a break, the dome north-centre with its door to the south, the telescopes in the north corners, the two brass discs, the
Forge on the middle terrace's west side, the ash at the basin's foot below a dashed line about two thirds up, the entry
passage to the south. It differs where the plan or the rules decide: the terraces' depths are the plan's (11, 17, 12
against the drawing's roughly 9, 12, 9); the stairways are cut into the terrace above; the dome stands 6 into the north
terrace, its body behind the north wall in the 8 solid rows; the Forge is a 4 x 6 hearth whose ring stands 3.9 clear of
the band (the drawing's Forge is a larger building lower on the terrace, where the last minute's band would reach it);
the middle terrace carries the template's two armillaries (the drawing has only the floor's star chart there).

Redraw: `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~AshenObservatoryDrawing"`,
then `python Tools/OpenMap/draw_open_map.py TestResults/openmap docs/research/images`.

### 6.6 The tests

`AshenObservatoryTests` (7): the hall's rectangle, its passage and its north wall, the three terraces and their levels,
the stairways (6 wide, 3 deep, their posts, the height along each, the walls between), the sites in M0's markers, the
dress, the validator's reading pinned, and the validator catching a bay, a shut pocket, a blocked stairway, a hall moved
into the band and the entry moved into the basin's middle (and a tide over the whole basin failing on the entry alone).
`AshTideRuleTests` (7): the numbers and their sweeps, a tide's rise, hold and ebb, the last minute's line known in
advance, a point in the ash, `InAsh` against the front on every clock, the drain and the slow, the levers refused.
CombatChecks runs both in every plain run. Unity's EditMode:
`pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -Filter "Cryptforge.Tests.AshenObservatoryTests;Cryptforge.Tests.AshTideRuleTests" -SkipApk`.
