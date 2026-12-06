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

## 5. M0 as built (2026-12-06)

Step M0 on `lead-integrate-38` (`3c882991`). A floor's sites - its rooms and fixtures - are a seam beside the walk's
(`IFloorMap`, docs/65 3.7): the court implements it from `FoundryMap`'s statics to the bit, an `OpenMap` layout authors
it with four new markers, and the scene and the simulation place every room and fixture through it. No scene, prefab,
asset or setting changed, and no switch or lever is needed: the three floors name no map and play the court's sites,
which are the same static bodies on the same arguments (the gate in 5.6).

### 5.1 The seam: `IFloorSites`

`Scripts/Art/IFloorSites.cs` (pure, in CombatChecks through the `Scripts/Art/*.cs` glob). Floor units, the floor's
origin where a run starts, as `IFloorMap`'s; deterministic, each answer from the sites' own body, nothing allocated once
built. `ArenaGeometry` carries a floor's sites beside its map (`ArenaGeometry.Sites`; `ArenaGeometry.Foundry` the court's
both; a hall's rhombus null), so the map in play names both: the scene's `ArenaView.Geometry`, the simulation's
`FoundryRun` map.

| Member | Contract | The court (`FoundryMap.Court`) | An open map (`OpenMapSites`) |
|---|---|---|---|
| `Entry(out x, out y)` | Where a floor on this map starts | `FoundryMap.EntryX, EntryY`: (0, 0), the origin | E's stand |
| `RoomSiteCount`, `RoomSiteRadius` | The halls' districts and the radius a hero walks into to begin a marked room (`ExitRule.IsWithinReach`). With 0 districts every hall opens where the hero stands | 4; 1.6 (`FoundryMap.RoomSiteRadius`) | The D markers' count; 1.6 (`OpenMapSites.RoomRadius`) |
| `RoomSite(hallsBefore, ordinal, out x, out y)` | The district of a floor's combat or elite room by its order among the floor's halls (1 the second hall; the first is fought where the floor begins), after the halls the run's earlier floors added (`EncounterController.LaterHalls`) | `FoundryMap.RoomSite`: the round across the climb | D((ordinal - 1) mod n + 1): the round from D1, `hallsBefore` checked but not read |
| `ForgeSite(out x, out y)` | True with the point the forge room waits at, marked as a hall is, until the hero walks into `RoomSiteRadius` of it; false: the forge opens where the hero stands | false | F's stand, or false without F |
| `AltarCount`, `AltarSite(i, out x, out y)` | The floor's altars (`AltarRule`, `AltarField`) | 2, `FoundryMap.AltarSite` | The Y markers, Y1 first |
| `GateExitSpot(out x, out y)` | The opened gate's landing the hero holds still on to leave (`ExitRule.GateRadius`, 1.3) | `FoundryMap.GateExitSpot` | G's stand |
| `PlaceAtGate(count, output)` | The gate boss's wave walking out: the boss first, any escort beside it; each `EntrySide.Far`, lateral 0; then it marches on the hero (`GateMarchFactor`) | `FoundryMap.PlaceAtGate` | The boss at G's stand; slot k alternately west and east along the floor's x, 1.3 further out each pair (`EscortSpacing`); a spot without a spawn's margin (0.62) of floor or a straight walk from the boss steps 1.3 south, up to 4 rows (`EscortRows`); none, and it throws |
| `Hazard` | The centre's hazard (`FloorHazard`): `None` or `PitEruption` (M1 adds the bell's and the ash tide's kinds) | `PitEruption` (`PitEruptionRule`'s band round the court's pit) | `None`, or the kind given to its constructor; never the pit (it throws) |

The horde's ring stays the map's (`IFloorMap.HordeSpot`): on an open map B1's ring by walk - the H mouths off the screen
first, then plain floor off the screen's sides (`OpenMapNav.SpawnOnFloor`, on).

### 5.2 Authoring a floor's sites on an `OpenMap` layout (C1, O1, M1)

A layout is docs/65 4.1's `OpenMapLayout` (`Scripts/Art/OpenMapLayout.cs`): rows of glyphs, row 1 the north, and a table
row (`OpenMapLayoutObject(label, x, y, level)`, owner coordinates: x 1..columns west to east, y 1..rows north to south)
for every object glyph, at the glyph's cell, with the level of the floor it hides. M0 adds four object glyphs to the
legend (`OpenMapLayout.KindOf`, `OpenMapSiteKind`'s four new kinds, appended):

| Glyph | Label in the table | Kind | Rule |
|---|---|---|---|
| `E` | `E` | `Entry` (existing) | Exactly one: where the floor starts and its first hall is fought |
| `D` | `D1`, `D2` ... | `HallDistrict` | None, or numbered 1..n once each with no gap; the order is the halls' route (floor 1 as the foundry plays it: halls 2 and 3 at D1 and D2, the Captain's post at D3, its copy at D4, then round again) |
| `F` | `F` | `Forge` | At most one; without it the forge opens where the hero stands |
| `G` | `G` | `Gate` | Exactly one: the boss's spot (it walks out from here) and the landing the hero holds still on after its fall |
| `Y` | `Y1`, `Y2` ... | `Altar` | None, or numbered 1..n once each with no gap |

Each site stands at its stand (`OpenMapSite.X, Y`): its cell's centre where a spawn's margin (0.62) of floor fits on its
level, else the nearest point within a unit on a tenth-unit grid; a marker with no stand throws. So keep every marker
at least one cell from a wall on its sides, or accept the shift: the test hall's G sits in a two-row recess of the north
wall and stands 0.2 south of its cell's centre. The build and the sites throw where a table and the grid disagree or a
rule above breaks, so a layout whose sites build plays every room.

Two more rules C1 and O1 should keep in their maps, which the sites do not check:
- **The chest's ring.** A room's chest stands where `ChestRule.SpotFor` puts it - not a site: 1.8 units east, north,
  west or south of (0, the framing's middle row), the middle row `OriginY + Rows / 2` (the floor's centre column x 0) in
  both the scene's `OpenMapView.Framing` and the simulation's `OpenMapSites.Geometry`. Keep that ring walkable, or M1
  adds a chest spot to the sites: the Choir's bell dais as drawn (radius about 5.5 at the centre) would cover it.
- **The gate's apron.** Leave floor for the escort beside G or south of it (`PlaceAtGate` throws rather than place a body
  in a wall); the test hall fits nine spots out of its recess. A gate's wave is one to three bodies today: floor 1's
  Warden walks out alone, floor 2's Regent with two Cinder Mites.

Wiring a floor to its sites: `OpenMap map = layout.Build(); var sites = new OpenMapSites(map, hazard);`. The scene: M1
calls `ArenaView.ShowOpenMap(map, sites)` (the sites ride `ArenaView.Geometry`; without them the open map keeps the court's,
docs/65's open phase) and stands the hero at `sites.Entry`. The simulation: `FoundryFloor.Layout = layout` (the run builds
its map and sites as the floor begins or is descended to, `OpenMapSites.Geometry()`). The example is
`Tests/Support/FloorSitesTestLayout.Hall`: a 40 x 40 walled hall, four 3 x 3 pillars, two edge mouths, E (20; 37), D1
(4; 20) west, D2 (7; 6) north-west, D3 (34; 6) north-east, D4 (37; 20) east, F (6; 34) south-west, G (20; 2) in the north
wall's recess, Y1 (34; 34), Y2 (20; 14); their stands in that order (-0.5, 3.5), (-16.5, 20.5), (-13.5, 34.5), (13.5,
34.5), (16.5, 20.5), (-14.5, 6.5), (-0.5, 38.3), (13.5, 6.5), (-0.5, 26.5).

### 5.3 Where the sites are read

| Reading | The scene | The simulation |
|---|---|---|
| The sites in play | `EncounterController.Sites` = `ArenaView.Geometry.Sites` | `FoundryRun.Sites` = its map's (`ArenaGeometry.Sites`) |
| The floor's start | M1 (the hero at `Entry`) | The constructor and a descent onto another map: the hero placed at `Entry`; a court floor after a court floor stands where it held the gate, as before |
| A later hall's district | `TryRoomSite` (the static overload takes the sites; the court's keeps its signature), `OpenMapRun.SiteAfterSwap` (overload with the sites) | `TryRoomSite`, `OpenRoomSite` |
| The marked room's radius | `EncounterController.RoomSiteRadius` (the reach, `ExitSealView`'s seal, `DevelopmentAutopilot`'s stop) | `_siteRadius` (the reach, the pilot's stop) |
| The Forge's walk | `TryForgeSite`, `MarkRoomSite`; reached: `EnterForge` | The same, `FloorStepKind.NonCombatRoom` marked |
| The gate | `OpenGateExit` (`GateExitSpot`), `SpawnWave` (`PlaceAtGate`) | `OpenGateExit`, `SpawnWave` |
| The altars | `AltarService.Initialize` | `AltarsOn(Sites)`, again on a descent onto another map |
| The pit | `PitEruptionService.IsRunning` and `Erupts(geometry)` | `StepPit`'s `_pitRunning` |

What stays the court's own: the pit's band and the autopilot's lure and shelter round it (`PitEruptionRule`,
`FootworkRule.RimSpot`, `Shelter`, `StepsIntoBand` - run only while the court's pit runs), its view
(`PitEruptionView`), P0a's Outworks sites, the court's pursuit graph, `OpenPhaseRule.ChallengeRadius` (the open phase's
ring) and the region's art.

### 5.4 Choices where the plan left room (each the lead's to overturn)

- *The arena names a floor's map and sites in the scene* (`ArenaGeometry.Sites`), the floor's definition in the
  simulation (`FoundryFloor.Layout`); no `FloorDefinition` field yet - M1's switch decides which floor shows which map
  and hands its sites to `ShowOpenMap`, and M3 can add the asset's field when the floors are placed.
- *The round on a new map starts at D1 on every floor* rather than going on from the halls the floors above opened (the
  court's round across the climb): a map's route is its author's.
- *The Forge walks like a hall*: marked, the horde and the floor's clock running on the walk, `HallReached` (and the
  telemetry's `hall_reached`, the simulation's `WalkSeconds`) raised as it is reached, the forge opening then.
- *One marker for the gate*: the boss's spot and the exit landing are G's stand (the court's are 0.5 apart on its
  landing); the escort steps across a north gate's axis, then south.
- *The shelved open phase keeps the court's sites* (it is a phase on the court's floor 1; its map carries the court's
  sites in both the scene and the simulation), so B4b and B6 read as before.
- *The scene's altars are built once a run* from the arena's sites at the start (`AltarService`, `AltarView`); the
  simulation rebuilds them on a descent onto another map. M1 must rebuild both when a floor's map changes.

### 5.5 What M1 needs from here

`ArenaView.ShowOpenMap(map, new OpenMapSites(map, hazard))` and the hero at `sites.Entry` for the floor that plays the
map, `HideOpenMap` and the court's sites (and the hero at the court's entry or the gate) on the way back; `AltarService`
and `AltarView` rebuilt on the new sites; the hazard's service (the bell, the ash tide) gated by `IFloorSites.Hazard` as
the pit's is; the greybox's marks for D, F, G and Y (labelled already: `OpenMapGreybox.LabelOf`); the chest's ring (5.2);
and the horde's leash on an open map, which only B4's open phase runs today (`EncounterController.StepLeashes`).

### 5.6 The gate: nothing changes without a map

Checked as docs/65 2.5 did: docs/62 12.6's command (`FOUNDRY_SEEDS=200 FOUNDRY_LEVERS=0 FOUNDRY_COHORTS=1
FOUNDRY_REALISM=typical`, `FOUNDRY_PARALLEL=6`, `FOUNDRY_EDITOR` at an empty folder) on 2 floors and on 4, and P0a's
Outworks probe (`FOUNDRY_SEEDS=40 OUTWORKS_VARIANTS=p0a FOUNDRY_REALISM=typical FOUNDRY_FLOORS=4`), from a binary built at
`lead-integrate-38` (`3c882991`) and one built at this step's code (`91c08d22`), each run from its own bin folder with a
`FOUNDRY_OUT` of its own a job (the worktree's ignored `Temp/m0`):

| Report | Before / after |
|---|---|
| 2 floors: `foundry-batch.csv` (1,076,287 bytes), `foundry-batch-floor2.csv` (134,499), `foundry-cohorts-floor2.csv` (501,613), `foundry-cohorts.md`, `foundry-gate.md` | byte-identical |
| 4 floors: the same five, `foundry-cohorts-floor3.csv` (466,968), `foundry-finale.csv` (325,894), `foundry-finale.md` | byte-identical |
| `foundry-batch.md`, 2 and 4 floors | identical but its date line and the batch table's `Wall s` column (wall-clock seconds), as docs/65 2.5 found |
| `outworks-p0a.csv` (111,919 bytes) and `outworks-p0a.md` | byte-identical |

15 of 17 files byte-identical, the other two differing only in time.

### 5.7 Tests and checks

CombatChecks and EditMode: `FloorSitesTests` (11): the court's sites `FoundryMap`'s statics to the bit (the districts
for 0-12 halls before and ordinals 1-12, the altars, the gate's landing, its wave for 1-6, the entry, no Forge, the pit);
`ArenaGeometry` carrying them; the rooms after the open map's stair on the court's sites; the layout's four markers, their
stands and the round from D1; the gate's wave of nine on the floor out of the recess, and a cramped gate refusing an
escort; the sites' checks (one E, one G, at most one F, D and Y numbered, never the pit); the three floors on the court's
sites; the test floor from E through the halls at D1 and D2, the Forge at F, the Captain's post and its copy at D3 and
D4, to the Warden out of G, its fall and the gate held (seed 3: 278 s, level 30, the Warden down in 55 s, no eruption);
the same way every time; and a floor below the court descended onto the test hall, starting at its E. EditMode only:
`FloorSitesSceneTests` (3): the climb's halls through `EncounterController.TryRoomSite` on the court's sites as before
and on a map's own, and the pit erupting only on the court's sites.

`dotnet build Tools/UnityCompileCheck/UnityCompileCheck.csproj -p:UnityLibrary=E:/MobileGame/Library -p:NuGetAudit=false`:
0 errors, 0 warnings. `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: 1,429 passed, none failed (1,418 at
`3c882991`; 11 new, `FloorSitesTests`). No GUID duplicated (six new `.meta` files, fresh random GUIDs).

Unity's gates for the lead (no Unity in the worktree), the new classes and those over what changed beside them - the
court's rooms, gate, altars and pit - then the suites as usual:

    pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "FloorSitesTests;FloorSitesSceneTests;ClimbFloorContentTests;FoundryMapTests;FloorMapSeamTests;ArenaGeometryTests;OpenMapRunTests;OpenMapLayoutTests;OpenMapGreyboxTests;OpenMapTests;OpenPhaseTests;AltarFieldTests;PitEruptionRuleTests;FootworkRuleTests;AutopilotCohortTests;FoundrySimulationTests;FoundrySimulationSceneValueTests;OpenMapSimulationTests;OutworksSimulationTests;FoundryFloorThreeTests;FoundryFinaleTests;DevelopmentSwitchTests"
    pwsh -File Tools/Run-UnityTests.ps1 -Platform PlayMode -SkipApk -Filter "FoundryRoomsFlowTests;RoomSiteFlowTests;GateBossFlowTests;GateHoldFlowTests;FoundryGateDoorTests;PitEruptionFlowTests;AltarFlowTests;FoundryDescentFlowTests;ExitSealPresentationTests;RunHudProgressTests;EliteStepInFlowTests;OpenMapObjectivesFlowTests;OpenMapFlowTests;OutworksFlowTests;ArenaViewTests;ArenaWalkTests;MapChoiceFlowTests;HordeFlowTests;TelemetryFlowTests;CombatSceneTests"

**Risks.** *Not run here*: every Unity test above (no Unity in the worktree). No scene test plays a floor on another map
(the scene reads the sites through the seam, but only M1 shows one, 5.5); the PlayMode flows prove the court reads as
before. The test floor is a test, not a design: no number of it (its 278 s, its picks) is a target.

## 6. C1 as built (2026-12-06)

Step C1 on `lead-integrate-38` (3c882991): the Choir of Gears as a pure `OpenMap` layout, the bell as a pure rule, the
Choir's validator, their tests and a drawing. Pure code only: nothing in the game or the default batch reads any of it (M1
does, behind `development/new-floor.txt`); the shared lines that moved are `OpenMap.MaxColumns` (6.1) and M0's four
site markers (6.2). Section 6 because M0's "M0 as built" is section 5 on its branch.

**Files.** `Scripts/Art/ChoirOfGearsLayout.cs` (the grid, its markers, the geometry's constants, `Hall`),
`Scripts/Combat/BellRule.cs` (`BellRule`, `BellReach`, `BellHall`, `BellLevers`, `BellClock`),
`Tests/Support/ChoirOfGearsValidator.cs`, `Tests/EditMode/ChoirOfGearsTests.cs` and `BellRuleTests.cs`,
`Tools/CombatChecks/ChoirOfGearsDrawing.cs` (explicit), a small addition to `Tools/OpenMap/draw_open_map.py` (any dump that
names its picture is drawn, with optional overlays; the Outworks' three drawings come out pixel for pixel as before), and the
drawing `docs/research/images/2026-12-06_choir_grid.png`. M0's format hunks (`OpenMapSiteKind`'s four kinds,
`OpenMapLayout.KindOf`'s D, F, G and Y, `draw_open_map.py`'s letters) are taken verbatim from M0's branch
(worktree-agent-a98128728c97aa35a at 40a5d440, one commit), so the Choir builds with the floor's markers here and the two
branches merge on identical lines.

### 6.1 The grid

61 x 56 one-unit cells (3,416, inside docs/65's budget of 42 x 96 = 4,032; 1,721 walkable), one level, no ramp, lava or lip:
floor at level 0 or solid. Offsets (i, j) from the bell's cell, i east and j north; the bell's centre is that cell's centre,
floor (0, 30.5) (column 30, row 30; the format's owner coordinates are x = i + 31, y = 26 - j).

| Part | Cells | From the drawing (the template's middle panel, 5 units a square) |
|---|---|---|
| The hall, a regular octagon | abs(i) <= 21, abs(j) <= 21, abs(i) + abs(j) <= 30: 43 units across the flats, the flats 19 long, the diagonals 17 (a regular octagon's 17.8) | "about 42 x 42"; one cell more so the bell sits on a cell's centre and the hall keeps all eight mirrors |
| The bell's dais, solid | every cell whose centre lies within 5.5 of the bell's (T) | radius about 5.5, impassable like the court's pit |
| Eight pillars, solid | 3 x 3 cells centred at (12, 5) and its turns and mirrors: a 5-12-13 triangle, so all eight stand exactly 13 out, 22.6 degrees off each axis, 44.8 and 45.2 degrees apart | a ring of about 13, pillars about 2.6 square: three cells on a one-unit grid (two would be 2) |
| West and east chapels | 7 x 9 (abs(i) 23...29, abs(j) <= 4) behind a one-cell wall with a 5-cell door (abs(j) <= 2) | 7 x 9 at x 23-30 |
| North-west and north-east chapels | squares turned 45 degrees against the diagonal walls (the west one i + j in -5...5, j - i in 33...43: 61 cells, about 7.8 a side) behind a two-cell wall with a door five units wide (abs(i + j) <= 3) | diamonds about 8.5 a side at (-18, 18.6) |
| The Forge | its furnace a 4 x 4 solid block in the south-west corner (i -17...-14, j -16...-13; B), the Forge's site in front of it at (-12, -12) (F) | the Forge box at x -16...-11, y -16...-12 |
| The gate | an alcove 9 x 3 (abs(i) <= 4, j 22...24), the gate in its back wall (G), the alcove its apron | the gate box x -5...5, y 21.4...26 |
| The entry | a passage 7 wide and 8 long (abs(i) <= 3, j -29...-22), E at its mouth on the hall | the entry bridge, 6 wide and 10 long ("a short entry passage") |
| The enemy openings | a one-cell notch at each end of the four diagonal walls, an edge mouth each (H1-H8) | the drawing's barred arches |

`OpenMap.MaxColumns` is 64, was 42 (docs/65 2.2's "42 x 96 at most"): the hall with its side chapels is 61 wide, and no
narrower grid holds a 43-unit octagon and two 7-deep chapels. A bound only: no layout of the game changes, and
`OpenMapTests.TheByteCarriesKindLevelLipAndMouth` now refuses 65 columns where it refused 43. The Observatory (44 x 40 and its
walls) needs a wider bound too, so O1 may carry the same line.

### 6.2 The sites, in M0's markers

The Choir's sites are authored in docs/66 M0's format (`OpenMapSites`: E, D1..., F, G, Y1...; the coordinator's message of
2026-12-06), with the format's own H for the openings and T and B for the dressing.

| Marker | `OpenMapSiteKind` | The floor's site | Cell (i, j) | Owner (x; y) | Stand, floor (x, y) |
|---|---|---|---|---|---|
| E | Entry | the entry, where the floor starts and its first hall is fought: the passage's mouth on the hall, so the first hall faces the hall as the court's does (the court's floor starts at its origin, in the court); the passage south of it is the way in | (0, -22) | (31; 48) | (0, 8.5) |
| D1 | HallDistrict | hall district 1: the west chapel | (-26, 0) | (5; 26) | (-26, 30.5) |
| D2 | HallDistrict | hall district 2: the north-west chapel | (-19, 19) | (12; 7) | (-19, 49.5) |
| D3 | HallDistrict | hall district 3: the north-east chapel | (19, 19) | (50; 7) | (19, 49.5) |
| D4 | HallDistrict | hall district 4: the east chapel | (26, 0) | (57; 26) | (26, 30.5) |
| F | Forge | the Forge, in front of its furnace's inner corner | (-12, -12) | (19; 38) | (-12, 18.5) |
| G | Gate | the gate: the boss's spot and the landing left from; the alcove and the hall's north are its apron | (0, 24) | (31; 2) | (0, 54.3), 0.2 off the gate's wall |
| Y1 | Altar | altar 1, south-east: the court's pair (one south, one north, `FoundryMap.AltarSites`) turned to this hall, in the open lane between P7 and P8, out of every shadow | (11, -11) | (42; 37) | (11, 19.5) |
| Y2 | Altar | altar 2, north-west, in the lane between P3 and P4 | (-11, 11) | (20; 15) | (-11, 41.5) |
| H1-H8 | Mouth | the enemy openings (OpenMap's horde ring), counter-clockwise from the south-west | (-10, -21), (10, -21), (21, -10), (21, 10), (10, 21), (-10, 21), (-21, 10), (-21, -10) | (21; 47), (41; 47), (52; 36), (52; 16), (41; 5), (21; 5), (10; 16), (10; 36) | 0.2 in from each notch's centre, diagonally |
| T | Landmark 1 | the hazard at the centre, the bell's dais (dressing; the floor's hazard kind is M1's) | (0, 0) | (31; 26) | - |
| B | Landmark 3 | the Forge's furnace (dressing) | (-15, -14) | (16; 40) | - |

- **The round.** D1-D4 walk the hall clockwise round the bell from the west: halls 2 and 3 of floor 1 at the west and
  north-west chapels, the Captain's post at the north-east one, its copy at the east one. Floor 1's route as M0's test floor
  plays it, E - D1 - D2 - F - D3 - D4 - G, walks 207.4 units (E-D1 34.8, D1-D2 25.8, D2-F 33.8, F-D3 49.4, D3-D4 27.2,
  D4-G 36.4): the Forge in the south-west sends the hero back across the hall between the halls; the lead may reorder the
  districts.
- **Checked against M0's own code.** M0's `OpenMapSites` (40a5d440), compiled in a scratch run on this branch and not
  committed, builds the Choir's sites with `FloorHazard.None` without a throw: the entry, the four districts in their round
  (ordinals 5 and 6 wrap to D1 and D2), the Forge, both altars, and the gate's wave of nine (`PlaceAtGate(9)`: the boss and
  four escorts in the alcove, the next four 3.9 units south at its mouth). The validator reads the same apron (R2, its copy of
  `GateSpot`'s arithmetic).
- **The room chest's ring.** `ChestRule.SpotFor` puts a room's chest 1.8 units round floor (0, 28), the map's middle row -
  2.5 south of the bell's centre, on the dais (radius 5.5), which stays as drawn: M1 adds a chest spot to the sites (M0's note).
- **The open phase's markers** (S, A, W, ...) are not used: the Choir plays rooms.

### 6.3 The bell (BellRule)

| Number | Value (sweep) | Note |
|---|---|---|
| `PeriodSeconds` | 12 (9-16) | toll n rings n x 12 s after the clock starts; M1/M2 choose the start (the floor's or the horde's) |
| `WarningSeconds` | 1.5 (1.2-2.0) | the swing before each toll (`BellClock.IsWarning`, `WarningProgress`) |
| `WaveSpeed` | 12 units/s (9-16) | the front leaves the bell's centre at the toll and runs to the octagon's corner, `BellHall.EndRadius` = 21.5 / cos 22.5 degrees = 23.27, in 1.94 s; the frame it passes the corner reads the corner itself, then the wave is over |
| `ShadowHalfWidth` | 1.5 units (1.0-2.0) | docs/66 gives none: the pillar as built (3 cells). A shadow is the sector atan(1.5 / 13) = 6.58 degrees either side of the pillar's bearing, from the pillar's centre (13 out) to the wall: 3.0 wide at the pillar, about 5 where it meets the wall (22.6 out) |
| `HeroShare` | 0.10 of the hero's maximum (0.06-0.14) | the pit's |
| `EnemyShare` | 0.40 of the enemy's maximum (0.25-0.60) | the pit's |
| `BossShare` | 0.05 (0-0.1) | not in docs/66: the pit's chip for a gate boss, should the boss meet the bell in the hall (0.4 would fell the Warden in three tolls) |

- **The hit test** (`BellRule.Reach`, one body never inlined, in doubles - a float's products are exact there, so Mono and
  .NET read every edge alike): Ahead while the front has not reached the point; once it has, Outside beyond the octagon
  (abs(x) and abs(y) <= 21.5, abs(x) + abs(y) <= 21.5 x sqrt 2 round the bell - the chapels, their doors, the gate's alcove,
  the entry passage and the notches: the walls stop the wave), Sheltered in a pillar's shadow (abs(p x d) x R <=
  (p . d) x ShadowHalfWidth and abs(p) >= R, with d the pillar's offset and R = 13), else Struck.
- **Each walker once a toll** (`BellClock.Strikes(ref lastToll, x, y)`): the front reads a walker the first frame it reaches
  it, struck or not, and the toll's number stays in the walker's own memory, so a walker that steps out of a shadow after the
  front has passed stays safe and none is struck twice; a walker that appears mid-wave starts with `lastToll = Tolls`.
- **The pay** (`BellRule.Pay(maximum, share)`, one body): `(float)(maximum * share)`. Health is a float, so nothing is
  rounded to an int (85 x 0.1 = 8.5 for Nix Vane).
- **The levers** (`BellLevers`, as `OpenPhaseLevers`: `Copy`, `Check`): every number above; `ShadowHalfWidth` reaches the
  hall through `ChoirOfGearsLayout.Hall(map, shadowHalfWidth)`, the rest the clock and the pay.

### 6.4 The validator (ChoirOfGearsValidator)

| Rule | Reading |
|---|---|
| C the markers (M0's format) | pass: E 1, G 1, F 1, D1-D4, Y1-Y2 numbered once each, H1-H8, landmarks T and B; 8 pillars |
| R1 every walkable cell on foot from E; no cell enclosed | pass: 1,721 of 1,721 cells by linked neighbours, 1,490 of 1,490 walker nodes (margin 0.6) |
| R2 the chapels, the Forge, the gate and the entry on foot from E; the gate's apron | pass: 17 of 17 sites (with the altars and the openings); walks from E: Y1 15.4, F 16.0, D1 and D4 34.8, Y2 37.4, D2 and D3 48.6, G 49.8; floor 1's route 207.4; the gate's wave fits 9 of 9 slots (at least 3: a gate's wave is one to three bodies today) |
| R3 a safe strip behind every pillar | pass: each strip 35 walkable cells and 32 walker nodes (at least 6), its nodes 15.18 to 22.59 from the bell; the eight are one strip turned |
| R4 every hall spot's walk to its nearest shadow within the warning at the hero's pace | **reported, not gated**: below |

**R4, the finding.** The walk is OpenMapNav's: its fields on the walkers' lattice (10 a step, 14 a diagonal), from a hall
cell's centre by its nearest clear corner to the nearest strip node. 1,358 hall cells (walkable, inside the octagon, where a
walker stands):

- **The lead's rule, the warning alone** (1.5 s x 3.5 units/s = 5.25 units): **370 cells are farther.** Two places: the ring
  between the dais and the pillars (the strips' walkable part starts behind the pillars, 15 or more from the bell, and the
  dais's rim is 6 out), and the middle of the eight lanes near the walls (22 out, mid-lane, the strips' edges 5.3-6.9 away).
  The worst walk is 11.51, from the dais's rim straight in front of a pillar, round it.
- **The race with the front** (the warning and the front's run to the strips' nearest node: (1.5 + 15.18 / 12) s x 3.5 =
  9.68 units. The front outruns every walker, so a hero who enters its shadow before the front reaches that point was never
  caught on the way; conservative by how much farther out a walker's own entry lies): **68 cells are farther**, all on the
  dais's rim inside the pillars' ring, in front of the pillars (the red ring in the drawing). Everywhere else a hero who moves
  at the swing reaches a shadow.
- To any shelter (a strip, or out of the hall by a chapel's door, the gate's alcove or the entry passage): 336 past 5.25, the
  same 68 past 9.68 - the doors help only near the walls.

R4 across the sweeps (`ChoirOfGearsDrawing.Levers` writes all 27; the period and the pay do not enter the walk):

| Warning s | Wave u/s | Shadow half-width | Strip cells / nodes | Past the warning's walk | Past the race with the front |
|---|---|---|---|---|---|
| 1.2 | 12 | 1.5 | 35 / 32 | 504 (4.2) | 116 (8.63) |
| **1.5** | **12** | **1.5** | **35 / 32** | **370 (5.25)** | **68 (9.68)** |
| 2.0 | 12 | 1.5 | 35 / 32 | 224 (7.0) | 4 (11.43) |
| 1.5 | 9 | 1.5 | 35 / 32 | 370 (5.25) | 4 (11.15) |
| 1.5 | 16 | 1.5 | 35 / 32 | 370 (5.25) | 116 (8.57) |
| 1.5 | 12 | 1.0 | 26 / 21 | 520 (5.25) | 128 (9.77) |
| 1.5 | 12 | 2.0 | 48 / 41 | 303 (5.25) | 48 (9.50) |
| 2.0 | 9 | 1.0-2.0 | 26-48 / 21-41 | 184-319 (7.0) | 0 |

For the lead: (a) R4 reads better as the race with the front than as the warning alone - the front takes another 1.3 s to
reach the shadows, and the hero moves from the swing; (b) the 68 cells on the dais's rim are the floor's one trap: stand by
the bell at the swing and no shadow is in reach. That is the design's verb ("draw the crowd in, then step behind a pillar") at
its sharpest. If it is too sharp, a 2.0 s warning or a 9 units/s wave leaves 4 cells, both inside section 2's sweeps; M2's
pilots decide. (c) The chapels, the gate's alcove and the entry passage are out of the wave (the walls stop it, as the
research had "Şapellere dalga girmez"), so a hall fight is never tolled; the alternative is a lever M1 could add.

### 6.5 The drawing

`docs/research/images/2026-12-06_choir_grid.png` (`ChoirOfGearsDrawing.TheChoirDrawn`, then `draw_open_map.py`): the grid as
the pure map has it, the strips (indigo), the cells past the warning's walk (orange) and past the race with the front (red),
the front's last reach (23.27), the pillars' ring (13), the dais (5.5), the altars' rings (1.2), the room chest's ring on the
dais (1.8), every marker and floor 1's route length. Beside the owner's drawing it reads the same: the octagon with the
bell on its dais at the centre, the eight pillars 22.5 degrees off the axes with their rays to the walls, the four chapels (the side ones square, the diagonal ones turned), the
gate's alcove north, the entry passage south, the Forge in the south-west corner, the openings at the diagonal walls' ends.
What differs is the grid's: the diagonal walls are stairs of cells, the diagonal chapels' corners single cells, and the pillars
3 units against the drawing's 2.6.

### 6.6 The tests

CombatChecks runs both classes in every plain run: `ChoirOfGearsTests` (6: the grid against the drawing's geometry cell by
cell, and its checksum; the pillars' ring and the dais; the markers and their stands; the bell's octagon is the hall's cells;
the validator's readings, pinned; R4 against the levers) and `BellRuleTests` (8: the numbers and their sweeps; the warning and
the toll; the front and its last frame; the strike as the front passes; the shadow's angular edges, from the pillar out; the
Choir's strips and lanes; each walker once a toll; the pay); `OpenMapTests.TheByteCarriesKindLevelLipAndMouth` reads the
new column bound. CombatChecks: 1,432 tests, all pass (1,418 before). Unity's EditMode:
`pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -Filter "Cryptforge.Tests.ChoirOfGearsTests;Cryptforge.Tests.BellRuleTests" -SkipApk`.
The drawing and the lever table: `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~ChoirOfGearsDrawing"`,
then `python Tools/OpenMap/draw_open_map.py TestResults/openmap docs/research/images` (the readings also in
`TestResults/openmap/choir-validation.md` and `choir-levers.md`).
