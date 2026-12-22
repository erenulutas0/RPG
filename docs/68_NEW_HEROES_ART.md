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

### Skill casts (2026-12-22)

Skills 2 and 3 have their own optional clips (RenderedMotion.Skill2 and Skill3; slots as in `Hero_Voltwright.asset`), 6
frames in each of the eight facings at 14 a second, 0.43 s; the damage lands at the press, so frame 0 is already the act.

| Clip | Skill | Pose |
|---|---|---|
| skill2 | Barrage | down on one knee under the pack, the wrench planted as a prop, a hand over the ear; the barrel nearly upright, a flash on each of the first three frames with one, two and three molten shells above it; the smoke, the rise, the settle |
| skill3 | Coil Anchor | a wide squat bent over a small coil on three claws ahead of the feet, the free hand on its cap, the wrench on its head with the bar out to the right; lightning along the floor for four frames; the rise with the coil still standing, the settle without it |

- The three shells and the anchor are in the sprite: the game draws the Barrage's impacts and the anchor's ring, not these.
- `PackVoltwrightSprites.py --add skill2,skill3` packs them alone on `CHR_Voltwright_1.png` (704 x 1716);
  `CHR_Voltwright_0.png` and its .meta are not written. The set: 432 frames, **3.38 -> 4.53 MB** as ASTC 4x4, two
  textures; the test pins 4.95 million bytes. The packer's halo for the anchor fades when the body is in front of it.
- Weak: from the north the anchor is behind the body, only the lightning's ends show; both poses bow the head, so from
  the south the hair hides much of the face; the anchor goes with the figure while the clip plays if Tess is walking,
  and the game shows no coil after it, only the ring.
- Unity has not imported the page or run the tests.

    blender --background --factory-startup --python Tools/ArtReview/BuildBlenderVoltwright.py -- --clips skill2,skill3 --out <render> --blend <file>
    python Tools/ArtReview/PackVoltwrightSprites.py --render <render> --docs <folder> --add skill2,skill3
    python Tools/ArtReview/ReviewRangedSkillPoses.py voltwright --out <folder> --art-direction E:/MobileGame/ArtDirection

Review pictures (untracked): `E:/MobileGame/ArtDirection/2026-12-22/skill-poses/voltwright/`.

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

### Skill casts (2026-12-22)

Skills 2 and 3 have their own optional clips (RenderedMotion.Skill2 and Skill3; slots as in `Hero_Beaconkeeper.asset`), 6
frames in each of the eight facings at 14 a second, 0.43 s; the damage lands at the press, so frame 0 is already the act.

| Clip | Skill | Pose |
|---|---|---|
| skill2 | Piercing Volley | a long lunge, the bow canted 45 degrees and held at the chest, one heavy burning arrow at full draw; loosed, the draw arm flung straight back and one ember streak ahead; held; the rise, the settle |
| skill3 | Scatter Shot | a wide low crouch squared to the crowd, the bow laid flat at the waist, three arrows splayed on the string; loosed, a fan of five ember streaks and the free arm flung out; held; the rise, the settle |

- The strike stands tall with the bow upright; these two are lower, one diagonal and one level, and neither carries the
  bow across the face from the south.
- `PackBeaconkeeperSprites.py --add skill2,skill3` packs them alone on `CHR_Beaconkeeper_1.png` (888 x 1880);
  `CHR_Beaconkeeper_0.png` and its .meta are not written. The set: 432 frames, **3.88 -> 5.47 MB** as ASTC 4x4, two
  textures; the test pins 5.95 million bytes.
- Weak: the Volley's arrow and streak are foreshortened toward the camera (south) and mostly behind the hood from the
  north; from the east and the west the flat bow is foreshortened to a short upright one, and the fan carries the Scatter
  Shot there; from the west the Volley's bow stands upright as the strike's does, and the lunge and the streak tell them
  apart. The skill strikes all round Sable, the pose shoots a fan ahead (the game's ring shows the reach).
- Unity has not imported the page or run the tests.

    blender --background --factory-startup --python Tools/ArtReview/BuildBlenderBeaconkeeper.py -- --clips skill2,skill3 --out <render> --blend <file>
    python Tools/ArtReview/PackBeaconkeeperSprites.py --render <render> --docs <folder> --add skill2,skill3
    python Tools/ArtReview/ReviewRangedSkillPoses.py beaconkeeper --out <folder> --art-direction E:/MobileGame/ArtDirection

Review pictures (untracked): `E:/MobileGame/ArtDirection/2026-12-22/skill-poses/beaconkeeper/`.

## Bastion

Orr Bramm, the Bastion: the Cinder Saw's owner (the brief's section 1, the bible docs/44 section 2.4). The owner approved
the design sheet `ArtDirection/2026-12-06/three-heroes-01/01-orr-bramm.png` (front three-quarter, rear three-quarter,
side, the flower close-up). It is a construct: "it".

**The route.**
- `Tools/ArtReview/BuildBlenderBastion.py` (Blender 4.5, headless, about 20 minutes on this machine's CPU): lofted and
  deformed geometry, weights computed from the geometry, the family's toon node group (painted value steps, a brush
  drift, baked contact occlusion, the cool rim, the foundry's warm rim and bounce), an inverted-hull contour, a rig with
  two-bone IK on both arms and legs, a rigid bell on the chest and the halo on its own bone, every clip an action in the
  .blend. The camera, the key light (the screen's upper left in every facing), the shading, the outline (#140F1E) and
  the floor point are Nix's and Ilya's, unchanged: orthographic, north and 30 degrees down, the rig stretched by
  1/cos 30, the west three facings rendered, never mirrored. The gold patterns (the hem and mid bands, the straps, the
  diamonds, the breastplate's border, the pauldrons' rims, the visor's slots) are painted in the materials from each
  part's own coordinates.
- `Tools/ArtReview/PackBastionSprites.py`: Nix's packer (a 4x box filter in linear light, a one-texel outline, each frame
  trimmed, MaxRects over three page shapes, the last page repacked small, pages cut to whole ASTC blocks), plus a soft
  bloom round the halo's ember edges and the pale-blue lights, added in light after the outline (as Ilya's crucible
  halo), found by their own colours. Writes `Assets/_Project/Art/Characters/Bastion/` (`CHR_Bastion_<n>.png` with
  .meta - Nix's importer settings: sprites, bilinear, no mipmaps, not readable, ASTC 4x4 on Android - and
  `BastionArtSet.asset`), fresh GUIDs, sprite names `bastion_<clip>_<facing>_<k>`.
- `Tools/ArtReview/ReviewBastionSprites.py`: the review images below, cut from the shipped atlases by their .meta.

**The look** (the sheet's silhouette and palette): a huge bell-shaped torso of purple iron (the brief's #393345 as its
shadow step, its mid lifted a step to #54476A so its planes read on the Foundry's dark violet stone, as Nix's darks
were) with worn gold (#B88C55) - a gold hem band in relief with eight studs, a mid band, a gold-outlined diamond in each
of the eight panels between them, straps up the front and back, a diamond between the shoulder blades; a pointed
breastplate with a gold border and diamond; one small dried flower (dusty pink petals, a dark rose heart, a stem with
two leaves and a gold clip) pinned at its right; great domed pauldrons with gold rims; short arms in banded upper-arm
plates and big gold-banded bracers with diamonds, gauntlet fists with knuckles and a thumb; short legs in greaves and
heavy boots on thick soles, gold cuffs, strapped and buckled; a small rounded helmet sunk in a high gorget, the slotted
visor lowered, two pale-blue (#A4DCE1) eyes glowing under it, a brass screw-bolt for each ear. Pale-blue light glows in
the shoulders, elbows, wrists, knees and ankles and in the halo's hubs. The head is carried a little bowed and tilted:
solemn, gentle, a little sad.

**The halo** (the Cinder Saw): an arc of rusty iron saw teeth, 18 to the circle (about 13 on the arc), hooked and leaning
clockwise as on the sheet, glowing ember-orange along their edges and points, on a plate over an inner rail of worn
gold (three inward spikes, brackets across the gap), round behind the head from a hub at each side of the upper back.
The sheet draws the arc open below the hubs (its rear view shows no ring across the back), so it cannot turn as a
rigid wheel.

**The halo's spin: baked into the clips.** The toothed band runs round its arc like a chain on a bar: out of one hub,
over the head, into the other, the teeth sinking into the plate as they reach a hub; the plate, the rail and the hubs
stay put. The teeth are one strip rebuilt every frame at its phase, running clockwise as seen from the front. Every
looped clip advances a whole number of teeth over its loop (idle two, a slow 25 degrees a second; the walk two a
stride; the walk strike three), so loops close exactly, and no step passes half a tooth, so the eye never reads the run
backwards. In the strike the teeth whirl (0.4 of a tooth a frame) with a translucent ember smear behind every point and
the edges flaring yellow-white; Groundbreak flares hardest at its impact; the death winds the saw down and cools it to
dark iron. A separate, continuously turning layer was weighed and left: the arc sits between the body and its
shoulders (behind the head from the south, in front of the back from the north), so a separate sprite would need a
mask per frame and new drawing code in `RenderedCharacterAnimator`, which this step does not touch. The game's own
Cinder Saw effect (`CombatEffectsView`: a blade circling the hero, the aura's edge ring) already shows the 2.0-unit aura
turning round the hero in battle; whether the Bastion keeps that circling blade beside its own halo is the wiring
step's choice.

The halo is cheated toward the camera (`HALO_CHEAT`): where the facing would turn its ring edge-on (east and west, a
vertical sliver behind the head) it yaws a quarter of the way back toward the camera (about 22 degrees; the diagonals
about 11, south and north none), so it reads as a ring from every side.

**Scale.** The giant of the roster: the model is drawn 1.05 times its design size, so the helmet stands about 1.63 units
(1.3 times the Vanguard's helm, 1.24) and the halo's teeth 2.06 units above the floor (1.66 times the Vanguard;
the top of its sprite); the bell's hem is 1.18 units across and the fists 1.44 (about twice the Vanguard's body). At the
S23's 120 pixels a unit that is about 247 pixels to the halo's top, Nix 145. The canvas is 2.625 x 2.64 units with
the floor origin centred 0.45 units above its bottom edge. `lineup.png` and `phone-stone.png` show it beside the others.

**Texels: 64 a unit, not 100.** At the family's 100 texels a unit its 336 frames would take 9.45 MB as ASTC 4x4,
3.4 times Nix's 2.80 MB: its frames are that much bigger (about 1.5 x 2.3 units against Nix's 0.7 x 1.3). So the Bastion
renders at 64 texels a unit and its sprites import at 64 pixels a unit; they draw at the same world size (nothing in the
drawing code assumes 100, and the pivot stays on a texel corner: texel (84, 29) of a 168 x 169 canvas). The cost is
sharpness: at the phone's 120 pixels a unit its frames are magnified 1.9 times instead of the family's 1.2. One frame
rendered at 100, 75 and 64 texels and set side by side on the Foundry's stone at the phone's size read alike at 1x; at
2x, 64 is a touch softer in the visor's slots and the bracers' diamonds. 75 texels would have cost 5.26 MB.

**Clips** (`RenderedMotion` order; timings as Ilya's and Nix's sets but the cast):

| Clip | Frames | Timing | What it shows |
|---|---|---|---|
| idle | 8 | 5 a second, loops | the bell breathing, the head nodding, the halo floating a beat behind and rolling, its teeth creeping round (two a loop), the joints' light breathing, one slow blink |
| walk | 8 | by distance: 1.35 floor units a cycle of two steps | a heavy walk, never a run: each boot planted flat half the cycle (one lands as the other lifts, no flight) sliding back at the floor's speed, lifted low and put down flat; the hips waddle (turning the stepping side forward, rolling over the planted foot) and sink as the feet spread, the bell turning and rolling less, a beat late; the fists swing heavily, the halo bobs after the body |
| walk strike | 8 | by distance, while a strike lasts | the walk's legs under the strike's brace: fists raised a little, the halo whirling hot (three teeth a stride) |
| strike | 5 | 20 a second; the Cinder Saw's 0.2 s interval plays it over 0.13 s | the grind: the body braces, sinks and shudders, the halo does the work - the teeth whirl with ember smears, the edges flare white-hot; its last frame is nearly the stance, so the idle shown between strikes in a crowd does not jump |
| cast (Groundbreak; `Skill2` since 2026-12-22) | 5 | 14 a second: 0.36 s | the bible's Groundbreak: its arms are too short to reach the floor, so it drops its whole weight - both fists raised before the face, then the bell slammed down onto the floor, the legs folding under it and the fists driven down at its sides, the halo flaring white and whirling; the shock held; the rise |
| hit | 3 | 20 a second, standing idle only | the bell rocks back, the head jolts, the fists fly up and out, the halo jumps, the joints flicker |
| death | 5 | 9 a second, holds the last frame | "The wall... is tired.": a stagger back, then it sits down - the bell settles onto the floor on its back hem, leaning back so the front lifts and the boots slide out under it, the fists come to rest on the floor at its sides, the head bows, the saw winds down and cools to iron and its lights go out |

| guard (Molten Guard, the `Cast` motion since 2026-12-22) | 5 | 12.5 a second: 0.4 s | the wall closes: the boots planted wide, the pauldrons rolled forward, both gauntlets clashed knuckle to knuckle before the chest, the halo tipped forward over the bowed head, every gold band heated to ember; held; opened again |
| skill3 (Halo Cast, `Skill3`, 2026-12-22) | 6 | 13 a second: 0.46 s | a discus throw, its only lopsided pose: the right fist flung out along the heading, the left swept back, the bell wrung round. The halo is off its back for the first four frames (0.31 s): the two hubs flare at the ends of their struts with nothing between them (the effect draws the flying halo); on the fifth it snaps back, whirling and hot |

42 frames a facing, 336 in all, as Nix's and Ilya's; 53 and 424 with the two poses of 2026-12-22. Root in place throughout (the game moves the hero). The walk's
cadence is the roster's slowest (the Vanguard's stride is 1.0, Ilya's 1.2, Nix's 1.25): its short legs reach 1.35 a
cycle only by sinking and waddling, so the heaviness is carried by the sink, the roll, the flat stomp and the lag of the
bell, the fists and the halo rather than by a slower step.

**Atlas budget.** `CHR_Bastion_0.png` 2040 x 1024, `_1` 2028 x 920 and `_2` 868 x 120: 4,058,880 texels at 96 % fill
(3,907,700 inside the frames' cells). As ASTC 4x4 (8 bits a texel, the Android override in each .meta, size limits 2048,
2048 and 1024): **3.87 MB**, against Nix's 2.80 MB (one page), Ilya's 4.20 (three) and the Vanguard's 5.75 (six); RGBA32
would be 15.5 MB. The excess over Nix's, 1.07 MB, is the giant's size: its frames hold 3.4 times Nix's texels at one
density (9.45 MB at 100 texels a unit), and 64 texels a unit bring that to 1.4 times, inside the range the roster
already ships for one hero. Three textures load with the set. Unreferenced, it enters no build until a hero names it;
from then every build carries it (about its compressed size in the APK).

**The skills' poses (2026-12-22).** The hero's slots are Molten Guard (1), Groundbreak (2) and Halo Cast (3). The Cast
motion now shows Molten Guard's new clip (sprites `bastion_guard_*`); the slam shipped as the Cast clip is `Skill2`, on the
same sprites (`bastion_cast_*`: names, ids and pixels unchanged); `Skill3` is new (`bastion_skill3_*`). The 88 new frames
lie on a page of their own, `CHR_Bastion_3.png` 1836 x 644; the first three pages and their metas are byte for byte what
they were. 5,241,264 texels, **5.00 MB** as ASTC 4x4 (3.87 before), four textures. `BuildBlenderBastion.py --clips
guard,skill3` renders the new clips alone and `PackBastionSprites.py` adds them to the shipped pages; review pictures by
`Tools/ArtReview/ReviewBastionNixSkills.py` in `ArtDirection/2026-12-22/skill-poses/bastion/` (untracked).

**Portrait.** As Nix's and Ilya's: the south idle frame itself, `bastion_idle_south_0` (on `CHR_Bastion_0`;
the packer keeps a referenced frame on its texture when re-packed). `portrait.png` shows it in the chooser's box beside
Ilya's and Nix's.

**Review images** (untracked, `ArtDirection/2026-12-06/bastion-blender-01/`, with the .blend `orr-bramm.blend`,
`frames.json` and a README): `sheet-idle.png`, `sheet-walk.png`, `sheet-walk-strike.png`, `sheet-strike.png`,
`sheet-groundbreak.png`, `sheet-hit.png`, `sheet-death.png` (every frame in all eight facings); `lineup.png` (the
Vanguard, Ilya, Nix and the Bastion at one scale, five facings); `phone-stone.png` and `phone-lava.png` (the S23's scale,
then where Nix stands 80 pixels tall, on the Foundry's stone and on molten orange); `gif-<clip>-south.gif` and
`gif-<clip>-south-east.gif` for every clip (the strike also at the Cinder Saw's rhythm in a crowd); `portrait.png`;
`design-vs-render.png` (the sheet's three views beside the model's, and the flower).

**Reproduce:**

    & 'E:/Blender/blender-4.5.9-windows-x64/blender.exe' --background --factory-startup --python Tools/ArtReview/BuildBlenderBastion.py -- --blend ArtDirection/2026-12-06/bastion-blender-01/orr-bramm.blend
    python Tools/ArtReview/PackBastionSprites.py --docs ArtDirection/2026-12-06/bastion-blender-01
    python Tools/ArtReview/ReviewBastionSprites.py --out ArtDirection/2026-12-06/bastion-blender-01 --render TestResults/bastion-render

The raw 4x frames go to `TestResults/bastion-render` (ignored). The packer reads only pixels, so a rebuild writes the same
atlases, metas and set; re-packing keeps every GUID.

**For the lead in Unity** (no Unity in the worktree):
- EditMode: `BastionArtSetTests` (new: the set complete in eight facings, 336 frames named by the packer, cut at 64
  texels a unit with the feet on the pivot, the atlases' import settings and the budget, the giant taller than the
  Vanguard, Groundbreak's Cast timing):

      pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "Cryptforge.Tests.BastionArtSetTests;Cryptforge.Tests.RiftbladeArtSetTests;Cryptforge.Tests.CinderArcanistArtSetTests;Cryptforge.Tests.VanguardRenderedArtSetTests;Cryptforge.Tests.RenderedCharacterArtTests"

- The first import: Unity imports the atlases, the set and the folder; nothing else re-imports. `git ls-files -z '*.meta'
  | xargs -0 grep -h '^guid:' | sort | uniq -d` prints nothing. Unreferenced, nothing here enters a build yet.
- When the hero is wired: its `_renderedArt` = `BastionArtSet`, its `_portrait` = `bastion_idle_south_0`; a
  `HeroMotionCapture` setup for it (none added here: the capture needs a hero id); the hero's tests (the portrait, the
  set worn by it alone, the skill that raises `AbilityController.Used` playing Groundbreak).
- In the scene: the 64-texel sprites at the hero's scale beside the 100-texel family (they should match the line-up);
  the hero's contact shadow and selection ring (sized for the family, likely too small under the bell); the giant's top
  against the HUD at the top of the view; the hit flash over the frames; sorting against the Foundry's props (2.1 units
  tall); the Cinder Saw's circling blade and edge ring beside the halo (keep, shrink or hide for the Bastion); the
  strike's flare and whirl flickering at the Saw's 0.2 s rhythm in a crowd (busy or alive); the cast's slam against
  whatever effect the skill gets.
- The phone: the purple bell on the dark violet stone (the gold and the outline carry it), the ember halo on lava, the
  eyes and the flower at the phone's size, ASTC banding in the bloom.

**Checked here.** `UnityCompileCheck`: 0 errors, 0 warnings (with `BastionArtSetTests`). CombatChecks: 1,476 passed,
none failed (the art is not compiled into the simulation). `git ls-files -z '*.meta' | xargs -0 grep -h '^guid:' | sort
| uniq -d` prints nothing. No shared scene code, hero list, `HeroDefinition` or capture tool was changed. The Unity
suites were not run (no Unity here).

**Open in the look** (the README lists each with the image that shows it): the strike's flare and whirl pulse five
times a second in a crowd (0.13 s hot, 0.07 s cool); the ember edges vanish on molten orange, where the dark teeth and
the outline carry the halo; the purple iron sits close in hue to the Foundry's violet stone (the gold and the outline
separate it) and reads lighter and cleaner than the sheet's rusted, pitted paint; 64 texels a unit are a touch softer
than the family at the phone's size; the face is the family's simple toon face (two pale eyes under the visor, the
sadness carried by the bowed head); the halo's camera cheat makes it swing about 11 degrees between facings; the walk's
cadence is only a little slower than Nix's (5.2 steps a second at the Foundry's pace), its weight carried by the sink
and the waddle; Groundbreak's raise lasts one frame (0.07 s); the flower is a pale dot of five or six pixels on the
phone; the halo's top stands about 250 pixels tall on the S23 and may crowd the top of the view.
