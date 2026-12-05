# 65 - The Foundry's open map: the P0b engineering plan and the path to the first release (2026-12-05)

**SHELVED 2026-12-06 by the owner.** After playing the greybox's plan the owner asked whether the map would be 3D like
Megabonk; it will not (the game keeps its fixed, angled portrait camera, section 2), and the owner shelved the open map:
"rafa kaldıralım ama tamamen bitmesin, ayrı bir dosyada dursun". Nothing is removed. Everything built here (B0-B6b)
stays on main behind `development/open-map.txt` and `FoundryLevers.OpenFloor`, both off; without them the game and the
default batch are as shipped (each step's byte-identical gate). The tag `shelf/open-map-2026-12-06` marks the last
commit with the open map live (main 860578f9). To pick it up again: section 7.6's open question (the Bell route's
danger) first, then B7-B10. The next work is the characters and the other maps.

A plan only when written; steps B0 (the seam), B1-B2 (the open map and its layouts), B3 (the objectives' rules), B4a
(the first playable greybox), B4b (the objectives, the Bell and the swap in the scene), B5 (the simulation and its
first probe), B6 (the lead's three calls and the exploration's fit) and B6b (the owner's five answers: the Captain's
post between the Forge and the Warden, the refit) have since been built, and sections 3.7, 4.4, 5.1, 2.5, 2.6, 7.4, 7.5
and 7.6 record them as built, with their checks. It turns the owner's direction of 2026-12-05
(the hand-built maps become each floor's boss room; a Megabonk-style open map below each floor; a double-tap jump there
and none in the dungeon) and the design foundations ChatGPT wrote with the owner
(`docs/research/2026-12-05_acik_harita_tasarim_temelleri_TR.md`, answers 1B 2B 3B 4A 5B 6A 7B 8B; "the design" below)
into engineering work, checked against the code on `08c0fed0`.

Read with: docs/62 (the proposal; section 12 is P0a as built and measured), docs/56 (the ship rule; the next fresh
block starts at seed 32001), docs/53 (the map choice), docs/57 section 13.8 (the clumsy cohort's 60 % ceiling).

Conventions: code paths are under `Assets/_Project/` (`Scripts/...`, `Tests/...`, `Data/...`). "Estimate" marks a number
that is reasoned, not measured. A separate agent is building the double-tap jump into P0a; this plan does not plan that
step and assumes its result: a pure jump body shared by the scene and the simulation (section 3.6 says what P0b needs
from it).

## 0. The short version

- **The design's numbers are a good first setting, but five of its assumptions do not hold in the code**
  (section 1): the jump "passes enemy bodies and contact damage" where enemies neither block nor touch; the horde
  "follows" a hero it cannot catch (every enemy walks 0.9-3.0 units a second against the hero's 3.5); the key's early
  exit now leads straight to the boss, 15 levels short; the four anvils pay cards, which the level at the boss does not
  count; and the "living" boss rooms are three new hazard systems with a balance confirmation each.
- **The map is small enough to be cheap.** 36 x 84 floor units is 3,024 unit cells, about 1,750 of them walkable in a
  two-loop layout: the same ground as today's court (about 1,750), re-shaped to 4 screens across and 3 up. A greybox is
  about 20,000 vertices against the court's 161-172,000.
- **One scene, two map roots, a swap at the stair.** No scene load. The floor geometry becomes an interface
  (`IFloorMap`); `FoundryMap` implements it unchanged, and the default batch stays byte-identical.
- **Navigation: one integer distance field toward the hero on the cell grid**, rebuilt when the hero changes cell (at
  most 3.5 times a second; estimate 0.1-0.5 ms on the S23), with one static field per objective. The same pure body
  runs in the simulation. It also gives the spawn ring by path distance, the leash and the layout validator.
- **Boss rooms in the first release: as tuned today.** The "living" court is staged after the floor's parity is
  confirmed, the Warden first.
- **Estimate:** P0b about **30 agent-days** (about 15 working days with three agents and the lead's Unity gate), P1 to
  the first release about **30** more. One confirmation block (32001-35200) for P0b, one for the tiers' re-read.
- **Eight questions for the owner** (section 9.2). The first two decide what P0b builds.
- **B5's first probe** (section 7.4, seeds 1-200, nothing tuned): the open floor as built is a weaker, healthier and
  shorter floor 1 than today's - 5-10 picks short at the Warden but at full health (the Forge's Mend now comes right
  before it), floor 1 3:03-3:59 against 4:10-4:50, the clumsy cohort 22 points kinder over the climb - and standing to
  farm out-earns every objective. The horde's share alone cannot fit both the key's route and the Bell's: three design
  questions come before B6's levers.

## 1. What the design asks versus what the code has

### 1.1 What holds

| The design says | The code |
|---|---|
| The camera shows 9 units across and 25-30 up | `_visibleWidth: 9` (`Scenes/Gameplay/Gameplay.unity:222`); the floor is drawn at half height (`Scripts/UI/Arena/FoundrySurface.cs:12-16`, `Scripts/Combat/ArenaFloor.cs:10-12`) |
| The hero walks 3.5 units a second on all three floors | `_speed: 2.5` (`Gameplay.unity:522`) times `FoundryPace = 1.4f` (`Scripts/UI/HeroMovementInput.cs:29`, applied at `:80`); the simulation the same (`Tests/Support/DescentSimulation.Foundry.cs:36`, `:1526`) |
| Lifting the finger stops the hero; a touch anywhere off the buttons is the stick | `HeroMovementInput.ReadDrag` (`:159-218`); the movement budget is off (`Scripts/Combat/HeroStamina.cs:23`, `CurrentRulesEnabled => false`), so 3.5 is the speed at every moment |
| 40 active enemies at most | `HordeRule.SceneCap = 40` (`Scripts/Combat/HordeDirector.cs:60`); the S23's density probe held 10-40 at 59.9 fps, p95 16.7 ms (the comment at `:55-58`, docs/21) |
| The horde walks in from 7-12 units | `FoundryMap.HordeSpotNear/Far` (`Scripts/Art/FoundryMap.cs:191`) |
| The boss fight lasts 55-85 s with its checkpoint | the Warden's designed band is 45-65 s (`Scripts/Combat/WardenRule.cs:17-25`); P50 38-51 s in docs/62 section 12.4 |
| The anvil: ring 2.2, 5 s, half-rate drain; the stair by the key or the Bell | built in P0a (`Scripts/Combat/OutworksRule.cs:26-28`, `:451`) |

### 1.2 Where they part

Each row: what the design assumes, what the code has, the consequence, and my recommendation.

| # | The design (its section) | The code | Consequence | Recommendation |
|---|---|---|---|---|
| 1 | The jump passes **ordinary enemies' bodies and contact damage** only while airborne (B, answer 5B); "with the same jump you get behind ordinary enemies" | Nothing blocks the hero but the map's edge: `HeroMotion.Move` (`Scripts/Combat/HeroMotion.cs:35-72`). Enemies keep a spacing among themselves only (`Scripts/Combat/PackMotion.cs:446-480`). There is no contact damage: an enemy stops 0.1 inside its weapon's reach (`PackMotion.cs:27`, `:219`, `:244`) and strikes through `AttackController`, at a reach of 1.5-1.7 (`Data/Weapons/Weapon_GruntStrike.asset:19` and kin). No enemy shoots: there is no projectile type in `Scripts/`. P0a's guard turns away **every** blow mid-arc, hazards included (`Scripts/Combat/EncounterController.Outworks.cs:29-48`). | As written the rule changes nothing: the hero already walks through the crowd. On flat ground the jump moves 2.4 units in 0.55 s (4.36 u/s) where the walk moves 1.93: **0.48 units gained**, then a 3 s wait. A jump "over" a pack lands 1.0 beyond an enemy that stood 1.4 ahead, inside its reach of 1.5. The jump's whole value is terrain (gaps, ledges) and whatever the guard turns away. | Owner question 1. Build 5B as: mid-air, an **ordinary enemy's strike** is turned away; a ground mark (a vent's eruption, the Keeper's Captain, any `IsTick` hazard) lands at the shadow. One shared predicate. Do not make enemies solid in P0b; keep it as a greybox lever if the jump feels pointless. |
| 2 | "The horde follows the ramps"; the ledge test gives 12 / 3.5 - 0.55 = **2.9 s** "at equal speed" (C) | Every enemy is slower than the hero: Tank 0.9, Captain 1.4, Grunt 1.6, Mite 2.2, Runner 3.0 (`Data/Enemies/Enemy_*.asset:22`). The crowd stays with the hero because the director **spawns** it 7-12 units round the hero by straight line, on any floor point (`FoundryMap.cs:193-201`), not because it catches up. Pursuit exists: a 36-node visibility graph round the pit and the islands (`Scripts/Art/FoundryPursuit.cs:8-37`). | A 12-unit detour is worth 3.5 s against a Runner, 4.9 s a Mite, 7.0 s a Grunt: above the design's own 2.5 s (1.5-4). And it is worth nothing if the next spawns land beside the chest. | Size the detour to the fastest role present: **9-10 units** gives 2.5 s against the Runner. Spawn by **path** distance (section 3.4). Measure "seconds from landing to the first strike" per role in the simulation; it is the acceptance number of the chest scene. |
| 3 | The map is 36 x 84 on the floor's horizontal and vertical axes: "4 screens across, 2.8-3.4 up" (C) | The court's plan is a design grid turned 45 degrees to the floor axes (`FoundryMap.cs:58-59`): about 1,616 walkable cells for the court and the gate landing (`:14-52`, after the corner cuts) and about 150 of bridge outside it: about 1,750. On screen the court is a diamond about 58 units across. | 36 x 84 is 3,024 cells; a two-loop layout with 4.5-unit paths walks about 1,750 of them. **The open map is the court's area, not docs/62's "2-3 times"**: what changes is the shape. Good for the budget; the owner should know. | Start at 36 x 84. Keep 42 x 96 (4,032 cells) as a format lever. Owner question 5. The grid is **floor-aligned** (section 2.2, owner question 6). |
| 4 | Jump range 2.4 (2.0-2.8); "no floor at the landing: stay, spend no charge" (B) | The hero stops 0.6 inside every edge (`HeroMotion.EdgeMargin`, `HeroMotion.cs:11`), on both sides of a gap. | The widest gap a 2.4 jump clears is 2.4 - 2 x 0.6 = **1.2 units**, and only from a take-off within 0.6-0.8 of the edge: a window of 0.2 units, 57 ms of walking. Ledge drops are fine (a window of 1.2 units). | Gaps for the jump are **one cell (1.0) wide**. The landing gets an assist: the farthest valid point along the heading up to the range, else the nearest valid one within 0.4 beyond it. Sweep the range to 2.8 in the greybox (gap 1.6). Wide rifts stay the pad's (7 units). |
| 5 | The Keeper first appears at 0:45 (35-60 s); its key opens the stair early (D, answer 6A) | P0a measured 0:45: the careful pilot left at 1:13, so the rule became 1:00 (`OutworksRule.cs:41-49`). It held the stair at 1:26-1:31 at **level 9** with 56-69 % of its health (docs/62 12.4, 12.9), and then played three halls and the gate's wait to reach the Warden at level 24-25. | In the new flow the stair leads to the Forge and the Warden. A key exit at about 1:30 meets the Warden some 15 levels short. The design allows "less XP on the key route", but docs/56 gates careful and first-card, the two cohorts that leave by the key. | Owner question 2. Recommend the Keeper at **1:30** (1:15-1:45): the key in hand at about 1:55, the exit 30-45 s before the Bell. The alternative is a top-up at the stair with the deeper start's mechanism (`Scripts/Progression/DescentStart.cs:48-58`). |
| 6 | Four Tithe Anvils (3-6); "if a card already gives power, do not pay XP twice" (D) | A capture is a level-up's offer outside the experience curve (`Scripts/Core/CombatSetup.cs:699`, `RunState.GrantBonusUpgrade`, `Scripts/Core/RunState.cs:105`). P0a's three anvils put the clumsy cohort two levels up and 16-32 clears of 200 ahead (docs/62 12.4). | "Level at the boss" understates power by the anvils captured. Four anvils are a sixth more picks than today's 24. | Define parity on **picks** (level - 1 + bonus picks), on health, and on the fight itself (section 7.3). The horde's experience share falls to make room. |
| 7 | The halls' XP is 100: split **65 % horde / 25 % objectives / 10 % exploration** (D) | Experience is paid per kill: the authored reward times a share, 0.2 for the horde (`HordeDirector.cs:66`), 0.4 in P0a's phase (`OutworksRule.cs:147`), full for a hall's wave. Objectives pay cards; a chest pays a heal, gold or a book (`Scripts/Combat/ChestRule.cs:7-31`). Nothing stores "the halls' XP". The elite rooms (`_foundryExtraElites: 1`, `Data/Floors/Floor_EmberHalls.asset:90`) and the gate's wait at Pressure also fed today's level 25. | The split cannot be set; it can only be measured. | Add per-source experience columns to the batch (horde, Keeper, challenge wave, crates). Fit the horde's share first, then the anvil and chest counts, as the design's section A says. Report the split that results. |
| 8 | 12 active enemies in the first 30 s, 25 in the middle, 36 at the Bell (D) | The targets are 4 / 10 / 16 by state, half again by the kill ratio, cap 40 (`HordeDirector.cs:48-60`); P0a's Bell adds waves of 4, 6, 8 (`OutworksRule.cs:110-115`). | The design's opening is three times today's. The horde hits at half damage with 0.3 of its health (`HordeDirector.cs:72-73`), so the count is the floor's whole pressure and most of its experience. | Start from today's targets and a Bell that reaches 32-36; treat 12 / 25 / 36 as a lever. Owner question 7. |
| 9 | "No silent spawn on visible ground": walk in from the side or from a marked pocket (D) | The ring is all round the hero (`FoundryMap.cs:196-199`), and the band shows 12-15 units up and down, so a spawn 7-12 units up the screen appears in view today. | A new spawn rule, and authored entry pockets where walls leave no off-screen floor. | Section 3.4. |
| 10 | The Bell at 2:40; the floor 160 + 25 + 15 + 70 = 270 s (A) | P0a's Bell is 1:45 and the halls follow (`OutworksRule.cs:99`); the gate opens no sooner than 210 s (`Floor_EmberHalls.asset:89`). P0a's parity lever was measured against "the gate's wait" (docs/62 12.3), which no longer exists. | P0a's mechanics carry over; **its balance numbers do not**. The boss arrives at about 3:20 against 3:30: the same order. | The Bell and the Keeper are already levers (`OutworksPhase(bellSeconds, keeperSeconds)`, `OutworksRule.cs:424`). |
| 11 | The whole boss room joins the fight: vents in sequence, the crane's load, lanes from the gate, roots along the rails (E, answer 7B) | Every boss attack is anchored on the hero: the Warden's mark where the hero stands, radius 2.2, 1.1 s (`WardenRule.cs:44-51`); the Regent's lanes 1.2 x 10, 1.7 s (`Scripts/Combat/RegentRule.cs:36-45`); Myrr's snare 1.5, 1.2 s (`Scripts/Combat/MyrrRule.cs:31-38`). Only the pit's eruption is anchored on the map (`Scripts/Combat/PitEruptionRule.cs:15-25`). The crane and the buttresses are art, with a walking footprint at most (`FoundryMap.cs:29-38`). | Three new hazard systems, each with a rule, a view, a simulation mirror, pilots' habits and a docs/56 confirmation: 3,200 + 3,200 + 1,200 seeds. The design's warnings (1.5 / 1.6 / 1.8 s) are not the shipped ones (1.1 / 1.7 / 1.2 s). | Section 6: as tuned in the first release; the Warden's living court after the floor is confirmed. Owner question 3. |
| 12 | The halls become an optional challenge; the Forge and the boss come directly (answer 7B) | Floor 1 is six rooms: kinds 0, 0, 0, 1, 2, 3 (`Floor_EmberHalls.asset`); the elite's room and the extra elite pay experience, gold and the elite's loot. One wave pack exists at a time: P0a's Keeper and its Bell swarm both use it (`EncounterController.Outworks.cs`, header). | Without the elite rooms their pay moves to the Keeper, which already is that room's wave (`OutworksRule.cs:43-45`). The Keeper, a challenge wave and the Bell cannot stand at once. | P0b: the challenge ring is sealed while the Keeper's pack stands and after the Bell. A second wave pack is a P1 item only if the owner misses it. |
| 13 | Three chests opened in 0.65 s; eight crates (D) | One chest a combat room, opened by walking onto it (`Scripts/Combat/ChestSpawner.cs:11-13`). No breakable exists in play. | New: a chest field and crates. | Section 5. Crates break when the hero walks over them, so the weapons never aim at a crate. |
| 14 | A deeper start keeps its catch-up levels (F) | Floor 2 starts at level 31, floor 3 at 44 (`DescentStart.cs:29-30`), read from today's floor 1. Floors 2-3 take their hall districts from the halls the earlier floors opened (`Scripts/Combat/EncounterController.cs:375`, `FoundryMap.cs:148-168`). | An open floor 1 that hands floor 2 another level, or another district order, makes a continued run and a direct start two different games. | Gate the level at floor 2's entry at 31 +- 1. Keep `hallsBefore` computed from the authored floor, so floors 2-3 walk the routes they were measured on. |
| 15 | The weak player is not forced to fight the Keeper; P0a's Bell killed no one (I) | P0a eased the clumsy cohort by 9.5-21 points of completion on 200 seeds (61 to 80 and 99 to 141 of 200, docs/62 12.4). The clumsy cohort's pooled completion stands at 57.0 % under a ceiling of 60 % (docs/57 13.8). | The gate is two-sided: docs/56's harm bar below, the ceiling above. An open map as kind as P0a breaks the ceiling. | Section 7.3; owner question 4. |

One fact of the lead's brief I could not find in the repository in this pass: "a scene load took 453 ms with 125 MB
allocated". Section 2.4 uses it as given.

## 2. Map and rendering

### 2.1 How floors and regions are built today

- **The map.** `FoundryMap` is a static, immutable layout: six rectangles, a bridge strip, four diagonal corner cuts and
  five solid work islands, in design coordinates turned 45 degrees to the floor (`Scripts/Art/FoundryMap.cs:14-59`).
  It answers `Contains`, `Segment` and `Move` with a square clearance of 0.6 (`:67-147`), places packs and horde spawns
  (`:188-220`) and names the halls', altars' and gate's spots (`:157-187`).
- **The switch.** `ArenaGeometry` is a struct with an `IsFoundry` flag that routes to those statics
  (`Scripts/Art/ArenaGeometry.cs:15`, `:40`, `:47`). `ArenaView.Geometry` returns `ArenaGeometry.Foundry`, resolved
  once a scene from the development files (`Scripts/UI/ArenaView.cs:28-43`, `Scripts/Core/DevelopmentStart.cs:62-66`).
  There is no per-floor geometry: a floor changes the **dress** only (`EncounterController.EnterFloor`, `:689-700`;
  `ArenaView.ApplyFloorTheme`, `:140-194`).
- **Height** is presentation only. `FoundrySurface.Height` is the gate ramp, a function of design u alone, rising 1.25
  (`FoundrySurface.cs:10-16`). The lift is applied to the camera (`Scripts/UI/ArenaCameraFollow.cs:52-53`), to every
  actor (`Scripts/UI/Arena/FoundryVisibilityView.cs:285-386`) and in about ten views. Combat, navigation and the
  simulation never see it.
- **The region.** `FoundryRegionView.Build` makes everything once, as batches by material and order
  (`Scripts/UI/Arena/FoundryRegionView.cs:31-118`), about 15,500 lines over the `FoundryRegion*.cs` partials: 36-41
  renderers and 161-172,000 vertices against the 174,000 ceiling (docs/62 3.2; floor 2 as captured: 39 renderers,
  162,743 vertices, docs/51 section 8; the ceiling's test, `Tests/PlayMode/GloamThemeTests.cs:241`).
- **Floors** are assets: `Data/Floors/Floor_EmberHalls.asset` and kin (rooms, `_foundryHallSurges: 2`,
  `_foundryGateNotBeforeSeconds: 210`, `_foundryExtraElites: 1`, the horde's roles).
- **One scene.** `Gameplay.unity` holds the whole climb; it is loaded again only to restart
  (`Scripts/Core/CombatSetup.cs:536`).
- **How far the map reaches into the code.** `FoundryMap.` stands on 239 lines of 41 runtime scripts. 162 of them
  are in the region's own `FoundryRegion*.cs` partials, which stay as they are. The seam is the other **77 lines in 18
  files** (`FoundryPursuit` 13, `OutworksRule` 12, `FootworkRule` 10, `EncounterController` 8 + 2, `FoundrySurface` 6,
  the pit's rule and view 6, the altars 3, the autopilot 3, the depth proof 3, two more ground views 4, `PackMotion` 2,
  `ArenaGeometry` 2, `HeroMotion`, `EntrySide`, `ExitSealView`) and 21 lines in the simulation's partials
  (`Tests/Support/DescentSimulation*.cs`). 69 test files name the map.

### 2.2 The open map's representation: `OpenMap`, a cell grid on the floor's own axes

A pure class in `Scripts/Art/` (no `UnityEngine`), linked into `Tools/CombatChecks/CombatChecks.csproj` as every shared
rule is.

- **Grid.** W x H cells of one floor unit, 36 x 84 by default, 42 x 96 at most. Cell (cx, cy) covers floor
  x in [cx - W/2, cx - W/2 + 1) and y in [cy, cy + 1). On screen a cell is 1 across and 0.5 up.
- **Floor-aligned, not the court's 45 degrees.** A route that runs up the screen is seen 12-15 units ahead; a route
  along the court's design axes leaves the 9-unit view after about 6. The court's own arrival bridge is already a
  floor-aligned strip (`FoundryMap.Bridge`, `FoundryMap.cs:53-55`) and the region already paves, rails and supports it
  (`FoundryRegionView.cs:55-76`, `FoundryRegionBridgeSupports.cs`), so the art has a precedent. The grid's transform to
  the floor is one function, so the 45-degree variant stays a half-day experiment (owner question 6).
- **A cell is one byte.** Kind (void, floor, ramp, gap, wall, entry pocket) and level 0-5. 3,024 bytes a layout.
- **Levels and height.** A level is 0.8 screen units (0.6-1.0, the design's visual peak for the jump). A ramp cell
  interpolates along its axis, as `FoundrySurface.Height` does along u. `OpenMap.Height(x, y)` replaces the lift
  everywhere the lift is read.
- **Walking.** Two neighbouring cells connect when both are floor or ramp at one level, or through a ramp's ends. A
  ledge is simply two floor cells of different levels with no ramp: **a wall for every walker, hero and enemy alike**.
  The design's one-way ledge is then only a rule of the jump's landing, which keeps navigation undirected.
- **`Contains`, `Segment`, `Move`.** The same contract as `FoundryMap`'s: a square clearance, the four offset corners
  (`FoundryMap.cs:74-86`), a slide along the two axes in sub-steps of 0.15 (`:132-147`). `Segment` is a grid traversal
  over the cells the four rays cross.
- **`CanLand(fromX, fromY, toX, toY)`.** The landing lies on the floor with the margin; its level is not above the
  take-off's; the track crosses no wall cell (gap cells are allowed). The design's "stay, spend no charge" is the
  caller's.
- **Markers.** Anvil slots, chest slots, crate spots, Keeper loops, the stair, the start, entry pockets, pad pairs,
  the challenge ring, landmarks: lists of floor points a layout.

**The height rule, from the projection.** A point draws at (x, y x 0.5 + height). Three cases follow:
- A ledge whose high side is **up the screen** shows its whole face, h tall, and hides nothing. This is the only way
  levels change across a ledge.
- A ledge whose high side is **down the screen** hides 2h floor units of the low ground behind it: 1.6 units at one
  level, room for a Mite. The validator rejects walkable cells there.
- A ledge facing **east or west** has a face of no width. Levels may differ sideways only across a gap or a wall at
  least a cell wide, drawn as a rail or a channel.

With that rule no actor ever stands behind map geometry, so the greybox needs neither the region's cutaway nor its
depth cover (`FoundryVisibilityView`, 651 lines). Tall landmarks (the crane, a stack) stand outside the walkable
columns.

### 2.3 Rendering and culling inside the S23 budget

| | The court today | Open map, greybox (P0b) | Open map, art (P1 target) |
|---|---|---|---|
| Walkable cells | about 1,750 | about 1,750 of 3,024 | the same |
| Renderers | 36-41, all built and alive | 21 chunks of 12 x 12 cells x up to 4 materials: at most 84, **16-40 in view** | at most 60 in view |
| Vertices | 161-172,000 | about 20,000 (estimate: 12,100 for the floor's quads, 2,400-4,800 for faces and walls, 3,000 for lips, chevrons and rings) | at most 130,000 in view, 300,000 in all (about 10 MB at docs/62's 33 bytes a vertex) |
| Draw calls with 40 enemies | 50-98 (docs/41) | under today's | at most 110 (docs/62 3.2) |

- **Chunks are renderers.** One mesh a chunk and material, merged at build as the region merges its batches, with
  tight bounds, so Unity's frustum culling drops what is off the screen. The view is 9 units across and about 39 up
  with the ground under the HUD: one or two chunk columns by four or five rows. Do not copy the region's widened
  decal bounds (`FoundryRegionView.cs:112-114`); order by sorting order.
- **Order.** The floor at the region's paving order (-15), faces and walls at -14, markers above. The camera already
  sorts sprites along +y (`ArenaView.cs:80-81`).
- **Effects** (embers, the lava's glow) run only in chunks within a screen and a half (docs/62 3.3).
- **The greybox is not grey boxes.** It uses the region's paving, wall and coping materials (`PlatformMaterialSet`) on
  flat shapes, with coloured rings and the baked crane and boiler as landmarks, so the owner can judge it on the phone
  (docs/62 section 5, P0b).
- **Frame gates** (unchanged from docs/62): p95 at most 20 ms (the design asks 18), no frame over 35 ms in a steady
  fight, and a 15-minute soak with the last minute's median at least 55 fps.

### 2.4 One scene or two, and what the transition costs

**One scene, two roots.** The open map's root and the foundry's root coexist under `ArenaView`; the stair swaps which
one is active.

| | One scene (recommended) | Two scenes |
|---|---|---|
| The transition | A fade of 0.25 s; the horde and the Bell's swarm released (`ReleaseHorde`, `EncounterController.cs:2013`); the open map's renderers switched off; the active map swapped; the hero carried (`HeroMotion.Carry`, `HeroMotion.cs:76`); the camera snapped (`ArenaCameraFollow.cs:109-113`); the jump switched off; the rooms set to Forge, then Boss. Budget 100 ms (docs/62 3.2); estimate under 20 ms, since nothing is built. | A scene load: 453 ms and 125 MB allocated (the lead's figure), a collection hitch after it |
| Run state | Stays where it is: `RunState`, the body pools (`EncounterController.cs:146-162`), the HUD, the telemetry | Everything `CombatSetup` owns must survive the load: a refactor of the scene's wiring |
| Start-up | The foundry region is built at `ArenaView.Awake` as today (`ArenaView.cs:87-95`); the greybox adds about an eighth of its vertices (estimate 20-40 ms). P1's art builds in slices, as the floor's dress is prepared in 1 ms slices since the 279 ms hitch (docs/62 3.2) | - |
| Memory | Both maps' meshes: about +1 MB for the greybox, +10 MB at the art target; gate +60 MB (docs/62) | The lower peak, the only gain |

Why the swap is small in code: `HeroMotion.Move` takes the geometry on every call (`HeroMotion.cs:35`), and every
`PackMotion` is made new with the geometry of the moment (`EncounterController.cs:919`, `:1471`, `:1855`). So the swap
is: release the packs, change what `ArenaView.Geometry` returns, begin again. `ArenaView.IsFoundryRegion` stays true for
the scene (the region exists); a new `ArenaView.OpenMapActive` tells the fourteen `IsFoundry` readers outside the
region which lift to use.

The fallback, if the S23's memory or start-up says so: build the foundry region during the open map's last minute, in
slices. A run that starts on floor 2 or 3 still builds it at the start.

### 2.5 B4a as built (2026-12-05): the first playable greybox

The first half of step B4 (section 8.1): the owner walks the open map on the phone with the floor's horde and the jump.
Built on B0, B1-B2 and the jump probe (`13853203`), then merged with B3 and V10's widening (`513ae212`, sections 5.1 and
4.4). Everything rides a development file; without it nothing changes (the gate below). The objectives, the Bell and the
stair's swap are B4b's, on B3's rules.

**Turning it on on the phone.** A development APK (docs/23's runbook), then, from a folder holding the file:

    echo A> open-map.txt
    adb shell "mkdir -p /sdcard/Android/data/com.cryptforge.prototype/files/development"
    adb push open-map.txt /sdcard/Android/data/com.cryptforge.prototype/files/development/

`A`, `B` or `C` picks the owner's layout (Crane Way, Broken Spine, Cross Scaffold); any other text means A; an empty file
is no open map. `jump-button.txt` (docs/62 13.5) adds the jump's button here too. `outworks.txt` is ignored while
`open-map.txt` is there. The map choice still opens: the Foundry plays the open map, a deeper map plays its floor as
shipped. To take it away: `adb shell rm /sdcard/Android/data/com.cryptforge.prototype/files/development/open-map.txt`. The
file is read as a run begins; a release build ignores it (`DevelopmentSwitchTests`).

**What is built.**

| Piece | As built | Where |
|---|---|---|
| The switch | `development/open-map.txt`, read as every development file is (the Editor and a development build only, on the foundry); its first line through `OpenMapStart.KeyFromSwitch`. It takes precedence over `outworks.txt`: an open-map run plays no Outworks, opens no channel, makes no pad | `DevelopmentStart.OpenMapSwitch`, `OpenMapStart` (pure), `EncounterController.DecideOpenMap`, `DecideOutworks` |
| The run | A run that begins on floor 1 of the authored foundry (no start-floor file, the map choice's Foundry) builds its own `OpenMap` from the layout and hands it to the arena (`ArenaView.ShowOpenMap`): `ArenaView.Geometry` then carries it (`ArenaGeometry.Map`), so the hero's walk and dash (`HeroMotion`, `HeroDash`), every pack's step, stopping point and pursuit (`PackMotion`, `OpenMapPursuit`) and the horde's spots ask it through B0's seam. The hero starts at E's stand, (-0.5, 3.5) on all three. The floor's rooms wait while the open phase runs, as they wait through P0a's; nothing ends the phase yet | `EncounterController.OpenMap.cs`, `ArenaView`, `HeroMovementInput.PlaceAt`, `CombatSetup` |
| The horde | Today's floor-1 horde director as the court runs it (its three roles, targets 4 / 10 / 16 by state and half again by the kill ratio, cap 40, the floor's clock growing it and overrunning the floor at 5:00), its state by the floor's clock on P0a's timings (`OutworksRule.HordeStateAt`: Horde from 0:20, Pressure from 0:60) and its pay P0a's open-phase share (0.4: no hall pays beside it; since the merge with B5 the phase's lever, `OpenPhaseRule.HordeExperience` at `OpenPhaseLevers.HordeExperienceShare` - 0.2, the shipped horde's, until B6 fits it - as the simulation pays). It walks in by the open map's ring (`OpenMap.HordeSpot`, section 3.4 as B1 built it): an edge mouth off the screen 7-12 units of walk away first, then 12-16, then plain floor off the screen's sides, then the far mouths - never ground in view. The leash: a horde enemy left behind - beyond 20 units of walk, or cut off, for 2 s in which it came no nearer - leaves unpaid for the body pool and the director fills its place; one walking in from a far mouth and still closing is never taken (section 3.4's leash with that guard: on terraces joined only by ramps the ring's first spots can lie beyond 20) | `EncounterController.OpenMap.cs` (`TickOpenMap`, `LeashHordeEnemy`) |
| The greybox | Built in code under the arena as the run starts, from `OpenMap.Cell` alone (`OpenMapGreybox`, pure): 21 chunks of 12 x 12 cells, each its own lava, terrain and markers renderers with tight bounds (up to 63; about 6-12 in view), on the scene's Sprites/Default. Flat colours: each level its own shade at its height (0.8 a level, the projection every actor uses: x, y / 2 + height); under every edge whose high side faces the camera a dark wall face, under a lit border on its top - the lip's (v) a brighter gold with teeth pointing down the one-way drop, ember where the drop is into lava; ramps as bands of steps (two a cell, a darker riser at each foot) rising north; lava sunk 0.15 under its own tiling ember texture, its tint breathing between 0.84 and 1.12 every 2.6 s (one colour set a frame), an ember edge on the ground round it; solid cells as dark blocks 0.2 above the ground beside them, never more than that above the surface north of them (so a block hides 0.4 of a unit, less than a walker's 0.6 margin); the map's south rim a face into the void; a faint unit grid on the ground (one tile a cell). The painter's order is a matter of rows (section 2.2's height rule): each chunk draws north first, the chunks north first by the camera's sort along +y. **About 3,500 vertices a layout** (A 3,496; B 3,532; C 3,556 on the widened grids: terrain about 2,300, lava 160, marks about 1,040) against the court floor's 161-172,000 | `OpenMapGreybox`, `OpenMapView` |
| The marks | Simple shapes and a label each, inert: E the owner's double lane; S a stepped plate in its hold ring with a column of light over it; each anvil its 2.2 ring and an anvil; chests, crates, the hall wave's seal (W), the secret (?), the pad (P) with its chevron and its carry dashed to its landing (P'), each edge mouth (H) a dark opening and a chevron in; T, V and B named on their bases; the Keeper's stops not drawn | `OpenMapGreybox.PlanMarkers`, `OpenMapView` |
| The court | Built as before (the boss room the stair will lead to) and hidden while the open map is shown: the region's meshes and dressing and the pit's sparks switched off, the region itself awake for its depth pass. The court's own pit and altars hold (`PitEruptionService`, `AltarService`, `AltarView`); placed once, they keep the court's ramp (`FoundrySurface.CourtLift`) | `ArenaView.SetCourtShown` |
| The lift | `FoundrySurface.Lift`, which the camera, the depth pass and every view that follows an actor read, is the open map's height while it is the floor in play (`IFloorMap.Height`): the camera follows the hero lifted by the ground, as by the court's ramp. Set and cleared by the arena that shows the map alone (a restart's new scene may begin before the old one goes) | `FoundrySurface`, `ArenaCameraFollow` |
| The depth pass | On the open map nothing stands behind map geometry, so `FoundryVisibilityView` only lifts: every actor, its floor sprites with it (no court ramp to bend them over) and every effect by the open map's height at its feet; no silhouettes | `FoundryVisibilityView.Place` |
| The jump | docs/62 section 13's double tap and button, the same 2.4 in 0.55 s, landing by the map: `HeroJump` takes an `IFloorMap` (`IFloorMap.CanLand`: down a lip, over lava or a gap within the arc, never up a level, never through a wall), an aim that cannot land stops at the last point the straight walk reaches and could land on (the edge stop's dust, no charge spent), and the stick turns it in the air only where the map still lands it. Enabled only while the open phase runs (`EncounterController.IsJumpFloor`) | `HeroJump`, `HeroMovementInput`, `OpenMapRunView` |
| The recharge | **2.5 s** (was 3.0), the owner's S23 session (13 jumps, 25 presses refused, 21 of them in the cooldown) - the P0a probe's too, which shares `JumpRule` | `JumpRule.RechargeSeconds` |
| The ready cue | A small warm glow on the floor under the hero's feet (radius 0.5): lit while a charge waits on a floor that jumps, dark in the air and through the recharge, and as the charge comes back a swell - 1.7 times its size at full alpha, settling over 0.35 s to a faint 0.42 - for the double tap and the button alike, on the open map and on P0a's court; no text. A hop or an edge stop, which spend nothing, relight it without a swell | `JumpReadyCue` (pure), `JumpReadyView` |
| Telemetry | `run_start` carries `open_map` (the layout's key) on an open-map run, a court run's line unchanged; `jump` and `jump_refused` as the probe's | `RunTelemetry`, `RunTelemetryContext.OpenMap` |

**Every number** (all named constants; the pure ones in CombatChecks): `OpenMapGreybox.ChunkCells` 12, `LavaDepth` 0.15,
`BlockRaise` 0.2, `VoidDrop` 1.4, `BorderWidth` 0.14, `EmberWidth` 0.1, `StepsPerCell` 2, `RiserShare` 0.26, `ToothSpacing`
0.5, `ToothDepth` 0.32, `BeaconHeight` 4.5; `OpenMapView.GlowLow` 0.84, `GlowHigh` 1.12, `GlowSeconds` 2.6, sorting orders
lava -19, terrain -18, marks -17, labels -16 (all under the ground effects' -13 and the actors); `JumpRule.RechargeSeconds`
2.5, `ReadyAlpha` 0.42, `ReadyFlashSeconds` 0.35, `ReadyFlashScale` 1.7, `ReadyRadius` 0.5; the leash `OpenMapNav.LeashUnits`
20 and `LeashSeconds` 2 (B1's).

**What B4b must add**, on B3's rules (section 5.1, "For B4"): one `OpenPhase` a run on the run's map in place of B4a's
open phase - its `HordeState` in place of P0a's timings, the horde's and the Bell's spots from `phase.Spawns.Fill` in place
of the ring alone, `Spawns.Landed()` at every jump's landing (the grace), the static fields built at load
(`Nav.PrepareSiteFields`), `new HeroLeap(phase.Pads)` for the pad - and the frame's events wired with their views: the
anvils' cards, the chests, the crates and the secret, the hall challenge (W), the Keeper on its stops, the Bell and its
swarm, the stair's hold (S); then the swap of section 2.4 on `SwapToBoss` - `FoundrySurface.HideOpenMap` and the court shown
again (`ArenaView.SetCourtShown(true)`), the arena's map back to the court (`ArenaView.OpenMap` null), the hero carried to
the court's origin, the rooms Forge and Boss, the court's pit and altars running again (they hold only while the open map
is shown), the jump refused in the boss room (`IsJumpFloor` false once the phase ends); the edge marks and the HUD's clock
(the floor clock counts to the overrun now); and B4a's leash guard reconciled with B3's spawns.

**What is still inert.** S (its mark and light only: nothing ends the phase, so a run on the open map ends as the hero
falls - the floor's clock overruns it after 5:00 as on the court - and the pause has no way out); every A, C, X, W, ? and
P (marks only; the pad carries nothing); H (marks; the horde walks in from them through the ring); the Keeper's stops (not
drawn); T, V and B (names). The lips are live: the jump drops off them.

**The gate: nothing changes without the file.** The simulation and the default batch never read the switch, the views or
the open map's scene code; the pure changes they compile (`JumpRule`, `HeroJump`, `JumpReadyCue`, `OpenMapStart`,
`OpenMapGreybox`) are the jump's and the greybox's, which no simulated run calls. Checked as section 3.7 did: docs/62 12.6's
command (`FOUNDRY_SEEDS=200 FOUNDRY_LEVERS=0 FOUNDRY_COHORTS=1 FOUNDRY_REALISM=typical`, `FOUNDRY_PARALLEL=6`,
`FOUNDRY_EDITOR` at an empty folder) on 2 floors and on 4, from a binary built at `lead-integrate-33` (`13853203`) and one
built at this step's code (`1fa59e43`), each run from its own `Tools/CombatChecks/bin/<side>` with a `FOUNDRY_OUT` of its
own; and, as the jump's numbers moved, P0a's Outworks probe beside it (`FOUNDRY_SEEDS=40 OUTWORKS_VARIANTS=p0a
FOUNDRY_REALISM=typical FOUNDRY_FLOORS=4`, `OutworksResearch.TheOutworksProbe`):

| Report | Before / after |
|---|---|
| 2 floors: `foundry-batch.csv` (1,076,287 bytes), `foundry-batch-floor2.csv` (134,499), `foundry-cohorts-floor2.csv` (501,613), `foundry-cohorts.md`, `foundry-gate.md` | byte-identical |
| 4 floors: the same five, `foundry-cohorts-floor3.csv` (466,968), `foundry-finale.csv` (325,894), `foundry-finale.md` | byte-identical |
| `foundry-batch.md`, 2 and 4 floors | identical but its date line and the batch table's `Wall s` column (wall-clock seconds), as section 3.7 and docs/62 12.6 found |
| `outworks-p0a.csv` (111,919 bytes) and `outworks-p0a.md` | byte-identical |

15 of 17 files byte-identical, the other two differing only in time; and the same 15 of 17 again from a binary built at
the merge with B3 (`7c520124`) against `13853203`. In the scene, `OpenMapFlowTests.WithoutTheSwitchNothingChanges` reads
the court as shipped.

**Tests.** CombatChecks and EditMode: `OpenMapGreyboxTests` (19: the chunks and the vertex budget; at every walkable
cell's centre the last terrain triangle drawn is its own floor or ramp - the painter's order hides no ground; every lava
cell under the lava; a face under every ledge facing the camera with its border, the lip's five cells in gold; blocks
hiding less than a walker's margin; a mark and a label for every objective; the plan a function of the map) and
`OpenMapJumpTests` (23: the switch's rule and the entry; the chest gap off A's lip into the pocket across the lava row;
the edge stop that keeps its charge; nothing climbs; lava crossed at one level; a drop only off a lip; the steer only
where the map lands it; refused off its floor; the 2.5 s recharge; the ready cue; a frame on the open map allocating
nothing). EditMode only: `DevelopmentSwitchTests` (the file read, and ignored by a release build) and `RunTelemetryTests`
(`open_map` on run_start; also in CombatChecks). PlayMode: `OpenMapFlowTests` (7: the switch starts a run at E on layout
A over `outworks.txt`, the greybox and the lift, the horde walking in off the screen, the court's pit and altars idle,
run_start's key; "B" names Broken Spine; the hero held by the lane's wall and a lava channel and lifted up ramp R5, the
camera with it; on A's east terrace, joined only by ramps, every enemy reaching the hero came by a ramp, none ever on lava,
none changing height but along a ramp; the double tap across the chest gap into the pocket with the cue dark in the air
and through the recharge and swelling as the charge comes back, the button shown; nothing changes without the file; and
walking with the horde, the frame's own work allocates nothing - the walk, the lava's breath, the jump's views, the depth
pass, the camera's lift, the leash).

`dotnet build Tools/UnityCompileCheck/UnityCompileCheck.csproj -p:UnityLibrary=E:/MobileGame/Library -p:NuGetAudit=false`:
0 errors, 0 warnings. `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: 1,376 passed, none failed, with
B3 merged (1,333 at `513ae212`; 1,353 on B4a alone against 1,310 at `13853203`; 43 new: `OpenMapGreyboxTests` 19,
`OpenMapJumpTests` 23, a `RunTelemetryTests` case). No GUID duplicated (ten new `.meta` files, fresh random GUIDs).

Unity's gates for the lead (no Unity in the worktree), the new tests and those over what changed beside them, then the
suites as usual:

    pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "OpenMapGreyboxTests;OpenMapJumpTests;JumpProbeTests;DevelopmentSwitchTests;RunTelemetryTests;OpenMapTests;OpenMapLayoutTests;FloorMapSeamTests;HeroMotionTests;PackMotionTests"
    pwsh -File Tools/Run-UnityTests.ps1 -Platform PlayMode -SkipApk -Filter "OpenMapFlowTests;OutworksJumpFlowTests;OutworksFlowTests;ArenaViewTests;ArenaWalkTests;FoundrySurfaceTests;FoundryElevationTests;FoundryActorDepthTests;FoundryXrayGateTests;FoundryXrayGateRenderTests;FoundryRegionTests;AltarFlowTests;PitEruptionFlowTests;HordeFlowTests;HordeBodyPoolTests;MapChoiceFlowTests;TelemetryFlowTests;CombatSceneTests"

**Decisions and risks.**

- *"Today's floor-1 horde director and waves"* is read as the director and its walk-ins as P0a played them in its phase:
  the floor's hall waves wait (the design makes them the optional challenge, W, B4b's). If the owner's walk feels empty,
  the first lever is the horde's targets (owner question 7), not the halls.
- *The leash's guard.* B1's leash alone (20 units, 2 s) would take an enemy walking in from a far mouth before it arrives
  wherever the ring's first spots lie beyond 20 (A's east terrace, joined only by ramps R3 and R6: no off-screen floor
  within 16, so the far mouths at 25-30). The scene counts the seconds only while the enemy comes no nearer; B3 and B5
  may prefer bounding the ring to the leash instead.
- *The painter's order* holds by section 2.2's height rule; the greybox tests prove it on all three layouts (no walkable
  cell's centre is drawn over). A layout breaking the rule would show it there first.
- *Not measured on the S23*: the frame (B7's), the build's cost at the run's start (estimate a few milliseconds: the plan
  is pure C# over 3,024 cells, about 50 renderers and 33 labels made once), memory (the court stays built: about +0.2 MB for
  the greybox).
- *Not supported*: the development autopilot on the open map (it routes by the court's sites), the gate's arrival
  (`gate-arrival.txt` is ignored on an open-map run).

### 2.6 B4b as built (2026-12-05): the objectives, the Bell and the swap to the boss room

The second half of step B4 (section 8.1), on B4a (section 2.5) and B3's rules (section 5.1): the open phase played in the
scene - one `OpenPhase` a run on the run's map - with the objectives drawn, the Bell, the stair held and the swap to the
court's forge and Warden, the HUD's count to the Bell, three edge marks and the owner's telemetry. Behind the same
`development/open-map.txt` (section 2.5 turns it on); without it nothing changes (the gate below).

**What the owner sees on the phone.** From E the stair's arrow at the top edge and an anvil's beside it, the HUD under
the top panel counting "Bell in 2:40". Standing in an anvil's ring draws a gold arc round it; full, it is a card offer and
the ring stays gold with a tick. Staying at a chest fills an arc round it; open, its lid lies thrown back (heal, gold, heal
in the order they open). Walking over a crate (or the secret) leaves rubble and a little cluster of experience and gold. At
1:30 the Keeper walks on where the hero cannot see - a column of lantern light rises there, its arrow joins the edge - and
walks its K stops until the hero comes within 7 units on foot or strikes it; its fall throws a gold ring out (the key) and
the stair's seal opens. The W ring starts its wave after 1.5 s inside it (grey while the Keeper stands or after the Bell,
beating red while its wave stands); its clear leaves a chest where it stood. At 2:40 the Bell: "THE BELL - Reach the
stair", the swarm walking in off the screen, the stair's light flowing up its beacon. Standing still on the open stair
0.7 s cuts to the court: the hero at the court's origin, the forge's choice, then the Warden out of the gate; no jump there.

**What is built.**

| Piece | As built | Where |
|---|---|---|
| The phase | One `OpenPhase` a run, made with the run's map at `Initialize` (`DecideOpenMap`), every site's static field built first (`Nav.PrepareSiteFields`); stepped each frame after the packs, the horde and the drops, nothing behind an open choice (`TickOpenMap`); its events answered in their bits' order (`AnswerOpenPhase`). B4a's interim phase (P0a's timings) is gone | `EncounterController.OpenMap.cs` |
| The horde | Its state the phase's (`OpenPhase.HordeState`: Ramp, Horde from 0:30, Pressure from 1:30 and through the Bell); its pay P0a's open-phase share, as B4a's | `OpenMapHordeState` |
| The spawns | The horde's spots and the Bell's from `phase.Spawns.Fill` - the ring by walk, the Bell's stair share first, and while a landing's grace runs nothing nearer the hero on foot than its nearest follower (the horde's or a wave's, `Nav.PathCost`) - the first a body's spacing clear of the living horde (`TryHordeSpot`'s rule); no clear spot, the horde waits; a Bell spawn takes the first candidate, and only an empty ring falls back to P0a's `EntrySides` round the hero. `Spawns.Landed()` at every jump's landing (`HeroJump.Landed`) and the pad's (its leap seen down) | `TryOpenSpot`, `NoteLeapLanding` |
| The leash | B4a's, its rule now pure (`OpenMapRun.StepLeash`): beyond 20 units of walk (or cut off) for 2 s in which it came no nearer. The guard is kept: `Spawns.Fill`'s last tier is the far mouths, which on A's east terrace lie 25-30 units off when no off-screen floor stands within 16 (the level design's own "a group that set off earlier from a far unseen mouth"); bounding the ring to the leash would leave that terrace without spawns | `StepLeashes`, `OpenMapRun` |
| The pad | `new HeroLeap(phase.Pads)` - the layout's P, 7 units east - handed to the walk; it launches while the open phase runs (`IsPadFloor`), the body lifted along its arc (`OpenMapRunView`), its centre filling as the hero stands on it, no blow landing mid-arc (P0a's `AirborneGuard`) | `HeroMovementInput`, `CombatSetup` |
| The anvils | `AnvilCaptured` (the anvil) after the `anvil` step's line: CombatSetup's grant, a level-up's offer of cards, as P0a's | `AnswerOpenPhase`, `CombatSetup.OnAnvilCaptured` |
| The chests | `ChestSpawner` pays each opened chest on the run's next chest ordinal (the open map's chests come before the boss room's, so the book's draw stays one a chest across the run) by `OpenPhaseRule.ChestRewardFor(phase.Chests.OrderOf(chest), ordinal, seed)` - heal, gold, heal - and raises `Opened` as every chest (the run's `chest_opened`, the coins and the heal's number) | `ChestSpawner.OnOpenMapStepped` |
| The crates and the secret | `CacheField.Drop`'s cluster into `GroundDrops.Add`, each drop the cache's experience and gold, picked up as a kill's | `LayCache` |
| The hall challenge | `ChallengeStarted`: the floor's third combat hall's first wave (the Slag Gate's: a Grunt, a Runner, two Cinder Mites; `OpenMapRun.ChallengeRoom`) laid round the ring by `IFloorMap.PlacePack` - in view: the player started it - at the hall's strength and pay, no room started; its last fall `ChallengeCleared` (the reward chest at the ring, paid as the map's; a card reward would go through `AnvilCaptured` with -1); the Bell withdraws it unpaid | `SpawnChallenge`, `ChallengeFell` |
| The Keeper | `KeeperDue`: the floor's first elite room's first wave (the Captain's post) round `OpenPhase.KeeperStart`'s stop by P0a's pack (`SpawnKeeperPack`, now shared), `KeeperArrived` in the same frame; it walks to `OpenPhase.KeeperGoal`'s point each frame with its pack's strikes counted (a rise turns it), its pace restored when it hunts and its patrol pace again when it gives the hunt up past the leash; its Captain's fall `KeeperFell` (the key); the Bell withdraws it | `SpawnOpenMapKeeper`, `OpenMapKeeperGoal`, `OnOpenMapEnemyDied` |
| The Bell | P0a's `BeginBell` (the Keeper's pack or the challenge's wave released, `SwarmDirector` over OutworksRule's 4 / 6 / 8), its spawns by `Spawns.Fill` with bell set, a Bell ordinal of its own so the stair share spreads 30 % | `AnswerOpenPhase`, `SpawnBellEnemy` |
| The stair | Its light (`StairOpened`); the open stair's seal, hold and arrow are `ExitSealView`'s, its fill the phase's own `StairShare` (0.7 s), read through `EncounterController.IsStairOpen`, `StairFloorX`, `StairHoldShare` (P0a's reading unchanged) | `ExitSealView` |
| The swap | On `SwapToBoss` (section 2.4, a cut): the Bell's swarm, the Keeper's pack, the challenge's wave and the horde's bodies released; the horde's director kept, so the floor's clock and its kill window walk on into the boss room on a new pack on the court; whatever lies on the open map swept to the hero (as a floor's clear, `CombatSetup.OnFloorCleared`); `ArenaView.HideOpenMap` (`ArenaView.OpenMap` null, the greybox dark, `FoundrySurface.HideOpenMap`, `SetCourtShown(true)`: the court's pit and altars run again); the hero at `OpenPhaseRule.ArriveX, ArriveY` (the court's origin) and, through `OpenMapSwapped`, its walk placed there and the camera snapped (`ArenaCameraFollow.SnapToTarget`); then the rooms. Its own work is timed (`SwapMilliseconds`, a stopwatch round all of it) | `SwapToBoss`, `ArenaView.HideOpenMap`, `CombatSetup.OnOpenMapSwapped` |
| The boss room | The open-map run's floor 1 plays the floor's forge then its boss room (`OpenMapRooms` by `OpenMapRun.RoomsAfterSwap`: the first forge, the last boss), the halls and the Captain's post not played; the gate holds for no clock (`GateNotBeforeOn` gives `OpenPhaseRule.GateNotBeforeSeconds`, 0); the Warden walks out of the gate as shipped; the jump and the pad refused (`IsJumpFloor`, `IsPadFloor` false), the button and the ready cue hidden; after the Warden the floor ends at the gate and floor 2 plays as shipped | `RoomsAsPlayed`, `GateNotBeforeOn` |
| The HUD's clock | While the phase runs, P0a's: "Bell in m:ss", then "THE BELL - Reach the stair" in ember; the floor's clock again from the swap | `FloorClockView` |
| The objectives' marks | Drawn over the greybox's marks (orders -15 and -14: over its marks and labels, under the ground effects and actors), in its flat lines: the anvil's charge arc and captured ring with a tick; the chest's stay arc and its lid thrown back (the challenge's chest drawn whole); rubble over a broken crate and the opened secret; the W ring grey while sealed, beating red while its wave stands, gold once cleared; the Keeper's lantern, its arrival's column of light (1.6 s) and the key's ring (1.2 s); the open stair's light flowing up its beacon (three dashes, 1.4 s a climb); the pad's dwell; one world label (an anvil's ring, the W ring that can start, the sealed stair) | `OpenMapObjectivesView` |
| The edge marks | At most three (`OpenMapRun.ChooseMarks`), drawn as P0a's arrows for those off the screen, merged when one name points one way, the open stair's arrow ExitSealView's: 1. the stair, from the start (the design: "the stair's light and its arrow are seen from the start"); 2. the chosen objective - the Keeper while it stands, else the nearest anvil not captured, on foot; 3. a near chance - the nearest shut chest or uncaptured anvil not already marked within 24 units on foot, else none (the design's "no standing row of icons at the phone's edge") | `OpenMapRun`, `OpenMapObjectivesView` |
| Telemetry | `open_map_step` (step: `anvil`, `chest`, `crate`, `secret`, `challenge_start`, `challenge_clear`, `challenge_withdrawn`, `keeper_arrived`, `keeper_fell`, `keeper_withdrew`, `bell`, `stair_open`; its index; the phase's clock and the floor's) and `open_map_swap` (the phase's clock and the floor's, `by` key or bell, `bell_escape`, the anvils, chests, crates and secret taken, the challenge's and the Keeper's ends); a court run's lines unchanged | `RunTelemetry.RecordOpenMap`, `RecordOpenMapSwap`, `RunTelemetryBridge.WatchOpenMap` |
| Text | P0a's `outworks.*` rows for the anvil, the Keeper, the Bell and the stair; two new rows, Turkish beside each: `open_map.chest_direction` (CHEST / SANDIK) and `open_map.challenge_instruction` (HALL WAVE - Stand in the ring to start / SALON DALGASI - Başlatmak için halkada dur). The glossary is still the owner's question | `Strings.txt` |

**Every new number** (named constants): `OpenMapRun.MaxMarks` 3 (the design's 2-4), `NearChanceUnits` 24 (not in the design;
a little under the screen's 25-30 units of height); `OpenMapObjectivesView.RiseSeconds` 1.6, `RiseHeight` 4, `KeySeconds`
1.2, `PulseSeconds` 0.8, `Motes` 3, `FlowSeconds` 1.4, `GroundOrder` -15, `FillOrder` -14. Every rule number is B3's
(section 5.1) at its default.

**Choices where the documents left room** (each the lead's to overturn):

- *The edge marks* (above): the stair from the start, by the design's own line, rather than only once open; the Keeper
  as the "chosen objective" while it stands (the key's route), the nearest anvil otherwise; the "near chance" bounded by
  a walk so the third arrow comes and goes.
- *The leash's guard kept* rather than bounding the ring to the leash (above).
- *The floor's clock through the swap*: the horde's director is kept, its bodies released, so the boss room starts at the
  floor clock's reading (about 200 s, section 6.1) and overruns at 5:00 as the court's; B5's simulation should do the same.
- *The open map's drops swept to the hero at the swap*, as at a floor's clear, so nothing earned is left on a map no one
  can walk again (B5's to mirror).
- *The chests' book draw* takes the run's chest ordinal from `ChestSpawner`'s count, so the boss room's chest after it is
  the next ordinal, not a repeat.
- *The pad's leap is guarded mid-arc* as P0a's (the design's 5B speaks of the jump; the pad is P0a's leap).
- *The challenge's start releases a fallen Keeper's standing escort*, unpaid (one wave pack at a time, row 12); the
  phase's seal reads only the Keeper itself.
- *The Keeper's arrival is marked* (the column of light) rather than its pack refusing in-view slots: `PlacePack` lays it
  3.5-12 units round the stop, in sight of it, on every stop of all three layouts (`OpenMapRunTests`).
- *The Bell's swarm is not leashed* (P0a's was not; a swarm member left behind keeps its place until the stair).
- *The swap is a cut*: no 0.25 s fade (section 2.4's), the camera snapped; the fade and the hint "use the ground in the
  dungeon" (section 6.1) are not built.
- *In the boss room a refused press logs `jump_refused` with `not_outworks`* (the probe's name for "not a jump floor").

**What is still inert.** T, V and B (names); the Keeper's stops (not drawn: the lantern and its arrival mark it); H (marks;
the horde walks in from them through the ring). Not built: "never both escapes of one pocket at once" (B3's), the swap's
fade, the jump's hint, the development autopilot on the open map, the pause's way out of the phase (the run ends as the hero
falls, or by the stair).

**The gate: nothing changes without the file.** The simulation and the default batch never read the switch, the scene or its views;
the pure files they compile that changed are new code no simulated run calls (`OpenMapRun`, `RunTelemetry`'s two
methods). Checked as section 2.5 did: docs/62 12.6's command (`FOUNDRY_SEEDS=200 FOUNDRY_LEVERS=0 FOUNDRY_COHORTS=1
FOUNDRY_REALISM=typical`, `FOUNDRY_PARALLEL=6`, `FOUNDRY_EDITOR` at an empty folder) on 2 floors and on 4, and P0a's
Outworks probe (`FOUNDRY_SEEDS=40 OUTWORKS_VARIANTS=p0a FOUNDRY_REALISM=typical FOUNDRY_FLOORS=4`), from a binary built at
`lead-integrate-33` (`724b892c`, B4a merged) and one built at this step's code (`29e5146a`, whose CombatChecks sources the
tip keeps), each run from its own `Tools/CombatChecks/bin/<side>` with a `FOUNDRY_OUT` of its own a job:

| Report | Before / after |
|---|---|
| 2 floors: `foundry-batch.csv` (1,076,287 bytes), `foundry-batch-floor2.csv` (134,499), `foundry-cohorts-floor2.csv` (501,613), `foundry-cohorts.md`, `foundry-gate.md` | byte-identical |
| 4 floors: the same five, `foundry-cohorts-floor3.csv` (466,968), `foundry-finale.csv` (325,894), `foundry-finale.md` | byte-identical |
| `foundry-batch.md`, 2 and 4 floors | identical but its date line and the batch table's `Wall s` column |
| `outworks-p0a.csv` (111,919 bytes) and `outworks-p0a.md` | byte-identical |

15 of 17 files byte-identical, the other two differing only in time. In the scene,
`OpenMapObjectivesFlowTests.WithoutTheFileTheCourtPlaysAsShipped` reads the court as shipped, and P0a's shared paths
(`SpawnKeeperPack`, `BeginBell`, the stair's seal, the HUD's Bell count, the pads' gate, `ChestSpawner`'s pay) read the
Outworks to the bit.

**Tests.** CombatChecks and EditMode: `OpenMapRunTests` (6: the rooms after the swap, the challenge's hall and the Keeper's
room, both packs placeable round every K stop and the W ring on all three layouts for any wave ordinal, the leash with its
guard, the three marks from E on all three layouts, and as the Keeper stands, a chest is reached and opened and anvils are
captured), `RunTelemetryTests` (open_map_step's twelve steps with both clocks, open_map_swap's account). PlayMode:
`OpenMapObjectivesFlowTests` (8: E through the Bell to the swap on layout A - the stair marked from the start, the HUD's
count, the Bell's swarm off the screen, the swap once, the court shown and the open map dark, the hero at the court's
origin, the jump refused and its cue dark, the forge, the Warden out of the gate and its fall opening the gate, the swap's
own work under 50 ms; B and C from the Bell to the forge, each swap timed; an anvil's card
offer, a chest's heal then its gold, a crate's drops; the Keeper's arrival, lantern and mark and its fall opening the
stair; the challenge's wave and its reward chest; nothing allocated with the Keeper walking, an anvil charging and the
horde on the map - the phase, the packs, the marks, the seal; and without the file the court as shipped). B4a's
`OpenMapFlowTests` now finds the layout's pad.

`dotnet build Tools/UnityCompileCheck/UnityCompileCheck.csproj -p:UnityLibrary=E:/MobileGame/Library -p:NuGetAudit=false`:
0 errors, 0 warnings. `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: 1,383 passed, none failed (1,376 at
`724b892c`; 7 new: `OpenMapRunTests` 6, a `RunTelemetryTests` case). No GUID duplicated (four new `.meta` files, fresh
random GUIDs).

Unity's gates for the lead (no Unity in the worktree), the new classes and those over what changed beside them, then the
suites as usual:

    pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "OpenMapRunTests;RunTelemetryTests;OpenPhaseTests;OpenMapGreyboxTests;OpenMapJumpTests;JumpProbeTests;DevelopmentSwitchTests;OpenMapTests;OpenMapLayoutTests;FloorMapSeamTests;HeroMotionTests;PackMotionTests;OutworksRuleTests;ChestRuleTests;LocalisationTableTests"
    pwsh -File Tools/Run-UnityTests.ps1 -Platform PlayMode -SkipApk -Filter "OpenMapObjectivesFlowTests;OpenMapFlowTests;OutworksFlowTests;OutworksJumpFlowTests;ChestPresentationTests;ExitSealPresentationTests;GateHoldFlowTests;GateBossFlowTests;FoundryRoomsFlowTests;FoundryDescentFlowTests;RoomSiteFlowTests;RunHudProgressTests;LabelAllocationTests;ArenaViewTests;ArenaWalkTests;FoundrySurfaceTests;FoundryElevationTests;FoundryActorDepthTests;FoundryXrayGateTests;FoundryXrayGateRenderTests;FoundryRegionTests;AltarFlowTests;PitEruptionFlowTests;HordeFlowTests;HordeBodyPoolTests;MapChoiceFlowTests;TelemetryFlowTests;CombatSceneTests"

**Risks.** *Not measured*: the swap's cost in the Editor (the PlayMode test prints it; estimate: re-showing the court's
region is most of it) and on the S23 (B7's, budget 100 ms); the frame with the objectives' views on the device. *Not run here*: every
Unity test above (no Unity in the worktree) - the PlayMode flow drives the phase by `SkipOpenMapClock` and carries the hero
(`PlaceAt`), so it proves the wiring, not the walk between objectives.

## 3. Navigation

### 3.1 What terraces, ramps and ledges need

1. The hero's walk: the slide along edges, the margin of 0.6, ledges as walls.
2. The enemies' pursuit **round by the ramps**. `PackMotion` reaches the map at three points: the target's turn onto
   the platform (`PackMotion.cs:329-330`), the pursuit's turning point (`:331`) and two segment tests on each step
   (`:346`, `:395`).
3. An enemy's stopping point. Today it is the point on an arc at its reach, turned round the hero until it lies on the
   platform (`PackMotion.cs:413-440`). On terraces "on the platform" is not enough: the point may lie across a ledge,
   in reach by straight line and a ramp away on foot. It must also see the hero: `Contains` **and**
   `Segment(hero, point)`.
4. Spawns by path distance, a leash, and the pilots' walking distances.
5. The layout's validation: everything in section 4.3 is a question about walking distance.

### 3.2 The options

Cost at 40 enemies on the S23 (estimates; step B1 of section 8 measures them in the Editor's profiler and on the
device).

| Option | How | Cost a frame | Cost at the hero's move | For | Against |
|---|---|---|---|---|---|
| **A. A distance field toward the hero on the cell grid** (recommended) | A breadth-first pass from the hero's cell over walkable neighbours, integer costs 10 straight and 14 diagonal, a bucket queue. Each enemy steps down the field; where it sees its target it walks straight, as today. | One lookup and eight compares an enemy, and up to four sight checks for smoothing: about 1 microsecond each, **under 0.05 ms** | A rebuild when the hero's cell changes: at most 3.5 a second. 3,024 cells x 8 neighbours is about 24,000 relaxations: **0.1-0.5 ms**, or half that bounded to the leash's 24 units of path. It can be sliced over two frames. | One body answers pursuit, spawns, the leash, the validator and the pilots. Integers, so the scene and the simulation cannot part in the last bit. No authored waypoints. 6 KB a field. | Paths are grid-shaped without the sight shortcut. A rebuild is a small spike. |
| B. A waypoint graph (today's `FoundryPursuit`, grown) | 60-90 nodes at ramp ends and corners; all pairs once a layout (about 730,000 steps, 2 ms). | A blocked enemy tests sight to every node (`FoundryPursuit.cs:52-57`): 90 tests x 0.5 microseconds. On terraces most enemies are blocked most of the time: **up to 1.8 ms** a step. | 90 sight tests and 8,100 minima for each pack: about 0.1 ms | Exists and is proven in the court. Straight paths. | The cost sits in the frame, not at the move. Nodes are authored a piece, and their relief is fragile (`FoundryPursuit.cs:24-25`). It gives no path distance for spawns or validation without more work. |
| C. Fields baked a layout | The next step for every pair of cells: 3,024 x 3,024 bytes. | A lookup | Nothing | No cost at runtime | 9.1 MB a layout, 27 MB for three, or 1-1.5 s of baking at load. More than 40 enemies need. |

**Recommendation: A, with a static field for each objective.** The hero's field is rebuilt as the hero moves. One
field each for the stair, the anvils, the chests, the Keeper's waypoints and the start is built once a layout: 12-16
fields, about 100 KB, 5-8 ms in slices at load. They serve the Keeper's patrol (`KeeperGoal`, `OutworksRule.cs:488`),
the pilots' routing, the validator and the edge marks. They replace P0a's walk estimate round the pit
(`OutworksRule.WalkEstimate`, `:259-283`).

### 3.3 The shared pure body

- `OpenMapNav` in `Scripts/Art/`, pure, linked into CombatChecks. Integer costs and a fixed neighbour order: no float
  enters the field.
- Floats enter at one place: the step direction from a cell to the next. One method, never inlined, as
  `ArenaFloor.FloorDistanceSquared` is (`ArenaFloor.cs:25-36`), for the reason the stamina divergence taught (docs/21).
- The seam:

      public interface IFloorMap
      {
          bool Contains(float x, float y, float margin);
          bool Segment(float x, float y, float tx, float ty, float margin);
          bool Move(ref float x, ref float y, float dx, float dy, float margin);
          float Height(float x, float y);                    // presentation only
          bool HordeSpot(int ordinal, int attempt, float heroX, float heroY, out float x, out float y);
          void PlacePack(int ordinal, int count, float heroX, float heroY, float separation, EntryPlacement[] output);
          bool CanLand(float fromX, float fromY, float toX, float toY);
          IPursuit NewPursuit();                             // one a PackMotion, as FoundryPursuit is today
      }
      public interface IPursuit
      {
          void Target(float x, float y, float goalX, float goalY, ref float targetX, ref float targetY);
      }

  `FoundryMap` gets an instance that forwards to its own statics, and `FoundryPursuit` implements `IPursuit` as it is.
  `ArenaGeometry` carries the map in place of its `IsFoundry` flag. **The seam's gate is the default batch
  byte-identical**, as docs/62 12.6 checked P0a's switch. As built, with each member's contract: section 3.7.
- The simulation: `FoundryRun.Map` is a static `ArenaGeometry.Foundry` today
  (`Tests/Support/DescentSimulation.Foundry.cs:1262`); it becomes the run's active map. A run rebuilds the hero's field
  at most 700 times a floor (200 s x 3.5): an estimated 20-40 ms a run on the desktop, a few percent of a run.

### 3.4 Spawns, the leash and the Bell

- **The spawn ring by path.** `HordeSpot` on the open map picks among cells whose field distance to the hero is 7-12
  units (up to 16 where the map is narrow), in this order: an entry pocket off the screen; a floor cell off the
  screen's sides (more than 5.5 units across from the hero); an entry pocket in view, with the spawn's rise as its
  mark. Never plain floor in view. The validator proves no ring is empty (V6).
- **After a landing** the ring ignores cells nearer by path than the nearest living follower for 2 s (a lever), so a
  jump's seconds are not spent by a spawn at the hero's feet. Without this the chest scene cannot work (row 2).
- **The leash.** A horde enemy more than 20 units of path from the hero for 2 s retires to the body pool and the
  director fills its place (docs/62 3.3 proposed 18). The detour of a ledge is 9-16, inside it, so followers stay.
- **The Bell.** 30 % (20-40) of its spawns come from cells nearer the stair than the hero is, by the stair's static
  field. Never both escapes of one pocket at once (V3 names them).

### 3.5 The cost in the simulation and on the device, to be measured first

Step B1 ends with two numbers in this document: the rebuild's time on the S23 (a development build's
`PerformanceMarkers`, 40 enemies on the greybox) and the simulation's run time with the map against without. If the
rebuild's p99 passes 1 ms, bound it to the leash and slice it.

**B1 on the desktop, as measured (2026-12-05).** `OpenMapBenchmark.TheRebuildWithFortyEnemies` (Tools/CombatChecks,
explicit; Release, .NET 9, a 12-thread Windows 11 desktop). The hero walks layout A from E to S and back six times at
3.5 units a second and 60 fps (8,784 frames, 146 s), and 40 enemies of the five roles' walks (0.9-3.0) step every frame
as `PackMotion` will through B0's seam: the stopping point at a reach of 1.5 turned until `IsStoppingPoint` holds, a
pursuit an enemy (the costliest case: `PackMotion` makes one a pack), the step's `Segment`, the leash with a respawn from
the ring by path (147 enemies leashed and respawned: the slow roles fall behind a hero who never stops).

| Microseconds | mean | p50 | p95 | p99 | max |
|---|---|---|---|---|---|
| The hero's field rebuilt (531 times, 3.6 a second) | 38 | 31 | 55 | 71 | 1,508 |
| 40 enemies' step, a frame | 28 | 14 | 67 | 82 | 1,696 |
| The frame's whole open-map cost | 30 | 15 | 69 | 100 | 1,697 |

The rebuild alone, from every walker node of each layout (1,279-1,302 nodes, three passes): whole, 28-34 µs mean and
43-68 µs p99; bounded to the leash's 24 units (`OpenMapNav.FieldBound`), 8-10 µs mean and 13-17 µs p99. The maxima of
1.4-1.7 ms are single frames of the operating system's: the timed code allocates nothing. Against section 3.2's 0.1-0.5 ms
on the S23, the desktop's 0.03-0.07 ms leaves the phone a factor of 7-15; B7 measures it there. The p99 is far under
1 ms, so the field is neither bounded nor sliced; the bound exists if the S23 asks for it. The simulation's cost with the
map waits for B5's partial; at about 700 rebuilds a floor (section 3.3) and 31 µs it is about 22 ms a run, inside 3.3's
20-40 ms.

### 3.6 What P0b needs from the jump probe

A pure body, stepped at the walk step as `HeroLeap` is (`OutworksRule.cs:534-655`), with: the charge and its 3 s,
the 0.55 s flight, the range, the 25-degree correction, and the landing asked of the map (`IFloorMap.CanLand`, with
row 4's assist). The guard is a rule of its own (row 1). The simulation's pilots need "would this jump land" as a
query with no side effect.

### 3.7 B0: the seam as built (2026-12-05)

The interface is `Scripts/Art/IFloorMap.cs` (`IFloorMap`, `IPursuit`), pure, in CombatChecks through the
`Scripts/Art/*.cs` glob. It is section 3.3's sketch with three members added (`IsStoppingPoint`, `Leashed`,
`HordeSpotAttempts`) and `IPursuit.Target`'s hero named the goal, since a pilot walks to an objective by it too.

**Rules for every member.** Floor units, the floor's origin where a run starts. Deterministic: the same arguments
(and, for a member that takes the hero, the same hero) give the same answer on every runtime, so the scene and the
simulation agree to the bit. A map's floats come from its own bodies; no caller repeats its arithmetic (docs/21's
lesson). Nothing allocates once the map is built except `NewPursuit`. A map may keep state about the hero (the open
map's field, rebuilt lazily when a query names the hero in another cell); such a map serves one run, and the simulation
gives each run its own instance. The court keeps none and is one shared instance, `FoundryMap.Court`.

| Member | Contract | The court (`FoundryMap.Court`) | The open map (B1) |
|---|---|---|---|
| `bool Contains(x, y, margin)` | A walker stands at (x, y) with `margin` round it: the square of half-side `margin` on the map's own axes lies wholly on walkable ground of one piece (no void, gap or wall under it, and no ledge across it). Margin 0 asks for the point alone. Callers pass `HeroMotion.EdgeMargin` (0.6) for anyone standing and 0.62 for a spawn | `FoundryMap.Contains`: the rectangles, bridge and corner cuts on the design axes, less the work islands | The four corners' cells are floor or ramp on the centre's level, or on a ramp that joins it |
| `bool Segment(x, y, tx, ty, margin)` | The square swept along the straight line stays on walkable ground and crosses no wall and no ledge: a walker changes level only along a ramp. Both ends count; touching a boundary blocks. Not promised symmetric to the bit: callers ask in the direction they walk | `FoundryMap.Segment`: the four corner rays' exact interval union, the islands swept exactly | A traversal over the cells the four rays cross |
| `bool Move(ref x, ref y, dx, dy, margin)` | max(1, ceil(max(\|dx\|, \|dy\|) / 0.15)) equal sub-steps, each straight where `Segment` allows it, else split along the map's two axes, each part taken where `Segment` allows it (a slide). True when the walker moved; it never leaves the ground | `FoundryMap.Move` (slides along the design axes) | The same, sliding along the floor's axes |
| `float Height(x, y)` | Presentation only: screen units added to the drawn y (a point draws at x, y x 0.5 + `Height`). No rule, navigation or simulation reads it | The gate ramp: 0 below design u 25, 1.25 above u 27, linear between. One body, `FoundryMap.RampHeight`, which `FoundrySurface` now calls | Level x 0.8, a ramp interpolated along its axis |
| `bool CanLand(fromX, fromY, toX, toY)` | No side effect. The landing is `Contains(to, 0.6)`, on a level no higher than the take-off's, and the straight track crosses no wall (gaps, void and lower ground may be flown over). The range, the correction, row 4's assist and "stay, spend no charge" are the caller's | `Contains(to, 0.6)`: one level, and a flight crosses the pit and the islands as P0a's pads do | As the contract |
| `bool IsStoppingPoint(x, y, heroX, heroY, margin)` | An enemy may stop at (x, y) to strike the hero: `Contains(x, y, margin)` and, on a map with levels, a straight walk joins the hero and the point (`Segment` with the margin). `PackMotion` turns each enemy's point round the hero until it holds (section 3.1, item 3) | `Contains(x, y, margin)` alone, as `PackMotion` always asked | `Contains` and `Segment(hero, point, margin)` |
| `IPursuit NewPursuit()` | A fresh pursuit for one pack or one pilot, never shared between packs or runs; called when a pack is made, never a frame | `new FoundryPursuit()` | A walker's step down the goal's field |
| `bool Leashed(x, y, heroX, heroY)` | The enemy stands beyond the map's leash from the hero by walking distance; the caller counts the seconds (section 3.4: 2 s, then the body pool) | Never: the court has no leash. No caller reads it yet; B3 and B5's horde are the first | 20 units of path on the hero's field |
| `int HordeSpotAttempts` | How many candidates `HordeSpot` offers a spawn; fixed for the map's life | 96 (16 angles x 6 rings) | The ring's candidate count |
| `bool HordeSpot(ordinal, attempt, heroX, heroY, out x, out y)` | The attempt-th candidate (the map's preferred first) for the horde's ordinal-th spawn: true with the spot when it is `Contains(spot, 0.62)`, false and the caller tries the next. No random draw: the ordinal turns the choice. The caller refuses a spot within a body's spacing of a living horde enemy (`TryHordeSpot`, scene and simulation) | `FoundryMap.HordeSpot`: rings 7-12 units by straight line | Section 3.4's ring by path, 7-12 (to 16) units, entry pockets off the screen first |
| `void PlacePack(ordinal, count, heroX, heroY, separation, output)` | `count` (1 to `PackLayout.MaxPackSize`) enemies round the hero into `output[0..count)`: each spot `Contains(spot, 0.62)`, a straight walk from the hero (`Segment` with 0.6), at least `separation` from the earlier spots (`ArenaFloor.FloorDistanceSquared`), side `EntrySides.SideOf(ordinal, slot)`, lateral 0. Throws `InvalidOperationException` when the ground cannot hold the wave | `FoundryMap.PlacePack`: rings 3.5-12 units | The same, on cells that see the hero |
| `IPursuit.Target(x, y, goalX, goalY, ref targetX, ref targetY)` | A walker at (x, y) heads for (targetX, targetY), a point at or beside its goal: an enemy's stopping point beside the hero, a pilot's objective. Where a straight walk (`Segment` with 0.6) reaches the target it stays; otherwise it becomes the next point on a way to the goal, reached in a straight walk; with no way, the walker's own spot. Every walker every step: no allocation. The goal may move; the pursuit may redo its work when it does | `FoundryPursuit`: the 36-node graph round the pit and the islands, its costs redone when the goal moves 0.25 | One step down the field, straightened by sight (section 3.2, A) |

**Where the map is read.** `ArenaGeometry.Map` carries it in place of the `IsFoundry` flag (`IsFoundry` stays, as
"the map is the court", for the region's backdrop); `null` is a hall's plain rhombus. `ArenaGeometry.IsOnPlatform` asks
`Contains`, and the new `ArenaGeometry.IsStoppingPoint` asks `IsStoppingPoint`. The scene's map of the moment is
`ArenaView.Geometry` (B4 swaps what it returns); the simulation's is `FoundryRun.Map` and its `Ground`, a run's own
field in place of the static (B5 swaps it). Through it: `HeroMotion.Move` (and the dash), `PackMotion` (the stopping
point, the pursuit, the step's and the slide's `Segment`), `EntrySides.Place` (`PlacePack` on a map's floor), the
horde's `TryHordeSpot` (scene and simulation), the Outworks Keeper's `PlacePack`, the autopilot's footwork
(`FootworkRule` and `AutopilotCohort`'s kite, escapes, step-in, flank and sidestep take the map) and walk, and every
`Contains` and `Segment` of the simulation's pilots and research partials.

**What stays the court's.** The halls' districts, the gate, the altars, the pit and its band (`PitEruptionRule`,
`FootworkRule.Shelter`), P0a's Outworks layout (`OutworksRule`'s sites and `WalkEstimate`), the region's art and the
depth proof: they are the court's own features, so they keep `FoundryMap`'s statics. Markers (anvils, chests, the
stair, the start) are each map's own; they are not in the seam.

**The gate: no behaviour changed.** Every court answer is the same static body on the same arguments (the explicit
`IFloorMap` members forward to them; `FoundrySurface`'s ramp is `FoundryMap.RampHeight`, moved, not copied), and no
arithmetic moved between assemblies. Checked by running the same set from two binaries, one built at `8c8742f7` (before
B0) and one at `1469344d` (the refactor), each with `dotnet build Tools/CombatChecks/CombatChecks.csproj -c Release
-p:NuGetAudit=false -o Tools/CombatChecks/bin/<side>` and run as `dotnet test Tools/CombatChecks/bin/<side>/CombatChecks.dll`,
with `FOUNDRY_PARALLEL=6`, `FOUNDRY_EDITOR` at an empty folder (no Editor or device evidence read) and a `FOUNDRY_OUT`
of its own a job:

    T="dotnet test Tools/CombatChecks/bin/<side>/CombatChecks.dll"
    # docs/62 12.6's command, on 2 floors and on 4
    FOUNDRY_SEEDS=200 FOUNDRY_LEVERS=0 FOUNDRY_COHORTS=1 FOUNDRY_REALISM=typical FOUNDRY_FLOORS=2 \
      $T --filter "FullyQualifiedName~FoundryBatchReport.TheFoundryFloorOverASeedBatch"
    FOUNDRY_SEEDS=200 FOUNDRY_LEVERS=0 FOUNDRY_COHORTS=1 FOUNDRY_REALISM=typical FOUNDRY_FLOORS=4 \
      $T --filter "FullyQualifiedName~FoundryBatchReport.TheFoundryFloorOverASeedBatch"
    # the off-by-default partials the seam reaches: the Keeper's PlacePack and the Bell's packs, the Wisp's blink and
    # the Regent's copies, Myrr's saplings, the Rush and the glyph's lure
    FOUNDRY_SEEDS=40 OUTWORKS_VARIANTS=p0a FOUNDRY_REALISM=typical FOUNDRY_FLOORS=4 \
      $T --filter "FullyQualifiedName~OutworksResearch.TheOutworksProbe"
    FOUNDRY_SEEDS=20 VAULTS_OPTIONS=wisp,all FOUNDRY_REALISM=typical \
      $T --filter "FullyQualifiedName~VaultsEnemiesResearch.TheVaultsEnemiesOnFloorTwo"
    FOUNDRY_SEEDS=20 FOUNDRY_REALISM=typical $T --filter "FullyQualifiedName~MyrrRoundResearch.MyrrAgainstTheWardenOnFloorThree"
    FOUNDRY_SEEDS=20 FOUNDRY_REALISM=typical $T --filter "FullyQualifiedName~HeroSkillsDescentResearch.TheSkillsInTheDescent"

| Report | Before / after |
|---|---|
| 2 floors: `foundry-batch.csv` (1,076,287 bytes), `foundry-batch-floor2.csv`, `foundry-cohorts-floor2.csv`, `foundry-cohorts.md`, `foundry-gate.md` | byte-identical |
| 4 floors: the same five, `foundry-cohorts-floor3.csv`, `foundry-finale.csv`, `foundry-finale.md` | byte-identical |
| `foundry-batch.md`, 2 and 4 floors | identical but its date line and the batch table's `Wall s` column (wall-clock seconds), as docs/62 12.6 found |
| `outworks-p0a.csv` and `.md`, `vaults-enemies.csv` and `.md`, `myrr-round.csv` and `.md`, `hero-skills-rule.csv` and `.md` | byte-identical |

21 of 23 files byte-identical, the other two differing only in time. `dotnet test Tools/CombatChecks -c Release
-p:NuGetAudit=false`: 1,250 passed, none failed, with the new `FloorMapSeamTests` (six tests: the court through the seam
to the bit on a grid of points, moves, horde spots and packs; the court's own answers; `ArenaGeometry` carrying the map;
the hero, a pack, the entries and the kite giving the court's results to the bit through a map that is not the court,
and asking it; a second map's walls holding the hero and its pack). `UnityCompileCheck`: 0 errors, 0 warnings.

Unity's gates are the lead's (no Unity in the worktree): EditMode and PlayMode in full, as for any change. The classes on
the seam, to read first or to run alone with `Tools/Run-UnityTests.ps1 -Filter`:
- EditMode: `FloorMapSeamTests`, `FoundryMapTests`, `ArenaGeometryTests`, `HeroMotionTests`, `PackMotionTests`,
  `PackSpacingTests`, `PackTests`, `FootworkRuleTests`, `AutopilotCohortTests`, `RegentRuleTests`, `HordeDirectorTests`,
  `SwarmDirectorTests`, `OutworksRuleTests`, `OutworksSimulationTests`, `FoundrySimulationTests`,
  `FoundrySimulationSceneValueTests` (Unity only), `AltarFieldTests` (Unity only), `FoundryCohortTests`,
  `FoundryFinaleTests`, `FoundryMyrrTests`, `FoundrySkillsTests`.
- PlayMode, the horde and the Outworks: `OutworksFlowTests`, `HordeFlowTests`, `HordeMotionTests`, `HordeBodyPoolTests`;
  the foundry's flows: `FoundryDescentFlowTests`, `FoundryRoomsFlowTests`, `RoomSiteFlowTests`, `GateBossFlowTests`,
  `GateHoldFlowTests`, `PitEruptionFlowTests`, `AltarFlowTests`, `ArenaWalkTests`; the autopilot's footwork:
  `EliteStepInFlowTests`, `GlassRegentFlowTests`, `MirrorSentryFlowTests`, `MyrrFlowTests`, `CinderBloomFlowTests`,
  `MapChoiceFlowTests`; the view and the ramp's lift: `ArenaViewTests`, `FoundrySurfaceTests`, `FoundryElevationTests`,
  `FoundryCavernTests`, `DensityProofParityTests`.

## 4. Authoring and seeded layouts

### 4.1 The format

Pieces are C# string tables in a pure file (`Scripts/Art/OpenMapPieces.cs`), because the simulation compiles sources,
not assets (`Tools/CombatChecks/CombatChecks.csproj`), and mirrors asset values as constants under
`FoundrySimulationSceneValueTests`.

- A **piece** is 12 x 12 cells (docs/62 3.1): two layers of 12 strings.
  - Terrain: `.` void, `0`-`5` floor at that level, `^` a ramp rising up the screen from the level below it, `~` a gap
    (lava), `#` a wall, `p` an entry pocket.
  - Markers: `A` an anvil slot, `C` a chest slot, `c` a crate, `K` a Keeper waypoint, `S` the stair, `H` the start,
    `L` a landmark, `1`-`4` a pad's launch and `a`-`d` its landing, `X` the challenge ring.
- A **layout** is a 3 x 7 table of (piece, mirrored or not) and its slot lists. 36 x 84 is exactly 3 x 7 pieces.
- **Pieces for P0b: about twelve.** The south sill (start, both forks in view), fork left, fork right, the service
  ramp, the ledge over the chest, the chest pocket, the plaza, the return ramp, the middle junction, the lava rift with
  its pad pair, the north pass, the stair head; and a solid filler.
- **Three layouts.** L1 is the acceptance scene of answer 3B: the chest's shortcut on the left. L2 puts the challenge
  ring on the right and the rift in the middle. L3 crosses the loops at the junction. Each may be mirrored left to
  right, which the floor-aligned grid makes free.
- **The seed.** A purpose of its own in the run's random (as `HordeRule.RandomPurpose = 5`, `HordeDirector.cs:79`), so
  no other draw moves: the layout (3), the mirror (2), four of six anvil slots (15), three of five chest slots (10), one
  of two Keeper loops (2). 1,800 arrangements, all enumerable.

### 4.2 Why enumerable matters

The validator runs in the tests over **every** arrangement, not at runtime: 1,800 maps x about 20 field passes is a
few seconds in CombatChecks. A run never rejects and redraws, so the scene and the simulation cannot disagree on which
map a seed gives, and a bad piece fails the build, not a player's run.

### 4.3 The validation tests (CombatChecks and EditMode, on the pure map)

| # | Rule | How |
|---|---|---|
| V1 | Every walkable cell is reached on foot from the start. No pocket exists that only a jump or a pad enters, so no enemy-free ground exists | One field from the start over cells with the hero's clearance |
| V2 | The stair, every anvil slot, every chest slot, every Keeper waypoint and the challenge ring are reached on foot, with no jump and no pad | The static fields are finite |
| V3 | Two escapes: each anvil's ring and the stair's approach have two walking routes to the loops that share no cell outside the ring; a chest's pocket has one and either a second or a jump out | Two augmenting paths on the cell graph |
| V4 | No balcony for farming: no cell from which the hero's longest reach covers a patch of ground whose walk to the hero is long. The Forge Bow reaches 5 and the Mortar 4 against an enemy's 1.5-1.7 (`Data/Weapons/*.asset:19`) | For each cell: the cells within 5 units by straight line whose path is more than 14 longer than the line; flag a patch of 12 cells or more. The simulation's hopper pilot tests what geometry cannot (section 7.2) |
| V5 | Anvils at least 12 units apart; 70 % of each ring walkable; no ring in a hidden strip | Geometry |
| V6 | From every hero cell, at least six spawn candidates off the screen within 7-16 units of path | The hero's field a cell |
| V7 | Every gap meant for the jump is one cell wide; every shortcut ledge has a landing pocket of 2 units (1.6-2.5) clear and a ramp back within 16 units for a hero who misses | Geometry and the fields |
| V8 | The height rule of section 2.2: no walkable cell within 2h + 0.5 behind a ledge whose high side is down the screen; no bare east or west ledge | Geometry |
| V9 | Paths: loops at least four cells wide, nothing walkable under two; the start to the stair 60 units or more by the line and 90-130 by either loop | The fields |
| V10 | The chest scene: from each shortcut ledge's top to its pocket the followers walk 9-16 units | The pocket's field |
| V11 | The same seed gives the same map in the scene and the simulation, and each layout's field checksums are pinned | A parity test |

### 4.4 B1-B2 as built (2026-12-05)

Steps B1 and B2, on `8c8742f7` with B0's contract (section 3.7) cherry-picked beneath them. Pure code only: nothing in
the game reads it until B4, and no scene, prefab, asset or setting changed.

**Files.** `Scripts/Art/OpenMap.cs` (the map, an `IFloorMap`), `OpenMapNav.cs` (the fields, the pursuit, the ring, the
leash), `OpenMapLayout.cs` (the authored format and its import) and `OpenMapLayouts.cs` (the owner's three layouts);
`Tests/Support/OpenMapValidator.cs` (section 4.3 adapted, with an exact walk for its measures);
`Tests/EditMode/OpenMapTests.cs` (B1) and `OpenMapLayoutTests.cs` (B2), run by CombatChecks and EditMode alike;
`Tools/CombatChecks/OpenMapBenchmark.cs` and `OpenMapDrawing.cs` (explicit); `Tools/OpenMap/draw_open_map.py`; the
drawings `docs/research/images/2026-12-05_openmap_A.png`, `_B.png` and `_C.png`, beside the owner's plans.

**The cell.** One byte: bits 0-2 the level (0-5; a ramp's is the level it rises to), bits 3-5 the kind (0 void, 1 solid,
2 lava, 3 floor, 4 ramp), bit 6 a lip (a jump may drop south off this floor: the owner's `v`), bit 7 an edge mouth
(`H`). Section 2.2's axes: cell (c, r) covers x in [c - 18, c - 17) and y in [r, r + 1); the owner's (x; y) is column
x - 1, row 84 - y, so E (18; 81) stands at (-0.5, 3.5) and S (18; 4) at (-0.5, 80.5). A ramp rises one level to the
north along its group's rows (its R cells side by side). Two cells side by side are linked when the ground's height runs
on across their edge, so a level step, a ramp's side and a gap are walls to every walker and navigation stays undirected:
the only one-way move is the jump's drop off a lip. An objective hides its cell, which is floor at the level its table
gives; each site has a stand, its cell's centre or the nearest point (a tenth-unit grid within a unit) where a spawn's
margin of 0.62 fits on its level - an edge mouth's lies 0.2 in from its cell's centre, 0.7 from the map's edge; C1's
0.2-0.3 from its centre, 0.7 off the lava.

**The fields.** The navigation runs on the cell corners: a corner is a node when its four cells are walkable and linked,
which for a margin between 0.5 and 1 (every walker's 0.6) is exactly where a walker stands, and a move between two nodes
is exactly a walk (`OpenMapTests.TheLatticeIsExactForTheWalkersMargin` checks every node and move of the three
layouts against `Contains` and `Segment`). A field is Dijkstra with a bucket queue over the eight moves, 10 a straight
step and 14 a diagonal, in a fixed order: integers only, a function of its goal alone, so the scene and the simulation
cannot part on it whatever order they ask in. The nav keeps four goal fields - the hero's, held while the hero stands
in its node, and a pilot's objective's beside it, so neither rebuilds the other's - and one static field a site,
built on first use or all at load (`PrepareSiteFields`: 31-32 fields, about 0.4 MB a layout).

**The seam's answers** (section 3.7's right-hand column, as built). No adapter is needed: `OpenMap : IFloorMap` and
`OpenMapPursuit : IPursuit`. A map carries its hero's field, so each run builds its own map (`OpenMapLayout.Build`).

| Member | The open map |
|---|---|
| `Contains`, `Segment` | Every cell the closed square touches (swept along the line for `Segment`) is walkable, and every two of them side by side are linked. Not "the four rays": at a margin over half a cell the square's middle sweeps over a one-cell gap that all four corner rays miss (`OpenMapTests.TheSweptSquareCatchesAGapBetweenItsCorners`). Touching a boundary blocks |
| `Move` | The court's sub-steps of 0.15 and two-axis slide, along the floor's axes |
| `Height` | The level x 0.8; a ramp's height along its run |
| `CanLand` | The take-off on the ground; the landing `Contains(to, 0.6)`, on the same level or lower only where the track leaves a lip across its south edge (the owner's one-way drop; "the same or lower via a drop"); the track crosses no wall, no map edge and no higher ground; lava and void are flown over. No range: the range, the correction and the assist are the jump's |
| `IsStoppingPoint` | `Contains(point, margin)` and `Segment(hero, point, margin)` |
| `NewPursuit` | `OpenMapPursuit`: the target kept when a straight walk reaches it; else the farthest of the next four nodes down its goal's field that the walker sees; else its own node; else it waits. The goal is the hero (the kept hero field) or a pilot's objective (a kept field of its own) |
| `Leashed` | More than 20 units of walk on the hero's field, or none |
| `HordeSpotAttempts` | 96 |
| `HordeSpot` | Section 3.4's ring by walk, in five tiers: a mouth off the screen 7-12 units away; one 12-16 away; plain floor off the screen's sides (more than 5.5 across) 7-12 away; 12-16 away; then the farther mouths, nearest first. Each of the first four turned by the ordinal. Never anything in the 11 x 32 view (9 x 30 and a unit each side); every spot stands the spawn's margin. `SpawnOnFloor` is on; off, the plain floor's tiers are empty - the owner's mouths only |
| `PlacePack` | The court's rings of 3.5-12 on the open map's `Contains` and `Segment` |

**The benchmark** (section 3.5, the desktop): the hero's field rebuilt in 38 µs mean and 71 µs p99 on layout A with
40 enemies stepping, whose step costs 28 µs mean and 82 µs p99 a frame; from every walker node of the three layouts
28-34 µs mean and 43-68 µs p99, 8-10 µs mean bounded to the leash's 24 units. Section 3.2 estimated 0.1-0.5 ms on the
S23; B7 measures it there.

**The layouts.** `OpenMapLayouts.CraneWay`, `BrokenSpine` and `CrossScaffold`: the doc's 84 rows of 36, verbatim
(`OpenMapLayoutTests.TheGridsAreTheDocsVerbatim` reads the doc), every object's level, the Keeper's stops K1... in the
patrol's order, the six ramps' bounds and levels, the lip, the pad (east, 7 units, its landing), the tower's, the crane's
and the bellows' solid bases, and the owner's route measures. `Build` throws where a table and the grid disagree. Section
4.1's pieces are not built: a piece set would assemble rows and table rows and call the same `Build`, so the map, the
navigation and the validator never know how a layout was made - `OpenMapLayout` is the seam for pieces. With whole maps
there are three arrangements, not 1,800.

**The validator** on the owner's layouts (the walkers' margin of 0.6; jumps, drops and pads off but in V7):

| Rule | A Crane Way | B Broken Spine | C Cross Scaffold |
|---|---|---|---|
| C: 4 anvils, 3 chests, 8 crates, 1 hall wave, 1 secret, 1 pad, 6 mouths, one Keeper | pass (K1-K5) | pass (K1-K4) | pass (K1-K4) |
| V1: every walkable cell on foot from E, by linked neighbours and by walker node | pass: 1,585 cells, 1,290 nodes | pass: 1,574, 1,279 | pass: 1,603, 1,302 |
| V2: every objective on foot from E | pass: 32 sites | pass: 31 | pass: 31 |
| V3: two final approaches to S (8 units out); two escapes an anvil (4 units out, each walking 8 more without coming back) | pass: S 2; A1-A4 2, 2, 3, 3 | pass: S 2; 2, 3, 2, 2 | pass: S 2; 2, 2, 2, 2 |
| V4: no safe balcony - levels meet only at ramps; every raised terrace has one | pass: no bare ledge; 3 raised terraces | pass; 2 | pass; 3 |
| V5: each anvil's 2.2 ring on walkable ground (the hero stands on all of it); anvils 12 apart | pass: 100 %; 20.0 | pass: 100 %; 17.7 | pass: 100 %; 22.0 |
| V6: the six mouths outside the 9 x 30 view round E | pass | pass | pass |
| V7: the chest's jump within 2.4 with the 0.6 margin; the gap at most 1.2 | pass: gap 1.0; shortest jump 2.21; a 0.20 band of take-off | pass: the same | pass: the same |
| V8: no ground hidden behind a ledge high to the south; no east-west ledge | pass: 0; 0 | pass | pass |
| V9: E to S 60 by the line; no ground too narrow to stand on | pass: 77 by the line, 83.14 walked; 0 | pass: 86.48; 0 | pass: 85.24; 0 |
| V10: the followers walk 9-16 from the ledge's top to the pocket | **fail: 17.91** | **fail: 16.71** | **fail: 16.30** |
| V11: one layout, one map and fields; pinned by the tests | pass | pass | pass |
| P: the owner's route measures, read again at their margin of 0.25 | pass | pass | pass |

Since V10's widening (below, the lead's call) the game's layouts read the same but for four rows: V1 1,590 cells and
1,296 nodes / 1,579, 1,285 / 1,608, 1,308 (five ramp cells more); V10 **pass: 15.91 / 14.71 / 14.30**; V11's checksums
(cells 06e88838 / 559629f6 / 7b68e840); P with the chest's walk re-measured (13.98 / 12.50 / 11.65 against the doc's new
13.97 / 12.49 / 11.64) and every other owner number as before. The table above is the owner's originals', and
`OpenMapLayoutTests.TheWideningIsFiveCellsAndOnlyTheOriginalsFailV10` keeps reading it on them (`OpenMapLayoutFixes.Originals`,
rebuilt to B2's checksums).

Read beside it (reported, not gated):

- **P, the import's check.** The validator walks the owner's routes again by the owner's own method - the exact
  shortest walk between corners that see each other, the cells shrunk 0.25 - and every number of the doc comes back to
  its second decimal: E to S 82.02 / 85.27 / 83.84 (theirs 83.83), the chest's walk 15.98 / 14.50 / 13.65, C1 to the pad,
  the pad's landing to S, every Keeper leg, every anvil's exits at 4.00. The grids, the ramps' levels and the links are
  the owner's design as the owner measured it.
- **V6, the owner's spawn rule.** From every walker node as the hero's: a mouth off the screen within 7-12 units of
  walk from 16-17 % of the nodes, within 7-16 from 29 %; six off-screen floor spots within 7-16 (section 4.3's V6)
  from 90-98 %. With mouths only, most of the floor has no mouth inside 16 units of walk: a group sets out early from a
  far mouth or the wave waits, as the owner's design says it will. Which rule B3 plays is a decision (`SpawnOnFloor`).
- **V7, the jump against the margin.** The owner's own jump, (5; 37.6) to (5; 40), lands 0.5 from the lava, inside the
  far edge's 0.6. With the game's margin the shortest jump off the lip is 2.21, and a straight 2.4 jump lands only from a
  0.20-unit band of the lip: section 1.2 row 4, exactly. Row 4's 0.4 of assist, read as "the range's end, else up to 0.4
  past it", widens the band to 0.60; read literally ("the farthest valid point up to the range" first), the assist never
  reaches past the range from standing ground, since the take-off's own ground is always a valid short landing - a point
  for the jump probe, whose landing rule this is. In C the owner's jump line, x = 7, runs along the pocket's east edge,
  0.5 from the lava beside it, inside the margin: a straight jump goes from x 3.1-6.9.
- **V9.** Section 4.3's 90-130 units by either loop is met by no layout. The owner designed 23-24 s of pure walk from E
  to S (82-85 units); the band was this plan's estimate before the design existed. Not gated.

**V10, the finding.** By the walkers' real margin (every enemy keeps `HeroMotion.EdgeMargin`, 0.6, from every edge) the
followers' walk from the ledge's top to the chest's pocket is 17.91, 16.71 and 16.30 against section 4.3's 9-16 and the
design's own 10-16; by the owner's measure it is 15.98, 14.50 and 13.65. The walk rounds the two-cell lava block between
the pocket and the ramp at four corners, and the wider margin adds about 0.7 a corner. By the design's own reckoning (a
follower at 3.5 units a second leaving with the hero, the 0.55 s flight and the 0.65 s opening) the time the chest buys
grows from 3.36 / 2.94 / 2.70 s to about 3.92 / 3.57 / 3.46 s; against the slower roles of the game (0.9-3.0 units a
second) it grows further, and B5's "seconds from the landing to the first strike, 2.5 (1.5-4) a role" is the reading
that decides. B2 left the grids as authored and proposed a minimal fix apart; the lead took it (below).

**V10's fix, taken - the lead's call, 2026-12-05** (one commit, "V10's widening taken", so the owner may still refuse it:
revert that commit). Ramp R4 one column wider to the west, over the lava block's east column: five cells a layout,
(9; y - 1) to (9; y + 3) from `L` to `R`, where y is the lip's row (38 in A, 42 in B, 46 in C), and R4's row in the table
x = 9...14. The lip, its gap, the pocket and the chest stay as authored; the block's west column still parts them from the
ramp, so no ledge appears. The followers' walk is 15.91 / 14.71 / 14.30 at the walkers' margin (13.98 / 12.50 / 11.65 at
the owner's) and every rule passes on all three, with E to S, the jump and the Keeper's loop unchanged; by the design's
own reckoning the chest buys 3.35 / 3.00 / 2.89 s at the walkers' margin, the 3.36 / 2.94 / 2.70 s the owner designed at
0.25. Narrowing the block from the west instead buys 0.4 only: the walk's diagonals lengthen as much as its straight legs
shorten. Applied to `OpenMapLayouts` (the rows, R4's table row and the chest's walk among the measures, re-measured by the
owner's method) and to the design doc together: its three grids, its R4 rows, its chest walks and the summary table, with a
note in Turkish (the lead's call, V10, the 0.6 margin, the numbers before and after). `OpenMapLayoutFixes` is now the
record: the five cells and the owner's originals rebuilt from them, so the validator still reads B2's finding on the
owner's grids. The drawings `docs/research/images/2026-12-05_openmap_A.png`, `_B.png` and `_C.png` are the game's layouts
with the five cells outlined; the proposal's `_A-fix.png`, `_B-fix.png` and `_C-fix.png` are retired. The owner's coloured
plans (`2026-12-05_outworks_plan-*.png`) still show the original grids.

**What the later steps take.** B3: the sites (`OpenMap.Sites`: anvils, chests, crates, the hall wave, the secret, the
pad and its landing, the Keeper's stops in order, the mouths, the stair, the entry) with their stands and static fields;
the spawn rule's choice. B4: `OpenMap` behind `ArenaGeometry.Map`, the greybox from the bytes (`OpenMap.Cell`) and the
lift from `Height`; a run's map from `OpenMapLayout.Build`. B5: the same, and `IPursuit` for the pilots' objectives.

**Running them.** CombatChecks runs both test classes in every plain run (`OpenMapTests`, 25 tests;
`OpenMapLayoutTests`, 7 with the widening's). Unity's EditMode:
`pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -Filter "Cryptforge.Tests.OpenMapTests;Cryptforge.Tests.OpenMapLayoutTests" -SkipApk`.
The drawings: `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~OpenMapDrawing"`,
then `python Tools/OpenMap/draw_open_map.py TestResults/openmap docs/research/images`.

## 5. Objectives in the open map

| Objective | P0a has (reusable) | What changes or is new |
|---|---|---|
| **Tithe Anvils** | `AnvilField` and its rule: ring 2.2, 5 s, half-rate drain (`OutworksRule.cs:26-37`, `:323-395`); the capture's offer (`CombatSetup.cs:342`, `:699`); the ring and the label (`Scripts/UI/OutworksView.cs`) | The three sites are constants in court coordinates: they come from the layout (four of six slots). The view's lift goes through the map (`OutworksView.cs:493`). No surge at a capture: the design steers the standing crowd. |
| **The Keeper** | `OutworksPhase`'s states, aggro at 7, the patrol at 0.7 pace, the health share of 12, the key (`OutworksRule.cs:49-57`, `:397-517`); it is the floor's first elite wave | The loop comes from the layout; the patrol walks by a waypoint's static field; the pack is placed by `IFloorMap.PlacePack` (the simulation's call, `Tests/Support/DescentSimulation.Outworks.cs:257`). It takes the removed elite rooms' pay. Its time is owner question 2. |
| **Chests** | `ChestRule`'s rewards by the run's chest ordinal (`ChestRule.cs`) | New `ChestField`: three of five slots, standing within reach for 0.65 s (0.4-0.9) opens one. `ChestSpawner` stays the hall floors'. |
| **Crates** | The ground drops and their collection (`EncounterController.cs:780-781`, docs/37) | New: eight (5-12) spots; a crate breaks when the hero walks over it (radius 0.6) and leaves a small experience or gold drop. No targeting change. |
| **The optional hall wave** | The halls' authored waves and the room-site wait (`EncounterController.cs:791-800`, site radius 1.6) | New inside the phase: standing in the ring for 1.5 s starts one of floor 1's hall waves there; the clear drops a chest. One a map (0-2). Sealed while the Keeper's pack stands and after the Bell (row 12). |
| **The Bell** | `OutworksPhase.Tick`, the swarm over the ladder 4 / 6 / 8, the HUD's clock ("Bell in 1:05") | 2:40 (2:25-2:55) as a lever; the ladder sized so the horde and the swarm reach 32-36; 30 % from the stair's side (section 3.4). |
| **The Ascent Stair** | `StepStair` and `ExitDwell`: standing still for 1 s within 1.3 (`OutworksRule.cs:100`, `:525`); the seal and its arrow (`Scripts/UI/ExitSealView.cs`) | The hold becomes 0.7 s (0.5-1.0) with the mark filling first. Held, it starts the transition of section 2.4, not the halls. |
| **Pads** | `HeroLeap`: a stand of 0.3 s on the centre launches (`OutworksRule.cs:187-191`, `:534-655`) | The pairs come from the layout; a carry of 7 units (6-9) at the pad's own time; one rift a map. |
| **Edge marks** | `OutworksView`, `EdgeLabel`, merged and stacked labels (docs/62 12.9) | At most three (`OutworksRule.MaxArrows` is 4, `:213`): the stair, the chosen objective, a near chance. |
| **The pilot** | `OutworksPilot`: objective by cohort habits, the notice share (`Scripts/Core/OutworksPilot.cs`) | Section 7.2. |
| **Telemetry** | `outworks_step` events (docs/62 12.7) | Add the chest, the crate, the challenge, the jump, the route taken. |
| **Text** | The `outworks.*` rows, Turkish beside each (`Resources/Localisation/Strings.txt:553-560`) | The chest, the challenge ring, the jump's hint, the map choice's copy (section 8, P1). |

Not in P0b: the vendor, the greed altars on the open map (the court's two stay the hall floors'), a second Keeper, the
magnet and the gilded anvil. They are slots in the format, empty.

### 5.1 B3 as built (2026-12-05)

Step B3 on B0, B1-B2 and the jump probe: the pure rules of the objectives, read from an open map's layout
(`OpenMap.Sites`). Pure code only - no `UnityEngine`, in CombatChecks and EditMode alike. Nothing in the game reads it
until B4 (the scene) and B5 (the simulation); no scene, prefab, asset or setting changed, and the default batch is
byte-identical (below). The rules read the layout's sites, which V10's widening (section 4.4, its own commit after this
step's, so it reverts alone) does not move: every rule test passes on the owner's grids as authored and as widened. The
numbers below were read on the widened grids.

**Files.** `Scripts/Combat/OpenPhaseRule.cs`: every number (`OpenPhaseRule`), the levers that carry them
(`OpenPhaseLevers`), the chests (`ChestField`), the walk-over caches - crates and the secret - (`CacheField`), the
hall-wave challenge (`HallChallenge`), the spawns' order (`OpenSpawns`) and the swap's record (`BossSwap`).
`Scripts/Combat/OpenPhase.cs`: the phase, `OutworksPhase`'s successor, and its frame's events (`OpenPhaseEvent`).
`Scripts/Combat/OutworksRule.cs`: P0a's `AnvilField` and `HeroLeap` take their sites from a layout - `AnvilField(x, y,
radius, charge, decay)`, and a new `PadSet` for `HeroLeap(PadSet)` - their parameterless constructors the court's to the bit
(`OpenPhaseTests.TheCourtsPadsAndAnvilsAreP0asToTheBit`; P0a's probe byte-identical, below). `Tests/EditMode/OpenPhaseTests.cs`,
22 tests on the three layouts, and a 23rd that comes with the widening's commit (`TheV10WideningMovesNoObjective`: the five
cells move no site the rules read, on `OpenMapLayoutFixes.Originals`).

**Reused from P0a**, not copied: `AnvilField` (the capture and the drain), `HeroLeap` (the pad: the stand on the centre,
the beat, the arc, never a walk across), `KeeperState` and the Keeper's goal (`OutworksPhase.KeeperGoal`'s loop and
turn), `OutworksRule.Within` (every radius, one body), the Keeper's pay (`OutworksRule.KeeperHealthShare` and kin, aliased),
the Bell's ladder and `SwarmDirector` (unchanged: the caller's), `ChestRule.RewardFor` (a chest's pay). The stair's hold is
`ExitDwell`'s rule - standing still on it, a step or a move starts it again - written in the phase, since `ExitDwell`'s 1 s
is the shipped finale's and gate's. `OutworksPilot` waits for B5's `OpenMapPilot`. From B1: `OpenMapNav`'s fields (every walk
here: the Keeper's aggro, its leash, its start, the spawns) and its ring (`HordeSpot`).

**Every number** (`OpenPhaseRule`; each one a lever in `OpenPhaseLevers`, which the phase copies and checks; the scene
plays the defaults):

| Constant | Value | Sweep | What |
|---|---|---|---|
| `BellSeconds` | 160 s (2:40) | 145-175 (2:25-2:55), design A | The Bell: the stair opens for everyone, a standing Keeper and a running challenge withdraw, the swarm rises |
| `HordeFrom` | 30 s | 20-35, design A's introduction | The horde's state by the phase's clock: Ramp, then Horde |
| `PressureFrom` | 90 s | 75-105, design A's middle of 45-70 s | Pressure from here, through the Bell |
| `KeeperSeconds` | 90 s (1:30) | 75-105 (1:15-1:45) | The Keeper's first appearance: the lead's call on owner question 2 (b), so the key saves only the last 30-45 s and the Bell |
| `KeeperAggroRadius` | 7 units **of walk** | - (P0a's 7) | It turns on a hero this near on foot, or on a strike |
| `KeeperPatrolShare` | 0.7 | - (P0a's) | Its patrol pace, a share of its walk |
| `KeeperHealthShare`, `KeeperExperienceShare`, `KeeperGoldShare` | 12, 3, 2 | - (P0a's; B6 fits the health to the design's 20 s fight, 14-26) | Its Captain's health and pay |
| `KeeperStopReach` | 2.2 | - (P0a's waypoint reach) | A stop counts as reached |
| `KeeperLeashUnits`, `KeeperLeashSeconds` | 20 units of walk, 2 s | - (`OpenMapNav`'s leash, section 3.4) | A hunting Keeper left this far behind this long walks back to its loop |
| `AnvilRadius` | 2.2 | 1.8-2.5, design D | The ring; moving inside it charges |
| `AnvilChargeSeconds` | 5 s | 4-6 | The capture: today's card pick (`RunState.GrantBonusUpgrade`), as P0a's |
| `AnvilDecayShare` | 0.5 | 0.35-0.65 | The drain outside the ring, a share of the fill rate |
| `ChestOpenSeconds` | 0.65 s | 0.4-0.9, design C and D | A chest opens once the hero has stayed this long within its reach |
| `ChestReach` | 0.75 | - (`ChestRule.PickupRadius`) | The reach; walking inside it is fine |
| `CrateRadius` | 0.6 | - (section 5) | A crate breaks under the hero's feet |
| `CrateDrops`, `CrateExperience`, `CrateGold` | 3 drops of 2 experience and 1 gold | not in the design: 2-4, 1-3, 0-2 | A crate's cluster: 6 and 3 a crate, 48 and 24 the map's eight - starting values for B6's split (design D: exploration 10 %, 5-15) |
| `SecretRadius` | 0.6 | - | The secret, walked onto |
| `SecretDrops`, `SecretExperience`, `SecretGold` | 5 drops of 2 and 3 | not in the design: 3-8, 1-3, 1-5 | Its cluster: 10 and 15 |
| `ClusterScatter` | 0.35 | - | A cluster's drops round its centre (inside the spawn margin and the pickup reach); eight fixed directions as float literals, no trigonometry |
| `ChallengeRadius` | 1.6 | - (`FoundryMap.RoomSiteRadius`, a hall's site) | The W ring |
| `ChallengeStartSeconds` | 1.5 s | not in the design: 1-2 (section 5) | The stay that starts the wave; a walk through at 3.5 never does (0.9 s) |
| `ChallengeHall`, `ChallengeWave` | 2, 0 | 0-2 | The wave: floor 1's third combat hall's first (the Slag Gate: Grunt, Runner, two Cinder Mites), at the hall's strength and pay |
| `ChallengeRewardKind` | Chest | Chest or Card, design D | The clear's reward: a chest at the ring, or a card |
| `PadDwellSeconds` | 0.3 s | 0.22-0.40, design B | The stand on the pad's centre (P0a's 0.35 trigger) |
| `PadCarry` | 7 units | 6-9, design B | The layout's own carry (`OpenMapLayoutPad.Carry`), east; the tests hold the two equal |
| `PadSeconds` | 0.9 s | - (P0a's) | The flight |
| `StairHoldSeconds` | 0.7 s | 0.5-1.0, design E | The stair's hold, the mark filling first (`StairShare`) |
| `StairRadius` | 1.3 | - (P0a's, the gate's) | Standing still within it holds |
| `SpawnOnFloor` | on | on / off | Off-screen floor joins the ring after the mouths; off, the owner's mouths only |
| `BellStairSidePercent` | 30 % | 20-40, design D | The Bell's spawns, by ordinal, that come first from cells nearer the stair than the hero (`StairSide`: integers, spread 0, 4, 7, 10 ...) |
| `LandingGraceSeconds` | 2 s | - (section 3.4's lever) | After a landing, nothing spawns nearer the hero on foot than its nearest follower |
| `ArriveX`, `ArriveY`, `GateNotBeforeSeconds`, `RoomAfter` | (0, 0), 0 s, the Forge then the Boss | - (section 6.1) | The swap: the court's origin, no gate hold, two rooms |

Counts are the layout's: four anvils, three chests, eight crates, one secret, one challenge, one pad, the Keeper's 4-5
stops. `OpenPhaseLevers.AnvilCount` and `ChestCount` play only the first n (section 7.2's 3 / 4 anvils, 2 / 3 chests).

**The frame.** `OpenPhase.Step(deltaTime, hero)` is the frame's last step and returns its events (`OpenPhaseEvent`, also
`Frame`; the anvil, chest and crate behind them in `FrameAnvil`, `FrameChest`, `FrameCrate`), in this order: the clock and
the Bell (`BellRang`, with `KeeperWithdrew` and `ChallengeWithdrew`), the stair's light (`StairOpened`, by the key or the
Bell), the Keeper due (`KeeperDue`), the anvils (`AnvilCaptured`), the chests (`ChestOpened`), the crates and the secret
(`CrateBroken`, `SecretOpened`), the challenge (`ChallengeStarted`), the spawns' grace, and the stair's hold
(`SwapToBoss`). The caller answers them in their bits' order; the scene and the simulation call it the same way:
1. the walk step (the jump, the pad's `HeroLeap` over `phase.Pads`; a landing calls `Spawns.Landed`);
2. the packs - the Keeper's walks to `KeeperGoal`'s point;
3. the horde, its state `phase.HordeState`, its spots by `Spawns.Fill`; the drops picked up;
4. `Step`, unless a choice is open (P0a's rule: nothing advances behind one).

`KeeperFell` and `ChallengeCleared` are the caller's, when those packs fall.

**The swap** is an event three ways: `SwapToBoss` among the frame's events, `SwappedToBoss` (a C# event, raised once, after
the frame's events are set) and `phase.Swap`, a `BossSwap` - the clock, by the key or the Bell, the Bell's escape seconds,
the anvils, chests, crates and secret taken, the challenge's and the Keeper's ends, and the arrival (the court's origin).
After it `Step` does nothing.

**Readings the code takes** (each with its test; the lead may want another):
- **The Keeper's aggro is by walk** (7 units on the hero's field), where P0a's was by the line: across a ledge a hero 4
  units off by the line is a ramp's walk away (`TheKeeperTurnsWithinSevenUnitsOnFootOrWhenStruck`: the lip's top and the
  chest's pocket in A, 4 by the line, 16.8 on the hero's field). On flat ground the same.
- **The leash.** P0a had none (its court was small). On the open map a hunting Keeper the hero leaves more than 20 units
  behind on foot for 2 s - the horde's leash, section 3.4 - gives up and walks back to the stop of its loop nearest it on
  foot (`KeeperLeashes` counts it; a strike resets the count; the caller sets its patrol pace again when the state is back to
  `Patrolling`). Its Captain walks 1.4 against the hero's 3.5, so without it the Keeper would trail the hero over the map.
- **Its strikes are a count**, `strikes` (its pack's strikes since it walked on): a rise turns it. P0a's caller passed a
  flag that stayed set; with a leash that would turn it again at once.
- **Its start**: the stop farthest from the hero on foot among those out of view, else the farthest; from E, K4 in A
  (76.8 units on the field), K2 in B (60.0), K1 in C (27.8: C's loop rings the south junction). Its pack is placed round
  the stop (`IFloorMap.PlacePack`, 3.5-12 units in sight of the stop), so an escort can stand in view when the stop lies
  near the view's edge: B4 marks the arrival (the lantern's rise) or places the pack refusing in-view slots.
- **One wave pack at a time** (row 12): the challenge is sealed while the Keeper stands or is due and after the Bell; the
  Keeper waits while the challenge's wave stands; the Bell withdraws a running wave unrewarded.
- **A chest's stay allows walking** inside its 0.75 reach, as the altars and anvils do (the altars' lesson of
  2026-10-24); stepping out starts it again. Its pay is `ChestRule`'s by the order the phase's chests open (heal, gold, heal
  - the three halls' chests it replaces) and the run's chest ordinal (the book).
- **Every rule reads the ground track**, mid-air too (docs/62 13.1's rule): a jump's or a pad's track over a crate breaks
  it; the stair's hold needs stillness, so a flight never holds it.
- **The Bell's swarm** keeps OutworksRule's ladder (4 / 6 / 8): with the horde's Pressure target of 16, half again at a
  kill ratio of one, 24 + 8 = 32, inside section 5's 32-36. Its spots come from `Spawns.Fill(ordinal, hero, bell: true)`,
  not P0a's `EntrySides.Place` round the hero, which would pop enemies in on visible ground. The ring is uneven: from E
  30-39 candidates (no mouth within 16 on foot there, 6 far mouths); from the twelve anvils 6-96, of which 2-79 lie
  nearer the stair. Where none does, a stair-side spawn takes the ring as it is.
- **Not built:** "never both escapes of one pocket at once" (section 3.4) - the Bell's stair share does not yet read V3's
  escapes; the edge marks, the telemetry and the text (B4).

**Checks.** `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false` at the tip (B3 and the widening): 1,333
passed, none failed (with the 23 new `OpenPhaseTests`); on B3's commit alone, before the widening, its 22 pass beside B2's
`OpenMapLayoutTests` as B2 left them. `UnityCompileCheck`: 0 errors, 0 warnings. **The default batch is byte-identical**,
as B0 checked (section 3.7): docs/62 12.6's command on 2 floors and on 4
(seeds 1-200, both heroes, the cohorts with typical hands) and P0a's probe on 40 seeds (`OUTWORKS_VARIANTS=p0a`, which
plays the shared `AnvilField` and `HeroLeap`), from binaries built before (`13853203`, lead-integrate-33) and after (this
step's tip, B3 and the widening), each run as section 3.7's commands with `FOUNDRY_PARALLEL=6`, `FOUNDRY_EDITOR` at an empty
folder and a `FOUNDRY_OUT` of its own a job:

| Report | Before / after |
|---|---|
| 2 floors: `foundry-batch.csv` (1,076,287 bytes), `foundry-batch-floor2.csv`, `foundry-cohorts-floor2.csv`, `foundry-cohorts.md`, `foundry-gate.md` | byte-identical |
| 4 floors: the same five, `foundry-cohorts-floor3.csv`, `foundry-finale.csv`, `foundry-finale.md` | byte-identical |
| `foundry-batch.md`, 2 and 4 floors | identical but its date line and the batch table's `Wall s` column, as docs/62 12.6 found |
| `outworks-p0a.csv` (111,919 bytes) and `outworks-p0a.md`: P0a's probe on seeds 1-40, four floors, typical hands | byte-identical |

15 of 17 files byte-identical, the other two differing only in time.

**For B4 (the scene).** Make one `OpenPhase` a run on the run's map (`OpenMapLayout.Build`) and build the map's static
fields at load (`Map.Nav.PrepareSiteFields()`: the stair's and the stops' fields are otherwise built the first time the
Bell's stair share or a leashed Keeper asks); `new HeroLeap(phase.Pads)` for the pad; the horde's and the Bell's spots from `phase.Spawns.Fill` (take the first a body's spacing clear of the horde,
`TryHordeSpot`'s rule), `Spawns.Landed()` at every landing and the nearest follower's walk (`Nav.PathCost`) while
`Spawns.GraceActive`; `HordeState` for the horde; the frame's events in their order - `AnvilCaptured` is the card (as
`CombatSetup.OnAnvilCaptured`), `ChestOpened` pays `OpenPhaseRule.ChestRewardFor(phase.Chests.OrderOf(chest), the run's chest
ordinal, seed)`, `CrateBroken` and `SecretOpened` lay `CacheField.Drop`'s spots with `Experience` and `Gold` each
(`GroundDrops.Add`), `ChallengeStarted` places the floor's `ChallengeHall`'s `ChallengeWave` round the ring (a rise mark: it is
the player's start, in view by design), `KeeperDue` spawns the Keeper's wave at `KeeperStart` and calls `KeeperArrived`,
`KeeperWithdrew` / `ChallengeWithdrew` / `BellRang` release and raise as P0a's `BeginBell`, `SwapToBoss` runs section 2.4's
transition with `phase.Swap`. The views read `Anvils` (charge, `ShareOf`), `Chests.HeldShare`, `Challenge.HeldShare`,
`StairShare`, `KeeperStop`. The jump's grace and the Keeper's arrival mark are the scene's.

**For B5 (the simulation).** The same load and frame on the same calls (`DescentSimulation.OpenMap.cs` beside the Outworks
partial, which stays as it is; a run's own map and phase, as the seam asks); `OpenPhaseLevers` is the research's lever set (each sweep above); the run's row takes `BossSwap`'s
account; `IPursuit` (`Map.NewPursuit()`) walks the pilot to an objective, the static fields (`Nav.SiteField`) price it; the
pilot's habits are B5's `OpenMapPilot`. Strikes on the Keeper's pack are a count the caller keeps from its walk-on.

**Running them.** CombatChecks runs `OpenPhaseTests` in every plain run. Unity's EditMode, the class and those over what it
shares: `pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "Cryptforge.Tests.OpenPhaseTests;Cryptforge.Tests.OpenMapLayoutTests;Cryptforge.Tests.OpenMapTests;Cryptforge.Tests.OutworksRuleTests;Cryptforge.Tests.OutworksSimulationTests;Cryptforge.Tests.JumpProbeTests"`;
PlayMode, P0a's flows over the shared `AnvilField` and `HeroLeap`: `OutworksFlowTests;OutworksJumpFlowTests`.

## 6. The boss room

### 6.1 The cheapest first-release version: the bosses as tuned today

- **The flow.** The stair held; the transition of section 2.4; the hero stands where every run starts today, the
  floor's origin in the east court (`DescentSimulation.Foundry.cs:1527`; the scene places the hero the same). The Forge
  opens at once, as the room it is (`RoomKind.Forge`); then the boss's room: the Warden walks out of the gate and
  marches at 3.5 times its pace until 4 units from the hero (`EncounterController.cs:1361-1363`), the boss reveal
  showing the gate. The rooms as played are two: Forge, Boss (since section 7.6, the owner's answer of 2026-12-05,
  three: Forge, the Captain's post at its own district, Boss). The halls and the elite's post (since 7.6 its extra
  copy) are not played, and the gate's hold reads 0 on the open floor through the knob P0a already routes (`GateNotBeforeOn`,
  `EncounterController.Outworks.cs:106`): a held gate wants a combat room before it (`ValidateGateHold`,
  `EncounterController.cs:611`; `GateHoldsForClock`, `:843-851`).
- **The walk is short because there is none.** The gate is 27 units from the origin, and the boss covers them. The
  design's rule ("walking to the far end is not a condition of the fight") is how the gate boss already works.
- **Why the origin and not the bridge.** Any other arrival spot changes the fight's ground against the pit's reach of
  3 (`PitEruptionRule.cs:20`), which is a balance change. At the origin the fight is the one every shipped
  confirmation has read.
- **What differs from today** is only what the hero brings: picks, health, gold, weapons, cooldowns; and the floor
  clock's reading (about 200 s against 210). That is the parity read of section 7.3.
- **No jump.** The jump's input is read only while the open phase runs, as the pad's is
  (`HeroMovementInput.cs:148`); the button hides; the hint "use the ground in the dungeon" shows once.
- **Floors 2 and 3** keep the hall route whole, on the districts they were measured on (row 14).
- **Cost:** about 2 agent-days inside step B4, and no confirmation of its own.

### 6.2 What the "living" boss room needs, a boss

| Boss | New rules | Reuses | Balance | Days (estimate) |
|---|---|---|---|---|
| **Forge Warden** (floor 1) | (1) The pit's vents heat the rim's four sides in turn, in place of the whole rim every 7 s. (2) The crane's load: a mark at authored drop points, 1.5 s (1.2-2.0), the slam's radius. (3) The fight's weight moves every 15 s (12-22) between the bridge's mouth, the crane and the gate's front: the Warden walks to an anchor, as the Keeper walks its loop. (4) A test over the court's cells: from every cell of a marked zone a safe cell lies within 3.5 x (warning - 0.35) = 4.0 units of walking. | `PitEruptionRule` (warning 1.5 already), `WardenSlamView`'s mark, `KeeperGoal`'s pattern, `FootworkRule` for the pilots | On from floor 1: **3,200 seeds**, at most two candidates. The Warden's share is itself waiting on the roster (C4, share 10, docs/56 block 19201-22400). | 6-7 |
| **Glass Regent** (floor 2) | Lanes anchored at the gate that cross the court and the bridge on alternate sides of the pit; the crane's foot and a buttress break a lane (a lane clipped by the work islands' footprints, `FoundryMap.cs:29-38`); a walkable gap of 3 units (2.5-4) tested from where the hero stands. | `RegentRule`'s lanes (1.2 x 10, 1.7 s: keep 1.7, inside the design's 1.3-2.2), the lane's view | **3,200 seeds**. The Regent has been read on blocks 801-2000, 2001-5200 and 25601-28800; the standing cohort's bite (docs/56 section 9, decision 3) must hold. | 6 |
| **Rootmother Myrr** (floor 3) | Roots that spread from the pit's rim along the rails to the crane's base and the gate's road; one arm closes as the last opens; the ground cracks 1.8 s before (1.4-2.4; shipped 1.2); a hero on the bridge or in a dead end keeps one walking escape. | `MyrrRule`'s snare, plant and escape margin (`MyrrRule.cs:31-53`) | **1,200 seeds** (block 18001-19200 was her first) | 6 |

Together: 18-19 agent-days and 7,600 fresh seeds, and the pilots' reading of marks that are no longer where the hero
stands, which is new modelling in each.

### 6.3 The staging I recommend

1. **First release: 6.1 for all three.** The floor changes; the bosses do not. One structural variable at a time is
   the design's own rule (its section F), and it is what makes the parity read mean something.
2. **After the open floor is confirmed and is the new baseline: the Warden's living court**, vents and crane first,
   the moving weight second, each a candidate with a written reason (docs/56 rule 4). It is the pattern for the other
   two. If the calendar allows it before the release, it is the last thing in P1, never beside the floor's own read.
3. **The Regent and Myrr with their floors' open maps (P2)**, when those floors are re-read anyway.

## 7. Simulation and balance

### 7.1 What `DescentSimulation` needs

1. **The seam** (section 3.3): the run's active map in place of the static one; 21 call sites.
2. **`DescentSimulation.OpenMap.cs`**, the successor of the Outworks partial (522 lines): the open phase's frames in
   the scene's order (the jump and the pad at the walk step, the packs, the horde by the phase's clock, the drops, then
   the phase: the clock, the Keeper, the anvils, the chests, the crates, the challenge, the Bell, the stair), then the
   swap and the two rooms on `FoundryMap`.
3. **The layout** from the run's seed, by the same pure generator.
4. **Route choices: `OpenMapPilot`.** The objective with the best value over cost, where cost is the walk by the
   static field (in seconds at 3.5) plus the crowd on the way, inside the time left to the Bell. A cohort is its
   habits, as in P0a (`OutworksPilot.Of`, `OutworksPilot.cs:64-81`):

   | Cohort | Habits on the open map |
   |---|---|
   | careful | Every anvil it has time for; hunts the Keeper; takes a shortcut chest by the jump; stands near the stair 20 s before the Bell; leaves by the key once its anvils are done |
   | standing | Walks to the nearest objective and stands; never jumps, never hunts |
   | first-card | The anvils on its way; leaves by the key at once |
   | clumsy | Misses objectives off the screen (the notice share, 70 %); never takes a ledge; a jump fails one time in ten and it walks round |
   | auto-farmer | Stands where it starts (reported, not a playing cohort) |

5. **Jumps for pilots.** As a route: when the jump or the pad saves at least 3 units of walk (P0a's `PadSaving`,
   `OutworksRule.cs:287`) and the cohort jumps. As an escape: the careful pilot jumps when its kite counts threats on
   every side and a landing away from them is valid. A realistic pilot mistimes some, on a dice purpose of its own (as
   `OutworksNoticePurpose = 4162`).
6. **Exploit pilots** (not cohorts; the design's "auto-farmer to look for exploits"): the **hopper**, which stands at a
   gap or a ledge and jumps across whenever a follower's path falls under 3 units; the **stair camper**, which walks
   to the stair and waits for the Bell; the **crate sweeper**.
7. **Power at the boss.** A run's row gains, at the stair and at the boss's reveal: level, bonus picks, picks in all,
   health share, gold, the first weapon's level; experience by source; seconds by segment; the route (key, Bell, long
   detour); where it died. P0a already writes the level and the health at the stair
   (`DescentSimulation.Outworks.cs`, `FoundryResult`).
8. **Scene and simulation agree.** Every constant under `FoundrySimulationSceneValueTests`; the Editor's
   `HordePacingMeasurement` (`Tests/PlayMode/HordePacingMeasurement.cs`) plays the open floor on six seeds within 10 %
   of the simulation; the map's parity test (V11).

### 7.2 The exploration (seeds 1-2000, as docs/56 rule 1 allows)

2 heroes x 5 cohorts x 200 seeds x 4 floors is 2,000 runs a variant; P0a's 12,000 runs took 23 minutes (docs/62
12.2), about 4 minutes a variant before the map's own cost. Levers, in the order they are fitted:

1. The horde's experience share on the open floor: 0.2 / 0.3 / 0.4 / 0.5.
2. The anvils (3 / 4 / 5) and the chests (2 / 3 / 4).
3. The Keeper's time: 0:45 / 1:15 / 1:30 / 1:45. The Bell: 2:25 / 2:40 / 2:55.
4. The horde's targets: today's; half again; the design's 12 / 25 / 36.
5. The jump: range 2.4 / 2.8, wait 3 / 4 s. The map: 36 x 84 / 42 x 96.

The boss's health is not a lever of this round (the design's section A says the same).

**Targets on the exploration seeds**, every playing cohort and both heroes unless said:

| Read | Target |
|---|---|
| Floor 1, P50 | 4:10-4:50 |
| The open phase to the stair held, P50 | 2:50-3:15 by the Bell; no sooner than 2:00 by the key |
| Picks at the Warden (level - 1 + bonus picks) | within 2 of shipped's P50, a cohort **and a route** |
| Health share at the Warden | within 5 points of shipped's P50; the low quarter reported |
| The Warden's fight, P50 | within 4 s of shipped's, inside 45-65 s |
| Picks at floor 2's entry (the level's offers and the bonus picks as floor 1 ends) | within 2 of shipped's P50, a cohort (the owner's answer of 2026-12-05, section 9.2; until then the level, 31 +- 1, `DescentStart.FloorTwoArrivalLevel`, which the anvils' picks without levels cannot meet - the level is now reported) |
| Gold extractable at floor 1's checkpoint, P50 | 90-110 % of shipped's; the P90 of a run that does everything reported |
| The Bell | deaths at most 3 % of its entries a cohort, and the escape's P50 at least 8 s (P0a's was 1-7 s: the Bell must be felt) |
| The careful pilot | at least three of four anvils (P50); the Keeper killed in at least 60 % of runs |
| The chest scene | seconds from the landing to the first strike: 2.5 (1.5-4), a role |
| Four-floor completion against shipped, 1-2000 | careful, first-card and clumsy each at least -0.5 points (inside docs/56's -1.0, because a change over the whole climb has a standard error of about 0.6 points for the clumsy cohort at 3,200 seeds, docs/56 section 10) |
| The clumsy cohort's pooled completion | at most 60 % (docs/57 13.8; it stands at 57.0 %): **an easing of at most about 3 points** |
| The exploit pilots | experience a minute at most 1.1 times the careful pilot's; no pilot unharmed for more than 30 s after the Bell |
| Uptime | a fight at least 75 % of the phase; no enemy within 6 units for at most 20 % of it (docs/62 4.2) |

If the two levers of the design (the horde's share, then the anvils and chests) cannot bring picks, health and the
fight inside these together, the round stops for a design decision with the owner, not for a third lever.

### 7.3 The confirmation, under docs/56

- **What it is.** A change that is on from floor 1: 3,200 seeds, both heroes, the four playing cohorts, typical hands,
  paired against `shipped` on the same code, with `paired_bootstrap.py`. Block **32001-35200**.
- **Candidates.** One, two at most, each with its reason written here before its read (rule 4).
- **Two A/A probes.** `aa-f1` (one unread draw as floor 1 begins; its SD is 13.0 completions in 400 seeds for the
  clumsy cohort) and a new **`aa-layout`**: the open floor with only the layout's draw shifted, which shows how far the
  choice of map alone moves a cohort. docs/62 7.3 expected this band to be wider than a creature's. A result inside it
  is "no measurable effect".
- **Pass.** docs/56's bar for careful, first-card and clumsy (the point at least -1.0, the lower bound at least -1.5);
  the standing cohort against its design target (no better than shipped by more than the Regent's bite allows on floor
  2); **and** the ceiling of 60 % for the clumsy cohort. An easing inside the ceiling passes and is reported.
- **Machine time.** `shipped`, two probes and one candidate: 4 x 3,200 x 2 x 4 = 102,400 runs, about 3.3 hours at
  P0a's rate.
- **Then** the open floor is the baseline. Read once on it: the tiers' matched cohorts (docs/54 section 21; 3,200
  seeds, block 35201-38400) and the deeper starts' levels (`DescentStart.cs:29-30`). P1's art changes no rule, so its
  check is the default batch byte-identical; a P1 change of a rule (a second layout set, the crates' pay) takes block
  38401-41600. The Warden's living court takes the block after.
- **A dependency.** The weapon roster and its two gate fights (C4, C5a) are confirmed and held on a branch (docs/56
  blocks 14801-18000, 19201-22400, 25601-28800). The open floor must be read against the game it will ship beside. The
  roster ships, or is left out of the first release, **before** block 32001 is spent (owner question 8).

### 7.4 B5 as built (2026-12-05)

Step B5 on B0, B1-B2, B3 and the jump probe (lead-integrate-33, `513ae212`): the open floor in the foundry simulation,
its pilot, the exploit pilots and the probe on the exploration seeds 1-200. Nothing is tuned: every number is B3's rule or
P0a's, and B6 reads this and tunes. No scene, view, prefab, asset or setting changed (B4a builds the scene apart).

**Files.**
- `Tests/Support/DescentSimulation.OpenMap.cs`: the open floor behind `FoundryLevers.OpenFloor` (off by default) and
  `DescentSimulation.OpenFloorLevers(shipped, layout, name, phase)`: `OpenFloorLayout` ("A", "B", "C", or null for the
  seed's), `OpenFloorPhase` (an `OpenPhaseLevers`, the research's lever set), `OpenFloorExploit` (an exploit pilot),
  `OpenFloorNoticeShare`. The run's row (`FoundryResult`) gains the phase's account; P0a's fields of the same meaning are
  reused (anvils, the Keeper, the key, the Bell, the escape, the pads, the level and health at the stair).
- `Scripts/Core/OpenMapPilot.cs`: the pilot, pure, one body for the simulation and the scene's `DevelopmentAutopilot`
  later (P0a's `OutworksPilot` is the precedent).
- `Scripts/Combat/HeroJump.cs`: the jump on a map - `TryLaunch(..., IFloorMap)` and `Move(..., IFloorMap)` ask the map's
  `CanLand` (the landing), `Segment` (the edge stop's near side) and `CanLand` from the take-off again (the steer), and
  `HeroJump.WouldLand(map, ...)` is section 3.6's query with no side effect. The court's calls (a channel flag, no map)
  run the same arithmetic as before, to the bit (`JumpProbeTests`, P0a's probe byte-identical, below).
- `Scripts/Combat/OpenPhaseRule.cs`: `OpenPhaseRule.HordeExperienceShare` and its lever `OpenPhaseLevers.HordeExperienceShare`
  - the phase's horde (and the Bell's swarm) pays this share of its authored experience: section 7.2's first lever, its
  starting value the shipped horde's 0.2 (P0a's 40 % was for a phase the halls still followed, the design's section A).
- `Scripts/Art/OpenMapLayouts.cs`: `OpenMapLayouts.ForSeed(seed)`, the run's layout on a purpose of its own
  (`RandomPurpose` 9, past RunRandom's 1-8): one draw the scene and the simulation share.
- `Tests/Support/DescentSimulation.Foundry.cs` and `.Outworks.cs`: the hooks, each a no-op without the lever, and three
  reads on every run that change nothing played: the picks earned, the bonus ones and the altars taken as the Warden walks
  out (`PicksAtGate`, `BonusAtGate`, `AltarsAtGate`), and the gold as a floor ends (`GoldAtEnd`: a cleared floor 1's
  checkpoint, with `Level` the level floor 2 begins at).
- `Tests/EditMode/OpenMapSimulationTests.cs` (13 tests, CombatChecks and EditMode) and `Tools/CombatChecks/OpenMapResearch.cs`
  (explicit: `TheOpenMapProbe`, refusing a seed past 2000, and `OneOpenMapRunTraced`).

**The frame**, as `OpenPhase` prescribes (section 5.1) and the scene will call it:
1. the walk step: a jump the pilot pressed launches on the open map (an edge stop keeps the charge); a jump or a pad's leap
   in the air has the step; a pad stood on launches after the walk; the jump's charge comes back on the game's clock; a
   landing - the jump's, an edge stop's or the pad's - calls `Spawns.Landed`;
2. the packs: the Keeper's walks to `KeeperGoal`'s point at the patrol share of its pace, at its own once it hunts, back
   to the patrol share when the leash sends it home; any other wave at the hero;
3. the horde: its state `phase.HordeState`, its spots `phase.Spawns.Fill`'s (the first a body clear of the horde; the
   landing's grace reads the nearest follower's walk); a horde enemy past the leash (20 units of walk, 2 s) leaves - its
   place vacated, no kill counted - and the director fills it again; the drops picked up;
4. `phase.Step` and its events in their order: the Bell (the Keeper's pack and a running challenge released, the swarm
   rising in the wave's pack over OutworksRule's ladder, its spots `Fill`'s with the stair's share, a body clear of the
   horde and the pack), the Keeper's walk-on (the floor's first elite room's first wave round `KeeperStart`'s stop by
   `IFloorMap.PlacePack`, the Captain at 12 times its health, x3 experience, x2 gold - an elite wave), a card for an anvil,
   a chest (`ChestRewardFor` by its order and the run's chest ordinal: heal, gold, heal, a book on top), a cache's
   cluster, the challenge's wave (floor 1's third hall's first wave round the ring, at the hall's strength and pay; its
   fall pays the chest at the ring), and last the swap.

**The swap and the boss room.** Any flight lands; the swarm, the wave and the horde's bodies go - the horde's director
and its clock stay, one floor clock as P0a's; the court is the map again with the hero at the floor's origin; floor 1's
rooms become `OpenPhaseRule.RoomAfter`'s two, the Forge (the autopilot takes Mend, its first option) and the boss's, with
no gate hold. The Warden walks out of the gate and marches as today, at today's share; the boss room's horde is today's
(the Boss state, the Horde state once the Warden is enraged); the pit runs from a fresh clock. Floors 2-3 take their
districts from the authored floor 1 (section 1.2 row 14) and play as before (`FloorsTwoAndThreeKeepTheHallRoute`).

**The pilot** (`OpenMapPilot.Of`): objectives priced by the static fields (`Nav.SiteField` at the hero's node, in walk
seconds at 3.5), routes by the map's pursuit (`Map.NewPursuit()`, the simulation's steer), the stair first once leaving.

| Cohort | Takes | How it picks | The Keeper | The pad / the lip's jump / escapes | Leaves |
|---|---|---|---|---|---|
| careful | anvils, chests, the secret, the challenge; crates within 4 units of detour | best value over cost (anvil 30, chest 15, challenge 20, secret 6, crate 3 against walk + work seconds), only what it can finish before the Bell | hunts it when within 12 units of walk, or once nothing else is left | the pad and the lip's jump where either saves 3 units of walk; every escape | by the key once nothing it would take is left; with nothing left and no key it waits on the stair; else the Bell |
| standing | anvils and chests; crates beside the way | the nearest it can finish before the Bell | fights it where it comes | the pad; no jump | by the key once done; else the Bell |
| first-card | anvils and chests; crates beside the way | the nearest, the clock ignored | hunts | the pad; half the shortcuts and half the escapes | at once with the key; else the Bell |
| clumsy | anvils, chests, crates, the secret | the nearest it has noticed | fights it where it comes | no pad, no lip; half the escapes, one press in ten mistimed (40 degrees off) | at once with the key; else the Bell |
| auto-farmer | nothing | stands where it starts and fights | fights it where it comes | none | at once with the key; else the Bell |

With typical hands an objective off the screen is noticed with P0a's 70 % (drawn once a run, `OpenNoticePurpose` 4163)
until it comes in view; the cohorts' jump shares and the mistimed presses draw on `OpenJumpPurpose` (4164). The lip's
jumps are found on the map: from each lip cell (the owner's `v`) a take-off 0.7 north of its south edge (the middle of
the 0.2 band, section 4.4's V7) and a jump of 2.4 due south, kept where `WouldLand` holds - three on each layout. A
shortcut walks to the take-off, stops within 0.08 and presses south; a take-off short of the band edge-stops to the lip
and presses again. Mid-air the pilot lets go of the stick. An escape is pressed once a surround (enemies within the
kite's reach on three of the four quadrants): the kite's push, else turned 45 then 90 degrees, the first that lands.

**The exploit pilots** (section 7.1 item 6; the careful cohort's fight, their own objective rule; reported, not gated):
the **camper** sweeps every anvil, chest, crate and the secret, then stays 90 s past the Bell fighting the swarm where it
stands; the **stair waiter** walks to the stair at once and waits on it; the **ledge camper** (the hopper) holds the lip's
middle take-off and drops into the chest's pocket whenever a follower comes within 3 units on foot, then walks back up by
the ramp, and leaves at the Bell.

**Readings the code takes** (for B4 to match, or to overrule here):
- What lies on the open map's ground at the swap flies to the hero, as a floor's clear sweeps it. It matters: the careful
  pilot holds the stair at level 9 and meets the Warden at 13-14 (the table below).
- The court's pit and altars do not run while the phase runs (their points mean nothing on the open map). After the swap
  the court's altars stand, but the Warden comes out a second after the Forge: no pilot took one before it.
- The Keeper's strikes are the hero's weapon, ability and skill hits; a burn's or a bleed's tick neither turns it nor
  holds its leash.
- The Keeper, the challenge and the Bell share the one wave pack (section 1.2 row 12); the challenge's wave is placed
  round its ring by `PlacePack`; a Bell place with no clear candidate takes the first candidate, then `PlacePack` round the
  hero (a place the swarm counts must fill).
- The boss room's chest is its authored room's (the shaped floor's seventh room: a heal), not the reshaped floor's
  second's (a gold), so the fight is today's (`ChestRoomOf`).
- The open map's chests take the run's chest ordinals, so the later floors' books are drawn on other ordinals than
  today's.
- The jump has no guard (docs/62 13.4); the pad keeps P0a's.

**The probe** (`OpenMapResearch.TheOpenMapProbe`): seeds 1-200 (docs/56 rule 1: an exploration spends no block), both
heroes, the five cohorts, typical hands, the climb's four floors; 25,200 climbs in 37 minutes on the 12-thread desktop
(45 with other agents' runs beside it).

    FOUNDRY_SEEDS=200 FOUNDRY_FLOORS=4 FOUNDRY_REALISM=typical OPEN_VARIANTS=all OPEN_EXPLOITS=all \
      dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~OpenMapResearch.TheOpenMapProbe"

It writes `open-map-probe.md` (every table below by hero, cohort and variant, with the killing blows, the experience by
source, the checkpoint, the chest scene by role, the exploit pilots and the targets) and a row a run in
`open-map-probe.csv` into `FOUNDRY_OUT`. Its variants: `open` (the seed's layout at OpenPhaseRule's numbers), `open-A`,
`open-B`, `open-C` (one layout for every seed) and, on the seed's layout, `bell145` / `bell175` (the Bell at 2:25 / 2:55),
`keeper75` / `keeper105` (the Keeper at 1:15 / 1:45) and `xp30` / `xp40` / `xp50` (the phase's horde share); the three
exploit pilots on the seed's layout. A seed traced: `OneOpenMapRunTraced` (`OPEN_TRACE_SEED`, `OPEN_TRACE_LAYOUT`,
`OPEN_TRACE_COHORT`, `OPEN_TRACE_EXPLOIT`, `FOUNDRY_REALISM`, `FOUNDRY_FLOORS`). Seed 1's careful Vanguard on A,
frame-perfect, reads sensibly: the four anvils by 0:56, the three chests and the secret, seven crates, the challenge's
wave at 1:13 (down in a second, its chest opened), the Keeper from 1:30 killed at 1:51, the stair held at 1:59 by the key
at level 7, the swept drops to 12, the Forge, the Warden out at 2:00 and down in 49.5 s, floor 1 cleared at 3:02, level 17.

**Power at the Warden, the floor and the climb**, `shipped` against `open` (P50; floor 1 and the climb P10 / P50 / P90 of
the clears; Picks: the level's offers and the bonus ones, the bonus in brackets - the court's two altars shipped, the
four anvils open; Warden fell: of the runs that reached it; of 200 seeds):

| Hero | Cohort | Variant | Floor 1 P10 / P50 / P90 | Climb P10 / P50 / P90 | Phase | Level | Picks (bonus) | Health | Warden s | Warden fell | Floor 1 cleared | Climb completed |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Vanguard | careful | shipped | 4:25 / 4:36 / 4:50 | 14:03 / 14:33 / 15:04 | - | 25 | 27 (2) | 0.88 | 51.3 | 195/199 | 195 | 192 |
| Vanguard | careful | open | 3:00 / 3:17 / 3:35 | 12:40 / 13:10 / 13:38 | 2:14 | 14 | 17 (4) | 1.00 | 47.8 | 200/200 | 200 | 193 |
| Vanguard | standing | shipped | 4:19 / 4:25 / 4:35 | 13:37 / 13:59 / 14:24 | - | 25 | 27 (2) | 0.88 | 41.4 | 187/199 | 187 | 159 |
| Vanguard | standing | open | 3:14 / 3:40 / 3:54 | 12:44 / 13:11 / 13:34 | 2:46 | 19 | 22 (4) | 1.00 | 39.0 | 198/200 | 198 | 175 |
| Vanguard | first-card | shipped | 4:25 / 4:34 / 4:42 | 14:00 / 14:21 / 14:45 | - | 25 | 27 (2) | 0.82 | 49.5 | 182/185 | 182 | 175 |
| Vanguard | first-card | open | 2:55 / 3:10 / 3:22 | 12:32 / 12:56 / 13:21 | 2:09 | 14 | 18 (4) | 1.00 | 45.3 | 194/195 | 194 | 178 |
| Vanguard | clumsy | shipped | 4:22 / 4:31 / 4:41 | 13:59 / 14:20 / 14:41 | - | 25 | 27 (2) | 0.56 | 48.0 | 79/104 | 78 | 61 |
| Vanguard | clumsy | open | 3:38 / 3:58 / 4:21 | 13:04 / 13:31 / 14:00 | 2:53 | 18 | 22 (4) | 1.00 | 50.3 | 172/197 | 171 | 98 |
| Vanguard | auto-farmer | shipped | 4:07 / 4:12 / 4:20 | 13:12 / 13:23 / 13:28 | - | 25 | 27 (2) | 0.61 | 33.4 | 10/106 | 10 | 4 |
| Vanguard | auto-farmer | open | 3:16 / 3:43 / 3:47 | 12:22 / 13:00 / 13:09 | 3:02 | 20 | 20 (0) | 1.00 | 31.4 | 47/179 | 47 | 7 |
| Ilya | careful | shipped | 4:23 / 4:31 / 4:42 | 13:57 / 14:20 / 14:45 | - | 25 | 27 (2) | 0.86 | 45.9 | 198/200 | 198 | 193 |
| Ilya | careful | open | 2:55 / 3:09 / 3:26 | 12:29 / 12:56 / 13:20 | 2:12 | 13 | 17 (4) | 1.00 | 41.3 | 200/200 | 200 | 194 |
| Ilya | standing | shipped | 4:17 / 4:22 / 4:30 | 13:37 / 13:55 / 14:12 | - | 25 | 27 (2) | 0.87 | 38.7 | 182/200 | 182 | 159 |
| Ilya | standing | open | 3:07 / 3:37 / 3:51 | 12:31 / 13:04 / 13:28 | 2:46 | 18 | 22 (4) | 1.00 | 37.6 | 198/200 | 198 | 175 |
| Ilya | first-card | shipped | 4:21 / 4:28 / 4:35 | 13:52 / 14:11 / 14:31 | - | 25 | 27 (2) | 0.81 | 44.2 | 198/200 | 198 | 183 |
| Ilya | first-card | open | 2:51 / 3:03 / 3:16 | 12:20 / 12:43 / 13:03 | 2:08 | 14 | 18 (4) | 1.00 | 40.6 | 200/200 | 200 | 192 |
| Ilya | clumsy | shipped | 4:20 / 4:31 / 4:44 | 13:55 / 14:24 / 14:59 | - | 25 | 27 (2) | 0.57 | 49.0 | 134/185 | 134 | 101 |
| Ilya | clumsy | open | 3:33 / 3:53 / 4:08 | 13:04 / 13:30 / 14:10 | 2:54 | 18 | 22 (4) | 1.00 | 45.8 | 199/200 | 199 | 151 |
| Ilya | auto-farmer | shipped | 4:02 / 4:08 / 4:16 | 13:15 / 13:23 / 13:28 | - | 25 | 27 (2) | 0.66 | 28.7 | 29/197 | 29 | 6 |
| Ilya | auto-farmer | open | 3:10 / 3:40 / 3:44 | 12:37 / 12:58 / 13:14 | 3:02 | 20 | 20 (0) | 1.00 | 29.1 | 67/200 | 67 | 10 |

At floor 1's checkpoint (the runs that cleared it, P50): the level floor 2 begins at is 30-31 shipped (the auto-farmer's 29)
and 17-18 open for the careful and first-card pilots, 21-22 for the others; the gold the checkpoint extracts is 184
shipped for every cohort and 153 open for the careful pilot, 135 first-card, 93-99 standing and clumsy, 53 the
auto-farmer (83 %, 73 %, 51-54 %, 29 % of today's).

By layout, both heroes pooled (P50): the layouts differ by about 20 s of phase and a level; A is the quickest for the
pilots that walk to their objectives, C for the one that stands (its Keeper's loop rings the south junction, so the
Keeper comes to it).

| Cohort | Floor 1: A / B / C | Phase: A / B / C | Level at the Warden: A / B / C | Picks: A / B / C | Climb completed: A / B / C |
|---|---|---|---|---|---|
| careful | 3:01 / 3:20 / 3:17 | 2:01 / 2:20 / 2:17 | 13 / 14 / 14 | 17 / 18 / 18 | 98% / 97% / 96% |
| standing | 3:21 / 3:41 / 3:40 | 2:28 / 2:47 / 2:46 | 18 / 18 / 19 | 22 / 22 / 22 | 88% / 87% / 87% |
| first-card | 2:56 / 3:08 / 3:14 | 1:58 / 2:09 / 2:16 | 14 / 14 / 14 | 18 / 17 / 18 | 94% / 93% / 94% |
| clumsy | 3:58 / 3:53 / 3:49 | 2:58 / 2:46 / 2:46 | 18 / 17 / 18 | 22 / 21 / 22 | 64% / 62% / 62% |
| auto-farmer | 3:41 / 3:42 / 3:13 | 3:02 / 3:03 / 2:34 | 20 / 20 / 18 | 20 / 20 / 18 | 5% / 5% / 4% |

The phase (`open`, both heroes pooled; a run's mean unless named; the experience dropped in the phase by its source):

| Cohort | Key / Bell | Escape P50 / P90 | Anvils | Chests | Crates | Secret | Challenge cleared | Keeper killed (its fall P50) | Pads | Jumps: shortcut / escape | Level at the stair / the Warden | Health at the stair | Leashed | Experience: horde / Keeper / challenge / Bell / caches |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| careful | 100% / 0% | - | 3.92 | 3.74 | 5.5 | 96% | 85% | 100% (1:55) | 0.46 | 0.65 / 0.05 | 9 / 14 | 0.63 | 61 | 221 / 42 / 20 / 0 / 43 |
| standing | 27% / 73% | 7.1 / 19.6 s | 3.48 | 2.69 | 4.9 | 89% | 2% | 29% (2:17) | 0.20 | 0 / 0 | 17 / 19 | 0.98 | 23 | 470 / 12 / 0 / 4 / 38 |
| first-card | 99% / 0% | - | 3.50 | 2.73 | 5.3 | 75% | 2% | 99% (1:54) | 0.19 | 0.19 / 0.04 | 11 / 14 | 0.62 | 39 | 267 / 42 / 0 / 0 / 39 |
| clumsy | 8% / 91% | 16.5 / 22.9 s | 3.91 | 2.92 | 7.7 | 94% | 0% | 12% (2:19) | 0 | 0 / 0.04 | 17 / 18 | 0.94 | 42 | 430 / 5 / 0 / 3 / 56 |
| auto-farmer | 22% / 73% | 22.5 / 23.8 s | 0.19 | 0 | 1.1 | 0% | 0% | 28% (2:11) | 0 | 0 / 0 | 19 / 20 | 0.90 | 30 | 529 / 12 / 0 / 1 / 7 |

No jump edge-stopped (the shortcut presses from inside the band); the Bell killed no one. Deaths in the phase: 8 of 1,600
playing climbs (first-card 5, clumsy 3, all before the Bell), and 21 auto-farmers of 400.

The lever sweeps, on the seed's layout, both heroes pooled - a cell is the level / the picks at the Warden (P50); the
phase (P50); the climb completed:

| Cohort | shipped | open | bell145 | bell175 | keeper75 | keeper105 | xp30 | xp40 | xp50 |
|---|---|---|---|---|---|---|---|---|---|
| careful | 25 / 27; -; 96.2% | 14 / 17; 2:12; 96.8% | 13 / 17; 2:10; 97.5% | 14 / 17; 2:12; 96.8% | 13 / 17; 2:10; 96.8% | 15 / 19; 2:30; 98.2% | 15 / 19; 2:12; 97.8% | 17 / 21; 2:12; 99.8% | 19 / 22; 2:11; 99.8% |
| standing | 25 / 27; -; 79.5% | 19 / 22; 2:46; 87.5% | 17 / 21; 2:31; 81.0% | 20 / 23; 3:01; 88.8% | 18 / 22; 2:46; 86.0% | 19 / 22; 2:46; 87.0% | 22 / 25; 2:46; 91.2% | 25 / 28; 2:46; 95.0% | 27 / 31; 2:46; 96.8% |
| first-card | 25 / 27; -; 89.5% | 14 / 18; 2:09; 92.5% | 14 / 18; 2:09; 92.8% | 14 / 18; 2:09; 92.5% | 12 / 16; 1:55; 91.2% | 16 / 19; 2:23; 94.2% | 16 / 20; 2:08; 93.5% | 18 / 22; 2:07; 96.2% | 20 / 23; 2:07; 97.5% |
| clumsy | 25 / 27; -; 40.5% | 18 / 22; 2:54; 62.2% | 16 / 20; 2:41; 60.5% | 19 / 23; 3:09; 63.5% | 18 / 22; 2:53; 62.0% | 18 / 22; 2:56; 63.5% | 21 / 25; 2:54; 67.8% | 24 / 28; 2:53; 71.8% | 26 / 30; 2:54; 79.0% |
| auto-farmer | 25 / 27; -; 2.5% | 20 / 20; 3:02; 4.2% | 18 / 18; 2:47; 3.5% | 21 / 21; 3:17; 4.8% | 20 / 20; 3:02; 4.2% | 20 / 20; 3:02; 4.5% | 23 / 23; 3:02; 8.0% | 26 / 27; 3:01; 9.0% | 29 / 29; 3:01; 13.2% |

Deaths by place, both heroes pooled, of 400 climbs a cohort (`shipped` / `open`): careful - floor 1's Warden 6 / 0, floor 2
6 / 10, floor 3 2 / 3; standing - the Warden 30 / 4, floor 2 32 / 34, floor 3 19 / 12; first-card - floor 1's halls 15 / 0,
the phase - / 5, the Warden 5 / 1, floor 2 9 / 4, floor 3 13 / 20; clumsy - floor 1's halls 111 / 0, the phase - / 3, the
Warden 77 / 27, floor 2 42 / 105, floor 3 8 / 16; auto-farmer - floor 1's halls 97 / 0, the phase - / 21, the Warden
264 / 265, floor 2 20 / 61, floor 3 9 / 36. Climbs completed: careful 385 / 387, standing 318 / 350, first-card 358 / 370,
clumsy 162 / 249, auto-farmer 10 / 17.

**The chest scene** (every landing of the lip's shortcut in the layout variants, every cohort): 1,378 landings, 1,301
struck before the stair; from the landing to the first strike P10 / P50 / P90 9.4 / 27.4 / 58.0 s - by the striker, the
Runner 12.9 s (406), the Cinder Mite 12.5 s (97), the Grunt 25.3 s (345), the Keeper's Captain 42.2 s (453). Nobody
follows the jump: the followers left on the ledge walk round at 0.9-3.0 units a second (section 1.2 row 2) and the leash
retires them, so the next blow comes from a fresh spawn.

**The exploit pilots**, against the careful pilot on `open` (P50; experience gained over the phase a minute of it):

| Hero | Pilot | Phase | Experience a minute | Against careful's | Unharmed after the Bell P50 / max | Deaths in the phase | Level at the Warden | Climb completed |
|---|---|---|---|---|---|---|---|---|
| Vanguard | careful | 2:14 | 147 | x1.00 | - | 0 | 14 | 193 |
| Vanguard | camper | 4:27 | 269 | x1.82 | 55.4 / 113.4 s | 0 | 30 | 200 |
| Vanguard | stair waiter | 2:41 | 201 | x1.36 | 0.7 / 0.7 s | 0 | 19 | 190 |
| Vanguard | ledge camper (18 hops a run) | 2:54 | 186 | x1.26 | 14.5 / 19.1 s | 1 | 18 | 190 |
| Ilya | careful | 2:12 | 147 | x1.00 | - | 0 | 13 | 194 |
| Ilya | camper | 4:27 | 268 | x1.82 | 54.7 / 114.9 s | 1 | 30 | 199 |
| Ilya | stair waiter | 2:41 | 202 | x1.37 | 0.7 / 1.0 s | 0 | 19 | 192 |
| Ilya | ledge camper (18 hops a run) | 2:54 | 187 | x1.27 | 14.0 / 18.5 s | 0 | 19 | 192 |

**What is off** against section 7.2's targets and the design's section A (the probe's own table; the playing cohorts on
`open` against `shipped`, both heroes; the worst cell named):

| Read | Target | Measured | Status |
|---|---|---|---|
| Floor 1, P50 | 4:10-4:50 (the design: about 4:30) | 3:03 (first-card Ilya) to 3:59 (clumsy Vanguard) | **off**: 0:11-1:07 short |
| The phase to the stair by the Bell, P50 | 2:50-3:15 | standing 2:47-2:48, clumsy 2:56-2:57 (careful and first-card leave by the key) | **off** at the edge for standing |
| The phase by the key | no sooner than 2:00 | P50 2:08-2:25; P10 1:56 (first-card), 1:59-2:00 (careful) | **off** at the edge (the P10) |
| Picks at the Warden against shipped's P50 | within 2 | -10 careful, -9 first-card, -5 standing and clumsy | **off** |
| Health at the Warden against shipped's P50 | within 5 points | +12 (careful) to +44 (clumsy): every cohort at 1.00 | **off** |
| The Warden's fight against shipped's P50 | within 4 s | -4.6 s (careful Ilya), -4.2 s (first-card Vanguard); -3.6 to +2.3 s the rest | **off** at the edge |
| The climb, P50 | 13-16 minutes | 12:43 to 13:31 | **off**: first-card and the careful Ilya under 13:00 |
| Level at floor 2's entry, P50 | 31 +- 1 | 17-18 (careful, first-card) and 21-22 (standing, clumsy) against 30-31 shipped | **off**: 9-14 levels under |
| Gold extractable at floor 1's checkpoint, P50 | 90-110 % of shipped's | 51 % (standing) to 83 % (careful) of shipped's 184 | **off** |
| Deaths after the Bell | at most 3 % of its entries | 0 | met |
| The Bell's escape, P50 | at least 8 s | standing 7.1 s, clumsy 16.5 s; careful and first-card leave by the key | **off** for standing |
| The careful pilot's anvils, P50 | at least 3 of 4 | 4 | met |
| The careful pilot kills the Keeper | at least 60 % | 100 % | met |
| The chest scene: the shortcut's landing to the first strike, P50 | 2.5 s (1.5-4) a role | 26.3 s on `open` (316 struck landings); 12.5-42.2 s by role over the layout variants | **off** |
| Four-floor completion against shipped | careful, first-card, clumsy at least -0.5 points | +0.5 to +4.5 careful and first-card; +18.5 / +25.0 clumsy | met (the harm bar) |
| The clumsy cohort's easing | at most about 3 points (the 60 % ceiling) | 62.3 % against 40.5 % pooled: +21.8 points | **off**: far too kind |
| The exploit pilots | experience a minute at most x1.1 careful's; unharmed after the Bell at most 30 s | camper x1.82 and 55 s P50 unharmed; stair waiter x1.37; ledge camper x1.27 | **off** |
| Uptime | a fight at least 75 % of the floor | 92-95 % | met |

**My reading** (no lever moved; the numbers are B3's and P0a's):
1. **The open floor as built is a weaker, healthier and shorter floor 1.** The phase pays its horde 20 % and lasts 2:10-3:00,
   where today's floor 1 pays three halls, two elites and a gate's wait at Pressure over 4:30: the hero meets the Warden 5-12
   levels and 5-10 picks down (13-20 against 25), and ends floor 1 9-14 levels under floor 2's 31 with 51-83 % of today's
   gold (the checkpoint). The design's own rule (section A: first the horde's share, then the anvils and chests) is the right
   order, but the sweep shows its reach: each 10 points of share buys about two levels to a pilot who leaves by the key at
   2:10 and three to one who stays to the Bell, so at 0.5 the standing and clumsy pilots reach parity (27 and 26) while the
   careful and first-card ones are still 6 and 5 levels short. The share alone cannot close parity for both routes: the key
   route leaves 30-45 s of farming on the table by design (the Keeper at 1:30, owner question 2's (b)). Section 7.2's stop
   rule applies before any third lever: this is a design question for B6 and the owner, not a tuning knob.
2. **The Forge now stands right before the Warden.** Its Mend (40 %) tops every cohort up to full health, where today two
   elite rooms come after it: +12 to +44 points of health at the Warden, the weak cohorts most. With the younger floor clock
   at the walk-out (2:10-3:00 against 3:30: a younger boss-room horde) and no altar taken (their difficulty), the Warden's
   fight is 1-5 s shorter (the clumsy Vanguard's 2 s longer) and far safer: the clumsy cohort's Warden deaths fall from 77 to
   27 and its four-floor completion rises 21.8 points (62.3 % against 40.5 %, the probe's levers without skills 2 and 3) -
   over the 3-point easing the 60 % ceiling allows. The deaths move to floor 2 (42 to 105), where the clumsy hero now begins
   at level 22 against its usual 31.
3. **Time is short.** Floor 1 runs 3:03-3:59 against 4:10-4:50 and the climb 12:43-13:31 against 13-16 minutes: no gate
   hold, a phase that ends at 2:10 by the key or 2:50 by the Bell, a Warden out a second after the Forge. The Bell and the
   Keeper levers move the phase by 15-20 s at most; the design's 25 s escape and 15 s transition do not happen (the stair
   is never far, and the transition is a frame).
4. **The Bell is not felt and the crowd cannot chase.** No death after it; the standing pilot's escape is 7.1 s, the careful
   and first-card pilots never hear it. The chest scene's 2.5 s is 27 s: enemies walk 0.9-3.0 against the hero's 3.5, the
   leash retires 23-61 stragglers a run, and a jump's seconds are worth nothing a walk would not buy (section 1.2 rows 1-2,
   measured). The pilots jump rarely (0.65 shortcuts a careful run) for the same reason.
5. **Standing still pays better than playing.** The camper earns 1.8 times the careful pilot's experience a minute and
   stands unharmed 55 s after the Bell (it meets the Warden at level 30 and completes every climb); the stair waiter earns
   1.37 times, the ledge camper 1.27 times; the auto-farmer cohort, which only stands, meets the Warden at 20, above the
   careful pilot's 14. The phase's experience is the horde's (68 % of the careful pilot's, 77 % of the first-card
   pilot's, 87-96 % of the others' - the design's split is 65 / 25 / 10), so time spent fighting in place beats time spent
   walking to objectives: the design's "sweeping crates must never pay better than walking to the boss", broken at the
   scale of the whole phase.
6. **The layouts read alike** (within about 20 s and a level); A is the quickest. The careful pilot meets the design's own
   counts (4 anvils, the Keeper at 1:55, 85 % of the challenges, the secret), so the objectives are reachable and readable
   by the fields; what they pay is the question.

**For B6** (nothing tuned here): section 7.2's order still holds - the horde's share first - but three structural
questions come before its fit, since no lever of 7.2 reaches them: (a) where the Forge stands (before the stair, or a Mend
smaller than 40 %), since it decides the health at the Warden; (b) what the key route is worth against the Bell route (the
key's pay, the Keeper's time, or a top-up at the stair, owner question 2's (c)), since one share cannot fit both; (c) what
stops a pilot farming in place (the Bell's swarm unpaid past its first waves, the horde's share falling with the phase's
clock, or the leash's spawns nearer the hero), since the exploit pilots out-earn every playing cohort. The floor's length
then follows from (a)-(c) and the Bell.

**Checks.**
- `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: 1,346 passed, none failed (1,333 before; 13 new
  `OpenMapSimulationTests`). `UnityCompileCheck`: 0 errors, 0 warnings.
- **The default batch is byte-identical**, as section 3.7 checked it: docs/62 12.6's command on 2 floors and on 4 (seeds
  1-200, both heroes, the cohorts with typical hands) and P0a's probe on 40 seeds (`OUTWORKS_VARIANTS=p0a`), from binaries
  built before (`513ae212`, lead-integrate-33) and after (this step's code tip, `94dd13ae`), each with section 3.7's
  commands, `FOUNDRY_PARALLEL=6`, `FOUNDRY_EDITOR` at an empty folder and a `FOUNDRY_OUT` of its own a job:

  | Report | Before / after |
  |---|---|
  | 2 floors: `foundry-batch.csv` (1,076,287 bytes), `foundry-batch-floor2.csv`, `foundry-cohorts-floor2.csv`, `foundry-cohorts.md`, `foundry-gate.md` | byte-identical |
  | 4 floors: the same five, `foundry-cohorts-floor3.csv`, `foundry-finale.csv`, `foundry-finale.md` | byte-identical |
  | `foundry-batch.md`, 2 and 4 floors | identical but its date line and the batch table's `Wall s` column |
  | `outworks-p0a.csv` (111,919 bytes) and `outworks-p0a.md`: P0a's probe on seeds 1-40, four floors, typical hands | byte-identical |

  15 of 17 files byte-identical, the other two differing only in time.
- The probe was run twice, on the code before and after the checkpoint's two readings (a read each, `94dd13ae`): all
  1,335,600 cells the two CSVs share came back identical. The open floor is deterministic, and reading a value moved
  nothing; the checkpoint's numbers came back the same again from floor 1 alone.
- Not built: the edge marks and the telemetry of the phase (B4's); the jump's guard and the landing assist (the probe's
  open questions, docs/62 13.7); "never both escapes of one pocket at once" (section 3.4); a second wave pack.

Unity's gates are the lead's: EditMode `OpenMapSimulationTests` and the classes over what B5 shares -
`pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "Cryptforge.Tests.OpenMapSimulationTests;Cryptforge.Tests.JumpProbeTests;Cryptforge.Tests.OpenPhaseTests;Cryptforge.Tests.OpenMapLayoutTests;Cryptforge.Tests.OutworksSimulationTests;Cryptforge.Tests.FoundrySimulationTests;Cryptforge.Tests.FoundryCohortTests"`;
PlayMode `OutworksJumpFlowTests` (the court's jump through the shared `HeroJump`). When B4's scene reads the open phase,
`FoundrySimulationSceneValueTests` gains its copies (the autopilot on `OpenMapPilot`, the spawns on `OpenSpawns`, the
leash on `OpenMapNav`'s numbers, the drops swept at the swap), and `HordePacingMeasurement` plays the open floor for B7's
10 % check.

### 7.5 B6 as built (2026-12-05)

Step B6 on lead-integrate-34 (`5e068134`: B0-B5 merged): the lead's calls on 7.4's three structural questions, each a pure
rule with a lever, then section 7.2's order - the horde's share, then the Bell and the Keeper inside B3's sweeps for the
floor's length. Exploration seeds 1-200 only (docs/56 rule 1; no confirmation block, 32001+ stays B10's). Every number
below is P50 unless named, Vanguard / Ilya, against `shipped` on the same seeds; a seed's P50 moves by its noise (the
bootstrap SD over seeds, 400 resamples: picks at the Warden 0-0.34, health 0.6-1.6 points - the clumsy cohort's 2.4-4.3 -,
floor 1 0.5-1.4 s), so a move of a pick, or of 2-3 points of health (5 for the clumsy cohort), is past it.

**The baseline, on the merged tree.** 7.4's probe again (`OPEN_VARIANTS=open`, the three exploit pilots, 4 floors, seeds
1-200) from a binary built at `5e068134`: the merge's two changes (HeroJump's edge stop asks `CanLand` on a map; the
scene pays the open horde through `OpenPhaseRule.HordeExperience`) move no headline cell of 7.4 - every P50 of the power
table and the exploit table is 7.4's - and a few runs inside the phase (the first-card Vanguard's
jumps 0.19 to 0.27 a run; one careful Vanguard run in 200 now hears the Bell, so the targets' two Bell cells read it -
5.6 s of escape, a 2:46 phase).
Every 7.4 off-target row stands as written there. The plumbing below at B5's values (a Mend of 0.4, a chest's 0.25, no
top-up, the Keeper's 3, the pay never ending) replays that baseline's floor 1 to the bit: 3,200 runs (the open floor and
the three exploit pilots), 32 columns, none differing.

**The rules and their levers** (each a named constant in `OpenPhaseRule` beside its sweep, a field of `OpenPhaseLevers`,
and one body the scene and the simulation both call):

| Call | Rule (pure) | Lever: fitted (sweep; B5) | The scene calls | The simulation calls |
|---|---|---|---|---|
| (c) farming in place | `OpenPhase.HordePays` (until `HordePaysAfterBellSeconds` after the Bell) and `OpenPhase.HordeExperienceNow` (`OpenPhaseRule.HordeExperience` at the share while it pays, 0 after), both never inlined; `OpenPhaseEvent.HordePayEnded` once, the frame the pay ends | `HordePaysAfterBellSeconds` **10 s** (0-20; never) | `HordeExperienceOf` and `SpawnBellEnemy` pay through `HordeExperienceNow`; `EndHordePay` zeroes the standing horde's and swarm's pay at the event | the horde's spawn and `SpawnOpenBellFoe` through `HordeExperienceNow` (no longer `TunedHordeExperience`); `OpenHordePayEnded` |
| (b) the key's route | `OpenPhaseRule.StairTopUp(secondsToBell, perSecond)` (rounded; never inlined), computed by `OpenPhase` at the swap when it is by the key, carried as `BossSwap.TopUpExperience` | `StairTopUpPerSecond` **10** experience a second (0-15; none) | `CombatSetup.OnOpenMapSwapped`: `Run.AddExperience(swap.TopUpExperience)` after `SwapToBoss` swept the drops; `open_map_swap` logs `top_up` | `OpenSwap`: the same grant after `CollectAll` (`FoundryResult.OpenXpTopUp`, in `OpenExperience` too) |
| (b) the Keeper's pay | `OutworksRule.KeeperExperience` (P0a's body) at the lever | `KeeperExperienceShare` **3** (3-15; 3) | `SpawnKeeperPack(..., experienceShare)`: the open map's lever, P0a's `OutworksRule.KeeperExperienceShare` on the court | `SpawnOpenKeeper` at the lever |
| (a) the Forge before the Warden | `OpenPhaseRule.ForgeOptionOnOpenFloor(option, mendFraction)`: a heal option heals the lever's share (id, name and text kept, so the card reads "Restore 10%"); other options as authored; never inlined | `ForgeMendFraction` **0.1** (0.05-0.4; Forge_Mend's 0.4) | `EncounterController.EnterForge`, floor 1 of an open-map run after the swap only | `EnterForge` when `_openSwapped` on floor 1 |
| (a) the chests' heals | `OpenPhaseRule.ChestRewardFor(opened, ordinal, seed, healFraction)` (the gold and the book `ChestRule`'s; never inlined) | `ChestHealFraction` **0.25** (0-0.25; 0.25) | `ChestSpawner.OnOpenMapStepped` at the phase's lever | `OpenChest` at the lever |
| 7.2's order | - | `HordeExperienceShare` **0.3** (0.2-0.5; 0.2), `BellSeconds` **175** (145-175; 160), `KeeperSeconds` **105** (75-105; 90) | as B4b | as B5 |

Without development/open-map.txt the scene never makes an `OpenPhase`, and the simulation never does without
`FoundryLevers.OpenFloor`; P0a's Outworks keeps its 3 and 0.4 (the gate below).

**The share pays in steps.** On floor 1 the horde is the Cinder Mite (authored 1), the Grunt and the Runner (10 each):
`HordeExperience` rounds 10 x share to 2 at 0.2, 3 at 0.25-0.34, 4 at 0.35-0.44, 5 at 0.45-0.54, and the Mite stays 1.
So 0.35 and 0.4 play the same floor to the bit (stage B's two pairs came back identical): 7.2's four steps are three.

**The sweeps** (floor 1 only, 200 seeds, both heroes, the four playing cohorts with typical hands; `OPEN_SWEEP` on the
probe, 2,000 runs a variant). A cell is the change in picks at the Warden against shipped's 27, Vanguard / Ilya.

Stage A, at B3's clock (the Bell 2:40, the Keeper 1:30), the pay ending 10 s after the Bell, a Mend of 0.4:

| Variant | careful | standing | first-card | clumsy |
|---|---|---|---|---|
| share 0.3 | -8 / -8 | -2 / -2 | -7 / -7 | -3 / -2 |
| share 0.4 | -6 / -6 | +1 / +1 | -5 / -5 | 0 / 0 |
| share 0.5 | -4 / -5 | +4 / +4 | -4 / -4 | +3 / +3 |
| 0.4, the pay ending at the Bell / 20 s after | -6 / -6 both | +1 / +1 both | -5 / -5 both | 0 / 0; 0 / +1 |
| 0.4, top-up 8 | -1 / -1 | +2 / +2 | 0 / 0 | 0 / 0 |
| 0.4, top-up 15 | +2 / +2 | +2 / +2 | +3 / +4 | 0 / 0 |
| 0.4, the Keeper's pay 10 | -4 / -4 | +1 / +1 | -4 / -4 | 0 / 0 |

Health at the Warden against shipped's (points), the same stage at 0.4: a Mend of 0.4 +12 / +14 careful, +12 / +13
standing, +18 / +19 first-card, +44 / +43 clumsy; 0.2 +5 / +6, +12 / +13, +8 / +11, +44 / +43; 0.1 with the chests'
heal at 0 -6 / -4, +12 / +13, -3 / 0, +35 / +43. The chests' heal is no lever: at 0.1 against 0.25 8 runs of 2,000
changed (the chests open early, on a hero at full health), and at 0 the mean health at the stair fell 0.006.

Stage B and C, at the sweeps' longest clock (the Bell 2:55, the Keeper 1:45), the pay ending 10 s after the Bell:

| Variant | careful | standing | first-card | clumsy |
|---|---|---|---|---|
| share 0.4, top-up 8 | 0 / 0 | +4 / +4 | +2 / +2 | +2 / +3 |
| share 0.4, top-up 10 | +1 / +1 | +4 / +4 | +3 / +3 | +2 / +3 |
| share 0.4, top-up 8, the Keeper's pay 6 | 0 / 0 | +4 / +4 | +2 / +2 | +2 / +3 |
| **share 0.3, top-up 10** | **-1 / -1** | **0 / 0** | **+1 / +1** | **-1 / 0** |
| share 0.3, top-up 9 / 11 | -1 / -1; 0 / 0 | 0 / 0 | 0 / 0; +1 / +1 | -1 / 0 |
| share 0.3, top-up 10, the pay ending at the Bell / 20 s after | -1 / -1 | 0 / 0 | +1 / +1 | -1 / -1; 0 / 0 |

Health against shipped's at share 0.3 and top-up 10, by the Mend: 0.08 careful -5 / -4, first-card 0 / +2; **0.1 -3 / -2,
+2 / +4**; 0.12 -1 / 0, +4 / +6; 0.15 +2 / +3, +7 / +9. The standing cohort +12 / +13 and the clumsy +34 / +43 at
every Mend: they reach the stair at 0.97-0.99 (the clumsy Vanguard 0.80) and the Forge has nothing to heal.

**Why these values.** The Bell's 15 s more of farming moved the Bell's pilots three picks up (stage A's 0.4 against stage
B's), so at the longest clock the share's step is 0.3 (3 a Grunt) - where 0.4 overshoots by four. The top-up then brings
the key's pilots to parity at 10 a second: they leave 25 s (careful, 248 / 261 experience) and 32-34 s (first-card,
322 / 345) before the Bell. The Keeper's pay is a weak second lever (one kill: 6 moved no P50, 10 two picks) and the
top-up alone fits, so it stays P0a's 3. The pay's end moves the playing cohorts by a pick at most anywhere in 0-20 s; 10
keeps the Bell's escape (7-17 s) paid for its first seconds and the camper at 0.6 of the careful pilot's experience a
minute. The Mend's 0.1 sits the two key cohorts inside 4 points of shipped (careful's shipped health is 5-6 points over
first-card's, from the same stair health, so one Mend fits both only between about 0.08 and 0.11). The Bell and the Keeper at
their sweeps' tops are the longest floor parity allows (below).

**The final read** (the defaults in code, 4 floors, seeds 1-200, both heroes, every cohort, the three exploit pilots;
7 minutes of machine):

    FOUNDRY_SEEDS=200 FOUNDRY_FLOORS=4 FOUNDRY_REALISM=typical OPEN_VARIANTS=open OPEN_EXPLOITS=all \
      dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~OpenMapResearch.TheOpenMapProbe"

| Hero | Cohort | Floor 1 P10 / P50 / P90 | Climb P10 / P50 / P90 | Phase (key / Bell) | Level | Picks (by key / by Bell) | Health (P25) | Warden s against shipped | Level at floor 2 | Gold | Climb completed (shipped) |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Vanguard | careful | 3:13 / 3:29 / 3:45 | 12:48 / 13:16 / 13:50 | 2:30 (100 % / 1 %) | 22 | 26 (26 / 24) | 0.85 (0.77) | -7.8 | 25 | 83 % | 200 (192) |
| Vanguard | standing | 3:23 / 3:54 / 4:10 | 12:50 / 13:25 / 13:51 | 3:01 (25 % / 75 %) | 24 | 27 (29 / 27) | 1.00 (1.00) | -3.8 | 27 | 51 % | 184 (159) |
| Vanguard | first-card | 3:02 / 3:17 / 3:31 | 12:32 / 13:00 / 13:25 | 2:23 (99 % / 0 %) | 25 | 28 (28 / -) | 0.83 (0.75) | -9.4 | 27 | 73 % | 197 (175) |
| Vanguard | clumsy | 3:49 / 4:08 / 4:28 | 13:17 / 13:41 / 14:17 | 3:10 (8 % / 91 %) | 22 | 26 (26 / 26) | 0.90 (0.61) | -2.1 | 26 | 54 % | 105 (61) |
| Ilya | careful | 3:08 / 3:24 / 3:35 | 12:38 / 13:06 / 13:34 | 2:29 (100 % / 1 %) | 22 | 26 (26 / 23) | 0.84 (0.76) | -6.2 | 25 | 83 % | 200 (193) |
| Ilya | standing | 3:19 / 3:51 / 4:04 | 12:46 / 13:16 / 13:40 | 3:01 (28 % / 72 %) | 24 | 27 (29 / 27) | 1.00 (0.98) | -3.0 | 26 | 51 % | 189 (159) |
| Ilya | first-card | 2:59 / 3:12 / 3:25 | 12:26 / 12:49 / 13:13 | 2:21 (100 % / 0 %) | 25 | 28 (28 / -) | 0.84 (0.78) | -6.6 | 27 | 73 % | 197 (183) |
| Ilya | clumsy | 3:45 / 4:03 / 4:21 | 13:15 / 13:45 / 14:27 | 3:09 (11 % / 90 %) | 23 | 27 (27 / 27) | 1.00 (1.00) | -5.2 | 26 | 54 % | 173 (101) |

Shipped, for the same columns (7.4): floor 1 4:22-4:36, the climb 13:55-14:33, level 25, picks 27, health 0.86 / 0.88
careful, 0.87 / 0.88 standing, 0.81 / 0.82 first-card, 0.56 / 0.57 clumsy, level at floor 2 30-31, gold 184. The phase's
experience (careful): the horde 47-49 %, the top-up 37-38 %, the Keeper, the challenge and the caches 15 % - the design's
65 / 25 / 10 if the top-up is the key's (the objective's) pay; the Bell's pilots' 87-90 % the horde's. Deaths in the
phase: 5 of 1,600 playing climbs (the first-card Vanguard 2, the clumsy Vanguard 3), none after the Bell.

The exploit pilots, against the careful pilot on the same seeds (experience a minute of the phase; the careful pilot's
counts its top-up - in brackets without it):

| Pilot | Phase | Experience a minute against careful's | Unharmed after the Bell P50 / max | Level at the Warden |
|---|---|---|---|---|
| camper | 4:42 | x0.63 / x0.61 (x0.94 / x0.95) | 55.6 / 113.7 s; 49.8 / 113.9 s | 24 |
| stair waiter | 2:56 | x0.99 / x0.98 (x1.50 / x1.52) | 0.7 / 1.2 s | 24 |
| ledge camper | 3:09 | x0.91 / x0.90 (x1.38 / x1.41) | 13.8 / 18.9 s; 13.9 / 18.8 s | 24 |

**The off-target table, before (7.4, the merged baseline) and after:**

| Read | Target | Before | After | Status |
|---|---|---|---|---|
| Floor 1, P50 | 4:10-4:50 | 3:03-3:59 | 3:12 (first-card Ilya) to 4:08 (clumsy Vanguard) | **off**: 0:02-0:58 short |
| The phase to the stair by the Bell, P50 | 2:50-3:15 | 2:46-2:57 | standing 3:01, clumsy 3:09-3:10 | met |
| The phase by the key, P10 | no sooner than 2:00 | 1:56 | 2:10 (first-card Ilya) | met |
| Picks at the Warden against shipped's P50 | within 2, a cohort and a route | -10 to -5 | -1 to +1; by route 23-29 (the standing pilot's key runs +2; the careful pilot's 1 % Bell runs -3 / -4) | met |
| Health at the Warden against shipped's P50 | within 5 points | +12 to +44 | careful -3 / -2, first-card +2 / +4; standing +12 / +13, clumsy +34 / +43 | **off** for the Bell's pilots |
| The Warden's fight against shipped's P50 | within 4 s | -4.6 to +2.3 | -9.4 (first-card Vanguard) to -2.1; careful -7.8 / -6.2 | **off** for the key's pilots |
| The climb, P50 | 13-16 minutes | 12:43-13:31 | 12:49 (first-card Ilya) to 13:45 | **off** at the edge |
| Level at floor 2's entry, P50 | 31 +- 1 | 17-22 | 25-27 | **off**: 4-6 under |
| Gold at floor 1's checkpoint, P50 | 90-110 % of shipped's | 51-83 % | 51-83 % (unchanged) | **off** |
| Deaths after the Bell | at most 3 % of its entries | 0 | 0 | met |
| The Bell's escape, P50 | at least 8 s | standing 6.8-7.6 s | standing 6.8 / 7.1 s, clumsy 16.6 / 16.0 s | **off** for standing |
| The careful pilot's anvils / its Keeper | 3 of 4 / 60 % | 4 / 100 % | 4 / 100 % | met |
| The chest scene, P50 | 2.5 s (1.5-4) | 26.3 s | 32.2 s | **off** (no lever here) |
| Four-floor completion against shipped | careful, first-card, clumsy at least -0.5 | +0.5 to +25.0 | +3.5 to +36.0 | met (the harm bar) |
| The clumsy cohort's easing | at most about 3 points | +21.8 (62.3 % against 40.5 %) | **+29.0** (69.5 % against 40.5 %) | **off**: further |
| The exploit pilots' experience a minute | at most x1.1 careful's | x1.26-x1.82 | x0.61-x0.99 counting the top-up as careful's (x0.94-x1.52 without) | met, by the top-up |
| Unharmed after the Bell | at most 30 s | camper 113-115 s max | camper 113.7 / 113.9 s max (P50 56 / 50); the others at most 19 s | **off** for the camper |
| Uptime | a fight at least 75 % | 92-95 % | 92 % | met |

**What is still off, and why.**
1. **The Bell's pilots meet the Warden at full health, and the clumsy cohort's easing grew.** The open phase barely
   hurts a pilot who fights where it stands: the standing pilots reach the stair at 0.97-0.99, the clumsy Ilya at 0.98
   (the Vanguard 0.80), and the phase kills 3 clumsy climbs of 400 where floor 1's halls kill 111. No Mend in (0, 1] and
   no chest heal reaches shipped's 0.56-0.88 for them - the danger is missing, not the heal - so call (a) fits the key's
   pilots only. With picks now at parity the clumsy pilot also meets the Warden stronger (26-27 picks against B5's 22):
   its Warden deaths are 31 against shipped's 77 and its four-floor completion 69.5 % against 40.5 %, past the 60 %
   ceiling. Its deaths move to floor 2 (75 against 42), where it begins 4-5 levels down.
2. **Floor 1 is short, and the ranges cannot make it long.** The phase cannot run past the Bell's 2:55 and its escape;
   the key's route ends at 2:21-2:30 and floor 1 at 3:12-3:29 by it, the Bell's at 3:51-4:08. Parity shortens the
   Warden's fight besides (below). The best inside B3's ranges is their tops, taken here.
3. **The Warden falls 2-9 s sooner than shipped's at the same picks.** The boss room's horde is younger (the floor's
   clock about 2:20-3:10 at the walk-out against 3:30) and no altar was taken before it (their difficulty, 7.4's reading);
   the key's pilots, whose Warden walks out earliest (2:21-2:30 on the floor's clock), take it fastest.
4. **The level at floor 2's entry is 25-27 against 31.** Parity is in picks: the four anvils' cards are picks without
   levels, so a hero at 26-28 picks stands 3-4 levels under one at 27 with the altars' two; and no elite rooms or gate
   hold come after the Warden's walk-out on the open floor. In picks the gap at floor 2 is about 2-3.
5. **Gold is untouched** (51-83 %): no call pays gold. The horde pays none, the phase's gold is the chests, crates, the
   secret and the Keeper's, and the Bell's pilots skip most of it.
6. **The exploit target is met only by the top-up.** Counting the stair's top-up as the careful pilot's (it is what
   playing the key's route pays), farming in place pays no better than playing; without it the stair waiter earns 1.5
   times the careful pilot's experience a minute and the ledge camper 1.4 - as the standing cohort does, whose way of
   earning they are. The lead's fallback - a share falling with the phase's clock - would take that pay from the standing
   and clumsy pilots alike and undo their parity, so it is not built. The camper earns 0.6 times but still stands 50-56 s
   unharmed after the Bell: the swarm (OutworksRule's 4 / 6 / 8) does not reach a level-24 hero that has swept the map.
7. **The Bell's escape** (standing 6.8-7.1 s) and **the chest scene** (32 s) are not this round's levers.

**Questions for the owner** (for the lead to translate):
1. **May the open floor be easier for a player who only fights in place?** The levers fit the key's route; the Bell's
   route meets the Warden at full health and the weakest players finish the climb 29 points more often (owner question 4
   recommended "no"). Making the phase dangerous again needs a rule these calls do not have - the horde's damage on the
   open map, a harder Bell, or one of the court's elite rooms between the Forge and the Warden.
2. **A shorter floor 1?** About 3:15-3:30 by the key and 3:50-4:10 by the Bell against today's 4:20-4:35; the climb 12:49-
   13:45. Or a Bell past 2:55 (outside the design's 2:25-2:55).
3. **Gold on the open floor**: the checkpoint pays 51-83 % of today's. Should the horde pay gold there, or the stair's
   top-up?
4. **The level at floor 2's entry**: is the target 31 levels, or today's picks (the anvils make the difference)?
5. **A Mend of 10 %** on the open floor's Forge (the card reads "Restore 10%"): acceptable, or would the owner rather
   keep the Forge's 40 % and have the key's route arrive hurt in some other way?

**Checks.**
- `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: 1,403 passed, none failed (1,397 at `5e068134`; new:
  `OpenPhaseTests.TheHordeStopsPayingItsLeversSecondsAfterTheBell`, `LeavingByTheKeyPaysTheSecondsLeftToTheBell`,
  `TheOpenFloorsForgeAndChestsHealTheirLeversShares`; `OpenMapSimulationTests.TheKeysExitPaysTheStairsTopUpAndTheKeepersLeverPays`,
  `AfterThePaysEndTheSwarmPaysNothing`, `TheOpenFloorsForgeHealsItsLeversShare`; changed: B3's numbers test reads the new
  levers in their sweeps, `TheHordesPayIsTheShippedHordesAtTheShippedShare` (renamed: the default share is no longer the
  shipped horde's) and `TheBellRingsAtItsTimeAndOpensTheStairForEveryone` (renamed), `RunTelemetryTests`' open_map_swap
  with `top_up`). `UnityCompileCheck`: 0 errors, 0 warnings. No new file, so no new `.meta`.
- **The default batch is byte-identical**, as section 3.7 checks it: docs/62 12.6's command on 2 floors and on 4 (seeds
  1-200, both heroes, the cohorts with typical hands) and P0a's probe on 40 seeds (`OUTWORKS_VARIANTS=p0a`, which plays
  the Keeper's pack through the changed `SpawnKeeperPack` share and the Outworks horde beside the open one), from binaries
  built before (`5e068134`, lead-integrate-34) and after (this step's code, `65d7eba3`), each with section 3.7's
  commands, `FOUNDRY_PARALLEL=6`, `FOUNDRY_EDITOR` at an empty folder and a `FOUNDRY_OUT` of its own a job:

  | Report | Before / after |
  |---|---|
  | 2 floors: `foundry-batch.csv` (1,076,287 bytes), `foundry-batch-floor2.csv` (134,499), `foundry-cohorts-floor2.csv` (501,613), `foundry-cohorts.md`, `foundry-gate.md` | byte-identical |
  | 4 floors: the same five, `foundry-cohorts-floor3.csv` (466,968), `foundry-finale.csv` (325,894), `foundry-finale.md` | byte-identical |
  | `foundry-batch.md`, 2 and 4 floors | identical but its date line and the batch table's `Wall s` column |
  | `outworks-p0a.csv` (111,919 bytes) and `outworks-p0a.md`: P0a's probe on seeds 1-40, four floors, typical hands | byte-identical |

  15 of 17 files byte-identical, the other two differing only in time.

Unity's gates are the lead's (no Unity in the worktree). EditMode, the classes changed and those over what they share:
`pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "Cryptforge.Tests.OpenPhaseTests;Cryptforge.Tests.OpenMapSimulationTests;Cryptforge.Tests.RunTelemetryTests;Cryptforge.Tests.OpenMapRunTests;Cryptforge.Tests.OutworksRuleTests;Cryptforge.Tests.OutworksSimulationTests;Cryptforge.Tests.ChestRuleTests;Cryptforge.Tests.FoundrySimulationTests;Cryptforge.Tests.FoundrySimulationSceneValueTests"`.
PlayMode, the new flow and those through the changed scene paths (the forge, the chests, the Keeper's pack, the horde's
pay): `pwsh -File Tools/Run-UnityTests.ps1 -Platform PlayMode -SkipApk -Filter "OpenMapObjectivesFlowTests;OpenMapFlowTests;OutworksFlowTests;ChestPresentationTests;FoundryRoomsFlowTests;GateBossFlowTests;HordeFlowTests;TelemetryFlowTests"` -
`OpenMapObjectivesFlowTests.TheKeysEarlyExitPaysItsTopUpAndTheForgeMendsTheOpenFloorsShare` is new: the key before the
Bell, the swap's top-up in the run and in `open_map_swap`, and the forge's Mend at the open floor's 10 %.

### 7.6 B6b as built (2026-12-05)

Step B6b on lead-integrate-35 (`fe6a7278`: B0-B6 merged and the lead's Mono rounding fix): the owner's answers to 7.5's
five questions (section 9.2, every one the lead's recommendation), one structural change, then 7.5's levers refitted in
7.2's order on the new structure. Exploration seeds 1-200 only (docs/56 rule 1); 32001+ untouched.

**The owner's answers** (2026-12-05): (1) the Bell's route must not be easier than today's floor 1 - after the swap the
court plays the Forge, **one elite room**, then the Warden, the elite room the court's own first (the Captain's post) as
today's floor 1 plays it; (2) floor 1's length follows from (1), the Bell and the Keeper refitted inside B3's ranges only
if still needed; (3) gold: see what the elite room brings, then fit a lever for the crates' and the secret's gold if the
checkpoint is still under 90 %; (4) floor 2's entry is read in **picks** (within 2 of shipped's P50), not level 31; (5)
the open floor's Mend at 10 % is accepted, refitted only if the health at the Warden leaves its band.

**The room change, one body for the scene and the simulation.**
- `OpenPhaseRule.RoomAfter` is the Forge, the elite room, the boss's (`RoomsAfterCount` 3).
- `OpenMapRun.RoomsAfterSwap(kinds, output)` now picks from the floor **as today's foundry plays it**
  (`EncounterController.FoundryRooms`: three halls, the Forge, the Captain's post, its extra copy, the Warden's Crucible)
  - the first Forge, the first elite room, the last boss room, indices 3, 4 and 6 - so each room keeps its place on
  today's floor 1. That place gives it, through two new pure readings both sides call, everything "as shipped":
  `OpenMapRun.SiteAfterSwap` (its district: a hall behind at least one hall opens at `FoundryMap.RoomSite` of its order -
  the post at the fourth hall's district, `RoomSite(0, 3)`, not round the hero) and `OpenMapRun.HallsBefore` (the halls it
  stands behind: three, so the horde's state while the hero walks to it and fights it is `HordeRule.StateFor(3)`,
  Pressure, as shipped - a fresh room list would have read 0 halls and Ramp). Its chest is placed and paid by that index
  too (room 4: a heal at `ChestRule.SpotFor(4)`), and so is the Warden's (room 6, as B5's simulation already read it).
- The scene: `EncounterController.OpenMapRooms` builds the list from `FoundryRooms(floor, ExtraElitesOn(floor))` and keeps
  the indices (`_openMapShipped`); `TryRoomSite` and `HallsCleared` read `OpenMapRun.SiteAfterSwap` / `HallsBefore` on an
  open-map run's floor 1; `ChestRoomIndex` (new) gives `ChestSpawner` the room's place for the chest's spot and reward.
  The last also closes a parity gap B4b left: the scene paid the open floor's Warden room's chest as room 1 (gold) where the
  simulation paid room 6 (a heal). The Captain's post is the shipped room in every other way: its wave as authored, its
  Captain an elite (`EliteRoom`), its pay the floor's, the hero walking to it from the court's origin while the horde runs
  on the floor's clock; the gate still holds for no clock (`GateNotBeforeSeconds` 0), so the Warden walks out as the post
  is cleared.
- The simulation: `OpenSwap` reshapes floor 1 by `OpenMapRun.RoomsAfterSwap` on the shaped floor's kinds; `TryRoomSite`,
  `HallsCleared` and `ChestRoomOf` read the same two bodies and the kept indices (`_openShipped`) after the swap.
- Telemetry: `open_map_swap` gains `rooms` ("forge+elite+boss", `OpenPhaseRule.RoomAfter`'s kinds), so a phone's log names
  the build's rooms; the post itself logs as any hall (`room_start` with `room_kind` elite, `hall_reached`).
- The probe: `FoundryResult.PicksAtEnd` (a read: the level's offers and the bonus ones as a floor ends) and the CSV's
  `picks_at_floor2`; the checkpoint table and the targets read floor 2's entry in picks (answer 4), the level reported; a
  death in the post after the swap is its own place (`open elite`); `crategold` and `secretgold` sweep the caches' gold
  (`OpenPhaseLevers.CrateGold`, `SecretGold`, B3's fields, now fitted levers); the simulation's trace writes the Forge's
  Mend on `forge_opened`.

**The baseline: the post in, B6's levers** (share 0.3, the pay ending 10 s after the Bell, a top-up of 10 a second,
the Mend 0.1, the Bell 2:55, the Keeper 1:45; 7.5's final command; the phase itself is 7.5's to the cell - its length,
routes, exploit pilots and their rates unchanged). Floor 1 grows 27-37 s (3:39-4:40 against 7.5's 3:12-4:08), as the
owner expected: the walk from the court's origin to the post's district and its fight take 23-24 s for the key's
pilots, 34-35 s for the Bell's, on the floor's clock at Pressure. The post pays: picks at the Warden +2 (careful) to +4
(standing, first-card) against 7.5's -1 to +1, and floor 2's entry +1 to +3 picks. It hurts the key's pilots (careful
-5 / -5 points, first-card -2 / 0) and barely the Bell's (standing +11 / +11, clumsy +27 / +36). Gold 64-97 % (the post's
Captain and escort; its chest is a heal). The clumsy cohort's easing +25.8 points (7.5's +29.0). The Warden's fight
-1.6 to -4.1 s against shipped's (7.5's -2.1 to -9.4): it walks out later on the floor's clock.

**The sweeps** (floor 1 only, 200 seeds, both heroes, the four playing cohorts with typical hands; `OPEN_SWEEP` on the
probe, 1,600 runs a variant; the Bell 2:55, the Keeper 1:45, the pay ending 10 s after the Bell and the Mend 0.1 unless
named). A cell is the change in picks at the Warden against shipped's 27, Vanguard / Ilya:

| Variant | careful | standing | first-card | clumsy |
|---|---|---|---|---|
| B6's: share 0.3, top-up 10 | +2 / +2 | +4 / +4 | +4 / +4 | +3 / +3 |
| share 0.3, top-up 6 / 4 | 0 / 0; -1 / -1 | +4 / +3; +3 / +3 | +2 / +2; 0 / 0 | +3 / +3 |
| share 0.2, top-up 10 | 0 / 0 | 0 / 0 | +2 / +2 | 0 / 0 |
| **share 0.2, top-up 8** | **0 / 0** | **0 / 0** | **+1 / +1** | **0 / 0** |
| share 0.2, top-up 6 / 4 | -1 / -1; -2 / -2 | 0 / 0 | -1 / 0; -2 / -2 | 0 / 0 |
| share 0.2, top-up 7 / 9 (Mend 0.15) | -1 / -1; 0 / 0 | 0 / 0 | 0 / 0; +1 / +1 | 0 / 0 |
| share 0.2, top-up 10, the pay ending at the Bell / 20 s after | 0 / 0 | 0 / 0 | +2 / +2 | 0 / -1; 0 / 0 |

Picks at floor 2's entry at share 0.2 and top-up 8: careful -1 / -1, standing 0 / 0, first-card 0 / 0, clumsy 0 / -1
(top-up 6: careful -2 / -1; 4: -3 / -2). Health against shipped's at share 0.2 and top-up 8, by the Mend (careful;
first-card): 0.1 -8 / -7, -4 / -2; 0.12 -7 / -5, -2 / 0; **0.15 -4 / -2, +1 / +3**; 0.18 -1 / 0, +4 / +5; 0.2 +1 / +2,
+5 / +7. The standing cohort +10 / +9 to +11 / +11 and the clumsy +23 / +33 to +27 / +34 at every Mend: they reach the
Forge at 0.94-0.97 and the post does not hurt them. Floor 1 moves at most 4 s across every sweep (careful 3:53-4:03,
first-card 3:40-3:50, standing 4:26-4:32, clumsy 4:40-4:44).

The caches' gold (at share 0.2, top-up 8; floor 1's checkpoint P50 against shipped's 184, careful / standing /
first-card / clumsy; no picks or health cell moved): a crate's drop 1 and the secret's 3 (B3's) 97 / 64 / 87 / 67 %;
2 and 3: 105 / 74 / 95 / 80; 2 and 4: 108 / 77 / 98 / 83; 2 and 5: 110 / 79 / 101 / 86; **3 and 3: 113 / 84 / 103 / 93**;
3 and 4: 116 / 86 / 106 / 96.

**The fit** (each a named constant in `OpenPhaseRule` with its reason, the levers' defaults):

| Lever | 7.5 (B6) | 7.6 (B6b) | Why |
|---|---|---|---|
| `HordeExperienceShare` | 0.3 | **0.2** (the shipped horde's) | The post and the walk to it pay what 0.3 bought: at 0.3 the Bell's pilots stood 3-4 picks over shipped's at every top-up; at 0.2 every Bell route is at parity |
| `HordePaysAfterBellSeconds` | 10 | 10 (kept) | 0 and 20 move one clumsy cell by a pick |
| `StairTopUpPerSecond` | 10 | **8** | The key's pilots: careful at parity, first-card a pick over; 7 puts careful a pick under, 9 moves no P50 |
| `ForgeMendFraction` | 0.1 | **0.15** | Owner answer 5's condition met: at 0.1 the careful pilot meets the Warden 7-8 points under shipped's with the post in; 0.15 centres both key cohorts (careful -4 / -2, first-card +1 / +3) |
| `BellSeconds`, `KeeperSeconds` | 175, 105 | 175, 105 (kept) | Already B3's tops; nothing inside the ranges lengthens the key's route (below) |
| `CrateGold` (a crate's drop) | 1 | **3** | Owner answer 3's condition met (64-97 % with the post in): 3 puts first-card and clumsy inside 90-110 % and misses careful (113 %) and standing (84 %) least; no cache lever closes their gap |
| `SecretGold`, `KeeperExperienceShare`, `ChestHealFraction` | 3, 3, 0.25 | kept | - |

**The final read** (the defaults in code, 4 floors, seeds 1-200, both heroes, every cohort, the three exploit pilots;
6 minutes of machine):

    FOUNDRY_SEEDS=200 FOUNDRY_FLOORS=4 FOUNDRY_REALISM=typical OPEN_VARIANTS=open OPEN_EXPLOITS=all \
      dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~OpenMapResearch.TheOpenMapProbe"

| Hero | Cohort | Floor 1 P10 / P50 / P90 | Climb P10 / P50 / P90 | Phase (key / Bell) | Level | Picks (by key / by Bell) | Health (P25) | Warden s against shipped | Level at floor 2 | Picks at floor 2 (against shipped) | Gold | Climb completed (shipped) |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Vanguard | careful | 3:45 / 4:00 / 4:20 | 13:28 / 13:57 / 14:32 | 2:31 (100 % / 0 %) | 21 | 27 (27 / -) | 0.84 (0.75) | -0.3 | 26 | 32 (-1) | 113 % | 192 (192) |
| Vanguard | standing | 4:05 / 4:31 / 4:46 | 13:36 / 14:04 / 14:30 | 3:01 (25 % / 75 %) | 22 | 27 (28 / 27) | 0.98 (0.93) | -0.6 | 27 | 32 (0) | 84 % | 176 (159) |
| Vanguard | first-card | 3:30 / 3:49 / 4:05 | 13:10 / 13:37 / 14:04 | 2:24 (98 % / 0 %) | 22 | 28 (28 / -) | 0.82 (0.72) | -1.8 | 27 | 32 (0) | 103 % | 183 (175) |
| Vanguard | clumsy | 4:25 / 4:44 / 4:59 | 13:56 / 14:26 / 15:05 | 3:10 (7 % / 91 %) | 21 | 27 (26 / 27) | 0.82 (0.38) | -1.4 | 27 | 33 (0) | 93 % | 92 (61) |
| Ilya | careful | 3:41 / 3:54 / 4:12 | 13:16 / 13:42 / 14:11 | 2:29 (100 % / 0 %) | 21 | 27 (27 / -) | 0.84 (0.73) | -0.2 | 25 | 31 (-1) | 113 % | 196 (193) |
| Ilya | standing | 3:59 / 4:28 / 4:43 | 13:24 / 13:57 / 14:20 | 3:01 (30 % / 70 %) | 22 | 27 (29 / 27) | 0.97 (0.92) | -0.4 | 27 | 32 (0) | 84 % | 178 (159) |
| Ilya | first-card | 3:26 / 3:43 / 4:00 | 13:00 / 13:24 / 13:52 | 2:23 (100 % / 0 %) | 22 | 28 (28 / -) | 0.83 (0.74) | -0.7 | 27 | 32 (0) | 103 % | 189 (183) |
| Ilya | clumsy | 4:21 / 4:41 / 5:00 | 13:58 / 14:25 / 15:08 | 3:08 (11 % / 89 %) | 21 | 27 (26 / 27) | 0.92 (0.86) | -1.9 | 27 | 32 (-1) | 93 % | 161 (101) |

Shipped, for the same columns (7.4, unchanged): picks 27, health 0.88 / 0.86 careful, 0.88 / 0.87 standing, 0.82 / 0.81
first-card, 0.56 / 0.57 clumsy, picks at floor 2's entry 32-33, level 30-31, gold 184 (its P90 184). The Warden walks out
at 2:46 (first-card) to 3:43 (clumsy) on the floor's clock against shipped's 3:30. The open floor's gold P90 (a run that
takes everything): careful 235 (128 %). The phase's experience (careful): the horde 45 %, the top-up 37 %, the Keeper,
the challenge and the caches 19 %; the standing pilot's 85 % the horde's. Deaths, both heroes, of 400 climbs a cohort:
the phase 7 of 1,600 playing climbs (first-card 3, clumsy 4), none after the Bell; the post 16 (all clumsy); the
Warden careful 2, standing 20, first-card 2, clumsy 85 (shipped 6, 30, 5, 77); floor 1's halls, shipped, 1, 1, 15, 111.

The exploit pilots, against the careful pilot on the same seeds (experience a minute of the phase; the careful pilot's
counts its top-up - in brackets without it):

| Pilot | Phase | Experience a minute against careful's | Unharmed after the Bell P50 / max | Level at the Warden |
|---|---|---|---|---|
| camper | 4:42 / 4:41 | x0.59 / x0.59 (x0.89 / x0.90) | 42.7 / 113.6 s; 35.0 / 114.3 s | 22 |
| stair waiter | 2:56 | x0.92 / x0.91 (x1.39 / x1.41) | 0.7 / 1.3 s; 0.7 / 1.2 s | 21 |
| ledge camper | 3:09 | x0.86 / x0.85 (x1.29 / x1.31) | 13.9 / 19.0 s; 13.9 / 18.4 s | 21 |

**Seed noise** (the bootstrap SD of a P50 over the 200 seeds, 400 resamples): picks at the Warden 0-0.46, health
0.4-1.6 points (the clumsy Vanguard's 4.9), floor 1 0.8-1.8 s. The first-card pilot's +1 is a whole pick, past it; the
careful Vanguard's -4.0 and Ilya's -2.2 points of health differ by about their noise.

**The off-target table, 7.5 and 7.6:**

| Read | Target | 7.5 | 7.6 | Status |
|---|---|---|---|---|
| Floor 1, P50 | 4:10-4:50 | 3:12-4:08 | 3:43 (first-card Ilya) to 4:44 (clumsy Vanguard): the Bell's pilots 4:28-4:44, the key's 3:43-4:00 | **off** for the key's pilots: 10-27 s short |
| The phase to the stair by the Bell, P50 | 2:50-3:15 | standing 3:01, clumsy 3:09-3:10 | 3:02-3:12 | met |
| The phase by the key, P10 | no sooner than 2:00 | 2:10 | 2:10 (first-card Vanguard) | met |
| Picks at the Warden against shipped's P50 | within 2, a cohort and a route | -1 to +1 | 0 to +1 (first-card); by route 26-29 | met |
| Health at the Warden against shipped's P50 | within 5 points | careful -3 / -2, first-card +2 / +4; standing +12 / +13, clumsy +34 / +43 | careful -4.0 / -2.2, first-card +0.6 / +2.5; standing +10.4 / +10.3, clumsy +26.1 / +34.3 | **off** for the Bell's pilots |
| The Warden's fight against shipped's P50 | within 4 s | -9.4 to -2.1 | -1.9 to -0.2 | met |
| The climb, P50 | 13-16 minutes | 12:49-13:45 | 13:24-14:26 | met |
| Picks at floor 2's entry against shipped's P50 (answer 4) | within 2, a cohort | (the level: 25-27 against 31, off) | -1 to 0 (the level 25-27, reported) | met |
| Gold at floor 1's checkpoint, P50 | 90-110 % of shipped's | 51-83 % | first-card 103 %, clumsy 93 %; careful 113 %, standing 84 % | **off** for careful (+3) and standing (-6) |
| Deaths after the Bell | at most 3 % of its entries | 0 | 0 | met |
| The Bell's escape, P50 | at least 8 s | standing 6.8 / 7.1 s | standing 7.0 s | **off** for standing (not this round's lever) |
| The careful pilot's anvils / its Keeper | 3 of 4 / 60 % | 4 / 100 % | 4 / 100 % | met |
| The chest scene, P50 | 2.5 s (1.5-4) | 32.2 s | 26.6 s | **off** (no lever here) |
| Four-floor completion against shipped | careful, first-card, clumsy at least -0.5 | +3.5 to +36.0 | 0 (careful Vanguard) to +30.0 | met (the harm bar) |
| The clumsy cohort's easing | at most about 3 points | +29.0 (69.5 % against 40.5 %) | **+22.8** (63.3 % against 40.5 %) | **off**: 6 points back, still over the 60 % ceiling |
| The exploit pilots' experience a minute | at most x1.1 careful's | x0.61-x0.99 (x0.94-x1.52) | x0.59-x0.92 (x0.89-x1.41) | met, by the top-up |
| Unharmed after the Bell | at most 30 s | camper 113.7 / 113.9 s max | camper 113.6 / 114.3 s max (P50 43 / 35); the others at most 19 s | **off** for the camper |
| Uptime | a fight at least 75 % | 92 % | 93 % | met |

**What is still off, and why.**
1. **The Bell's route is still easier than today's floor 1** (the owner's answer 1 is built but not met). The post is
   today's room, at today's Pressure, but it meets a hero of level 21-22 at 0.94-0.97 of its health - the Bell's
   pilots reach the Forge almost whole, as in 7.5 - and it kills 16 clumsy climbs in 400 where floor 1's three halls kill
   111. Their Warden is today's again (the clumsy cohort's deaths there 85 against shipped's 77, the fight within 2 s),
   so the whole gap is the halls': the clumsy cohort finishes the climb 22.8 points more often (7.5: 29.0), over the
   60 % ceiling, and the standing pilot meets the Warden 10 points healthier. No lever of 7.2 reaches it - the Mend has
   nothing to heal, the share is at parity - so it goes back to the owner: the court's second elite room as well (the
   shipped floor's extra copy at its own district; an estimate: 15-25 s more and a second post's damage, the picks to
   refit again), the horde's damage on the open map, or a harder Bell (7.5's options), or accept an easier floor 1 for
   the weakest players.
2. **Floor 1 is short for the key's pilots only**: 3:43-4:00 against 4:10, with the Bell and the Keeper at B3's tops
   (2:55, 1:45). The Bell's pilots are inside now (4:28-4:44). The line stops here: a longer key route needs a Keeper
   past 1:45 or a Bell past 2:55, outside B3's ranges (7.5's question 2).
3. **Gold misses at both ends by little**: careful 113 %, standing 84 %. The 29-point gap is what the standing pilot
   leaves on the map (the Keeper's double gold, the challenge's chest, a chest in three); a crate pays every pilot
   alike, so no cache value puts both inside. 3 a drop misses least.
4. **The exploit target is met only by the top-up** (as 7.5): without it the stair waiter earns x1.39-x1.41 and the
   ledge camper x1.29-x1.31; the camper earns x0.59 but stands unharmed up to 114 s after the Bell (P50 35-43 s).
5. **The Bell's escape** (standing 7.0 s) and **the chest scene** (26.6 s) are not this round's levers.

**Checks.**
- `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: 1,404 passed, none failed (1,403 at `fe6a7278`; new:
  `OpenMapRunTests.TheCaptainsPostOpensAtItsShippedDistrictBehindThreeHalls`; changed: `OpenMapRunTests.TheSwapPlaysTheForgeTheCaptainsPostThenTheBossRoom`
  (renamed), `OpenMapSimulationTests.TheSwapLeadsToTheForgeTheCaptainsPostThenTheWardenAtTheCourtsOrigin` (renamed: the
  post at its district, its Captain after the swap), `TheOpenFloorPlaysTheSameWayEveryTime` (three rooms, one clock
  through the post), `TheOpenFloorsForgeHealsItsLeversShare` (the Mend read off the Forge's offer: the swept drops' level-ups
  move the maximum before the post), `TheSimulationsNumbersAreTheRules` (the share the shipped horde's again),
  `OpenPhaseTests` (three rooms after the swap, the share's pay, the caches' gold in its sweep), `RunTelemetryTests`
  (`open_map_swap`'s `rooms`)). `UnityCompileCheck`: 0 errors, 0 warnings. No new file, so no new `.meta`.
- **The default batch is byte-identical**, as 7.5 checked it: docs/62 12.6's command on 2 floors and on 4 (seeds 1-200,
  both heroes, the cohorts with typical hands) and P0a's probe on 40 seeds (`OUTWORKS_VARIANTS=p0a`), from binaries
  built before (`fe6a7278`, lead-integrate-35) and after (this step's code, `5e8b552a`), each with `FOUNDRY_PARALLEL=6`,
  `FOUNDRY_EDITOR` at an empty folder and a bin and a `FOUNDRY_OUT` of its own a job:

  | Report | Before / after |
  |---|---|
  | 2 floors: `foundry-batch.csv` (1,076,287 bytes), `foundry-batch-floor2.csv` (134,499), `foundry-cohorts-floor2.csv` (501,613), `foundry-cohorts.md`, `foundry-gate.md` | byte-identical |
  | 4 floors: the same five, `foundry-cohorts-floor3.csv` (466,968), `foundry-finale.csv` (325,894), `foundry-finale.md` | byte-identical |
  | `foundry-batch.md`, 2 and 4 floors | identical but its date line and the batch table's `Wall s` column |
  | `outworks-p0a.csv` (111,919 bytes) and `outworks-p0a.md`: P0a's probe on seeds 1-40, four floors, typical hands | byte-identical |

  15 of 17 files byte-identical, the other two differing only in time.

Unity's gates are the lead's (no Unity in the worktree). EditMode, the classes changed and those over what they share:
`pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "Cryptforge.Tests.OpenMapRunTests;Cryptforge.Tests.OpenPhaseTests;Cryptforge.Tests.OpenMapSimulationTests;Cryptforge.Tests.RunTelemetryTests;Cryptforge.Tests.ChestRuleTests;Cryptforge.Tests.FoundrySimulationTests;Cryptforge.Tests.FoundrySimulationSceneValueTests;Cryptforge.Tests.OutworksSimulationTests"`.
PlayMode, the new case and the flows through the changed scene paths (the room sites, the horde's halls cleared, every
chest's index, the swap's log line):
`pwsh -File Tools/Run-UnityTests.ps1 -Platform PlayMode -SkipApk -Filter "OpenMapObjectivesFlowTests;OpenMapFlowTests;RoomSiteFlowTests;ChestPresentationTests;FoundryRoomsFlowTests;FoundryDescentFlowTests;GateBossFlowTests;GateHoldFlowTests;HordeFlowTests;TelemetryFlowTests;OutworksFlowTests"` -
`OpenMapObjectivesFlowTests.AfterTheForgeTheCaptainsPostOpensAtItsDistrictThenTheWarden` is new (the forge, the post at
`FoundryMap.RoomSite(0, 3)` with the horde at Pressure and nothing standing there until the hero comes, its Captain an
elite and its wave as authored, its chest at room 4's spot, then the Warden out of the gate as room 3 with room 6's chest,
and `"rooms":"forge+elite+boss"` in the log); `FromTheEntryThroughTheBellTheStairSwapsToTheBossRoom` now walks through
the post (three rooms, the Warden as room 3).

## 8. The phased plan

Estimates are agent-days as docs/62 counts them: an agent's working day with its checks and a review. Worktrees have
no Unity, so every Unity gate (EditMode, PlayMode, the Editor's measurement, the APK) is the lead's, on one checkout,
one run at a time, with no edit under `Assets/` while it runs. That gate, the measuring machine and the owner's plays
are the three things that do not parallelise.

### 8.1 P0b: the Foundry's open map in greybox, end to end (about 30 agent-days)

| Step | Work | Days | Needs | Done when |
|---|---|---|---|---|
| B0 | **The seam** (as built: section 3.7). `IFloorMap`, `IPursuit`; `FoundryMap` and `FoundryPursuit` behind them; `ArenaGeometry` carries the map; the simulation's active map | 3 | - | The default batch byte-identical on 4 floors and on 2 (docs/62 12.6's command); CombatChecks, EditMode and PlayMode green; no behaviour changed. Built 2026-12-05: the batch and CombatChecks met (section 3.7); EditMode and PlayMode wait for the lead's Unity run |
| B1 | **`OpenMap` and `OpenMapNav`** (pure; as built: sections 3.5 and 4.4): cells, levels, `Contains`, `Segment`, `Move`, `Height`, `CanLand`, the hero's field, the static fields, the stopping point that sees the hero, the spawn ring, the leash; unit tests; a micro-benchmark | 4 | The interface agreed (B0's first day) | Tests green; the rebuild's time written into section 3.5 (desktop now, the S23 at B7) |
| B2 | **Pieces, three layouts, the validator** V1-V11 (as built: section 4.4 - the owner's three whole layouts, no pieces) | 2.5 | B1's format (its first day) | All 1,800 arrangements pass; a picture of each layout (a PNG from the pure map) for the owner |
| B3 | **The pure rules of the objectives** from the layout (as built: section 5.1): the anvils' sites, the Keeper's loop, `ChestField`, crates, the challenge ring, pads, the Bell's placement, the stair's hold, the open phase's state (the successor of `OutworksPhase`) | 1.5 | B1 | Rule tests green in CombatChecks. Built 2026-12-05: `OpenPhaseTests` green, the default batch byte-identical; EditMode waits for the lead's Unity run |
| B4 | **The scene.** The greybox view in chunks; the camera's lift by the map; the objectives' views; three edge marks; the HUD's clock; the swap at the stair; the rooms Forge, Boss; the jump off in the boss room; the development switch | 5 | B0, B1, B3 | PlayMode flow tests: start to the Warden's fall on each layout; the swap's frame under 50 ms in the Editor. B4a built 2026-12-05 (section 2.5): the switch, the run on the open map with the floor's horde, the greybox, the lift, the jump by the map and its ready cue. B4b built 2026-12-05 (section 2.6): one `OpenPhase` a run, the objectives' views, the Keeper, the challenge, the Bell, three edge marks, the HUD's count, the swap to the forge and the Warden, the owner's telemetry; `OpenMapObjectivesFlowTests` runs layout A from E to the Warden's fall and B and C to the forge, timing each swap; EditMode and PlayMode wait for the lead's Unity run |
| B5 | **The simulation.** `DescentSimulation.OpenMap.cs`, `OpenMapPilot`, the exploit pilots, the batch's tables, the scene-value tests | 5 | B0, B1, B2, B3 | The research test writes its report on seeds 1-200; a traced run reads sensibly; simulation tests green. Built 2026-12-05 (section 7.4): the probe on seeds 1-200 and a traced run read, `OpenMapSimulationTests` green, the default batch byte-identical; nothing tuned; EditMode waits for the lead's Unity run |
| B6 | **The exploration** of section 7.2 and the tuning it asks for | 3 | B5 | Every target of 7.2 met, or the round stopped with a question for the owner. Built 2026-12-05 (section 7.5): the lead's three calls as levers (the pay ending 10 s after the Bell, the stair's top-up of 10 a second by the key, the open floor's Mend at 10 %), the share 0.3, the Bell 2:55, the Keeper 1:45; picks at parity a cohort and a route, the key's pilots' health and the exploit pilots inside; stopped with five owner questions - the Bell's pilots at full health, the clumsy cohort 29 points easier, floor 1 3:12-4:08, gold 51-83 %; EditMode and PlayMode wait for the lead's Unity run. B6b (section 7.6): the owner's answers - the Captain's post between the Forge and the Warden as today's floor 1 plays it, floor 2's entry in picks - and the refit (share 0.2, top-up 8, Mend 0.15, a crate's drop 3 gold): picks at parity at the Warden and at floor 2, floor 1 3:43-4:44, the Warden's fight within 2 s; still off: the Bell's pilots 10-34 points healthier and the clumsy cohort 22.8 points easier, the key's floor 1 10-27 s short, gold 84-113 % |
| B7 | **The lead's gate.** EditMode and PlayMode; `HordePacingMeasurement` on six seeds within 10 % of the simulation; a development APK; the S23: p95 at most 20 ms, the rebuild's cost, the swap at most 100 ms, a 15-minute soak; captures | 2 | B4, B6 | The gates of docs/62 section 5 (P0b) met on the device |
| B8 | **Review and fixes** | 3 | B4-B7 | - |
| B9 | **The owner plays** three runs of today's floor 1 and three of the open floor on the S23, and the two acceptance scenes (the chest's shortcut; the Bell's escape) | owner | B7 | "Which do you want to play again?"; the owner finds the stair, an anvil and the Keeper without help; "I would take that risk again for the chest" |
| B10 | **The confirmation** of section 7.3 on 32001-35200 | 1 (+3.3 h of machine) | B9's yes; owner question 8 answered | Pass; the block recorded in docs/56 section 10 |

**In parallel, with three agents:**
- Agent 1 (pure code, no Unity): B0, then B5.
- Agent 2 (pure code, no Unity): B1, then B3, then B6 with agent 1.
- Agent 3: B2 from B1's second day, then B4 with the lead's Unity gate.
- The lead: integration, B7, B8's review.
- The critical path is B0 → B5 → B6 → B7 → B9 → B10: about 15 working days and the owner's play.

**Kill or continue.** After B6: if parity cannot be reached with the design's two levers, stop for the owner. After B9:
if the owner prefers today's floor 1, the open map stops; the anvils and the Keeper can still join the hall floor as
P0a did (docs/62 section 5).

### 8.2 P1: the first release (about 30 agent-days after P0b)

The release is: the Foundry's open map with its art; floors 2 and 3 on the hall route; the map choice's copy.

| Step | Work | Days | Needs | Done when |
|---|---|---|---|---|
| R1 | **The kit of the Outer Courts**: about 25 modules (paving variants, ledge faces, ramps, the lava channel's edges, the bellows pad, the Tithe Anvil, the stair, crates, rails, the crane and the stack as landmarks) on the Blender pipeline; the chunked view on real materials | 10-11 | B9's yes | In view at most 130,000 vertices, 60 renderers, 110 draw calls with 40 enemies; the owner's art review a module family |
| R2 | **The jump's art**: 16 frames (2 heroes x 8 directions x one air pose), the shadow's narrowing, the landing's dust | 3 | The probe's result | The owner reads the arc and the landing; no new frame for a weapon |
| R3 | **Readability**: the ledge's lip, the ramp's chevrons, the landing pocket's mark, the stair's light, the two loops' silhouettes; a sketch of the route on the pause panel only if the owner's test asks | 2 (+1.5) | R1 | The owner finds both loops' ends unprompted on 5 seeds |
| R4 | **HUD and settings**: the jump's wait ring, the optional jump button (52 dp), the dungeon's hint | 1.5 | The probe | PlayMode tests; Turkish beside each row |
| R5 | **The map choice's copy** (the design's section F): the Foundry card "Outer Courts → Forge Warden / open exploration, double-tap to jump"; the Vaults and Gardens cards "hall route / three halls → Forge → elite → floor boss"; "Next: Vaults, hall route" at the checkpoint; no lock or "soon" label. Rows through `Loc` (the cards' rows are `Strings.txt:521-532`), the glossary of docs/60 | 1 | - | `MapChoiceFlowTests` and the text-fit tests green in both languages |
| R6 | **Sound hooks**: the Bell, the stair, an anvil, the jump, a chest | 1 | - | - |
| R7 | **The switch becomes the game**: floor 1 plays the open map without the development file; a first-run hint; the profile and the run log read the new events; release-build checks | 1.5 | B10 | A release build plays it; a development build can still play the hall floor 1 for comparison |
| R8 | **Balance on the baseline**: the byte-identical check after the art; the tiers' re-read (35201-38400); the deeper starts; a floor-1 start that continues into the hall route, and direct starts on floors 2 and 3, read apart | 3 (+ machine) | B10, R7 | docs/54 section 21's reads repeat; floor 2's entry level 31 +- 1 |
| R9 | **The S23**: the full climb, 13-16 minutes, thermal; the jump under the crane; the Bell's escape; a lower phone if one is at hand | 2 | R1, R7 | The design's frame targets (p95 18 ms, p99 30 ms) or docs/62's gates, said which |
| R10 | **Review, fixes, the owner's reviews** | 4 | all | - |

**In parallel:** art (R1-R3) beside code (R4-R7) beside balance (R8, once B10 has passed). The release path's own work
(docs/59: SDKs, the store's forms) runs beside all of it and is not counted here.

**P0b + P1: about 60 agent-days.** With three agents, about six calendar weeks and three owner sittings (B9, the art
review, the release candidate).

### 8.3 After the release (not planned here)

The Warden's living court (6-7 days, one block); the Vaults' and the Gardens' open maps with their own terrain rule
and their living bosses (about 22 days each by docs/62's count plus section 6.2's).

## 9. Risks and questions

### 9.1 Risks

| Risk | Why | First response |
|---|---|---|
| **The jump has nothing to do** (high) | Rows 1, 2 and 4: no body to pass, a crowd that cannot catch a walking hero, a 1.2-unit gap. The design's target sentence rests on rules the game does not have. | Build the chest scene first: one piece with a ledge, a pocket and a ramp, on the phone in B4's first days. Decide owner question 1 on it. |
| **Parity has a narrow window** (high) | The harm bar below, the 60 % ceiling above, the routes differing by 1-2 minutes of farming, the anvils outside the level. P0a missed both ways at once: careful a level down, clumsy two up. | Parity on picks and on the fight; routes read apart; the two levers in order; stop and ask if they do not suffice. |
| **The seam breaks the shipped game** (medium) | 77 lines in 18 files and the simulation, under 69 test files that name the map. | B0 alone, first, with byte-identity as its only gate. |
| **Heights do not read** (medium) | A flat projection: sideways faces have no width, a ledge facing away hides ground. | The height rule (2.2) in the validator; the lip and the shadow in the greybox, not left to the art. |
| **Spawns pop in a tall view** (medium) | The ring is inside the screen's height today. | Entry pockets and the off-screen rule; V6. |
| **Performance** (medium) | 25-36 enemies for two and a half minutes, a field rebuild, both maps in memory, a 15-minute climb the S23 has not soaked. | B7 before any art; the rebuild bounded and sliced; the region built late if memory asks. |
| **The pilots' routing is a guess** (medium) | Human routing varies more than human fighting (docs/62 7.3). | The owner's own run log (`outworks_step`) from B9 laid beside the pilots; the notice share and the route choice are levers. |
| **One wave pack** (low) | The Keeper, a challenge wave and the Bell share it. | Sequenced in P0b; a second pack only if the owner misses it. |
| **Three layouts are learnt in an evening** (low) | 1,800 arrangements, six shapes. | The mirror and the slots; a second layout set is P1's lever. |
| **Scope** (high) | 60 agent-days before a release that also waits on docs/59 and on the roster's decision. | The kill gates after B6 and B9; the development switch until B10; floors 2-3 untouched. |

### 9.2 Questions for the owner

Short and plain; the lead translates them. Questions 1 and 2 are needed before B3; 3-8 before B10.

1. **What should the jump do against the crowd?** Today nothing blocks the hero, and no enemy hurts by touch.
   - (a) Leave the crowd as it is. The jump crosses gaps and ledges, and an ordinary enemy's blow cannot land in the
     air. **Recommended.**
   - (b) Make ordinary enemies solid on the open map, so the hero must jump or go round. A large change: the hero can
     be boxed in, and every number moves.
   - (c) (a) now, and (b) as a switch in the greybox, tried only if the jump feels pointless on the chest scene.
2. **When may the key take a player to the boss?** The stair now leads straight to the Warden.
   - (a) As the design says: the Keeper at 0:45, the key at any time. The player meets the Warden far too weak.
   - (b) The Keeper at about 1:30; the key saves the last 30-45 s and the Bell's swarm. **Recommended.**
   - (c) The key at any time, and the stair tops the hero up to the floor's level, as a deeper start does.
3. **The boss rooms in the first release?**
   - (a) As they are tuned today, in today's court, with a short arrival. **Recommended.**
   - (b) Also the Warden's living court (vents in turn, the crane's load): about 7 more agent-days and one more
     balance read, after the floor's own.
   - (c) All three living: about 19 agent-days and three reads.
4. **May the open floor be easier for a weak player than today's floor 1?** P0a was, by a lot.
   - (a) No: as hard as today, inside the 60 % ceiling. **Recommended.**
   - (b) Yes, a little, and the tiers are re-tuned afterwards.
5. **The size.** 36 x 84 is the ground of today's court, drawn 4 screens across and 3 up.
   - (a) Start there and decide on the phone. **Recommended.**
   - (b) 42 x 96 from the start: a third more ground, and probably a floor over 4:50.
6. **The look of the ground.**
   - (a) Square to the screen: routes run up the tall screen and ledges face the camera, as the arrival bridge does.
     **Recommended.**
   - (b) Diagonal, like the court: the boss room's look, but routes run off a 9-unit screen sideways.
7. **How thick is the crowd?**
   - (a) Today's (4, then 10, then 16, more for a fast killer) and 32-36 at the Bell. **Recommended to start.**
   - (b) The design's 12, then 25, then 36.
8. **The weapon roster and the open floor.** Both are large; the open floor's balance read needs a fixed game beside
   it.
   - (a) Decide the roster first (ship it or leave it out), then read the open floor. **Recommended.**
   - (b) Read both together: one read, two changes, and no way to tell which one moved a number.

**The owner's answers of 2026-12-05 to section 7.5's five questions** (every one the lead's recommendation; built and
read in section 7.6):
1. *May the open floor be easier for a player who only fights in place?* **No: the Bell's route must not be easier than
   today's floor 1.** On floor 1 of an open-map run the court plays, after the swap, the Forge, then one elite room, then
   the Warden - the court's own first elite room (the Captain's post) as today's floor 1 plays it (its definition, its
   district, its pay and its rules as shipped), not a new enemy; scene and simulation through one pure room list
   (`OpenMapRun.RoomsAfterSwap`).
2. *A shorter floor 1?* Floor 1's length follows from answer 1 (the lead expected 30-40 s more); the Bell and the Keeper
   are refitted inside B3's ranges only if still needed.
3. *Gold on the open floor?* See first what the elite room brings; if floor 1's checkpoint gold is still under 90 % of
   shipped's, a lever for the crates' (and the secret's) gold is fitted.
4. *The level at floor 2's entry?* **The target is picks**: the level's offers and the bonus picks as floor 1 ends, within
   2 of shipped's P50 a cohort, not level 31 (section 7.2's target row).
5. *A Mend of 10 % on the open floor's Forge?* **Accepted**; refitted only if the health at the Warden leaves its band
   with the elite room in.
