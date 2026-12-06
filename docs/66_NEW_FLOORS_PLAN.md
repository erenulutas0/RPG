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
