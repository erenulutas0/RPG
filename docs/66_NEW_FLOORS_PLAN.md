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

## 7. O1 as built (2026-12-06)

*At the merge with C1 (lead, 2026-12-06): both steps extended `draw_open_map.py` in ways that do not fit together, so O1's
version lives on as `Tools/OpenMap/draw_observatory_map.py` and `AshenObservatoryDrawing` points to it; C1's stays
`draw_open_map.py`. Both draw the Outworks layouts as before.*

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
`Tools/OpenMap/draw_observatory_map.py` (a dump may name its own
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

### 7.1 The grid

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

### 7.2 The sites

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

### 7.3 The rule and its numbers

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

### 7.4 The validator's findings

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

### 7.5 The drawing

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
then `python Tools/OpenMap/draw_observatory_map.py TestResults/openmap docs/research/images`.

### 7.6 The tests

`AshenObservatoryTests` (7): the hall's rectangle, its passage and its north wall, the three terraces and their levels,
the stairways (6 wide, 3 deep, their posts, the height along each, the walls between), the sites in M0's markers, the
dress, the validator's reading pinned, and the validator catching a bay, a shut pocket, a blocked stairway, a hall moved
into the band and the entry moved into the basin's middle (and a tide over the whole basin failing on the entry alone).
`AshTideRuleTests` (7): the numbers and their sweeps, a tide's rise, hold and ebb, the last minute's line known in
advance, a point in the ash, `InAsh` against the front on every clock, the drain and the slow, the levers refused.
CombatChecks runs both in every plain run. Unity's EditMode:
`pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -Filter "Cryptforge.Tests.AshenObservatoryTests;Cryptforge.Tests.AshTideRuleTests" -SkipApk`.

## 8. M2 as built (2026-12-06)

Step M2 on `lead-integrate-39` (`22165312`: M0, C1 and O1 merged): both new floors in the foundry simulation behind a
research lever, the pilots' habits on them, a probe, and the rules' numbers fitted on the exploration seeds 1-200
(docs/56 rule 1: no block spent; the next fresh block, 32001, is not this step's). No scene, prefab, asset or setting
changed; the default batch is byte-identical (8.8).

### 8.1 The simulation

**Files.** `Tests/Support/DescentSimulation.NewFloors.cs` (new: the lever, the floor, the rule in the frame, the habits,
the readings), hooks in `DescentSimulation.Foundry.cs` (each a no-op without the lever, listed below), the open phase's
leash loop moved into one body in `DescentSimulation.OpenMap.cs` (`LeashHorde`, the same loop), the probe
`Tools/CombatChecks/NewFloorsResearch.cs` (explicit) and the tests `Tests/EditMode/NewFloorsSimulationTests.cs`.

**The lever.** `FoundryLevers.NewFloor` (`None`, `Choir`, `Observatory`; `None` by default) and
`DescentSimulation.NewFloorLevers(shipped, floor, name, bell, ash)`: floor 1 plays the named layout
(`NewFloorOf`: a copy of floor 1 with `FoundryFloor.Layout` set - its rooms, horde, gate hold and Warden floor 1's, its
next floor the shipped floor 2), so M0's seam does the rest: the hero starts at E, the halls go round D1-D4, the Forge
waits at F, the Warden walks out of G and the gate is left from G's landing (section 5). Without the lever `NewFloorOf`
returns the shipped floor object itself. Floors 2 and below are the shipped court's: the descent stands the hero at the
court's origin (M0's `EnterFloorMap`), the rule ends with floor 1. Beside it, research only: `NewFloorBell`
(`BellLevers`) and `NewFloorAsh` (`AshTideLevers`), the rules' numbers (null: the rules' defaults); `NewFloorLeash`
(on); `NewFloorRule` (on; off plays the map and its sites alone - the reading of what the map does apart from its rule,
8.4).

**The floor's clock.** The floor's active seconds with nothing held: it stops while a choice is open and while the
boss's reveal holds the fight (the pit's own pauses), from the floor's first frame - the lead's call for the bell ("the
clock from the floor's start"), and the ash's. The floor's length the ash's last minute counts back from is the gate's
opening, `FoundryLevers.GateNotBeforeSeconds` (floor 1's 3:30): the last minute is the gate's last minute.

**The rule in the frame**, where the court's pit runs (after the altars, before the chest and the pilot), through the
rules' one non-inlined bodies:

| Rule | Each frame (the clock running) | The body |
|---|---|---|
| The bell (Choir) | `BellClock.Step`; an enemy the bell has not seen starts with the toll on the floor (`BellToll = Tolls`, C1's rule for a walker that appears mid-wave); while the wave runs the hero, then every enemy, reads the front once a toll (`BellClock.Strikes`); struck, the hero pays `BellRule.Pay(maximum, HeroShare)` (the harm "bell", counted apart), an enemy `EnemyShare`, the gate boss `BossShare` (as the pit's spill hits) | `BellRule.Reach`, `BellRule.Pay` |
| The ash (Observatory) | `AshExposure.Step(InAsh(clock, length, hero))` and `AshTide.HeroTickDamage` a tick (the harm "ash") | `AshTide.InAsh`, `AshTideRule.TickDamage` |
| The ash's slow | the hero's walk step is `AshTide.HeroPace(step, InAsh)` (the Riftblade's walk too; its dash is not slowed) | `AshTideRule.Pace` |
| The ash's spawns | the horde's ring skips a spot in the ash (`TryHordeSpot`; the mouths are dry) | `AshTide.InAsh` |

The chapels, the gate's alcove and the entry passage are out of the wave (`BellReach.Outside`): a hall fought in a
chapel is never tolled, and the front never reaches the chapels' far half (past `BellHall.EndRadius`). Enemies walk the
ash unhurt and unslowed, as O1 proposed (`EnemyPaceShare` 1, `EnemyDrainPerSecond` 0; other values, and `FloodsEntry`,
are refused here - not built).

**The horde's leash** on these maps: docs/65 3.4's, the open phase's one body (`OpenMapNav.StepLeash` through
`LeashHorde`) - a horde enemy past 20 units of walk from the hero for 2 s retires and the director fills its place round
the hero. It changes little (8.4: the map alone with and without it within the seeds' noise) and the scene's M1 needs
it on an open map (section 5.5), so it is on with the floor.

**The room chest** stands at `ChestRule.SpotFor`'s ring, as the brief asked until M1's chest spot lands. On the Choir
that ring lies on the bell's dais, out of reach: no chest is opened on the Choir's floor 1 (the court opens 0.8-1.4 a
floor, a heal in two), a known difference that reads in the health at the Warden (8.4, 8.7). On the Observatory the ring
stands on the middle terrace and 0.4 a floor are opened.

**Readings** (`FoundryResult`, every run; 0 or null off the new floors): the floor's key; the bell's tolls, the hero's
reading of each front (struck, in a shadow, outside the hall), the health it took, the tolls the pilot answered, could
not reach a shelter for or let pass, the enemies it struck and felled, its strikes on the Warden; the ash's tides (the
band's), the seconds in it, its ticks, the health it took, the seconds the pilot spent leaving it; the leash's
retirements (`OpenLeashed`, the open phase's field).

**Hooks in `DescentSimulation.Foundry.cs`**, each returning at once without the lever: the constructor's `NewFloorOf`
(the same floor) and `BeginNewFloor`; the walk step's `NewFloorPace` (the step itself); `StepNewFloor` after `StepPit`;
`StepFloorLeash` after `StepOpenLeash`; `NewFloorRefusesSpot` in `TryHordeSpot`; `NewFloorShelterGoal` in `PilotGoal`
before the pit's shelter, and before the walk to the opened gate while it is open (its out values in locals, so nothing it
computes leaks into the goal when it declines).

### 8.2 The pilots' habits

`NewFloorHabits.Of(cohort)` (the brief's habits; draws on dice of their own, `NewFloorPurpose` 4165, so nothing else a
run draws moves). The habit sits where the court's pilot shelters from the pit: after the Warden's mark and the hazard
marks (a slam is dodged first), before the kite.

| Cohort | The bell (Choir) | The ash (Observatory) |
|---|---|---|
| careful, standing | every toll: from the swing until the front has passed it, the nearest shelter it reaches before the front | leaves the ash at once; leaves the basin as a tide swells or rises toward it |
| first-card | 3 tolls in 4 (usually) | as careful |
| clumsy | half the tolls, and 0.5 s late | leaves the ash only after 1 s in it; never reads a swell |
| auto-farmer | never | never |

- **The shelter (Choir).** The pilot reads the swing a reaction after it begins (`PilotRealism.GlowReaction`, the pit's
  glow's, 0.25 s with typical hands) and the habit's lateness, never in a lapse. It walks to the shelter node it reaches
  soonest among those it reaches before the front: the lattice's nodes the hero stands on that lie 0.3 deep in one
  pillar's shadow, or 0.6 out of the hall (a chapel's door, the alcove, the passage), the walk by the hero's own field at
  its pace against the swing's seconds left and the front's run to the node (C1's race). None in reach, it fights on
  and takes the toll (counted: unreachable). In a shadow, or out of the hall by its wall, it holds still until the front
  has passed it; 1.5 units out of the hall (a chapel's floor) it plays on. No aim error is drawn for the shelter (the
  strips are lit; the reaction, the lapses and the habit's dice carry the human).
- **Leaving the ash (Observatory).** In the ash, after its reaction (and the clumsy pilot's second), to a unit past the
  line the tide on the floor stops at: straight north on its own terrace, or by the stairway nearest it when the line
  lies past the basin (the last minute's band). Before a rise (the swell's 2 s and the rise), out of the basin to the
  same point when it stands south of the line.
- On the walk to the opened gate after the Warden's fall the shelter comes first, before the walk to G (`PilotGoal`'s
  first branch; nothing without the lever): the rule still runs there, where on the court nothing stands to make the pit
  run. Read without it first, the careful pilot's bell deaths on the Choir were all on that walk (5 of 400 at C1's
  numbers); with it, none.

### 8.3 The probe

`NewFloorsResearch.TheNewFloorsProbe` (explicit; refuses a seed past 2000) plays `shipped` (the court) and each new floor
on the same seeds, every hero asked, every cohort, typical hands, the climb's four floors (or `FOUNDRY_FLOORS`), and
writes `new-floors-probe.md` (floor 1's length P10 / P50 / P90, the picks and the health share as the Warden walks out,
the Warden's fight and its falls, floor 1's deaths by the killing blow - the bell, the ash, the horde, a hall's wave, an
elite room's, the boss -, the climb's completion, the rule's readings, the targets against `shipped` with each P50's
seed noise - a bootstrap of 400 over the seeds - and a pooled row a variant) and `new-floors-probe.csv` (a row a run).
`OneNewFloorRunTraced` traces one seed (`NEW_TRACE_FLOOR`, `_HERO`, `_SEED`, `_COHORT`). The final read:

    FOUNDRY_SEEDS=200 FOUNDRY_FLOORS=4 FOUNDRY_REALISM=typical NEW_HEROES=all \
      dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~NewFloorsResearch.TheNewFloorsProbe"

Sweeps: `NEW_BELL` / `NEW_ASH` set every variant's start ("Field=value,..." or the short names: the bell's `period`,
`warning`, `speed`, `shadow`, `hero`, `enemy`, `boss`; the ash's `first`, `cycle`, `flood`, `rise`, `ebb`, `swell`,
`reach`, `band`, `last`, `drain`, `tick`, `slow`), `NEW_SWEEP` adds variants (`key:floor=choir,hero=0.08,...;...`, with
`rule=0` for the map alone and `leash=0`), `NEW_VARIANTS=none` and `NEW_SHIPPED=0` play only the sweep (the CSVs pair
by seed with an earlier `shipped`: the simulation is deterministic), `NEW_COHORTS`, `NEW_HEROES` (`vanguard,ilya` by
default; `nix`, or `all`: Nix's own runs play its Daggers whether or not the roster's lever is on, docs/63 19.3).

### 8.4 What the maps do before their rules

Every number in 8.4-8.6 is floor 1 (or the climb where named) on seeds 1-200, typical hands, Vanguard / Ilya, P50,
against `shipped` (the court) on the same seeds; "health" is the share of the maximum as the Warden walks out, in
points; "picks" the level's offers and the bonus ones then; a cell's seed noise (the bootstrap SD of its P50 over the
seeds) is 0-0.5 picks, 1-2.5 points of health (the clumsy cohort's up to 2.5) and 0.6-1.5 s of floor; a cohort's
climb-completion change over 200 seeds a hero moves by about 5 points either way on noise alone, 3.4 pooled over both
heroes (the clumsy cohort's, 37-67 % completing).

The map alone (`NewFloorRule` off: the layout's sites, the leash, no bell and no ash) already parts from the court:

| Variant | Picks | Health careful | standing | first-card | clumsy | Floor 1 cleared, clumsy | Clumsy climb (V / I / both) |
|---|---|---|---|---|---|---|---|
| the Choir's map | -2 to -1 | -5.5 / -5.3 | -15.1 / -11.6 | -7.4 / -10.3 | +6.2 / +7.9 | +24.0 / +14.0 | +16.0 / +11.5 / +13.8 |
| the Observatory's map | 0 | -6.6 / -4.6 | -15.1 / -12.9 | -7.2 / -11.5 | +3.9 / +7.6 | +25.5 / +19.0 | +20.0 / +18.0 / +19.0 |
| the Choir's map, no leash | -2 | -7.8 / -5.7 | -16.8 / -11.9 | -10.8 / -12.0 | +2.9 / +8.8 | +20.5 / +16.0 | - |
| the Observatory's map, no leash | 0 | -8.5 / -5.8 | -15.6 / -12.4 | -7.4 / -11.6 | +4.4 / +7.0 | +24.0 / +19.0 | - |

Why, read off the runs (the means a floor-1 run, every playing cohort): the halls fought in the Choir's chapels and on
the Observatory's terraces hurt more - the node waves take 0.32-0.43 of the hero's maximum against the court's 0.23-0.31:
no pit to draw a wave to and burn it (the standing pilot's way of fighting on the court), and less room to kite; no room
chest is opened on the Choir (the ring on the dais, 8.1) and 0.4 a floor on the Observatory against the court's 0.8-1.4,
a heal in two of them; the horde dies less on the Choir (570-585 kills against 590-670), so the hero reaches the
Warden a level or two under the court's. And the clumsy pilot, whom the court's pit burns as it walks back into the
glow, has no pit on these maps: it reaches the Warden healthier and clears floor 1 14-26 points more often. The leash
changes none of it beyond the noise (the rows without it). So the health target, against the court, is out of the
rules' reach for the standing cohort (-12 to -15 on the map alone) before any rule plays, and every rule only takes
health away.

### 8.5 The fit

The brief's order: the bell's warning at 2.0 s first (the lead's call on C1's R4), then the bell's warning, wave speed,
hero pay and period, and the ash's cycle, drain, slow and band, inside their sweeps, toward picks within 2 and health
within 5 points of the court, floor 1 inside 4:10-4:50, the clumsy cohort's climb within about 3 points, and the rule
felt. Floor 1 runs 4:16-4:41 (P50) in every variant read, both floors, every cohort and hero: the gate's 3:30 hold
sets it, so the length was never off and moved no choice.

**The bell.** C1's numbers (a toll every 12 s, a 1.5 s swing, the front at 12, the hero's pay 10 %) and the lead's 2.0 s:

| Variant | Picks | Health careful | standing | first-card | clumsy | Floor 1 cleared, clumsy | Clumsy climb (V / I / both) | Careful struck a floor | Bell deaths careful / clumsy (of 400) |
|---|---|---|---|---|---|---|---|---|---|
| C1 (1.5 s) | -2 | -7.8 / -10.6 | -16.2 / -16.3 | -27.5 / -34.6 | -17.5 / -25.8 | -13.5 / -19.5 | -10.5 / -24.0 / -17.3 | 2.23 | 5 / 80 |
| 2.0 s | -4 to -2 | -3.5 / -6.8 | -11.8 / -13.5 | -25.8 / -34.7 | -17.5 / -22.8 | -12.5 / -16.0 | -8.0 / -21.5 / -14.8 | 1.21 | 3 / 74 |

The 2.0 s swing halves the careful pilot's strikes and the tolls it cannot reach a shelter for (1.1-1.4 to 0.2-0.3 a
floor: the dais rim's trap closes, C1's R4 at 2.0 s leaves 4 cells past the race with the front), but the first-card and
clumsy pilots, who let a toll in four and one in two pass, pay as before: 25-35 points of health and 15 points of the
clumsy climb. Each lever from there, one at a time (2.0 s, the others at C1's; read before the exit walk's shelter of
8.2 was added, which moves the rows by a run or two):

| Variant | Picks | Health careful | standing | first-card | clumsy | Floor 1 cleared, clumsy | Careful struck a floor | Bell deaths careful / clumsy |
|---|---|---|---|---|---|---|---|---|
| warning 1.8 s | -3 to -2 | -7.3 / -9.9 | -13.0 / -13.1 | -26.0 / -36.3 | -16.4 / -22.8 | -11.5 / -19.5 | 1.90 | 2 / 98 |
| wave 9 u/s | -4 to -2 | -2.5 / -5.1 | -9.7 / -10.0 | -23.1 / -31.4 | -12.6 / -20.7 | -11.0 / -21.0 | 0.91 | 6 / 80 |
| wave 16 u/s | -2 | -6.8 / -10.6 | -15.5 / -14.4 | -29.2 / -32.1 | -17.8 / -23.6 | -15.0 / -24.0 | 2.31 | 10 / 95 |
| period 9 s | -4 to -2 | -4.7 / -7.3 | -10.2 / -12.6 | -32.1 / -35.2 | -20.7 / -29.0 | -29.0 / -37.5 | 1.85 | 6 / 118 |
| period 16 s | -3 to -2 | -4.6 / -6.6 | -13.9 / -12.6 | -20.0 / -26.7 | -15.0 / -16.1 | -5.5 / -7.5 | 0.75 | 9 / 58 |
| pay 6 % | -4 to -2 | -2.2 / -5.8 | -11.1 / -11.9 | -17.7 / -24.1 | -9.9 / -11.0 | +5.5 / +2.0 | 1.21 | 1 / 39 |
| pay 8 % | -4 to -2 | -3.3 / -6.5 | -11.3 / -12.9 | -21.8 / -29.4 | -12.3 / -17.8 | -4.0 / -7.0 | 1.21 | 2 / 69 |
| pay 12 % | -4 to -2 | -4.0 / -6.7 | -12.0 / -14.0 | -29.0 / -38.2 | -19.3 / -26.3 | -22.5 / -27.5 | 1.20 | 3 / 121 |

The pay and the period are the levers that reach the pilots who let tolls pass; the warning is best at its top; a slower
wave helps every cohort a little but holds the sheltered pilots longer (the standing pilot four picks under); a faster
one strikes more of all. So the period and the pay together, with the exit walk's shelter (8.2) - the careful pilot's
bell deaths were all on that walk - and the climb read for the clumsy cohort:

| Variant (2.0 s, 12 u/s) | Picks | Health careful | standing | first-card | clumsy | Floor 1 cleared, clumsy | Clumsy climb (V / I / both) | Careful struck a floor | Bell deaths careful / clumsy |
|---|---|---|---|---|---|---|---|---|---|
| 16 s, 6 % | -3 to -2 | -4.0 / -5.3 | -12.5 / -12.1 | -15.2 / -19.4 | -8.4 / -6.8 | +9.0 / +5.5 | +9.0 / +2.0 / +5.5 | 0.32 | 0 / 18 |
| **16 s, 7 %** | **-3 to -2** | **-4.3 / -5.6** | **-12.8 / -12.1** | **-16.2 / -21.7** | **-9.0 / -9.7** | **+5.5 / +4.5** | **+5.0 / 0.0 / +2.5** | **0.32** | **0 / 23** |
| 16 s, 8 % | -3 to -2 | -4.6 / -6.0 | -13.3 / -12.1 | -18.5 / -23.7 | -11.5 / -11.8 | +2.0 / +2.5 | +0.5 / -4.5 / -2.0 | 0.32 | 0 / 33 |
| 14 s, 6 % | -4 to -2 | -4.2 / -5.4 | -10.8 / -11.6 | -14.9 / -21.3 | -5.8 / -5.7 | +11.5 / +4.5 | +6.0 / -0.5 / +2.8 | 0.49 | 0 / 24 |
| 14 s, 7 % | -4 to -2 | -4.3 / -5.7 | -10.8 / -11.8 | -16.4 / -23.6 | -9.7 / -8.8 | +6.5 / +3.0 | +2.0 / -2.0 / 0.0 | 0.49 | 0 / 26 |

**The bell's fit: the swing 2.0 s, a toll every 16 s, the front 12 u/s, the hero's pay 7 %** (`BellRule`'s constants,
the enemies' 40 % and the boss's 5 % and the shadows' 1.5 kept). Between 6 % and 8 % at 16 s the clumsy climb crosses
the court's (+5.5 to -2.0 pooled) and 7 % sits inside "about 3" (+2.5; by hero +5.0 / 0.0, each inside a hero's noise);
14 s reads the same on the climb but holds the standing Vanguard four picks under, as the 12 s rows do, where 16 s holds
every cohort at -2 or -3 (the map alone's -1 or -2). The careful pilot is struck about once in three floors and dies to
the bell in none of 400 runs; the clumsy pilot dies to it in 23 (6 %).

**The ash.** O1's numbers first (a tide every 40 s from 0:40, 15 s up, a 2 s swell, the line 8 up the basin, the last
minute's band 4 into the terrace, the hero 6 % a second at 60 % pace), then each swept lever:

| Variant | Picks | Health careful | standing | first-card | clumsy | Floor 1 cleared, clumsy | Clumsy climb (V / I / both) | Ash deaths careful / clumsy (of 400) | T2 (the last minute's worst escape) |
|---|---|---|---|---|---|---|---|---|---|
| **O1's** | **0** | **-7.0 / -6.2** | **-15.6 / -15.1** | **-7.9 / -12.4** | **+2.6 / +5.7** | **+9.0 / +2.0** | **+9.0 / +2.0 / +5.5** | **7 / 36** | **45 %** |
| cycle 30 s | 0 | -7.2 / -7.3 | -16.1 / -15.2 | -8.8 / -12.1 | +2.8 / +5.4 | +7.5 / +1.0 | - | 25 / 46 | 45 % |
| cycle 35 s | 0 | -7.1 / -4.9 | -16.1 / -14.3 | -7.9 / -13.4 | +2.9 / +7.5 | +12.5 / +3.0 | +12.5 / 0.0 / +6.2 | 23 / 35 | 45 % |
| cycle 55 s | 0 | -6.8 / -5.0 | -14.9 / -13.5 | -8.8 / -13.8 | +3.7 / +5.9 | +16.5 / +10.5 | - | 5 / 21 | 45 % |
| drain 4 % | 0 | -7.0 / -5.6 | -14.7 / -14.9 | -7.9 / -11.5 | +2.8 / +6.0 | +12.5 / +6.0 | - | 4 / 21 | 30 % |
| drain 6.5 % | 0 | -7.3 / -6.3 | -15.6 / -15.1 | -8.5 / -12.6 | +2.6 / +5.3 | +8.5 / +1.5 | +9.0 / +1.0 / +5.0 | 8 / 41 | 48 % |
| drain 7.5 % | 0 | -7.3 / -6.3 | -15.7 / -15.1 | -8.5 / -13.2 | +2.6 / +5.3 | +8.0 / -1.5 | +9.0 / -2.0 / +3.5 | 7 / 46 | **56 %** |
| drain 9 % | 0 | -7.5 / -6.3 | -15.8 / -15.2 | -8.5 / -13.6 | +2.5 / +5.3 | +5.0 / -4.0 | +7.5 / -4.0 / +1.8 | 10 / 53 | **67 %** |
| slow 50 % | 0 | -7.0 / -6.2 | -15.6 / -15.1 | -8.5 / -12.7 | +2.6 / +5.3 | +8.0 / -3.0 | - | 5 / 40 | **53 %** |
| slow 75 % | 0 | -7.0 / -5.4 | -15.4 / -14.7 | -7.9 / -13.2 | +2.8 / +5.8 | +14.5 / +7.5 | - | 8 / 29 | 36 % |
| slow 75 %, drain 8 % | 0 | -7.0 / -5.8 | -15.6 / -14.9 | -7.9 / -13.2 | +2.6 / +5.8 | +11.5 / -0.5 | +13.0 / -2.0 / +5.5 | 10 / 44 | 48 % |
| slow 70 %, drain 7.5 % | 0 | -6.7 / -6.2 | -15.6 / -15.0 | -7.9 / -12.3 | +2.6 / +5.6 | +11.5 / +3.0 | +12.0 / -0.5 / +5.8 | 7 / 43 | 48 % |
| band 3 | 0 | -7.3 / -5.4 | -15.1 / -14.3 | -7.8 / -11.4 | +3.3 / +6.4 | +14.5 / +7.5 | - | 4 / 25 | under 45 % |
| band 6 | -1 to 0 | -7.6 / -8.4 | -16.3 / -16.5 | -9.1 / -14.3 | +1.9 / +4.9 | +8.0 / +1.5 | +11.5 / +1.5 / +6.5 | 11 / 46 | **50.3 %** |

(The cycle's, the drain's 4 % and 9 %, the slows alone and the bands were read before the exit walk's shelter; the ash's
exit deaths are a run or two.)

**The ash's fit: O1's numbers kept; the line stops.** The ash is met little: the route climbs out of the basin before the
first tide (the first hall at E is down in 14 s), so the careful pilot stands in it about a second a floor (3 s at its
P90) and loses 3-4 % of its health to it, almost all under the last minute's band in the Warden's fight, where it
finishes heroes the Warden has worn (the careful Vanguard 7 runs of 200). The clumsy climb sits at +5.5 pooled (+9.0 /
+2.0), 2.5 points past "about 3" and inside the pooled noise. The levers that would close it break O1's own validator
rule T2 - "it pushes; it does not kill": the last minute's worst walk out of the ash at most half the hero's health - the
drain past 6.7 % at the 60 % pace (7.5 %: +3.5 pooled, 56 %; 9 %: +1.8, 67 %), the band at 6 (50.3 %), the slow at
50 % (53 %); a lighter slow (70-75 % pace) with the drain T2 then allows (7.5-8 %) reads as O1's; the shorter cycles
put more of the last minute's tides on the gate's wait and the Warden's fight and cost the careful pilot more (23-25
deaths of 400; its floor-1 clears 10-16 points under the court's, O1's 2-5) than the clumsy one. So nothing is changed;
`AshTideRule`'s comments carry the reasons.

### 8.6 The final read against the targets

The fitted defaults in code (the bell 2.0 s / 16 s / 12 u/s / 7 %; the ash O1's), the climb's four floors, seeds 1-200,
every cohort, typical hands, the three heroes - Nix on its own runs, which play its Daggers with or without the roster's
lever (docs/63 19.3) - 9,000 climbs in 18 minutes (`Temp/m2/final` in the worktree, outside the repository):

    FOUNDRY_SEEDS=200 FOUNDRY_FLOORS=4 FOUNDRY_REALISM=typical NEW_HEROES=all \
      dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~NewFloorsResearch.TheNewFloorsProbe"

Each cell court / Choir / Observatory, P50 unless named (picks and health as the Warden walks out; the Warden's fights
it fell in, walk-out to fall; the climb's four floors cleared, of 200; floor 1's deaths whose killing blow was the bell
or the ash):

| Hero | Cohort | Floor 1 P50: court / Choir / Observatory | Picks at the Warden | Health at the Warden | Warden s | Climb completed (of 200) | Rule deaths on floor 1: Choir / Observatory |
|---|---|---|---|---|---|---|---|
| Vanguard | careful | 4:28 / 4:32 / 4:19 | 27 / 25 / 27 | 0.82 / 0.78 / 0.75 | 44.1 / 44.9 / 41.1 | 184 / 183 / 174 | 0 / 7 |
| Vanguard | standing | 4:24 / 4:29 / 4:18 | 28 / 25 / 27 | 0.83 / 0.70 / 0.67 | 40.1 / 42.6 / 39.0 | 174 / 144 / 139 | 2 / 3 |
| Vanguard | first-card | 4:27 / 4:30 / 4:19 | 27 / 25 / 27 | 0.73 / 0.57 / 0.65 | 44.1 / 43.1 / 41.4 | 155 / 131 / 137 | 8 / 4 |
| Vanguard | clumsy | 4:28 / 4:31 / 4:24 | 27 / 25 / 27 | 0.51 / 0.42 / 0.53 | 45.2 / 47.0 / 44.9 | 75 / 85 / 93 | 16 / 18 |
| Vanguard | auto-farmer | 4:09 / 4:12 / 4:05 | 28 / 25 / 27 | 0.50 / 0.18 / 0.42 | 32.3 / 31.2 / 27.7 | 5 / 1 / 3 | 41 / 2 |
| Ilya | careful | 4:28 / 4:32 / 4:20 | 27 / 24 / 27 | 0.91 / 0.85 / 0.85 | 44.1 / 45.1 / 42.0 | 199 / 195 / 194 | 0 / 0 |
| Ilya | standing | 4:22 / 4:25 / 4:18 | 27 / 24 / 27 | 0.93 / 0.81 / 0.78 | 38.2 / 39.7 / 37.7 | 191 / 178 / 176 | 0 / 1 |
| Ilya | first-card | 4:27 / 4:28 / 4:19 | 27 / 25 / 27 | 0.88 / 0.66 / 0.76 | 44.1 / 42.9 / 41.7 | 193 / 180 / 186 | 0 / 3 |
| Ilya | clumsy | 4:28 / 4:32 / 4:25 | 27 / 25 / 27 | 0.63 / 0.54 / 0.69 | 45.2 / 48.9 / 46.3 | 134 / 134 / 138 | 7 / 18 |
| Ilya | auto-farmer | 4:10 / 4:08 / 4:07 | 27 / 25 / 27 | 0.71 / 0.28 / 0.65 | 31.7 / 31.0 / 29.3 | 16 / 2 / 12 | 39 / 3 |
| Nix | careful | 4:33 / 4:33 / 4:24 | 27 / 25 / 27 | 0.73 / 0.70 / 0.66 | 49.2 / 49.5 / 46.2 | 156 / 158 / 155 | 0 / 6 |
| Nix | standing | 4:24 / 4:24 / 4:18 | 27 / 25 / 27 | 0.71 / 0.63 / 0.59 | 39.8 / 40.2 / 38.8 | 145 / 122 / 112 | 1 / 6 |
| Nix | first-card | 4:31 / 4:32 / 4:23 | 27 / 25 / 27 | 0.59 / 0.43 / 0.49 | 48.1 / 48.4 / 45.0 | 119 / 90 / 99 | 15 / 2 |
| Nix | clumsy | 4:34 / 4:41 / 4:37 | 27 / 25 / 27 | 0.46 / 0.34 / 0.45 | 52.5 / 57.4 / 59.3 | 40 / 49 / 66 | 18 / 30 |
| Nix | auto-farmer | 4:07 / 4:09 / 4:04 | 28 / 25 / 27 | 0.50 / 0.20 / 0.45 | 29.3 / 29.8 / 27.7 | 6 / 1 / 4 | 34 / 1 |

Floor 1's deaths by the killing blow (Vanguard / Ilya / Nix, of 200 each; bell or ash, horde, the halls' waves, the elite
rooms', the boss): the careful pilot on the Choir 0, 0, 0 to the bell (the court's floor kills it 11, 1, 32 in all,
the Choir 7, 5, 27); on the Observatory 7, 0, 6 to the ash, at the Warden's fight under the last minute's band. The
rules' readings a floor, careful / first-card / clumsy: the Choir tolls 13-16 times; the hero is struck 0.3-0.5 /
2.1-2.5 / 4.2-4.9 times (1-2 % / 11-13 % / 19-22 % of its maximum), shelters in a shadow 9.5-10.2 / 5.6-8 / 4-5.6 times;
it lets 0 / 3.4-4.1 / 6.4-7.8 tolls pass by its habit and finds no shelter in reach 0.1-0.3 times; the bell strikes
82-107 enemies a floor and fells 1-5 of them outright (the hero finishes the rest), and the Warden about once. The
Observatory's six tides (three of them the band's) hold the careful pilot in the ash 0.9-1.1 s a floor (3-4 s at P90,
3-4 % of its health), the clumsy one 1.8-3.0 s (6-9 s at P90, 7-12 %).

**Against the targets** (the playing cohorts, the three heroes; a P50's seed noise 0-0.5 picks, 1-3.3 points of health,
0.2-3.4 s of floor 1):

| Read | Target | The Choir | The Ashen Observatory |
|---|---|---|---|
| Floor 1, P50 | 4:10-4:50 | 4:24-4:41: **met** | 4:18-4:37: **met** |
| Picks at the Warden against the court's | within 2 | -2 (9 cells), -3 (Vanguard standing, Ilya careful and standing): **off by one** in 3 of 12 | -1 to 0: **met** |
| Health at the Warden against the court's | within 5 points | careful -2.4 to -5.5 (Ilya's just past); standing -8.8 to -12.7; first-card -16.0 to -21.7; clumsy -9.0 to -11.9: **off** but the careful (the map alone: standing -11.6 to -15.1, first-card -7.4 to -10.3) | careful -6.2 to -7.0; standing -12.8 to -15.6; first-card -7.9 to -12.4; clumsy -0.7 to +5.7: **off** - the standing and first-card pilots' the map's (8.4); the careful just past (the map's -4.6 to -6.6), the clumsy inside but Ilya's |
| The clumsy cohort's climb against the court's | within about 3 points | +5.0 / 0.0 / +4.5 (Vanguard, Ilya, Nix); +2.5 the first two pooled: **met** | +9.0 / +2.0 / +13.0; +5.5 the first two pooled: **off** by 2.5, inside the pooled noise (3.4); T2 bounds the levers (8.5) |
| The rule felt: the careful pilot takes some hits, dies to it rarely | - | struck 0.3-0.5 times a floor; 0 deaths of 600: **met** (lightly felt) | 0.9-1.1 s in the ash a floor, 3-4 % of its health; 13 deaths of 600: **met** |
| ...and the clumsy pilot dies to it more | - | 41 of 600: **met** | 66 of 600: **met** |

The climb's completion for the other cohorts, which the brief did not target, against the court's (Vanguard / Ilya /
Nix, points): the Choir careful -0.5 / -2.0 / +1.0, standing -15.0 / -6.5 / -11.5, first-card -12.0 / -6.5 / -14.5; the
Observatory careful -5.0 / -2.5 / -0.5, standing -17.5 / -7.5 / -16.5, first-card -9.0 / -3.5 / -10.0. Read against
docs/56's harm bar these floors would be hardenings for the standing and first-card players (the standing ones the
map's, 8.4), which M3's placement (floors 4 and 5, above the Gardens) will read on its own climb.

### 8.7 What is still off, and why

1. **Health at the Warden, standing and first-card.** The standing pilot meets the Warden 9-16 points under the court's
   on both floors, and the map alone does it (8.4): no pit to draw the halls' waves to, the chapels' and terraces' halls
   harder to kite, fewer chests. Every rule only takes health away, so no lever reaches it. The first-card pilot on the
   Choir is 16-22 points under: 7-10 the map's, the rest the bell's on a pilot that lets a toll in four pass; the pay at
   the sweep's bottom (6 %) gives 1-2 points back and the clumsy climb 3. Its health target is not met inside the sweeps.
2. **The Choir's picks, -2 to -3.** The map alone is -1 to -2 (the horde dies less round the chapels); the bell's
   standstills cost the rest. 16 s is the sweep's top; the target ("within 2") holds in 9 cells of 12 and misses by one
   for the Vanguard's standing pilot and Ilya's careful and standing ones.
3. **The Choir's room chest** lies on the dais (`ChestRule.SpotFor`'s ring) until M1's chest spot: no chest is opened on
   the Choir's floor 1, where the court opens 0.8-1.4 (a heal in two). It is part of 1; M1's spot gives it back.
4. **The ash is barely met.** The Observatory plays almost as its map alone (health within about 2 points of it; the
   clumsy climb +5.5 against the map's +19). The route leaves the basin before the first tide and the ash comes back
   only in the last minute's band, in the Warden's fight. The clumsy cohort's climb stays 2.5 points past "about 3"
   (inside its noise); closing it needs the drain or the band past O1's T2 (8.5).
5. **The clumsy cohort meets these floors kinder than the court.** On the maps alone it clears floor 1 14-26 points more
   often (no pit to walk back into); the bell takes that back to +2.5 on the climb by design of the fit, the ash to +5.5.
6. **The Choir's exit walk** - the walk to G after the Warden's fall - is under the bell, where the court's is quiet; the
   pilot shelters on it (8.2); about one of a floor's 16 tolls falls there.
7. Not measured: the scene's own autopilot on these floors (M1's); the bell's swing and its lit shadows read on a phone
   in 2.0 s; Nix in the sweeps and on the maps alone (the fit read the Vanguard and Ilya; Nix is in the final read).

### 8.8 The gate: nothing changes without the lever

Checked as section 5.6 did: docs/62 12.6's command (`FOUNDRY_SEEDS=200 FOUNDRY_LEVERS=0 FOUNDRY_COHORTS=1
FOUNDRY_REALISM=typical`, `FOUNDRY_PARALLEL=6`, `FOUNDRY_EDITOR` at an empty folder) on 2 floors and on 4, and P0a's
Outworks probe (`FOUNDRY_SEEDS=40 OUTWORKS_VARIANTS=p0a FOUNDRY_REALISM=typical FOUNDRY_FLOORS=4`), from a binary built at
`lead-integrate-39` (`22165312`) and one built at this step's code (`daade274`: the simulation, the exit walk's shelter,
the bell's fit and the ash's comments), each run from its own bin folder with a `FOUNDRY_OUT` of its own a job (the
worktree's ignored `Temp/m2`):

| Report | Before / after |
|---|---|
| 2 floors: `foundry-batch.csv` (1,096,948 bytes), `foundry-batch-floor2.csv` (137,739), `foundry-cohorts-floor2.csv` (533,288), `foundry-cohorts.md`, `foundry-gate.md` | byte-identical |
| 4 floors: the same five, `foundry-cohorts-floor3.csv` (501,424), `foundry-finale.csv` (361,145), `foundry-finale.md` | byte-identical |
| `foundry-batch.md`, 2 and 4 floors | identical but its date line and the batch table's `Wall s` column (wall-clock seconds), as docs/65 2.5 found |
| `outworks-p0a.csv` (111,946 bytes) and `outworks-p0a.md` | byte-identical |

15 of 17 files byte-identical, the other two differing only in time.

### 8.9 Tests and checks

- `NewFloorsSimulationTests` (8, CombatChecks and EditMode): without the lever floor 1 is the shipped floor object and the
  rules' lever sets alone change nothing a run plays; the new floor is floor 1 on its layout with floor 1's rooms and the
  shipped floors below; the Choir plays its rooms at its sites (E, D1, F, G), the bell tolls on the floor's clock, the
  fronts read once a toll, the hero pays at most `HeroShare` of its maximum a strike, the wave strikes the crowd and the
  leash retires the left-behind; the careful pilot shelters and the auto-farmer never; the habits by cohort; the
  Observatory drains a tick at a time and the careful pilot walks out of the ash; the floors below play the court without
  the rule; the same run every time (a clumsy Ilya with typical hands on each floor).
- The bell's tests follow its new numbers: `BellRuleTests` reads the fitted numbers inside their sweeps and the clock,
  the front and the strikes at C1's levers (a toll every 12 s after a 1.5 s swing, the front at 12), so their arithmetic
  stands; `ChoirOfGearsTests` pins R4 at the 2.0 s swing (the warning's walk 7.0, 224 hall cells past it; the race with
  the front 11.43, 4 past it - C1's 1.5 s, 370 and 68, read as a lever); `ChoirOfGearsDrawing`'s lever table keeps the
  warning's three steps (1.2, 1.5, 2.0). The ash's numbers are O1's, so `AshTideRuleTests` and `AshenObservatoryTests`
  are as they were. The drawing `docs/research/images/2026-12-06_choir_grid.png` stays C1's (its orange cells are the
  1.5 s swing's).
- `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: 1,476 passed, none failed (1,468 at `22165312`; 8 new,
  `NewFloorsSimulationTests`), at `daade274`'s code. `dotnet build
  Tools/UnityCompileCheck/UnityCompileCheck.csproj -p:UnityLibrary=E:/MobileGame/Library -p:NuGetAudit=false`: 0 errors,
  0 warnings. Two new `.meta` files, fresh random GUIDs, none duplicated.
- Parity: the simulation calls the rules' own bodies (`BellClock.Strikes` and `BellRule.Reach`, `BellRule.Pay`;
  `AshTide.InAsh`, `AshTideRule.TickDamage`, `AshTideRule.Pace`; `OpenMapNav.StepLeash`); it adds no arithmetic the scene
  must repeat, and rounds no float to an int. The pilots' habits are the simulation's (the scene's autopilot on these
  floors is M1's to build).

Unity's gates are the lead's (no Unity in the worktree). EditMode, the new class and those over what changed:

    pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "Cryptforge.Tests.NewFloorsSimulationTests;Cryptforge.Tests.BellRuleTests;Cryptforge.Tests.ChoirOfGearsTests;Cryptforge.Tests.AshTideRuleTests;Cryptforge.Tests.AshenObservatoryTests;Cryptforge.Tests.FloorSitesTests;Cryptforge.Tests.OpenMapSimulationTests;Cryptforge.Tests.FoundrySimulationTests;Cryptforge.Tests.FoundrySimulationSceneValueTests"

No PlayMode test reads anything this step changed (no scene script was touched).

### 8.10 Questions for the owner (for the lead to translate)

1. **The standing player on these floors.** The new floors' halls (the chapels, the terraces) hurt the player who
   fights where it stands 9-16 points more than the court's halls, which the pit's lure helps. Accept it as the floors'
   character, or give the halls more room (a wider chapel, a pillar fewer) when M3 places them?
2. **The bell for the player who ignores it.** At 7 % a toll every 16 s the careful player is struck about once in three
   floors; a player who lets a toll in four pass meets the Warden 9-11 points of health lower than the careful one, one
   who lets half pass dies to it in 6 runs of 100. Is that the bell's bite the owner wants, or should a missed toll cost
   less (6 %) and the floor be a little kinder still?
3. **The ash is mostly a last-minute threat.** As drawn, the route climbs out of the basin before the first tide; the ash
   matters only in the last minute's band and the Warden's fight. Should the ash reach the route (a first hall later in
   the basin, a higher line, or a tide over the whole basin from 0:20), at the cost of O1's bounds (T1's dry first hall,
   T2's "it pushes, it does not kill") - or stay a backdrop?
4. **The Choir's room chest.** Where on the Choir should a room's chest stand (M1 adds the spot)? The fit read the floor
   without any chest; a reachable one heals the hero about a chest a floor more.

## 9. M1 as built (2026-12-06)

Step M1 on `lead-integrate-39` (`22165312`: M0, C1 and O1 merged): the two new floors playable in the scene as greyboxes
behind `development/new-floor.txt`, with M0's four open items closed. Without the file nothing changes (8.5). No scene,
prefab, asset or setting changed; the simulation's files are untouched (M2's, in parallel) - the chest spot reaches the
simulation through `ChestRule.SpotFor`, the one body it already calls, so no `DescentSimulation.*` edit was needed.

### 9.1 Turning it on on the phone

A development APK (docs/23's runbook), then:

    adb shell "mkdir -p /sdcard/Android/data/com.cryptforge.prototype/files/development"
    adb shell "echo choir > /sdcard/Android/data/com.cryptforge.prototype/files/development/new-floor.txt"

`choir` plays the Choir of Gears, `observatory` the Ashen Observatory, either case; any other text means the Choir; an
empty file is no new floor. To switch: the same line with the other word. To take it away:
`adb shell rm /sdcard/Android/data/com.cryptforge.prototype/files/development/new-floor.txt`. It is read as a run begins;
a release build ignores it (`DevelopmentSwitchTests`). It takes precedence over `open-map.txt` and `outworks.txt` (the
phone's `open-map.txt` with `A` may stay: with `new-floor.txt` there the open map does not play). The map choice still
opens: the Foundry plays floor 1 on the new floor, a deeper map plays as shipped.

What the owner sees: floor 1 begins at E on the new map (the court hidden), the first hall fought there; halls 2 and 3
wait at D1 and D2 (marked as the court's districts are; the hero walks to them), the Forge at F, the Captain's post and its
copy at D3 and D4, then the gate's hold and the Warden out of G; the gate is left from G's landing, the checkpoint opens, and floor 2
is the court as shipped (the hero at the court's entry). On the Choir the bell swings every 12 s of the floor's clock: the
dais glows and a ring swells round it for 1.5 s, then a bright ring runs out to the walls, broken in the pillars' indigo
shadows; caught in the open the hero loses a tenth of its health (an ember ring flashes under it), in a shadow nothing (an
indigo ring). On the Observatory the basin is dry for 40 s, then the ash rises over it (a pale band) to the dashed line,
holds and ebbs, every 40 s; in the ash the hero walks at 60 % and loses 6 % a second; the ash's edge swells along the
basin's south wall 2 s before a rise; in the floor's last minute (from 2:30, the gate opening at 3:30) the line turns
ember on the middle terrace's southern band and the tide reaches it. No jump on either floor.

### 9.2 The lead's calls (2026-12-06), as built

| Call | As built |
|---|---|
| The switch: `development/new-floor.txt`, `choir` or `observatory`, any case; other text the Choir; empty or missing nothing; Editor and development builds, the foundry; a release build ignores it | `DevelopmentStart.NewFloorSwitch`, `NewFloorStart.KeyFromSwitch` (pure) |
| Floor 1 of the foundry plays the map: its sites (`OpenMapSites`), hall route, Forge, elite and gate, the Warden as stand-in, the floor's rule; floors 2+ as shipped | `EncounterController.DecideNewFloor`: the map built, `ArenaView.ShowOpenMap(map, sites)`, the hero at E; the rooms are floor 1's as the foundry plays them (`FoundryRooms`), placed through M0's seams |
| It wins over `open-map.txt` and `outworks.txt` | `DecideOpenMap` and `DecideOutworks` play neither on such a run; `OpenMapKeyFor` gives null |
| No jump on these floors | No `HeroJump`, no pad, no ready cue |
| The Choir: the bell's clock starts at the floor's start; chapels, the gate's alcove and the entry passage outside the wave; the boss takes 5 %; BellRule's defaults | `BellService`: a `BellClock` on `BellLevers`' defaults stepped by the floor clock's advance (the horde's: frozen through a choice, the forge, the boss's reveal) from the floor's first frame; `BellRule.Reach`'s `Outside` beyond the octagon; `BossShare` for `EncounterController.GateBoss` |
| The Observatory: 42 wide as O1 built; the caller passes the floor's clock and length (the gate's opening); AshTideRule's defaults | `AshTideService`: `AshTide(new AshTideLevers(), 8, 19)` read on `FloorClockSeconds` and `NewFloorStart.FloorLength(GateNotBeforeSeconds)` - floor 1's 210 s |

### 9.3 What is built

| Piece | As built | Where |
|---|---|---|
| The switch and the maps | `NewFloorStart` (pure): the key, the layout (`ChoirOfGearsLayout`, `AshenObservatoryLayout`), the hazard (`FloorHazard.Bell`, `FloorHazard.AshTide`, new kinds), the sites, the floor's length | `Scripts/Art/NewFloorStart.cs`, `IFloorSites.cs` |
| The run | `DecideNewFloor` before the open map and the Outworks; `IsOnNewFloor` while the map is the floor in play; `LeaveNewFloor` in `DescendToNextFloor` (the horde released first): `ArenaView.HideOpenMap`, the hero at the court's `Entry` (the simulation's `EnterFloorMap`: a floor on another map starts at its entry), `NewFloorLeft` for the walk and the camera (`CombatSetup.OnNewFloorLeft`); a test hook `SkipFloorClock` | `EncounterController.NewFloor.cs` |
| The greybox | `OpenMapGreybox`/`OpenMapView` as built for the open map: the Choir one level (its walls, dais and pillars as blocks), the Observatory three levels and six stairways; the court hidden, and shown again on floor 2 (B4b's `HideOpenMap`). New marks: a district (D) its 1.6 reach's ring round a smaller one, the Forge (F) an anvil in that ring, the gate (G) a portcullis in its 1.3 hold ring, an altar (Y) its 1.2 ring round a diamond; E and H as B4a drew them; the D, F and G labels at 0.12 (the others 0.08), each kind its own colour | `OpenMapGreybox.PlanMarkers`, `OpenMapView.Label` |
| (1) The room chest's spot | `IFloorSites.ChestSpot(roomIndex, out x, out y)`, asked first by `ChestRule.SpotFor` (the scene's `ChestSpawner` and the simulation's one body): the court answers false and keeps ChestRule's ring to the bit; `OpenMapSites` stands ChestRule's ring round the map's middle where a spawn's margin of floor stands, else carries each turn outward along its own direction a tenth of a unit at a time (`OpenMapSites.ChestRing`, never inlined, built once with the sites). The Observatory's and M0's test hall's rings stand where they stood, to the bit; the Choir's four come off the bell's dais at (6.2, 28), (0, 36.7), (-6.2, 28) and (0, 24.3), between the dais's rim and the pillars. A turn with no floor within 20 units (a test's corridor) keeps ChestRule's ring | `IFloorSites`, `FoundryMap`, `OpenMapSites`, `ChestRule` |
| (2) The altars rebuilt | `AltarService` builds its field on the floor in play's sites and again, fresh, when they change (`FieldRebuilt`): floor 1's Y1/Y2, floor 2's court pair; `AltarView` draws the sigils again, lifted by the open map's ground on a new floor (the Observatory's north terrace) and by the court's ramp on the court. They hold only while an open map carries the court's sites (docs/65's open phase, `ArenaView.HoldsCourtSites`) | `AltarService`, `AltarView`, `ArenaView` |
| (3) The leash | Every floor played on an open map leashes its horde by that map's walk (`OpenMapRun.LeashNav`: the map's `OpenMapNav`, null on the court and a hall): on a new floor `TickNewFloor` runs B4a's `StepLeashes` each frame the horde walks (not behind a choice or the forge's freeze) - beyond 20 units of walk, or cut off, for 2 s in which it came no nearer, a horde enemy leaves unpaid and the director fills its place; one still closing is never taken | `EncounterController.NewFloor.cs`, `.OpenMap.cs`, `OpenMapRun` |
| (4) The hazard's service | Each rule's service runs only while the floor in play's sites name its hazard (`BellService.Rings`, `AshTideService.Floods`), as the pit's does (`PitEruptionService.Erupts`, unchanged): the bell or the ash on floor 1, the court's pit from floor 2 | `BellService`, `AshTideService`, `PitEruptionService` |
| The bell | Each frame the floor's clock ran: the clock stepped by its advance (in steps of at most 0.5 s), each walker tracked (the hero; each wave and horde place with its body - a new body, or one stood up again from the pool, starts at the toll now ringing, so a running wave does not read it), and while a wave runs each walker read once by `BellClock.Strikes`; a struck hero pays `BellRule.Pay(max, 0.1)` (`IsTollingHero` names the killer), a struck enemy 0.4 of its own, the gate's boss 0.05; each toll's account closed as its wave ends (`Tolled`) | `Scripts/Core/BellService.cs` |
| The bell's view | The eight shadows drawn always on the bell's floor (each from where the ray leaves its pillar to the octagon's wall, a subtle indigo); the warning: the dais glows, brightening and beating to the toll, and a ring swells round it from 5.9 to 7.3; the wave: a ring at the front's distance in 144 segments, each shown only where its middle is on the hall's floor, inside the octagon and out of every shadow, fading toward the walls; a ring flashing out under the hero, ember struck, indigo spared (0.55 s). Built once; a frame sets colours and scales and, while a wave runs, its vertices in place | `Scripts/UI/BellView.cs`, `UI/Arena/FloorRuleShapes.cs` |
| The ash | Each frame the floor's clock ran: the tide read (`AshTide.Read`), the hero in its ash (`AshTide.InAsh`) stepping its `AshExposure` and paying `AshTide.HeroTickDamage` a tick (`IsDrainingHero` names the killer); the walk's step through `AshTide.HeroPace` (`HeroMovementInput.FloorPace`: the frame's seconds times the stamina's factor, as the stamina's slow reaches the walk; null on every other floor); each tide's account closed as it leaves the floor (`TideEnded`). Enemies unhurt and unslowed (O1's proposal) | `Scripts/Core/AshTideService.cs`, `HeroMovementInput` |
| The ash's view | The ash: a pale band over every walkable cell from the basin's south wall to the front, at its ground's height - the middle terrace's southern band and stairways too in the last minute; the next tide's stop (`StopY`) dashed across the hall, pale for a tide's line (y 16), ember for the band's (y 23), the band's stretch tinted ember while that tide is to come; the warning: a strip swelling along the basin's south wall and the line beating. Built once; a frame sets colours and scales and, while the front moves, the ash's vertices | `Scripts/UI/AshTideView.cs` |
| Telemetry | `run_start` carries `new_floor` (the key); `bell_toll` (toll, floor_clock, hero `struck`/`sheltered`/`outside`/`none`, enemies_struck, enemies_killed, the hero's health); `ash_tide` (tide, start, band, hero_seconds, damage, floor_clock, the hero's health); run_end's `killed_by` names `bell_toll` or `ash_tide` when a rule fells the hero | `RunTelemetry`, `RunTelemetryContext.NewFloor`, `RunTelemetryBridge.WatchFloorRules`, `CombatSetup` |

**Every new number** (named constants): `BellView.WaveSegments` 144, `WaveWidth` 0.45, `FlashSeconds` 0.55, `StripSteps`
10, sorting orders -15 (the shadows, the dais's glow, the ash) and -14 (the rings, the lines, the flash); `AshTideView.DashLength`
0.7, `DashGap` 0.45, `DashWidth` 0.14; `BellService.MaxStepSeconds` 0.5; `OpenMapSites.ChestTenths` 18, `ChestStepLimit` 200.
Every rule number is BellRule's and AshTideRule's default.

### 9.4 Choices where the brief left room (each the lead's to overturn)

- *The hero after the new floor* stands at the court's entry (the origin), as the simulation's descent onto another map
  stands it (`EnterFloorMap`), not at the court's gate; floor 2 then plays as shipped.
- *The bell's clock is the floor's*: it steps by the floor clock's advance, so it freezes with the horde (a choice, the
  forge, the boss's reveal), and a skip of the floor's clock (the test hook) rings the tolls it passes without reading
  anyone. It stops when the horde goes (the boss's fall): the walk out of the gate is quiet. The same holds for the ash.
- *The ash's drain runs on the frame's seconds* on frames the floor's clock ran (a skipped clock pays nothing); its slow
  scales the walk's step, the dash's travel untouched.
- *The chest's rule rather than a marker*: no layout changed (C1's and O1's grids and checksums stand).
- *Enemies struck by the bell show their own hit feedback*; only the hero's flash is new.
- *Both rule services are added on any new-floor run*, each inert off its floor.
- *Not supported*: the development autopilot on these floors (it routes by the court's sites), `gate-arrival.txt` (ignored
  on such a run), a new floor deeper than floor 1 (M3).

### 9.5 The gate: nothing changes without the file

Checked as docs/65 2.5 did: docs/62 12.6's command (`FOUNDRY_SEEDS=200 FOUNDRY_LEVERS=0 FOUNDRY_COHORTS=1
FOUNDRY_REALISM=typical`, `FOUNDRY_PARALLEL=6`, `FOUNDRY_EDITOR` at an empty folder,
`FullyQualifiedName~FoundryBatchReport.TheFoundryFloorOverASeedBatch`) on 2 floors and on 4, and P0a's Outworks probe
(`FOUNDRY_SEEDS=40 OUTWORKS_VARIANTS=p0a FOUNDRY_REALISM=typical FOUNDRY_FLOORS=4`, `OutworksResearch.TheOutworksProbe`),
from a binary built at `lead-integrate-39` (`22165312`) and one built at this step's code (`41adddb6`, whose sources the
tip keeps), each run from its own bin folder with a `FOUNDRY_OUT` of its own a job (the worktree's ignored `Temp/m1`):

| Report | Before / after |
|---|---|
| 2 floors: `foundry-batch.csv` (1,096,948 bytes), `foundry-batch-floor2.csv` (137,739), `foundry-cohorts-floor2.csv` (533,288), `foundry-cohorts.md`, `foundry-gate.md` | byte-identical |
| 4 floors: the same five, `foundry-cohorts-floor3.csv` (501,424), `foundry-finale.csv` (361,145), `foundry-finale.md` | byte-identical |
| `foundry-batch.md`, 2 and 4 floors | identical but its date line and the batch table's `Wall s` column (wall-clock seconds), as docs/65 2.5 found |
| `outworks-p0a.csv` (111,946 bytes) and `outworks-p0a.md` | byte-identical |

15 of 17 files byte-identical, the other two differing only in time (on 4 floors the two date lines fell in the same
minute: only `Wall s` differs). The sizes are not M0's (5.6): the base moved under both sides alike (the weapon roster
shipped as the default, `be98f7a4`). The 2-floor run's first filter took the whole report class and so also ran its
Daggers' sweep once a side: `daggers-role.csv` (103,177 bytes) byte-identical too, its `.md` but its date line.

### 9.6 Tests and checks

CombatChecks and EditMode: `NewFloorTests` (18: the switch's word, every case; each floor's map, sites, hazard
and length; the court's and a hall's chest on ChestRule's ring to the bit; an open map's ring on floor kept to the bit
through ChestRule on both framings; the Choir's chest off the dais, on the floor, the first tenth out, a corridor's turn
left to the ring; the bell's test spots - the open lane struck once, the shadow passed once - and the Observatory's in and
out of the ash; the leash on every open map and nowhere else; an enemy left behind leaving and one closing staying),
`OpenMapGreyboxTests.TheNewFloorsGreyboxesDrawEveryCellAndMarkEverySite` (2: the painter's order over every walkable cell,
the blocks, the six stairways, a mark and a label for every site), `RunTelemetryTests` (2: `new_floor` on run_start;
`bell_toll` and `ash_tide`). EditMode only: `DevelopmentSwitchTests` (the file read, and ignored by a release build; its
word). PlayMode: `NewFloorsFlowTests` (8): the switch starts the Choir at E over `open-map.txt` and `outworks.txt` with
the greybox, every site marked, the court hidden, the bell running, the altars at Y, the pit idle and run_start's key; the
bell's toll strikes the hero in the open lane once for a tenth (the warning's glow and ring, the wave, the ember flash)
and spares it in a shadow (the indigo flash), both logged; the Observatory starts on its three levels and six stairways,
the tide holds the basin and the hero there walks at 60 % and pays the drain's ticks, on the dry terrace neither, the ebb
logged; a floor 1 run on each map reaches the Warden out of G (the halls at D1 on, the Forge at F, the gate's hold moved
on by the test hook), its gate opens at G's landing, and descending shows the court again with its altars and pit, the
hero at its entry; without the file nothing changes; a frame on each floor allocates nothing (the bell's frame, its
warning and its wave, the tide's frame, the ash, the walk's pace, the leash).

`dotnet build Tools/UnityCompileCheck/UnityCompileCheck.csproj -p:UnityLibrary=E:/MobileGame/Library -p:NuGetAudit=false`:
0 errors, 0 warnings. `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: 1,490 passed, none failed (1,468 at
`22165312`; 22 new: `NewFloorTests` 18, `OpenMapGreyboxTests` 2, `RunTelemetryTests` 2). No GUID duplicated (ten new `.meta`
files, fresh random GUIDs).

Unity's gates for the lead (no Unity in the worktree), the new classes and those over what changed beside them, then the
suites as usual:

    pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "NewFloorTests;OpenMapGreyboxTests;DevelopmentSwitchTests;RunTelemetryTests;FloorSitesTests;FloorSitesSceneTests;ChestRuleTests;OpenMapRunTests;ChoirOfGearsTests;BellRuleTests;AshenObservatoryTests;AshTideRuleTests;OpenMapTests;OpenMapLayoutTests;AltarFieldTests;PitEruptionRuleTests;FoundrySimulationTests;OpenMapSimulationTests"
    pwsh -File Tools/Run-UnityTests.ps1 -Platform PlayMode -SkipApk -Filter "NewFloorsFlowTests;OpenMapFlowTests;OpenMapObjectivesFlowTests;OutworksFlowTests;OutworksJumpFlowTests;AltarFlowTests;PitEruptionFlowTests;ChestPresentationTests;FoundryRoomsFlowTests;RoomSiteFlowTests;GateBossFlowTests;GateHoldFlowTests;FoundryDescentFlowTests;ExitSealPresentationTests;LabelAllocationTests;DensityProofParityTests;FoundryActorDepthTests;ArenaViewTests;ArenaWalkTests;MapChoiceFlowTests;HordeFlowTests;TelemetryFlowTests;CombatSceneTests"

**Risks.** *Not run here*: every Unity test above - the PlayMode flows were written against the code, not watched, so a
first run may need small fixes (a flow's frame counts, the boss's reveal's wait). *Not measured*: the frame on the S23
(the greybox a few thousand vertices a map; the ash's cells moved only while the front moves; the wave's 144 segments only
while it runs), the build's cost at the run's start. *Not shaped*: the rules' numbers are BellRule's and AshTideRule's
defaults, which M2 is fitting; the views are greybox, not the drawings' art.

## 10. The painted stone as built (2026-12-12)

The two floors' ground, walls and capping stones, painted by the owner's ChatGPT to the lead's brief and accepted in one round
(`ArtDirection/2026-12-12/new-floor-surfaces-01`, untracked: `TASK.md`, its `check.py`, `REPORT.md`). Both halls are enclosed,
so there is no backdrop plate: past the walls is ink.

- **The textures.** `Art/Environment/Halls`, six, tiling, ASTC 6x6: paving (8 x 8 units, 1024), masonry (4 x 4, five courses
  of 0.8, a terrace's step; 512) and coping (4 x 1, a metal rail along its edge; 1024 x 256). `PlatformMaterialSet.HallFor`
  gives a floor's three by `NewFloorStart`'s key; a floor without all three keeps the greybox, as docs/65's open maps do.
- **The plan.** `HallSurface` (`Scripts/Art`, pure, in CombatChecks) draws the map's cells in `OpenMapGreybox`'s place: north
  walls three courses high where only stone lies behind, every other wall and block no higher than 0.2 over the ground behind
  it (the greybox's own rule, so nobody is hidden), a capped rail along every edge of the floor, the Choir's slanted walls cut
  straight across their stairs of cells. No rule, cell or number of the walk changed; a slant's cell stays solid, so the hero
  stops up to half a cell before it.
- **The view.** `OpenMapView` holds seven meshes of one material each for the whole hall. The ground lies under the bell's
  strips and the ash; the walls and blocks over them (`StoneWallOrder`). Of the greybox only the Forge's and the gate's marks
  stay, until those objects are painted; its letters are gone.
- **Checks.** `HallSurfaceTests` (no stone over any walkable cell's centre, the walls' heights, the slants), `FloorThemeTests`,
  `NewFloorsFlowTests`. Stills: `Run-NewFloorBossProof.ps1 -Boss ChoirHall | ObservatoryHall`.
- **Open.** The objects (the bell, the pillars, the dome, the telescopes, the forges, the gates, two floor inlays) are briefed
  in `ArtDirection/2026-12-12/new-floor-props-01/TASK.md`; until then the dais, the pillars and the dome are plain blocks. Not
  seen on a phone.

## 11. The objects as built (2026-12-12)

What stands on the two floors, modelled in Blender by the owner's ChatGPT to the lead's brief and accepted in one round (17
pictures; `ArtDirection/2026-12-12/new-floor-props-01`, untracked: `TASK.md`, `REPORT.md`). One was changed: the delivered
pillar, a small dark box on a wide tray, read as an open chest in play, so the lead gave it a pillar's proportions and a pale
stone top in the same script (`new-floor-props-02`; the script also at `Tools/ArtReview/BuildBlenderFloorProps.py`).

- **The layout.** `HallProps` (`Scripts/Art`, pure): the bell, eight pillars, the forge and the gate on the Choir; the dome, two
  telescopes, two armillaries and the hearth on the Observatory, each on the solid cells the map already has for it. Under
  them `HallSurface` draws floor, not a block. No cell or rule changed.
- **The pictures.** `Art/Environment/Halls/Props`, packed by `Tools/ArtReview/PackHallProps.py`: 128 texels a unit, ASTC 6x6,
  about 4.1 MiB on Android; a `HallPropSet` a floor. The bell is one still picture and five windows of its swing.
- **The view.** `HallPropsView`: each object sorts as an actor does, by its footprint's centre on the actors' order, so whoever
  stands south of it is drawn over it and whoever stands north behind it. The brief's height rule keeps the helmet of
  anybody behind one in sight; an object the hero stands behind also thins.
- **The bell swings.** `BellSwing`: through the toll's warning (or Nine's breath) it rocks wider and wider, meets the toll at
  its full swing and dies away in about three seconds. It reads the clock and changes nothing of it.
- **The doors.** The Choir's gate and the dome's door stand shut until the floor's way out opens.
- **The inlays.** Two brass rings round the bell; a silver star chart on the Observatory's middle terrace.
- **The mute** on the pillar Nine hushes (docs/71 N2) stands on the painted pillar's top.
- **Checks.** `HallPropsTests`, `FloorThemeTests`, `NewFloorsFlowTests`. Nothing of the greybox is left on these two floors.
- **Open.** Not seen on a phone. An enemy behind an object shows its head alone and the object does not thin for it. The
  altars are still the rings every floor has.
