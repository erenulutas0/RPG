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
