# 68 - The new heroes' art (2026-12-06)

The three heroes of `docs/research/2026-12-06_yeni_karakterler_chatgpt_TR.md` (the owner's approved sheets in
`ArtDirection/2026-12-06/three-heroes-01/`), each built on the one-model Blender route Ilya, the Vanguard and Nix use
(docs/45 section 8, docs/46 "Nix's art"). One section a hero; each is self-contained.

## Voltwright

Tess Coil, the Voltwright (docs/44 section 2.5; the brief's section 2): the tower's impatient, brilliant electrical
engineer, whose signature weapon is the Magma Mortar (a shell lobbed 4 units, a 2.5-unit blast). The art set is built
and packed; it is **not wired**: no HeroDefinition or hero list names it yet (a later step), so nothing in the game
draws it and no scene code changed. The bible gives Tess no pronoun; the code and this section say "it", as for Nix and
Ilya.

**The route** (Nix's, unchanged where not named):
- `Tools/ArtReview/BuildBlenderVoltwright.py` (Blender 4.5, headless, about 22 minutes for the 336 frames on this machine's CPU under load):
  lofted and deformed geometry, weights computed from the geometry, the family's toon node group (painted value steps,
  a brush drift, baked contact occlusion, the cool rim and the foundry's warm rim and bounce), an inverted-hull contour
  (a warm ink, #16100F), a rig with two-bone IK on both arms and legs plus the vest's four tail panels, the hair's puff,
  the mortar (its aim and recoil), the smoke and Pip, and every clip an action in the .blend. Camera, light, scale and
  pivot are Ilya's, Nix's and the Vanguard's: orthographic, north and 30 degrees down, the key on the screen's upper
  left in every facing, 100 texels a world unit, 2.2 x 2.5 units of canvas, the floor origin on texel (110, 45). The
  west three facings are rendered, never mirrored: the wrench stays in the right hand, the coil on the left of the
  back, the mortar on the right.
- New on this route: a bone may move and scale as well as turn (the mortar's recoil along its barrel, the smoke rising
  and swelling, Pip's bob and puff); Pip's bone turns its face to the camera in every facing; parts shown only on some
  frames (the flash, the shell, the smoke, the Overclock's arcs) are toggled per frame; and the render records the glows
  a sprite cannot hold (where Pip, the muzzle and the coil project, how hard each shines) in frames.json.
- `Tools/ArtReview/PackVoltwrightSprites.py`: Nix's packer (a 4x box filter in linear light, a one-texel outline, each
  frame trimmed, MaxRects over three page shapes, the last page repacked small, pages cut to whole ASTC blocks) with
  Ilya's halo: Pip's cyan halo on every frame, the muzzle's orange on the shot's flash frames, the coil's cyan when it
  flares (the Overclock, the hit's flicker, the death's short circuit), laid on in light after the outline. Writes
  `Assets/_Project/Art/Characters/Voltwright/` (`CHR_Voltwright_<n>.png` with its .meta - Nix's importer settings:
  sprites, bilinear, no mipmaps, not readable, ASTC 4x4 on Android - and `VoltwrightArtSet.asset`), fresh GUIDs, sprite
  names `voltwright_<clip>_<facing>_<k>`.
- `Tools/ArtReview/ReviewVoltwrightSprites.py`: the review images below, cut from the shipped atlases by their .meta.

**The look** (the sheet's silhouette and palette): lean and quick, leaning forward; curly, voluminous auburn hair tied up
in a puff with a copper band, ringlets beside the face; round goggles with copper rims and cyan lenses over the eyes (a
dark pupil behind each glass); graphite work clothes - a shirt with the sleeves rolled to the elbows, a kerchief,
baggy trousers with knee pads and a thigh pocket tucked into heavy boots with copper toe caps; a long copper-leather
(#B96C47) vest, a standing collar and shoulder pads, its skirt cut into pointed tails (short at the front edges, long at
the sides and the back slit); a belt, a tool belt slung lower with four pouches (a cyan vial, tool handles); the pack's
straps over the shoulders with a chest strap; a long steel wrench in the right hand. On the back: a leather pack, the
big copper coil on its left round a cyan (#54C9CF) core that shows between the turns, its lead curling up to the
terminal Pip sits on; on the pack's top right the stubby iron mortar with copper bands, its bore glowing molten
orange. **Pip**: a little ball of cyan light with two dot eyes and five short sparks, bobbing over the coil's tip,
always facing the camera.

One reading of the sheet: the sheet's three views disagree on which side the coil and the barrel sit; the build follows
the rear view (the coil on Tess's left, the barrel on the right of the pack's top, so the mortar fires over the right
shoulder, the wrench side) and docs/44's "a giant copper coil on one shoulder".

**Clips** (`RenderedMotion` order):

| Clip | Frames | Timing | What it shows |
|---|---|---|---|
| idle | 8 | 5 a second, loops | breath, the head cocked, the puff stirring, the coil's hum (its glow swells and eases), Pip bobbing and wobbling |
| walk | 8 | by distance: 1.2 floor units a cycle of two steps | a quick light run leaning forward, each foot planted 42 % of the cycle at the floor's speed, the vest's tails kicking and trailing, the wrench trailing back, the puff bouncing, Pip riding a beat late |
| walk strike | 8 | by distance, while a strike lasts | the run's legs under the shot: the barrel tipped to fire, the big flash, the wrench pointing ahead |
| strike | 5 | 20 a second (RenderedCharacterFrames.StrikeSeconds caps the Mortar's 1.8 s at 0.25 s) | the Magma Mortar fires over the right shoulder: the shot (the barrel tipped to a high forward lob, the big flash and the molten shell leaving, the body kicked down, the wrench hand pointing at the target, the free hand gripping the strap, Pip jolted up), the recoil (the barrel slid back, a small flash, the first smoke), the smoke rising as the barrel swings back, the settle |
| cast (Overclock) | 5 | 14 a second: 0.36 s (Ilya's cast timing) | the wind-up (knees bent, the wrench drawn back, the coil brightening), the thrust (the wrench up and forward, the coil flaring, arcs round it and to Pip and the mortar, Pip puffed up), a held peak with other arcs, the come-down, the recovery |
| hit | 3 | 20 a second, standing idle only | the flinch, the tails whipping a beat late, the coil flickering, Pip jumping |
| death | 5 | 9 a second, holds the last frame | "Grounding! I said grounding!": a jolt back with a short circuit off the coil, the knees go, Tess folds onto its hands with the wrench laid on the floor, the coil's light dies and Pip dims and sinks |

42 frames a facing, 336 in all, as Nix's and Ilya's; the set draws no optional Dash motion. The cast is an Overclock pose
because docs/44 lists Overclock among Tess's skills; no Voltwright skill exists in the game yet, so the clip's 0.36 s is
not tied to one (the lead may retime `VoltwrightArtSet`'s Cast once the skill exists).

**Atlases and memory.** `CHR_Voltwright_0.png`: one page, 1728 x 2048, 3,538,944 texels at 95 % fill. As ASTC 4x4
(the Android override, size limit 2048): **3.38 MB** - Nix's 336 frames take 2.80 MB, Ilya's 4.20 MB, the Vanguard's
368 take 5.75 MB. Tess's frames are about 9 texels taller than Nix's (Pip's sparks and the hair's puff over the head)
and 7 wider (the coil out past the left shoulder, so it shows from the front as on the sheet; the wrench; the shot's
flash): 0.58 MB over Nix's, the cost of the pack's silhouette. The page is already at the 2048 limit, so any growth
becomes a second page (`VoltwrightArtSetTests` pins 3.7 MB). One texture loads with the set. Tess stands about 130
texels above its pivot to the top of the puff seen from the south and 135 to Pip's sparks (162 pixels on the S23, at 120
a unit), against Nix's 122.

**Review images** (untracked, never committed: `E:\MobileGame\ArtDirection\2026-12-06\voltwright-blender-01\`, with
the .blend `tess-coil.blend`, frames.json and a README): `sheet-idle.png`, `sheet-walk.png`, `sheet-walk-strike.png`,
`sheet-strike.png`, `sheet-cast.png`, `sheet-hit.png`, `sheet-death.png` (every frame in all eight facings);
`lineup.png` (the Vanguard, Ilya, Nix and Tess at one scale from their atlases, five facings); `phone-stone.png` and
`phone-lava.png` (the S23's scale, then Tess at about 80 pixels tall, on the Foundry's stone and on molten orange);
`gif-<clip>-south.gif` and `gif-<clip>-south-east.gif` for walk, walk-strike, strike, cast and idle; `portrait.png`
(the south idle frame at 1x, 2x and 4x); `design-vs-render.png` (the sheet's three views beside the model's).

**The portrait** is made as Nix's, Ilya's and the Vanguard's are: the south idle frame itself, `voltwright_idle_south_0`
(64 x 143 texels). The HeroDefinition that wears the set names it as `_portrait` by its atlas's GUID; the packer
then keeps that frame on that atlas on every repack.

**For the lead in Unity** (no Unity in the worktree):
- EditMode: `VoltwrightArtSetTests` (new: the set complete in eight facings, 336 frames named by the packer, the stride,
  cut at 100 texels a unit with the feet on the pivot, the atlases' import settings and the budget, the portrait's
  frame, the Overclock's timing and no Dash):

      pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "Cryptforge.Tests.VoltwrightArtSetTests;Cryptforge.Tests.RiftbladeArtSetTests;Cryptforge.Tests.RenderedCharacterArtTests"

- The first import: Unity imports the folder, one atlas and the set; nothing else re-imports. `git ls-files -z '*.meta'
  | xargs -0 grep -h '^guid:' | sort | uniq -d` prints nothing.
- Wiring (a later step, not done here): a `HeroDefinition` with `_renderedArt` = `VoltwrightArtSet` and `_portrait` =
  `voltwright_idle_south_0`; then a `voltwright` setup in `Tools/ArtReview/HeroMotionCapture.cs` (it needs the hero on the
  roster, so none was added here) to capture the stance, the run, the shot on the run and the Overclock in the
  Foundry beside Nix and Ilya.
- What to look at in the game: the hit flash over the new frames; the halos (Pip's cyan, the muzzle's orange) over the
  Foundry's lighting and against the Magma Mortar's own shell and blast effects (`EffectArt`), which should start where
  the sprite's flash is (above the right shoulder) - the sprite has no shell in flight beyond the mouth; the sorting of
  the tall pack and Pip against the Foundry's props; the shot's 0.25 s against the Mortar's 1.8 s rhythm (the stance
  holds between shots); and on the phone, the ASTC banding in the coil's cyan core and the copper vest's soft steps.

**Open in the look** (the README lists each with the image that shows it): copper on lava - the vest and the auburn
hair sit close to molten orange, so on lava the figure is carried by the outline, the graphite and Pip's cyan, and the
muzzle's orange flash is weak (`phone-lava.png`); facing west, north-west and south-west the shot's flash is mostly
behind the head, the barrel being on the right of the pack (`sheet-strike.png`); facing south and south-east the
Overclock's raised wrench is foreshortened and crosses the face on the peak frames (`sheet-cast.png`); the hair reads as
a mass of round curls, rounder than the sheet's loose ones, and the head a little bigger than Nix's (`lineup.png`,
`design-vs-render.png`); Pip is about 9 texels across with its halo, a cyan spark whose eyes read only from 2x up
(`phone-stone.png`, `portrait.png`); the pupils behind the goggles can read owl-like (`portrait.png`); the vest's copper,
the brief's #B96C47 as its mid step, is lighter and more orange than the sheet's rusted copper (`design-vs-render.png`);
pooling in the death, the vest's tails splay into spikes from the north and the east (`sheet-death.png`).

**Checked here.** `UnityCompileCheck`: 0 errors, 0 warnings (with `VoltwrightArtSetTests`). CombatChecks: 1,476
passed, none failed (the art is not compiled into the simulation). `git ls-files -z '*.meta' | xargs -0 grep -h
'^guid:' | sort | uniq -d` prints nothing with the new metas staged.

## Beaconkeeper

Sable Quill, the Beaconkeeper (new; the brief's section 3), whose weapon is the Forge Bow: a direct hit at 5 units,
every 4th shot a crit, one shot every 1.2 s. The sheet: `ArtDirection/2026-12-06/three-heroes-01/03-sable-quill.png`
(front and rear three-quarter, side, the feather close-up).

**The route.**
- `Tools/ArtReview/BuildBlenderBeaconkeeper.py` (Blender 4.5, headless, 15 to 20 minutes on this machine's CPU):
  lofted and deformed geometry, weights computed from the geometry, the family's toon node group (painted value steps,
  a brush drift, baked contact occlusion, the cool rim and the foundry's warm rim and bounce), an inverted-hull contour,
  a rig with two-bone IK on both arms and legs plus the skirt's four panels, the sash's tails, the braid, the hip
  lantern and the bow's two limbs (they flex as the string is drawn), and every clip an action in the .blend. The
  string, the nocked arrow and the ember burst are rebuilt for each frame from the solved pose: the string runs from
  nock to nock, through the left fist when drawn. Camera, light, scale and pivot are the family's, unchanged:
  orthographic, north and 30 degrees down, the key on the screen's upper left in every facing, 100 texels a world unit,
  the floor origin on texel (110, 45); the canvas is 2.2 x 2.7 units (Nix's 2.5 and 0.2 more, for the bow raised
  overhead in the cast; the packer trims every frame). The west three facings are rendered, never mirrored, so the bow
  stays in the right hand, the quiver's mouth over the left shoulder and the braid on the right. `--literal` and
  `--lighter-black` render the two comparison palettes of "Readability" below.
- `Tools/ArtReview/PackBeaconkeeperSprites.py`: Nix's packer (a 4x box filter in linear light, a one-texel outline
  #140F1E, each frame trimmed, MaxRects over three page shapes, the last page repacked small, pages cut to whole ASTC
  blocks), with one change: it ranks layouts by the fewest pages, then the fewest texels (Nix's ranks texels first;
  here four 1024-wide pages would have saved 2 % of the texels for four textures). Writes
  `Assets/_Project/Art/Characters/Beaconkeeper/` - one page, `CHR_Beaconkeeper_0.png`, with Nix's importer settings
  (sprites, bilinear, no mipmaps, not readable, ASTC 4x4 on Android, its size limit 2048) and
  `BeaconkeeperArtSet.asset` - new GUIDs, sprite names `beaconkeeper_<clip>_<facing>_<k>`. It refuses a comparison or
  `--preview` render.
- `Tools/ArtReview/ReviewBeaconkeeperSprites.py`: the review images below, cut from the shipped atlas by its .meta.

**The look** (the sheet's silhouette and palette). Tall, lean and very upright, calm and watchful. A hood shaped like a
lantern cowl: a bell flared over the shoulders that narrows to a point crowned by a small iron lantern - six glowing
panes, a pointed roof, a hanging ring - its opening rimmed and lined in ochre; the hood's shadow covers the upper face
(the eyes are not drawn; the nose, mouth and chin are lit). A long dark braid from behind the right ear over the right
shoulder, tied in ochre; a pale quill behind the left ear; a soot cowl at the throat. A layered soot-black (#1F1D24)
coat: a ragged shoulder capelet piped and lined in ochre; a long skirt open at the front, its hem cut into points and
piped in ochre, with ochre under-panels whose points show between the black ones; an ochre front panel at the left of
the opening carrying the beacon tower and its flame; a sea-green (#3E8F8A) sash knotted at the left hip, its two tails
hanging; a belt, a slanting hip belt, the quiver's strap across the chest, bronze buckles; buckled bracers; tall
buckled boots to just under the knee. The Forge Bow: forge-blackened iron, 1.45 units along its limbs - longer than
Sable is tall (1.43 to the lantern's ring); held at rest its tip stands about 1.52 units up - asymmetric (the grip
below the middle), its limbs knuckled, iron spurs on its back, recurved barbed tips, the grip bound in leather; its
string a thin glowing ember line. A bronze quiver on the back, seven arrows with sea-green fletching fanned over the
left shoulder. A small lantern hanging at the right hip. Sable holds the bow in the right hand and draws with the left
(the sheet's bow hand; the arrows over the left shoulder fit it).

Departures from the sheet (`design-vs-render.png`): the face is the family's toon face under a painted hood shadow, not
the sheet's painted face; the names on the feathers are below a texel and are not modelled; the sheet's many small
straps are reduced to the belt, the hip belt and the quiver's strap; the bow is a knuckled, spurred stave, not the
sheet's broad bladed limbs (at 100 texels a unit a blade 0.05 wide is five texels and reads as a stave anyway); the
sash's tails are shorter; the ochre and the sea-green are a step brighter (below).

**Clips** (`RenderedMotion` order):

| Clip | Frames | Timing | What it shows |
|---|---|---|---|
| idle | 8 | 5 a second, loops | breath; the bow upright at the front right; the skirt, the sash's tails, the braid and the hip lantern stirring; the lanterns and the string breathing |
| walk | 8 | by distance: 1.35 floor units a cycle of two steps | a long, upright stride (each foot planted 42 % of the cycle at the floor's speed), the bow carried upright, the skirt's front kicking, its back, the sash and the hip lantern trailing |
| walk strike | 8 | by distance, while a strike lasts | the walk's legs under the loose: side-on, the bow aimed along the travel, the string flashing, an ember burst at the arrow rest |
| strike | 5 | 20 a second: 0.25 s, all of `StrikeSeconds(1.2)` | the Forge Bow's shot, from the moment it fires: the full draw (the arrow nocked, its head an ember, the limbs flexed), the loose (the string snaps straight and blazes, an ember burst), the follow-through, the bow lowering, the settle toward the idle |
| cast | 5 | 14 a second: 0.36 s, as Ilya's and the Vanguard's | the bow raised skyward as a beacon is lit: swung up, raised overhead beside the hood, the string struck, the string blazing from tip to tip with a flare at the upper tip and the hood's lantern flaring, held, lowered |
| hit | 3 | 20 a second, standing idle only | the flinch: the hood turned from the blow, the bow jolted out, the cloth whipping a beat late |
| death | 5 | 9 a second, holds the last frame | a stagger, the knees go, Sable kneels with the bow planted upright before it and slumps against it, the hood bowed; the hood's lantern, the hip lantern and the string go dark |

42 frames a facing, 336 in all, as Ilya's and Nix's; no optional Dash motion. The strike starts at the full draw because
the drawing starts a strike when the shot fires (`AttackController.Attacked`), as the family's strikes start at their
contact; the game's tracer is the arrow in flight. Sable's skills are not designed yet: the cast is a gesture any
skill 1 can use (`AbilityController.Used` plays the Cast clip).

**Readability on the Foundry's dark stone.** Sable is mostly black and the floor is a dark violet stone (its median
about #403E49 in the in-game capture, its darkest twentieth #242123 or below). Measured, not guessed: `readability-stone.png`
places five frames (idle south, south-east and north-east, walk, strike) over the stone in many positions, at the S23's
120 pixels a unit and at Nix's 80-pixel check's, and counts the figure's texels whose CIELAB colour difference from the
stone right behind is under 10 (they melt into it) and over 30 (they stand out):

| At the S23's scale (at the 80-pixel check's) | Melt | Stand out |
|---|---|---|
| the sheet's flat values: soot #1F1D24, ochre #C9963A, sea-green #3E8F8A, narrow ochre piping, the family's rim (`--literal`) | 20.5 % (21.1 %) | 17.1 % (16.4 %) |
| a lighter black - its mid #2D2A35, its lit step #4E4959 - all else as shipped (`--lighter-black`, rejected) | 30.4 % (30.8 %) | 19.6 % (19.1 %) |
| as shipped | 20.4 % (21.3 %) | 19.8 % (19.4 %) |

The first idea, a slightly lighter black, was built and rejected on this measure: the stone is mid-dark, so a lighter
black lands on the stone's own values and half again as many texels melt. The black stays the sheet's #1F1D24, so the
figure reads as a dark silhouette against the floor's mid tones, and the read comes from what sits on it: a strong cool
rim on the black cloth (1.6 against the family's 0.35), which draws a pale line on its upper and left edges where it
crosses the darkest bands; the ochre (mid #DAA748, lit #F6CB70) and the sea-green (mid #50AAA1, lit #86D8CB) a step
brighter than the sheet's; the ochre piping on the capelet's hem and the skirt's points nearly twice as wide as in the literal render;
the ochre rim round the hood's opening; and three small lights - the hood's lantern, the hip lantern and the ember
string. As shipped melts no more than the sheet's values and stands out about a sixth more (17.1 % to 19.8 %);
`phone-stone.png` shows it beside the family at the S23's scale and alone at the 80-pixel check's.

**Atlas budget.** `CHR_Beaconkeeper_0.png`: one page, 1984 x 2048, 4,063,232 texels at 95 % fill. As ASTC 4x4 (the
Android override): **3.88 MB** - Nix's 2.80 MB and 38 % more, under Ilya's 4.20 MB (Ilya's staff, hood tip and the
crucible's halo, three pages) and the Vanguard's 5.75 MB (six pages). RGBA32 would be 15.5 MB. Why more than Nix: the
frames are as wide as Nix's (65.5 texels on average against 65.9) and 38 % taller (175.7 against 127.4), and the mean
frame holds 11,458 texels against 8,324. The height is the design's: the lantern-crowned hood stands 1.43 units (Nix's
hair 1.22), the bow's tip about 1.52 at rest, 1.75 aimed and 2.25 raised in the cast, and every frame keeps them. The
first pack, before trimming, took 3.94 MB on two pages (2048 x 1980 and 468 x 152); holding the bow lower at rest and
on the move, a lower anchor for the shot (at the throat, not the cheek) and a lower raise in the cast saved 2.3 % of
the frame texels, and ranking by pages put the set on one texture. Getting near Nix's 2.80 MB would take a shorter bow
or a smaller Sable, against the brief ("taller than the character"; "tall, lean"). One texture loads with the set.

**Portrait.** As Nix's, Ilya's and the Vanguard's: the south idle frame itself, `beaconkeeper_idle_south_0` (161
texels tall, 154 above the floor; Nix's is 130 and 122). The bow makes the frame taller, so a view that fits it with
`preserveAspect` (HeroChoiceView, MapChoiceView) draws Sable's figure about a fifth smaller than Nix's: `portrait.png`
shows the two in one box. If the owner wants the figures alike there, a portrait cropped below the bow's tip is a
packer change, not a render.

**Review images** (untracked, `ArtDirection/2026-12-06/beaconkeeper-blender-01/`, with the .blend `sable-quill.blend`,
frames.json and a README): `sheet-<clip>.png` for idle, walk, walk-strike, strike, cast, hit and death (every frame in
all eight facings); `lineup.png` (the Vanguard, Ilya, Nix and Sable at one scale, five facings); `phone-stone.png` and
`phone-lava.png` (the S23's scale, then Nix's 80-pixel check's, on the stone and on molten orange);
`readability-stone.png` (the measures above); `gif-<clip>-south.gif` and `gif-<clip>-south-east.gif` (every clip at 2x
the phone's scale on stone); `design-vs-render.png` (the sheet's three views beside the model's); `portrait.png`.

Reproduce:

```powershell
$blender = 'E:/Blender/blender-4.5.9-windows-x64/blender.exe'
$build = 'Tools/ArtReview/BuildBlenderBeaconkeeper.py'
& $blender --background --factory-startup --python $build -- --blend E:/MobileGame/ArtDirection/2026-12-06/beaconkeeper-blender-01/sable-quill.blend
python Tools/ArtReview/PackBeaconkeeperSprites.py --docs E:/MobileGame/ArtDirection/2026-12-06/beaconkeeper-blender-01
# the two comparison palettes, five frames each
foreach ($v in @(@('--literal', 'literal'), @('--lighter-black', 'lighter'))) {
  $o = "TestResults/beaconkeeper-$($v[1])"; $b = "TestResults/$($v[1]).blend"
  & $blender --background --factory-startup --python $build -- $v[0] --preview --facings south,south-east,north-east --clips idle --out $o --blend $b
  & $blender --background --factory-startup --python $build -- $v[0] --preview --frame 2 --facings south-west --clips walk --out $o --blend $b
  & $blender --background --factory-startup --python $build -- $v[0] --preview --facings south-east --clips strike --out $o --blend $b
}
python Tools/ArtReview/ReviewBeaconkeeperSprites.py --out E:/MobileGame/ArtDirection/2026-12-06/beaconkeeper-blender-01 --art-direction E:/MobileGame/ArtDirection --render TestResults/beaconkeeper-render --literal TestResults/beaconkeeper-literal --lighter TestResults/beaconkeeper-lighter
```

The raw 4x frames go to `TestResults/beaconkeeper-render` (ignored). A rebuild writes the same atlas, metas and set;
re-packing keeps every GUID.

**For the lead in Unity** (no Unity in the worktree):
- EditMode: `BeaconkeeperArtSetTests` (new: the set complete in eight facings, 336 frames named by the packer, cut at
  100 texels a unit with the feet on the pivot, the frames' sizes, the atlas's import settings and the budget, the
  strike filling `StrikeSeconds` at the Forge Bow's 1.2 s, the cast's length), beside the family's art-set suites:

      pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "Cryptforge.Tests.BeaconkeeperArtSetTests;Cryptforge.Tests.RiftbladeArtSetTests;Cryptforge.Tests.CinderArcanistArtSetTests;Cryptforge.Tests.VanguardRenderedArtSetTests;Cryptforge.Tests.RenderedCharacterArtTests"

- The first import: Unity imports one atlas, the set and the folder; nothing else re-imports. `git ls-files -z '*.meta' |
  xargs -0 grep -h '^guid:' | sort | uniq -d` prints nothing.
- Wiring (a later step, not done here): the hero's `_renderedArt` = `BeaconkeeperArtSet`, `_portrait` =
  `beaconkeeper_idle_south_0` on `CHR_Beaconkeeper_0.png`; the loadout's renderers stay dark as for every rendered hero
  (the bow is in the render). `Tools/ArtReview/HeroMotionCapture.cs` then needs a setup for the new hero to capture it
  in the Foundry (none is added here: without a HeroDefinition it has nothing to load).
- In the scene and on the phone: the black against the Foundry's lit stone (the measure above is on a capture, not in
  the lit scene); the glowing string and the strike's ember burst against the Forge Bow's own tracer (`EffectArt`, from
  the hero to its target): the burst sits at the arrow rest, where a shot leaves the bow - check that the two read as
  one shot, not two flashes; the strike at the bow's 1.2 s rhythm (0.25 s of shot, 0.95 s of idle or walk between);
  the hit flash over a mostly black figure; the sorting of the tall bow against the Foundry's props (the bow's tip about
  1.52 units up at rest, 2.25 in the cast); the ASTC banding in the lanterns' glow.

**Open in the look** (the review folder's README lists each with the image that shows it): the hood is fuller from
behind than the sheet's and reads as a large black cone there; the bow is a plain stave beside the sheet's bladed
limbs; the face under the hood is the family's toon face with a painted shadow; on lava the ember string and the ochre
sink into the orange; the death kneels against the bow rather than falling, a choice to confirm; the shot toward the
camera (south) is foreshortened, the bow seen edge-on across the face; Sable's portrait is drawn smaller than Nix's.

**Checked here.** `UnityCompileCheck`: 0 errors, 0 warnings. CombatChecks: 1,476 passed, none failed (the art is not
compiled into the simulation). `git ls-files -z '*.meta' | xargs -0 grep -h '^guid:' | sort | uniq -d` prints nothing.
