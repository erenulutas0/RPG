# 87 - The floors' decor (2026-12-22)

Each floor gets its own look on top of the ground it already has: what lies on the stone, pools of light, dressed walls, objects past
the edges, and behind the two enclosed floors a far plate instead of black. **Presentation only:** no walk, rule, spawn or simulation
reads it. A floor without a set looks as it did before.

**State:** branch `lead-n-maps`, not merged. It waits for the owner's word on the pictures. No Unity test has run on it (the licence has
lapsed); it is compiled, its pure tests pass, and the packed files were drawn back and compared with the artists' pictures.

## 1. The floors

| Floor | Set | What it brings |
|---|---|---|
| 1 Foundry | `foundry` | firelight and shade over the stone, the riveted seal, the great chain, the crest before the gate, a molten channel along the north wall, three moulds, sword, axe and hammer inlays, tool racks, a half-forged giant sword and lit furnace mouths on the rim (second pass, 2026-12-22) |
| 2 Ice | `ice` | broken ice with shapes under it, snow along the walls, light shafts, silver channels, a glass seal, crystals and icicles; the machines, the keepers and the gate are its own (`Resources/Ice`) |
| 3 Gloam | `gloam` | a pale path to the gate, moss and roots, a lily pool, a root well in the pit, trees and hanging growth on the rim; the machines, the keepers and the gate are its own (`Resources/Gloam`), and its paving is 1.3 times lighter |
| 4 Choir of Gears | `choir` | a planetary gear for a floor, organs, stained glass, masks, clockwork pillars, turning gears behind the walls |
| 5 Ashen Observatory | `observatory` | a star dial round the lens, its beam down the axis, windows and shelves, statues, the dead sun and the clouds |

## 2. The parts

| File | What it does |
|---|---|
| `Scripts/Art/FloorDecor.cs` | `FloorDecorPiece` (one placed picture), `FloorDecorPlan` (one mesh a layer), `CourtFaces` (the court's walking floor as flat faces, from `FoundryMap`'s bounds; ground pictures are cut to it, so nothing hangs over the pit or the void) |
| `Scripts/Art/Unity/FloorDecorSet.cs` | the asset `Resources/Decor/<floor>`: one page, a far plate, the placed pieces, the hall objects whose picture it replaces |
| `Scripts/UI/Arena/FloorDecorView.cs` | draws it, changes it with the floor's dress, moves the far plate with the camera, thins what stands before the hero |
| `Tools/ArtReview/PackFloorDecor.py` | `python -B Tools/ArtReview/PackFloorDecor.py <floor> <folder with layout.json>` writes the page, the far plate and the asset; it keeps their ids |

Layers from back to front: `far` (-20), `ground` and `glow` (-15 on the court), `wall`, `standing` (among the actors), `rim` (0), `over`
(above the actors). The order of the list is the order of drawing inside a layer: do not sort it.

## 3. Cost

One page of 2048 x 2048 a floor, and a far plate on the enclosed ones: 1.8 to 3.6 MiB a floor as ASTC 6x6, reckoned. Only the floor in play is loaded.
One draw a layer. Nothing is allocated a frame. Limits held by `FloorDecorSetTests`: 4,000 vertices, 8 turning pieces, 40 standing ones.
The APK's growth is not measured; it needs a build.

## 4. Tests

- `FloorDecorTests` (engine-free, also in `Tools/CombatChecks`): the court's faces cover its floor once and nothing else; pictures are cut
  at the pit and the edge without stretching; the layers' order; the flicker's bounds.
- `FloorDecorSetTests` (EditMode): the shipped sets - inside their page, nothing standing where a hero walks, the limits above.
- `FloorDecorFlowTests` (PlayMode): the court changes its decor with its dress, the halls bring theirs, a frame allocates nothing.

## 5. To look at on the first Unity run

1. The foundry's second pass is lighter than its first (luminance .28 to .32 in the three phone frames), so the enemies gain little
   contrast on the open floor. Read them there, and see that the faint burst mould and the south statue over the hammer inlay's tip do
   not trouble the eye. Only the pools flicker; the channel, the drips and the sparks stand still.
2. The observatory's light plate is drawn small (14 texels a unit): look for bands after compression.
3. The choir's and the observatory's ground pictures overlap by a few texels: look for thin lines between them.
4. Statues and lamps on the observatory's stair posts hide up to .7 unit behind them. They thin as the hero passes; an enemy there is
   still hidden.
5. Nine's mute sits on the clockwork pillar at 1.25 (`BellView.DecorMuteLift`), measured on the picture only.
6. The old thin star shows its tips round the foundry's new crest.
7. The ice and the garden wear new machine pictures on the foundry's cards and depth boxes: look at the pipe joints, and at what thins
   when the hero stands behind the tall mirror wall and the tree crowns. The cards draw the whole picture, so nothing is cut off.
8. The garden's engine-made moss caps (`Cap` in `FoundryRegionTheme.cs`) are now (1.22, 1.42, 1.06), as the artist suggested: compare
   them with the new pictures.
9. The yards' own objects (section 7): see its list.
10. The garden's root well is drawn on the `rim` layer and is cut to the near rail and its posts. If the pit's rail moves, cut it again.

## 6. Checks so far (2026-12-22, no Unity)

Compile 0 errors, 0 warnings. Rule tests 2254 of 2254 on `95a151e7` (2336 listed, 82 run by hand); after it only pictures, sets, one
EditMode test and this document changed. Each packed set was drawn back and compared with its artist's layout: the differences are
one-pixel shifts of outlines in the preview.

## 7. The yards' own objects on floors 2 and 3

The yard press, the moulding table, the braziers, beacons and court lanterns, the pipes and (ice only) the two vessels in the pit are meshes
the engine builds once for floor 1. On floors 2 and 3 the floor's own pictures stand in their places (`FoundryRegionYardProps.cs`).

| Foundry | Ice | Garden |
|---|---|---|
| yard press | mirror frame and quicksilver press | a fallen trunk that has swallowed the press |
| moulding table | alembic and lens bench | potting bench with mushrooms |
| braziers, beacons | silver bowls with a frost flame | root stems with a lantern-flower or lamp fungi |
| court lanterns | glass lantern with a crystal | root lantern |
| pipes | glass tubes with quicksilver, silver joints | twisted roots, a knot at the joints |
| pit vessels and hoods | frozen bell jars down to the pool | kept: the root well stands before them |

How it works:

- **Leaving out.** While `Build` runs, what a builder creates inside `using(YardReplaced(...))` is written down as a stretch of its batch's
  vertices. Nothing in the mesh changes, so floor 1 is untouched and merged batches need no splitting. The theme's grade, already
  worked out on a worker and laid over the mesh as a vertex stream, leaves these stretches clear and without area. Without alpha the
  cutaway shader writes neither colour nor depth.
- **Standing in.** The same builders record a slot: the point, the object's kind and the depth footprint of the object replaced. The
  theme's cards are cut from one page (`Resources/Ice/YardProps.png`, `Resources/Gloam/YardProps.png`: 2048 x 1024, 120 px a unit, one
  layout) and carry the footprint's depth and thinning flag, so actors pass before and behind them and they thin as the object did.
- **Drawing.** Low cards (press, table, rim pipes) under the rails of their rank, high ones over the ironwork, on the ice a third layer
  under the deck. The material is the region's iron with its cutaway; the page is on a property block. The flames move with
  `FoundryFlameMotion`.
- **The change.** Geometry on a worker and objects made hidden during the preparation of the floor; the change only shows them, binds the
  page and lays their cells on the depth cover (`FoundryDepthCover.Lay`), which `Lift` puts back exactly.

Cost: ice 684 vertices in 3 draws, garden 668 in 2; one page of about 1.2 MB in ASTC 6x6, held only while its floor is worn or prepared.
The foundry's stretches (17 925 vertices) still pass the vertex stage, without area.

Left as recoloured foundry: the shrines on the rim (their stone is merged with the masonry), the column and stone sockets under the lamps,
the pipes' saddles, the reservoir's short branch pipe.

The page: `python -B Tools/ArtReview/PackYardProps.py <renders>`; its `CELLS` and the table in `FoundryRegionYardProps.cs` are twins.

Checked without Unity: nine of the region's builders, run outside the engine (its calls stubbed) from the commit before and from this one, give the same batches byte
for byte (137 923 vertices with UVs, colours, triangles and owners; the casting bench's builder needs the engine and was left out).
`FoundryYardPropsTests` and the neighbouring yard, pipe, vessel and depth cover tests pass there too, except one that needs a real `Mesh`.
`FoundryYardPropsFlowTests` (the change of dress in the scene) has only been compiled.

To look at on the first Unity run: lamps against the rails and posts near them; the bell jars' icicles at the pit's near rail; the pipe ends at
the boilers; the hero behind the press, the table and a brazier; the frame time of the change of floor.
