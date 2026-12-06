# 68. The new heroes' art

The three heroes of `docs/research/2026-12-06_yeni_karakterler_chatgpt_TR.md` (the Cinder Saw's, the Magma Mortar's and
the Forge Bow's owners), built on the one-model Blender route Ilya, the Vanguard and Nix use (docs/45 section 8, docs/46
"Nix's art"): one procedural model per hero, rendered to sprites in eight facings, packed into atlases with a
`RenderedCharacterArtSet`. Each section is one hero's art, self-contained; none of them is wired into a `HeroDefinition`
or a hero list here (a later step does that).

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
| cast (Groundbreak) | 5 | 14 a second: 0.36 s | the bible's Groundbreak: its arms are too short to reach the floor, so it drops its whole weight - both fists raised before the face, then the bell slammed down onto the floor, the legs folding under it and the fists driven down at its sides, the halo flaring white and whirling; the shock held; the rise |
| hit | 3 | 20 a second, standing idle only | the bell rocks back, the head jolts, the fists fly up and out, the halo jumps, the joints flicker |
| death | 5 | 9 a second, holds the last frame | "The wall... is tired.": a stagger back, then it sits down - the bell settles onto the floor on its back hem, leaning back so the front lifts and the boots slide out under it, the fists come to rest on the floor at its sides, the head bows, the saw winds down and cools to iron and its lights go out |

42 frames a facing, 336 in all, as Nix's and Ilya's. Root in place throughout (the game moves the hero). The walk's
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
