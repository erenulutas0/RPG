"""Orr Bramm, the Bastion (docs/68 "Bastion"; the brief docs/research/2026-12-06_yeni_karakterler_chatgpt_TR.md section 1,
the bible docs/44 section 2.4): a reproducible stylised construct, rig, animation and sprite render, on the one-model
route Ilya (BuildBlenderArcanist.py), the Vanguard (BuildBlenderVanguard.py) and Nix (BuildBlenderRiftblade.py) use.

Run with Blender 4.5 LTS, headless (15 to 25 minutes on this machine's CPU):

    blender --background --factory-startup --python Tools/ArtReview/BuildBlenderBastion.py -- [options]

Options after the "--":
    --out DIR        raw frames and frames.json (default TestResults/bastion-render, git-ignored)
    --blend PATH     the saved scene (default ArtDirection/2026-12-06/bastion-blender-01/orr-bramm.blend)
    --facings LIST   a comma-separated subset of south,south-east,east,north-east,north,north-west,west,south-west
    --clips LIST     a comma-separated subset of idle,walk,walk-strike,strike,cast,hit,death,guard,skill3
    --samples N      Cycles samples per render pixel (default 10)
    --ppu N          texels a world unit (default 64; see "Scale and texels" below)
    --preview        only the first frame of each clip (--frame N: that frame instead)
    --no-render      build and save the .blend, render nothing

Who it is: the owner's approved design sheet (ArtDirection/2026-12-06/three-heroes-01/01-orr-bramm.png). A half-living
guardian construct, "it": a huge bell-shaped armoured torso of purple iron (#393345) with worn gold trim (#B88C55) -
a gold hem band with studs, a mid band, gold-outlined diamonds in the eight panels between them, straps up the front
and the back and a diamond between the shoulder blades; a pointed breastplate over the chest with one small dried
flower pinned at its right; great domed pauldrons; short arms ending in big bracers and gauntlet fists; short powerful
legs in greaves and heavy boots; a small rounded helmet sunk in a high gorget, its slotted visor lowered over two
pale-blue (#A4DCE1) glowing eyes, a brass screw-bolt for each ear. Pale-blue light glows in every joint (shoulders,
elbows, wrists, knees, ankles) and in the halo's two hubs. Solemn, gentle, a little sad: the head is carried a little
bowed and tilted.

Its weapon is its HALO (the Cinder Saw): an arc of jagged iron saw teeth glowing ember-orange at their edges, round
behind the head from one hub at the upper back to the other, over an inner rail of worn gold. The design sheet draws
the arc open below the hubs (its rear view shows no ring across the back), so the halo cannot turn as a rigid wheel:
its toothed band runs round the arc like a chain on a bar - out of one hub, over the head, into the other - while the
plate, the rail and the hubs stay put. The spin is baked into every clip (see "The halo's spin" below).

Scale and texels. Orr Bramm is the giant of the roster: its helmet stands about 1.3 times the Vanguard's helm and its
halo's top about 1.65 times, it is about twice the Vanguard's width (the bell and the fists), and its frames hold about
3.4 times Nix's texels at one density. At the family's 100 texels a world unit its 336 frames would take 9.45 MB as
ASTC 4x4 (Nix's take 2.80 MB), so it renders at PPU (64) texels a unit: the sprites import at 64 pixels a unit and draw
at the same world size, and the atlas comes to 3.87 MB, under Ilya's 4.20. At the phone's 120 pixels a unit the
frames are magnified 1.9 times instead of the family's 1.2; side by side on the Foundry's stone at the phone's size,
100, 75 and 64 texels read alike, 64 a touch softer in the visor's slots at 2x. The camera, the light, the toon shading,
the outline and the floor point are
the family's, unchanged: orthographic, looking north and down 30 degrees (the game's 2:1 floor), the rig stretched by
1/cos(30), eight facings by turning the rig with the camera and the key fixed (the light on the screen's upper left,
nothing mirrored), the floor origin on the same texel corner in every frame.

The halo's spin. The teeth are one strip of 18 teeth (a 20-degree pitch, about 13 on the arc at a time) rebuilt every
frame at its phase; near each hub the teeth sink into the plate, so they leave one hub and enter the other. The band
runs clockwise as seen from the front (the teeth's hooked points lead). Each clip advances the phase by a whole number
of teeth over its loop, so the looped clips close exactly; a step never passes half a tooth, so the eye never reads the
run backwards. Idle turns two teeth a loop (slow, 25 degrees a second), the walk two teeth a stride, the strike and the
walk strike whirl (0.4 of a tooth a frame) with an ember smear trailing every point and the edges flaring, the
Groundbreak cast flares hardest at its impact, the death winds the saw down and lets it cool to iron. A separate,
continuously turning layer was weighed and left: the arc is drawn between the body and its shoulders (behind the head,
in front of the back from the north), so a separate sprite would need a mask per frame and new drawing code; the
game's own Cinder Saw effect (CombatEffectsView: a blade circling the hero and the aura's edge ring) already shows the
2.0-unit aura turning round the hero in battle.

The halo is also cheated toward the camera: in the facings where its ring would turn edge-on (east and west, a
vertical sliver behind the head), it yaws a quarter of the way back toward the camera (HALO_CHEAT), as a painter would
draw it, so it reads as a ring from every side.

Nothing here is generated imagery: the geometry is lofted rings and deformed primitives, the vertex weights are computed
from the geometry, the shading is the family's toon node group fed by authored palettes (the gold patterns are painted
in the materials from each part's coordinates), and every frame is a pose computed by the functions below. One model
renders every frame and every facing, so details cannot drift between frames. The clips are the game's RenderedMotion:
idle 8, walk 8 and walk strike 8 (driven by distance: STRIDE floor units a cycle), strike 5, the cast 5 (Groundbreak,
its skill 2: the whole bell dropped onto the floor), hit 3, death 5 (it sits down and its lights go out), and since
2026-12-22 the other two skills' poses: guard 5 (Molten Guard) and skill3 6 (Halo Cast).
"""
import bpy
import bmesh
import json
import math
import sys
import time
from pathlib import Path
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

ROOT = Path(__file__).resolve().parents[2]
ARGV = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []


def option(name, default=None):
    if name in ARGV:
        i = ARGV.index(name)
        return ARGV[i + 1] if i + 1 < len(ARGV) and not ARGV[i + 1].startswith('--') else True
    return default


# Resolved: Blender reads a relative render path against the .blend's folder, not the working directory.
OUT = Path(option('--out', str(ROOT / 'TestResults/bastion-render'))).resolve()
BLEND = Path(option('--blend', str(ROOT / 'ArtDirection/2026-12-06/bastion-blender-01/orr-bramm.blend'))).resolve()
SAMPLES = int(option('--samples', 10))
PREVIEW = bool(option('--preview', False))
PREVIEW_FRAME = option('--frame')
RENDER = not option('--no-render', False)

# ---- The sprite contract: the family's camera and pivot, at the Bastion's own texel density ----
PPU = int(option('--ppu', 64))
SS = 4
# The canvas: 2.64 x 2.64 world units (the giant and its halo, the Groundbreak's drop and the death's sprawl), the floor
# origin 0.45 units above its bottom edge and centred, both on whole texels so the pivot is a texel corner.
CANVAS_PX = (2 * int(round(1.32 * PPU)), int(round(2.64 * PPU)))
PIVOT = (CANVAS_PX[0] // 2, int(round(0.45 * PPU)))
CANVAS = CANVAS_PX[0] / PPU
CANVAS_HEIGHT = CANVAS_PX[1] / PPU
ELEVATION = math.radians(30)
HEIGHT = 1 / math.cos(ELEVATION)
FACINGS = [('south', 270), ('south-east', 315), ('east', 0), ('north-east', 45), ('north', 90),
           ('north-west', 135), ('west', 180), ('south-west', 225)]
# The walk is driven by distance (RenderedCharacterArtSet.StrideLength): a heavy walk, never a run - each foot is
# planted half the cycle (DUTY 0.5: one lands as the other lifts, no flight) and slides back at the floor's speed, so the
# feet never skate. A cycle of two steps covers STRIDE floor units, as long as its short legs allow (the hips sink and
# the pelvis waddles to reach it), so its cadence is the slowest of the roster's (the Vanguard 1.0, Ilya 1.2, Nix 1.25).
STRIDE = 1.35
DUTY = 0.5
# The model is authored in design units and drawn MODEL_SCALE larger (about the floor origin): its helmet then stands
# 1.63 units (1.3 times the Vanguard's 1.24), the halo's teeth 2.07 on screen, the fists 1.4 across.
MODEL_SCALE = 1.05
CLIPS = {  # frames, frames a second, loops: RenderedMotion's timings (Ilya's art set's)
    'idle': (8, 5.0, True),
    'walk': (8, 0.0, True),          # driven by distance, not time
    'walk-strike': (8, 0.0, True),   # the walk's legs under the strike's brace and the whirling halo
    'strike': (5, 20.0, False),      # the Cinder Saw grinds every 0.2 s: the clip plays over 0.13 s of it
    'cast': (5, 14.0, False),        # Groundbreak: 0.36 s, the impact on its second frame
    'hit': (3, 20.0, False),
    'death': (5, 9.0, False),
    # The skills' poses (2026-12-22). 'cast' above is Groundbreak, skill 2: it keeps its name so its shipped sprites keep
    # theirs; skill 1's own cast is 'guard', Molten Guard; 'skill3' is Halo Cast.
    'guard': (5, 12.5, False),       # 0.4 s
    'skill3': (6, 13.0, False),      # 0.46 s: the halo is off its hubs for the first four frames (0.31 s)
}

wanted_facings = option('--facings')
wanted_clips = option('--clips')
FACING_SET = [f for f in FACINGS if not wanted_facings or f[0] in wanted_facings.split(',')]
CLIP_SET = [c for c in CLIPS if not wanted_clips or c in wanted_clips.split(',')]


def lin(hexstr, alpha=1.0):
    """sRGB hex to the linear RGBA the node inputs take; the Standard view transform writes it back exactly."""
    h = hexstr.lstrip('#')
    out = []
    for i in (0, 2, 4):
        c = int(h[i:i + 2], 16) / 255
        out.append(c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4)
    return (*out, alpha)


def smooth(e0, e1, x):
    t = max(0.0, min(1.0, (x - e0) / (e1 - e0)))
    return t * t * (3 - 2 * t)


def lerp(a, b, t):
    return a + (b - a) * t


def V(x, y, z):
    return Vector((x, y, z))


# ---------------------------------------------------------------------------------------------------------------------
# Scene: BuildBlenderArcanist.py's
# ---------------------------------------------------------------------------------------------------------------------
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.engine = 'CYCLES'
scene.cycles.device = 'CPU'
scene.cycles.samples = SAMPLES
scene.cycles.use_adaptive_sampling = False
scene.cycles.use_denoising = False
scene.cycles.seed = 7
scene.cycles.max_bounces = 1
scene.cycles.diffuse_bounces = 0
scene.cycles.glossy_bounces = 0
scene.cycles.transmission_bounces = 0
scene.cycles.volume_bounces = 0
scene.cycles.transparent_max_bounces = 24
scene.cycles.pixel_filter_type = 'BOX'
scene.cycles.filter_width = 1.0
scene.render.film_transparent = True
scene.render.resolution_x = CANVAS_PX[0] * SS
scene.render.resolution_y = CANVAS_PX[1] * SS
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = 'PNG'
scene.render.image_settings.color_mode = 'RGBA'
scene.render.image_settings.color_depth = '8'
scene.render.image_settings.compression = 15
scene.view_settings.view_transform = 'Standard'
scene.view_settings.look = 'None'
scene.view_settings.exposure = 0
scene.view_settings.gamma = 1
scene.world = bpy.data.worlds.new('No light: the materials shade themselves')
scene.world.use_nodes = True
scene.world.node_tree.nodes['Background'].inputs['Strength'].default_value = 0
bpy.context.preferences.filepaths.save_version = 0
collection = scene.collection

# Screen axes in world space. The camera looks north (+Y) and down 30 degrees.
RIGHT = Vector((1, 0, 0))
UP = Vector((0, math.sin(ELEVATION), math.cos(ELEVATION)))
FORWARD = Vector((0, math.cos(ELEVATION), -math.sin(ELEVATION)))
TOWARD = -FORWARD
KEY = (-0.52 * RIGHT + 0.78 * UP + 0.36 * TOWARD).normalized()
RIM = (-0.65 * RIGHT + 0.55 * UP - 0.52 * TOWARD).normalized()
WARM_RIM = (0.55 * RIGHT - 0.3 * UP - 0.78 * TOWARD).normalized()
HALF = (KEY + TOWARD).normalized()


# ---------------------------------------------------------------------------------------------------------------------
# Shading: the family's toon group (Ilya's, as Nix's: painted value steps, a brush drift, baked contact occlusion, the
# cool rim, the foundry's warm rim and bounce)
# ---------------------------------------------------------------------------------------------------------------------
def build_toon_group():
    ng = bpy.data.node_groups.new('Bastion toon', 'ShaderNodeTree')
    io = ng.interface
    for name, kind, default in [
            ('Light', 'NodeSocketColor', (1, 1, 1, 1)), ('Mid', 'NodeSocketColor', (.5, .5, .5, 1)),
            ('Shadow', 'NodeSocketColor', (.2, .2, .2, 1)), ('Deep', 'NodeSocketColor', (.05, .05, .05, 1)),
            ('Glow', 'NodeSocketColor', (0, 0, 0, 1)), ('Spec', 'NodeSocketFloat', 0.0),
            ('Spec Color', 'NodeSocketColor', (1, 1, 1, 1)), ('Rim', 'NodeSocketFloat', 0.35),
            ('Occlusion', 'NodeSocketFloat', 1.0), ('Band Shift', 'NodeSocketFloat', 0.0),
            ('Glint', 'NodeSocketFloat', 0.0)]:
        socket = io.new_socket(name, in_out='INPUT', socket_type=kind)
        socket.default_value = default
    # A colour, not a shader: materials mix zones as colours and emit once (Ilya's note on Cycles 4.5's Mix Shader).
    io.new_socket('Color', in_out='OUTPUT', socket_type='NodeSocketColor')
    n, l = ng.nodes, ng.links
    gi = n.new('NodeGroupInput')
    go = n.new('NodeGroupOutput')
    geo = n.new('ShaderNodeNewGeometry')

    def vec(v):
        c = n.new('ShaderNodeCombineXYZ')
        c.inputs[0].default_value, c.inputs[1].default_value, c.inputs[2].default_value = v
        return c.outputs[0]

    def math_node(op, a, b=None, c=None):
        m = n.new('ShaderNodeMath')
        m.operation = op
        for i, value in enumerate((a, b, c)):
            if value is None:
                continue
            if isinstance(value, (int, float)):
                m.inputs[i].default_value = value
            else:
                l.new(value, m.inputs[i])
        return m.outputs[0]

    def dot(a, b):
        d = n.new('ShaderNodeVectorMath')
        d.operation = 'DOT_PRODUCT'
        l.new(a, d.inputs[0])
        l.new(b, d.inputs[1])
        return d.outputs['Value']

    def step(value, low, high):
        r = n.new('ShaderNodeMapRange')
        r.interpolation_type = 'SMOOTHSTEP'
        l.new(value, r.inputs['Value'])
        r.inputs['From Min'].default_value = low
        r.inputs['From Max'].default_value = high
        return r.outputs['Result']

    def mix(fac, a, b):
        m = n.new('ShaderNodeMixRGB')
        if isinstance(fac, (int, float)):
            m.inputs['Fac'].default_value = fac
        else:
            l.new(fac, m.inputs['Fac'])
        l.new(a, m.inputs['Color1'])
        l.new(b, m.inputs['Color2'])
        return m.outputs['Color']

    def add_colour(a, b, fac):
        m = n.new('ShaderNodeMixRGB')
        m.blend_type = 'ADD'
        l.new(fac, m.inputs['Fac'])
        l.new(a, m.inputs['Color1'])
        l.new(b, m.inputs['Color2'])
        return m.outputs['Color']

    normal = geo.outputs['Normal']
    half_lambert = math_node('MULTIPLY_ADD', dot(normal, vec(KEY)), 0.5, 0.5)
    lit = math_node('ADD', half_lambert, gi.outputs['Band Shift'])
    first = step(lit, 0.32, 0.56)
    second = step(lit, 0.6, 0.86)
    colour = mix(first, gi.outputs['Shadow'], gi.outputs['Mid'])
    colour = mix(second, colour, gi.outputs['Light'])
    colour = add_colour(colour, gi.outputs['Light'], math_node('MULTIPLY', step(lit, 0.86, 0.98), 0.1))
    coords = n.new('ShaderNodeTexCoord')
    brush = n.new('ShaderNodeTexNoise')
    brush.inputs['Scale'].default_value = 5.0
    brush.inputs['Detail'].default_value = 1.5
    l.new(coords.outputs['Generated'], brush.inputs['Vector'])
    drift = n.new('ShaderNodeCombineColor')
    for channel, spread in enumerate((0.3, 0.3, 0.24)):
        l.new(math_node('MULTIPLY_ADD', brush.outputs['Fac'], spread, 1 - spread / 2), drift.inputs[channel])
    paint = n.new('ShaderNodeMixRGB')
    paint.blend_type = 'MULTIPLY'
    paint.inputs['Fac'].default_value = 1.0
    l.new(colour, paint.inputs['Color1'])
    l.new(drift.outputs[0], paint.inputs['Color2'])
    colour = paint.outputs['Color']
    closed = math_node('SUBTRACT', 1.0, step(gi.outputs['Occlusion'], 0.3, 0.97))
    colour = mix(closed, colour, gi.outputs['Deep'])
    # The foundry's glow from below: surfaces turned down catch a faint ember bounce.
    bounce = math_node('MULTIPLY', math_node('MAXIMUM', dot(normal, vec(Vector((0, 0, -1)))), 0.0), 0.16)
    warm = n.new('ShaderNodeRGB')
    warm.outputs[0].default_value = lin('#FF7A3A')
    colour = add_colour(colour, warm.outputs[0], bounce)
    facing = n.new('ShaderNodeLayerWeight')
    facing.inputs['Blend'].default_value = 0.4
    rim = math_node('MULTIPLY', step(facing.outputs['Facing'], 0.55, 0.85),
                    math_node('MAXIMUM', dot(normal, vec(RIM)), 0.0))
    rim = math_node('MULTIPLY', rim, gi.outputs['Rim'])
    rim_colour = n.new('ShaderNodeRGB')
    rim_colour.outputs[0].default_value = lin('#C9D6FF')
    colour = add_colour(colour, rim_colour.outputs[0], math_node('MULTIPLY', rim, 0.45))
    warm_rim = math_node('MULTIPLY', step(facing.outputs['Facing'], 0.7, 0.92),
                         math_node('MAXIMUM', dot(normal, vec(WARM_RIM)), 0.0))
    warm_rim_colour = n.new('ShaderNodeRGB')
    warm_rim_colour.outputs[0].default_value = lin('#FF9C55')
    colour = add_colour(colour, warm_rim_colour.outputs[0], math_node('MULTIPLY', warm_rim, 0.55))
    half = math_node('MAXIMUM', dot(normal, vec(HALF)), 0.0)
    spec = math_node('MULTIPLY', step(math_node('POWER', half, 48.0), 0.35, 0.55), gi.outputs['Spec'])
    colour = add_colour(colour, gi.outputs['Spec Color'], spec)
    glint_colour = n.new('ShaderNodeRGB')
    glint_colour.outputs[0].default_value = lin('#FFFDF0')
    glint = math_node('MULTIPLY', step(math_node('POWER', half, 220.0), 0.4, 0.7), gi.outputs['Glint'])
    colour = add_colour(colour, glint_colour.outputs[0], glint)
    glow = n.new('ShaderNodeMixRGB')
    glow.blend_type = 'ADD'
    glow.inputs['Fac'].default_value = 1.0
    l.new(colour, glow.inputs['Color1'])
    l.new(gi.outputs['Glow'], glow.inputs['Color2'])
    l.new(glow.outputs['Color'], go.inputs['Color'])
    return ng


TOON = build_toon_group()

PALETTES = {
    # light, mid, shadow, deep. The iron's shadow step is the brief's purple iron (#393345); its mid is lifted a step
    # (as Nix's darks were) so the bell's planes still read on the Foundry's dark violet stone.
    'iron': ('#7C6A98', '#54476A', '#3B3349', '#1D1828'),
    'iron-dark': ('#554868', '#372E46', '#251F31', '#120E19'),
    'gold': ('#EDCD94', '#B88C55', '#7E5B37', '#3D2919'),
    'gold-worn': ('#CFA977', '#9C7449', '#664A2F', '#33241A'),
    'halo': ('#946F66', '#644848', '#412E33', '#20151A'),
    'face': ('#433853', '#2A2335', '#1C1725', '#0E0B13'),
    'petal': ('#F7E4D8', '#DDBBAD', '#A88480', '#5E4652'),
    'heart': ('#C06470', '#913F4A', '#5E2632', '#33141C'),
    'stem': ('#8E8762', '#665C3F', '#453D2A', '#221E14'),
}
OUTLINE = '#140F1E'
GLOW_BLUE = '#A4DCE1'
GLOW_CORE = '#EEFDFF'
EMBER = '#FF7424'
EMBER_HOT = '#FFC870'


class Shading:
    """Builds a material: toon colours per palette, mixed as colours by the zones the material computes, emitted
    once. The material shades itself; the scene has no lights."""

    def __init__(self, name):
        self.mat = bpy.data.materials.new(name)
        self.mat.use_nodes = True
        self.nodes = self.mat.node_tree.nodes
        self.links = self.mat.node_tree.links
        for node in list(self.nodes):
            self.nodes.remove(node)
        self.out = self.nodes.new('ShaderNodeOutputMaterial')
        self._occlusion = None
        self._attrs = {}

    def occlusion(self):
        if self._occlusion is None:
            a = self.nodes.new('ShaderNodeAttribute')
            a.attribute_type = 'GEOMETRY'
            a.attribute_name = 'occlusion'
            sep = self.nodes.new('ShaderNodeSeparateColor')
            self.links.new(a.outputs['Color'], sep.inputs[0])
            self._occlusion = sep.outputs[0]
        return self._occlusion

    def attr(self, name):
        """A float the mesh carries per vertex (heights, heat, trails), interpolated across the faces."""
        if name not in self._attrs:
            a = self.nodes.new('ShaderNodeAttribute')
            a.attribute_type = 'GEOMETRY'
            a.attribute_name = name
            self._attrs[name] = a.outputs['Fac']
        return self._attrs[name]

    def value(self, v, name=None):
        node = self.nodes.new('ShaderNodeValue')
        node.outputs[0].default_value = v
        if name:
            node.name = name
        return node.outputs[0], node

    def toon(self, palette, spec=0.0, spec_color='#FFF4D6', rim=0.35, band_shift=0.0, occlusion=True, glint=0.0):
        light, mid, shadow, deep = PALETTES[palette] if isinstance(palette, str) else palette
        g = self.nodes.new('ShaderNodeGroup')
        g.node_tree = TOON
        g.inputs['Light'].default_value = lin(light)
        g.inputs['Mid'].default_value = lin(mid)
        g.inputs['Shadow'].default_value = lin(shadow)
        g.inputs['Deep'].default_value = lin(deep)
        g.inputs['Spec'].default_value = spec
        g.inputs['Glint'].default_value = glint
        g.inputs['Spec Color'].default_value = lin(spec_color)
        g.inputs['Rim'].default_value = rim
        g.inputs['Band Shift'].default_value = band_shift
        if occlusion:
            self.links.new(self.occlusion(), g.inputs['Occlusion'])
        if palette == 'gold':
            heat = driven(self, 'Plate heat', 0.0)
            hot = self.mix(self.step(self.facing(0.35), 0.3, 0.8), self.rgb('#FF9A3C'), self.rgb(EMBER))
            return self.mix(self.math('MINIMUM', heat, 1.0), g.outputs['Color'], hot)
        return g.outputs['Color']

    def rgb(self, hexstr):
        node = self.nodes.new('ShaderNodeRGB')
        node.outputs[0].default_value = lin(hexstr)
        return node.outputs[0]

    def mix(self, fac, a, b):
        m = self.nodes.new('ShaderNodeMixRGB')
        if isinstance(fac, (int, float)):
            m.inputs['Fac'].default_value = fac
        else:
            self.links.new(fac, m.inputs['Fac'])
        self.links.new(a, m.inputs['Color1'])
        self.links.new(b, m.inputs['Color2'])
        return m.outputs['Color']

    def add(self, a, b, fac):
        m = self.nodes.new('ShaderNodeMixRGB')
        m.blend_type = 'ADD'
        if isinstance(fac, (int, float)):
            m.inputs['Fac'].default_value = fac
        else:
            self.links.new(fac, m.inputs['Fac'])
        self.links.new(a, m.inputs['Color1'])
        self.links.new(b, m.inputs['Color2'])
        return m.outputs['Color']

    def math(self, op, a, b=None, c=None, clamp=False):
        m = self.nodes.new('ShaderNodeMath')
        m.operation = op
        m.use_clamp = clamp
        for i, value in enumerate((a, b, c)):
            if value is None:
                continue
            if isinstance(value, (int, float)):
                m.inputs[i].default_value = value
            else:
                self.links.new(value, m.inputs[i])
        return m.outputs[0]

    def any(self, *masks):
        out = masks[0]
        for m in masks[1:]:
            out = self.math('MAXIMUM', out, m)
        return out

    def both(self, *masks):
        out = masks[0]
        for m in masks[1:]:
            out = self.math('MULTIPLY', out, m)
        return out

    def near(self, value, centre, width):
        """1 where value lies within width of centre, else 0."""
        return self.math('LESS_THAN', self.math('ABSOLUTE', self.math('SUBTRACT', value, centre)), width)

    def between(self, value, low, high):
        return self.both(self.math('GREATER_THAN', value, low), self.math('LESS_THAN', value, high))

    def step(self, value, low, high):
        r = self.nodes.new('ShaderNodeMapRange')
        r.interpolation_type = 'SMOOTHSTEP'
        self.links.new(value, r.inputs['Value'])
        r.inputs['From Min'].default_value = low
        r.inputs['From Max'].default_value = high
        return r.outputs['Result']

    def diamond(self, x, y, half_x, half_y, inner=0.62):
        """A diamond's outline round (0, 0) in a plane of coordinates x, y: 1 on the band between inner and 1 of its
        size."""
        d = self.math('ADD', self.math('DIVIDE', self.math('ABSOLUTE', x), half_x),
                      self.math('DIVIDE', self.math('ABSOLUTE', y), half_y))
        return self.between(d, inner, 1.0)

    def uv(self, layer='UVMap'):
        node = self.nodes.new('ShaderNodeUVMap')
        node.uv_map = layer
        sep = self.nodes.new('ShaderNodeSeparateXYZ')
        self.links.new(node.outputs['UV'], sep.inputs[0])
        return sep.outputs[0], sep.outputs[1]

    def backfacing(self):
        return self.nodes.new('ShaderNodeNewGeometry').outputs['Backfacing']

    def facing(self, blend=0.5):
        lw = self.nodes.new('ShaderNodeLayerWeight')
        lw.inputs['Blend'].default_value = blend
        return lw.outputs['Facing']

    def rust(self, colour, scale=9.0, amount=0.3):
        """Worn iron: soft warm blotches of rust over the purple, fixed to the undeformed surface."""
        coords = self.nodes.new('ShaderNodeTexCoord')
        noise = self.nodes.new('ShaderNodeTexNoise')
        noise.inputs['Scale'].default_value = scale
        noise.inputs['Detail'].default_value = 3.0
        self.links.new(coords.outputs['Generated'], noise.inputs['Vector'])
        blot = self.math('MULTIPLY', self.step(noise.outputs['Fac'], 0.56, 0.7), amount)
        tint = self.nodes.new('ShaderNodeMixRGB')
        tint.blend_type = 'MULTIPLY'
        self.links.new(blot, tint.inputs['Fac'])
        self.links.new(colour, tint.inputs['Color1'])
        tint.inputs['Color2'].default_value = lin('#C88C78')
        return tint.outputs['Color']

    def finish(self, colour, strength=None):
        e = self.nodes.new('ShaderNodeEmission')
        self.links.new(colour, e.inputs['Color'])
        if strength is not None:
            self.links.new(strength, e.inputs['Strength'])
        else:
            e.inputs['Strength'].default_value = 1.0
        self.links.new(e.outputs[0], self.out.inputs['Surface'])
        return self.mat


def plain(name, palette, **kw):
    s = Shading(name)
    return s.finish(s.toon(palette, **kw))


def outline_material():
    s = Shading('Contour (inverted hull)')
    emit = s.nodes.new('ShaderNodeEmission')
    emit.inputs['Color'].default_value = lin(OUTLINE)
    transparent = s.nodes.new('ShaderNodeBsdfTransparent')
    mix = s.nodes.new('ShaderNodeMixShader')
    s.links.new(s.backfacing(), mix.inputs['Fac'])
    s.links.new(emit.outputs[0], mix.inputs[1])
    s.links.new(transparent.outputs[0], mix.inputs[2])
    s.links.new(mix.outputs[0], s.out.inputs['Surface'])
    return s.mat


MATERIALS = {}
# Value nodes the frame loop drives: the joints' and the eyes' pale-blue light, the halo's heat and its whirl.
# Molten Guard's 'Plate heat' turns every gold band and trim to ember (0 in every other clip: the gold as painted).
DRIVEN = {'Joint glow': [], 'Eye glow': [], 'Halo heat': [], 'Whirr': [], 'Plate heat': []}


def driven(s, name, default):
    out, node = s.value(default, name)
    DRIVEN[name].append(node)
    return out


# The bell's gold, painted from its own coordinates (height above the floor and the way round from the front).
HEM_Z = 0.375
MID_BAND_Z = 0.70


def build_materials():
    m = MATERIALS
    m['outline'] = outline_material()
    m['iron'] = Shading('Purple iron')
    s = m['iron']
    m['iron'] = s.finish(s.rust(s.toon('iron', spec=0.22, spec_color='#B9A8D8', rim=0.45)))
    s = Shading('Dark iron (joints)')
    m['iron-dark'] = s.finish(s.toon('iron-dark', spec=0.2, spec_color='#A898C8', rim=0.4))
    m['gold'] = plain('Worn gold', 'gold', spec=0.55, spec_color='#FFE6B0', rim=0.4, glint=0.5)
    m['gold-worn'] = plain('Rail gold', 'gold-worn', spec=0.45, spec_color='#FFE0A8', rim=0.4, glint=0.3)
    m['face'] = plain('Face under the visor', 'face', rim=0.25)
    m['petal'] = plain('Dried petals', 'petal', rim=0.3, band_shift=0.06)
    m['heart'] = plain('Flower heart', 'heart', rim=0.2)
    m['stem'] = plain('Stem', 'stem', rim=0.2)

    # The bell: purple iron; worn gold in the hem band, the mid band, the straps between the eight lower panels and the
    # diamond outlined in each, two straps up the front and two up the back, a diamond between the shoulder blades.
    s = Shading('Bell')
    u, _ = s.uv()
    z = s.attr('height')
    around = s.math('SUBTRACT', s.math('FRACT', s.math('ADD', s.math('MULTIPLY', u, 8.0), 0.5)), 0.5)  # -0.5..0.5 a panel
    from_front = s.math('ABSOLUTE', s.math('SUBTRACT', s.math('FRACT', s.math('ADD', u, 0.5)), 0.5))   # 0 front, 0.5 back
    hem = s.math('LESS_THAN', z, HEM_Z + 0.042)
    mid = s.near(z, MID_BAND_Z, 0.016)
    lower = s.between(z, HEM_Z + 0.04, MID_BAND_Z - 0.014)
    straps = s.both(lower, s.math('GREATER_THAN', s.math('ABSOLUTE', around), 0.43))
    diamonds = s.both(lower, s.diamond(around, s.math('SUBTRACT', z, 0.535), 0.3, 0.115, 0.66))
    studs = s.both(lower, s.math('LESS_THAN', s.math('ADD', s.math('DIVIDE', s.math('ABSOLUTE', around), 0.07),
                                                       s.math('DIVIDE', s.math('ABSOLUTE', s.math('SUBTRACT', z, 0.535)),
                                                              0.03)), 1.0))
    upper = s.between(z, MID_BAND_Z + 0.012, 1.2)
    front_straps = s.both(upper, s.near(from_front, 0.075, 0.008))
    back_straps = s.both(upper, s.near(from_front, 0.425, 0.008))
    back_diamond = s.both(s.math('GREATER_THAN', from_front, 0.4),
                          s.diamond(s.math('SUBTRACT', from_front, 0.5), s.math('SUBTRACT', z, 1.02), 0.05, 0.085, 0.55))
    gold = s.any(hem, mid, straps, diamonds, studs, front_straps, back_straps, back_diamond)
    colour = s.mix(gold, s.rust(s.toon('iron', spec=0.22, spec_color='#B9A8D8', rim=0.45)),
                   s.toon('gold', spec=0.55, spec_color='#FFE6B0', rim=0.4, glint=0.5))
    m['bell'] = s.finish(s.mix(s.backfacing(), colour, s.toon('iron-dark', rim=0.0)))

    # The breastplate: iron, gold along its edges and a gold diamond above its point.
    s = Shading('Breastplate')
    u, v = s.uv()
    edge = s.any(s.math('LESS_THAN', u, 0.07), s.math('GREATER_THAN', u, 0.93), s.math('GREATER_THAN', v, 0.92))
    diamond = s.diamond(s.math('SUBTRACT', u, 0.5), s.math('SUBTRACT', v, 0.26), 0.13, 0.11, 0.0)
    gold = s.any(edge, diamond)
    m['breastplate'] = s.finish(s.mix(gold, s.rust(s.toon('iron', spec=0.25, spec_color='#B9A8D8', rim=0.45,
                                                         band_shift=0.04)),
                                      s.toon('gold', spec=0.55, spec_color='#FFE6B0', rim=0.4, glint=0.5)))

    # Plates with a gold rim at their lower edge (the pauldrons) and bands at both ends (the bracers, the greaves, the
    # upper-arm plates); the bracers carry a gold diamond on their outer face.
    s = Shading('Pauldron')
    _, v = s.uv()
    gold = s.any(s.math('LESS_THAN', v, 0.2), s.near(v, 0.5, 0.035))
    m['pauldron'] = s.finish(s.mix(gold, s.rust(s.toon('iron', spec=0.3, spec_color='#C4B4E0', rim=0.5, band_shift=0.03)),
                                   s.toon('gold', spec=0.55, spec_color='#FFE6B0', rim=0.4, glint=0.5)))
    s = Shading('Bracer')
    u, v = s.uv()
    out = s.math('ABSOLUTE', s.math('SUBTRACT', s.math('FRACT', s.math('ADD', u, 0.5)), 0.5))   # 0 on the outer face
    gold = s.any(s.math('LESS_THAN', v, 0.12), s.math('GREATER_THAN', v, 0.86),
                 s.diamond(out, s.math('SUBTRACT', v, 0.48), 0.1, 0.2, 0.55))
    m['bracer'] = s.finish(s.mix(gold, s.rust(s.toon('iron', spec=0.25, spec_color='#B9A8D8', rim=0.45)),
                                 s.toon('gold', spec=0.55, spec_color='#FFE6B0', rim=0.4, glint=0.5)))
    s = Shading('Banded plate')
    _, v = s.uv()
    gold = s.any(s.math('LESS_THAN', v, 0.12), s.math('GREATER_THAN', v, 0.88))
    m['banded'] = s.finish(s.mix(gold, s.rust(s.toon('iron', spec=0.25, spec_color='#B9A8D8', rim=0.45)),
                                 s.toon('gold', spec=0.55, spec_color='#FFE6B0', rim=0.4, glint=0.5)))

    # The gorget: iron with a gold top edge.
    s = Shading('Gorget')
    _, v = s.uv()
    m['gorget'] = s.finish(s.mix(s.math('GREATER_THAN', v, 0.66), s.rust(s.toon('iron', spec=0.25, rim=0.45)),
                                 s.toon('gold', spec=0.55, spec_color='#FFE6B0', rim=0.4, glint=0.5)))

    # The helmet: a plain dome of the same iron, a step glossier.
    s = Shading('Helmet')
    m['helmet'] = s.finish(s.mix(s.backfacing(), s.rust(s.toon('iron', spec=0.4, spec_color='#C8B8E8', rim=0.5,
                                                               band_shift=0.03), 11.0, 0.22),
                                 s.toon('face', rim=0.0)))

    # The visor: lowered over the eyes, gold along its top and bottom edges, iron between with dark slots.
    s = Shading('Visor')
    u, v = s.uv()
    trim = s.any(s.math('LESS_THAN', v, 0.24), s.math('GREATER_THAN', v, 0.78), s.math('LESS_THAN', u, 0.05),
                 s.math('GREATER_THAN', u, 0.95))
    slot = s.both(s.near(s.math('FRACT', s.math('MULTIPLY', u, 6.0)), 0.5, 0.14), s.between(v, 0.32, 0.7),
                  s.between(u, 0.12, 0.88))
    colour = s.mix(trim, s.toon('iron', spec=0.3, rim=0.45), s.toon('gold', spec=0.55, spec_color='#FFE6B0', glint=0.5))
    colour = s.mix(s.math('MULTIPLY', slot, s.math('SUBTRACT', 1.0, trim)), colour, s.rgb('#0E0B13'))
    m['visor'] = s.finish(s.mix(s.backfacing(), colour, s.toon('face', rim=0.0)))

    # The pale-blue light in the joints, the hubs and the eyes: a cool glass, near white where it faces the camera.
    # Dimmed (the blink, the death) it fades to a dark cold glass, never to a black hole; past 1 it brightens.
    for key, name, value in (('glow', 'Joint glow', 1.0), ('eye', 'Eye glow', 1.0)):
        s = Shading('Pale-blue light (%s)' % name.lower())
        strength = driven(s, name, value)
        colour = s.mix(s.step(s.facing(0.35), 0.45, 0.85), s.rgb(GLOW_BLUE), s.rgb(GLOW_CORE))
        lit = s.mix(s.math('MINIMUM', strength, 1.0), s.rgb('#2C3442'), colour)
        m[key] = s.finish(lit, s.math('MAXIMUM', strength, 1.0))

    # The halo: a warm, rusty iron, ember-orange along its hot edges (the mesh's 'ember': 0 inside, 1 at the teeth's
    # points and cutting faces - not 'heat', which Cycles reads as a smoke volume's grid), brightening and whitening as
    # the saw works (the frame loop's 'Halo heat').
    for key, name, metal in (('halo', 'Halo iron', 'halo'), ('halo-plate', 'Halo plate', 'halo')):
        s = Shading(name)
        heat = driven(s, 'Halo heat', 0.6)
        edge = s.step(s.attr('ember'), 0.22, 0.8)
        glow = s.math('MULTIPLY', edge, s.math('MULTIPLY', heat, 1.45))
        base = s.rust(s.toon(metal, spec=0.35, spec_color='#FFD2B0', rim=0.45, glint=0.4), 13.0, 0.35)
        colour = s.mix(s.math('MINIMUM', glow, 1.0), base, s.rgb(EMBER))
        colour = s.add(colour, s.rgb(EMBER_HOT), s.math('MULTIPLY', s.math('MAXIMUM', s.math('SUBTRACT', glow, 0.75),
                                                                           0.0), 0.9))
        m[key] = s.finish(colour)

    # The whirl: on the strike's frames a translucent ember smear trails every tooth's point (the mesh's 'trail').
    s = Shading('Saw whirl')
    whirr = driven(s, 'Whirr', 0.0)
    trail = s.attr('trail')
    colour = s.mix(s.step(trail, 0.3, 0.95), s.rgb(EMBER), s.rgb(EMBER_HOT))
    emit = s.nodes.new('ShaderNodeEmission')
    s.links.new(colour, emit.inputs['Color'])
    alpha = s.math('MINIMUM', s.math('MULTIPLY', trail, whirr), 0.9)
    transparent = s.nodes.new('ShaderNodeBsdfTransparent')
    mix = s.nodes.new('ShaderNodeMixShader')
    s.links.new(alpha, mix.inputs['Fac'])
    s.links.new(transparent.outputs[0], mix.inputs[1])
    s.links.new(emit.outputs[0], mix.inputs[2])
    s.links.new(mix.outputs[0], s.out.inputs['Surface'])
    m['whirr'] = s.mat


build_materials()


# ---------------------------------------------------------------------------------------------------------------------
# Geometry helpers: BuildBlenderArcanist.py's, with each part's material and weights registered where it is made
# ---------------------------------------------------------------------------------------------------------------------
PARTS = {}          # name -> object
MATERIAL_OF = {}    # name -> material key
WEIGHTS_OF = {}     # name -> weights(co) -> {bone: weight}
OCCLUDERS = []      # bodies that cast the baked contact occlusion (never the swinging fists or the halo)
NO_CONTOUR = set()  # small or glowing parts: a dark ring round them reads as a hole
SUBDIVIDE = {}      # name -> subdivision levels
THIN = {}           # name -> the contour's thickness as a share of CONTOUR


def new_object(name, verts, faces, uvs=None, smooth_shade=True):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(v) for v in verts], [], faces)
    mesh.update()
    if uvs is not None:
        layer = mesh.uv_layers.new(name='UVMap')
        for poly in mesh.polygons:
            for loop_index, corner in zip(poly.loop_indices, uvs[poly.index]):
                layer.data[loop_index].uv = corner
    for poly in mesh.polygons:
        poly.use_smooth = smooth_shade
    obj = bpy.data.objects.new(name, mesh)
    collection.objects.link(obj)
    PARTS[name] = obj
    return obj


def loft(name, rings, closed=True, cap_end=False, cap_start=False, smooth_shade=True):
    """Quads between consecutive rings (each a list of points, same length). Rings run counter-clockwise seen from
    the side the normals face; u runs around the ring (0..1), v along the rings (0..1)."""
    n = len(rings[0])
    m = len(rings)
    verts = [p for ring in rings for p in ring]
    faces, uvs = [], []
    cols = n if closed else n - 1
    for j in range(m - 1):
        for i in range(cols):
            i1 = (i + 1) % n
            faces.append((j * n + i, j * n + i1, (j + 1) * n + i1, (j + 1) * n + i))
            u0, u1 = i / cols, (i + 1) / cols
            v0, v1 = j / (m - 1), (j + 1) / (m - 1)
            uvs.append([(u0, v0), (u1, v0), (u1, v1), (u0, v1)])
    for cap, j, flip in [(cap_start, 0, True), (cap_end, m - 1, False)]:
        if not cap:
            continue
        centre = sum(rings[j], Vector()) / n
        verts.append(centre)
        c = len(verts) - 1
        for i in range(cols):
            i1 = (i + 1) % n
            face = (j * n + i, j * n + i1, c)
            faces.append(tuple(reversed(face)) if flip else face)
            uvs.append([(0.5, float(j > 0))] * 3)
    return new_object(name, verts, faces, uvs, smooth_shade)


def ellipse(cx, cy, z, rx, ry, count, start=0.0, end=2 * math.pi, closed=True, wobble=None):
    pts = []
    steps = count if closed else count - 1
    for i in range(count):
        a = start + (end - start) * i / steps
        r = 1 + (wobble(a) if wobble else 0)
        pts.append(Vector((cx + rx * r * math.cos(a), cy + ry * r * math.sin(a), z)))
    return pts


def sphere(name, centre, radii, rings=12, segments=20):
    verts, faces = [], []
    for j in range(1, rings):
        lat = -math.pi / 2 + math.pi * j / rings
        for i in range(segments):
            lon = 2 * math.pi * i / segments
            verts.append(Vector((centre[0] + radii[0] * math.cos(lat) * math.cos(lon),
                                 centre[1] + radii[1] * math.cos(lat) * math.sin(lon),
                                 centre[2] + radii[2] * math.sin(lat))))
    bottom = len(verts)
    verts.append(Vector((centre[0], centre[1], centre[2] - radii[2])))
    top = len(verts)
    verts.append(Vector((centre[0], centre[1], centre[2] + radii[2])))
    for j in range(rings - 2):
        for i in range(segments):
            i1 = (i + 1) % segments
            faces.append((j * segments + i, j * segments + i1, (j + 1) * segments + i1, (j + 1) * segments + i))
    for i in range(segments):
        i1 = (i + 1) % segments
        faces.append((bottom, i1, i))
        faces.append((top, (rings - 2) * segments + i, (rings - 2) * segments + i1))
    return new_object(name, verts, faces)


def tube(name, path, radii, count=10, closed=True, cap_start=True, cap_end=True, twist_ref=Vector((0, -1, 0))):
    """A tube along a polyline with a radius per point (rx, ry or r); its frames are transported to stay untwisted.
    rx lies along twist_ref (made perpendicular to the path), ry across it."""
    rings = []
    prev_normal = None
    for k, p in enumerate(path):
        tangent = (path[min(k + 1, len(path) - 1)] - path[max(k - 1, 0)]).normalized()
        if prev_normal is None:
            normal = (twist_ref - tangent * twist_ref.dot(tangent))
            if normal.length < 1e-6:
                normal = Vector((1, 0, 0)) - tangent * tangent.x
            normal.normalize()
        else:
            normal = (prev_normal - tangent * prev_normal.dot(tangent)).normalized()
        prev_normal = normal
        binormal = tangent.cross(normal)
        r = radii[k]
        rx, ry = (r, r) if isinstance(r, (int, float)) else r
        ring = [p + normal * (rx * math.cos(2 * math.pi * i / count)) + binormal * (ry * math.sin(2 * math.pi * i / count))
                for i in range(count)]
        rings.append(ring)
    return loft(name, rings, closed=closed, cap_start=cap_start, cap_end=cap_end)


def ring_band(name, centre, axis, radius, width, thickness, count=24):
    """A short band (a flat ring) round an axis through centre: a glowing joint ring or a gold collar on a limb."""
    axis = axis.normalized()
    return tube(name, [centre - axis * width / 2, centre + axis * width / 2], [radius, radius], count,
                cap_start=False, cap_end=False)


def weld(obj, dist=0.0012):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=dist)
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()


def outward(obj):
    """Recomputes a closed part's face normals to point out (the plate shells built from cross-sections)."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()


def add_height(obj):
    """The rest height of every vertex, as a float attribute the bell's material paints its bands by."""
    attr = obj.data.attributes.new('height', 'FLOAT', 'POINT')
    for i, v in enumerate(obj.data.vertices):
        attr.data[i].value = v.co.z


def register(obj, material, weights, occluder=False, contour=True, subdivide=0, thin=1.0):
    MATERIAL_OF[obj.name] = material
    WEIGHTS_OF[obj.name] = weights
    if occluder:
        OCCLUDERS.append(obj)
    if not contour:
        NO_CONTOUR.add(obj.name)
    if subdivide:
        SUBDIVIDE[obj.name] = subdivide
    if thin != 1.0:
        THIN[obj.name] = thin
    return obj


def mirror_x(v):
    return Vector((-v.x, v.y, v.z))


def fixed(bone):
    return lambda co: {bone: 1.0}


def blend(a, b, share):
    return lambda co: {a: 1 - share, b: share}


# ---- Measurements (design units: metres-like, feet on z = 0, facing -Y, the Bastion's left is +X; drawn MODEL_SCALE
# larger). The helmet's top stands at 1.57, the halo's teeth at 1.86; the bell's hem 1.12 across, the fists 1.37. ----
HIP_Z = 0.74
HIP_X = 0.165
KNEE = V(HIP_X, -0.012, 0.40)
ANKLE = V(HIP_X, 0.004, 0.085)
ANKLE_Z = ANKLE.z
SHOULDER = V(0.4, 0.02, 1.12)
ELBOW = V(0.5, 0.05, 0.915)
WRIST = V(0.556, 0.0, 0.755)
FIST = V(0.566, -0.02, 0.648)      # the gauntlet's centre: the IK target for both arms
HAND_END = V(0.572, -0.03, 0.54)
HEAD_C = V(0, -0.042, 1.44)
HALO_C = V(0, 0.27, 1.40)
# The halo, in its own plane (x across, z up, y the depth behind the body): an inner rail of worn gold, a gap, the saw's
# plate, its teeth. The arc runs from HALO_ENDS[0] (on the Bastion's left, below the horizontal) over the top to
# HALO_ENDS[1], degrees counter-clockwise from +x as seen from the front; a hub at each end.
HALO_RAIL = (0.272, 0.302)
HALO_PLATE = (0.33, 0.386)
HALO_TIP = 0.458
HALO_ENDS = (-40.0, 220.0)
HALO_DEPTH = 0.032        # the plate's thickness
TEETH_DEPTH = 0.026
PITCH = 20.0              # degrees a tooth: 18 round the full circle, about 13 on the arc
TEETH = int(round(360 / PITCH))
HUB_RADIUS = 0.088
HUB_AT = 0.33             # the hubs' centres, from the halo's centre

# The bell: rings of (z, radius x, radius y, centre y) from the hem up under the gorget. A bell's flare: narrow round
# the shoulders, widening steadily to the hem.
BELL = [(HEM_Z, 0.562, 0.47, 0.012), (0.43, 0.536, 0.452, 0.01), (0.51, 0.502, 0.428, 0.006), (0.62, 0.466, 0.402, 0.0),
        (0.75, 0.43, 0.372, -0.006), (0.88, 0.394, 0.34, -0.012), (0.99, 0.358, 0.312, -0.018),
        (1.08, 0.324, 0.286, -0.02), (1.15, 0.288, 0.259, -0.018), (1.205, 0.242, 0.224, -0.012),
        (1.245, 0.182, 0.174, -0.004), (1.27, 0.11, 0.108, 0.0)]


def bell_radius(z):
    """The bell's radii and centre at a height, interpolated between its rings."""
    prof = BELL
    if z <= prof[0][0]:
        return prof[0][1:]
    for (z0, rx0, ry0, cy0), (z1, rx1, ry1, cy1) in zip(prof, prof[1:]):
        if z0 <= z <= z1:
            t = (z - z0) / (z1 - z0)
            return lerp(rx0, rx1, t), lerp(ry0, ry1, t), lerp(cy0, cy1, t)
    return prof[-1][1:]


def on_bell(phi, z, out=1.0):
    rx, ry, cy = bell_radius(z)
    return V(rx * out * math.cos(phi), cy + ry * out * math.sin(phi), z)


def bell_normal(phi, z):
    rx, ry, _ = bell_radius(z)
    rx2, ry2, _ = bell_radius(z + 0.02)
    slope = ((rx - rx2) * abs(math.cos(phi)) + (ry - ry2) * abs(math.sin(phi))) / 0.02
    return V(math.cos(phi) / rx * 0.4, math.sin(phi) / ry * 0.4, slope * 0.4).normalized()


def build_head():
    face = sphere('Face', HEAD_C + V(0, -0.004, -0.014), (0.104, 0.1, 0.106), 12, 20)
    register(face, 'face', fixed('head'), occluder=True, subdivide=1)
    # The helmet: a dome, open at the front from the jaw up to the visor; the face shows through the opening.
    rings = []
    count = 36
    levels = [  # z above the head's centre, radius x, radius y, centre y, front gap (degrees)
        (-0.1, 0.114, 0.112, 0.014, 160),
        (-0.055, 0.126, 0.124, 0.01, 140),
        (-0.012, 0.131, 0.13, 0.006, 118),
        (0.02, 0.132, 0.131, 0.004, 0.5),
        (0.058, 0.124, 0.123, 0.004, 0.5),
        (0.09, 0.104, 0.103, 0.004, 0.5),
        (0.113, 0.072, 0.071, 0.004, 0.5),
        (0.128, 0.028, 0.028, 0.004, 0.5),
    ]
    for z, rx, ry, cy, gap in levels:
        g = math.radians(gap)
        rings.append(ellipse(HEAD_C.x, HEAD_C.y + cy, HEAD_C.z + z, rx, ry, count, math.radians(-90) + g / 2,
                             math.radians(270) - g / 2, closed=False))
    helmet = loft('Helmet', rings, closed=False, cap_end=True)
    weld(helmet)
    register(helmet, 'helmet', fixed('head'), occluder=True, subdivide=2)
    # The visor, lowered: a slotted band across the front, its lower edge over the eyes.
    rings = []
    for z, r in ((-0.004, 0.134), (0.018, 0.138), (0.04, 0.138), (0.062, 0.134)):
        rings.append(ellipse(HEAD_C.x, HEAD_C.y + 0.006, HEAD_C.z + z, r, r * 0.98, 18, math.radians(-90 - 60),
                             math.radians(-90 + 60), closed=False))
    register(loft('Visor', rings, closed=False), 'visor', fixed('head'), occluder=True, subdivide=1)
    for side, s in ((1, 'L'), (-1, 'R')):
        eye = sphere('Eye ' + s, HEAD_C + V(0.042 * side, -0.096, -0.047), (0.022, 0.013, 0.019), 8, 12)
        register(eye, 'eye', fixed('head'), contour=False)
        # The ear bolts: brass screw heads on the helmet's sides, the visor's hinges.
        bolt = tube('Ear bolt ' + s, [HEAD_C + V(0.118 * side, 0.004, 0.022), HEAD_C + V(0.158 * side, 0.004, 0.022)],
                    [0.034, 0.034], 14, twist_ref=V(0, 0, 1))
        register(bolt, 'gold', fixed('head'), thin=0.7)
        slot = tube('Ear bolt slot ' + s, [HEAD_C + V(0.159 * side, 0.004, -0.004), HEAD_C + V(0.159 * side, 0.004, 0.048)],
                    [(0.004, 0.006)] * 2, 6)
        register(slot, 'face', fixed('head'), contour=False)
    neck = tube('Neck', [V(0, 0.01, 1.24), V(0, -0.006, 1.31), V(0, -0.024, 1.38)], [0.07, 0.068, 0.066], 12)
    register(neck, 'iron-dark', lambda co: {'neck': smooth(1.25, 1.33, co[2]), 'chest': 1 - smooth(1.25, 1.33, co[2])})


def build_torso():
    # The bell: closed rings from the hem up under the gorget, u from the front centre round the left side.
    rings = [ellipse(0, cy, z, rx, ry, 56, math.radians(-90), math.radians(270)) for z, rx, ry, cy in BELL]
    bell = loft('Bell', rings, closed=True, cap_end=True)
    add_height(bell)
    register(bell, 'bell', fixed('chest'), occluder=True, subdivide=1)
    # The hem's gold band in relief, its eight studs at the panels' seams, and the mid band.
    hem = [on_bell(math.radians(-90 + 360 * i / 64), HEM_Z + 0.02, 1.0) + V(0, 0, 0) for i in range(65)]
    hem = [p + (p - V(0, BELL[0][3], p.z)).normalized() * 0.006 for p in hem]
    register(tube('Hem band', hem, [(0.024, 0.014)] * 65, 8, cap_start=False, cap_end=False, twist_ref=V(0, 0, 1)),
             'gold', fixed('chest'), occluder=True, thin=0.8)
    band = [on_bell(math.radians(-90 + 360 * i / 64), MID_BAND_Z, 1.025) for i in range(65)]
    register(tube('Mid band', band, [(0.016, 0.008)] * 65, 8, cap_start=False, cap_end=False, twist_ref=V(0, 0, 1)),
             'gold', fixed('chest'), occluder=True, thin=0.7)
    for k in range(8):
        phi = math.radians(-90 + 360 * (k + 0.5) / 8)
        stud = sphere('Hem stud %d' % k, on_bell(phi, HEM_Z + 0.022, 1.055), (0.022, 0.022, 0.022), 6, 10)
        register(stud, 'gold', fixed('chest'), contour=False)
    # The gorget: a high collar round the neck, rising at the front under the chin, gold along its top.
    rings = []
    for t, (z, r) in enumerate(((1.225, 0.2), (1.262, 0.19), (1.296, 0.172), (1.322, 0.16))):
        ring = ellipse(0, -0.006, z, r, r * 0.94, 32, math.radians(-90), math.radians(270))
        for p in ring:
            front = max(0.0, -(p.y + 0.006) / r)
            p.z -= 0.012 * front ** 2 * (t / 3)       # a little lower at the front, under the chin
        rings.append(ring)
    register(loft('Gorget', rings, closed=True), 'gorget', fixed('chest'), occluder=True, subdivide=1)
    # The breastplate: a shield over the chest, pointed below, standing a little proud of the bell.
    rows = []
    shape = [(0.905, 0.6), (0.94, 8.0), (0.99, 20.0), (1.05, 31.0), (1.12, 39.0), (1.19, 44.0), (1.235, 47.0)]
    for z, half in shape:
        row = []
        for i in range(17):
            phi = math.radians(-90 - half + 2 * half * i / 16)
            row.append(on_bell(phi, z, 1.0) + bell_normal(phi, z) * 0.02)
        rows.append(row)
    register(loft('Breastplate', rows, closed=False), 'breastplate', fixed('chest'), occluder=True, subdivide=1)
    build_flower()
    # The pauldrons: great domes over the shoulders, tilted outward, a gold rim along the lower edge.
    for side, s in ((1, 'L'), (-1, 'R')):
        centre = V(0.345 * side, 0.01, 1.13)
        tilt = Matrix.Rotation(math.radians(24 * side), 3, 'Y')     # the dome's crown leans out over the arm
        rings = []
        for h, r in ((-0.075, 0.205), (-0.035, 0.213), (0.01, 0.204), (0.05, 0.176), (0.08, 0.128), (0.097, 0.05)):
            rings.append([centre + tilt @ V(r * math.cos(a), 0.94 * r * math.sin(a), h)
                          for a in [2 * math.pi * i / 36 for i in range(36)]])
        dome = loft('Pauldron ' + s, rings, closed=True, cap_end=True)
        register(dome, 'pauldron', blend('chest', 'upper_arm.' + s, 0.3), occluder=True, subdivide=1)
        rim = [centre + tilt @ V(0.209 * math.cos(a), 0.94 * 0.209 * math.sin(a), -0.07)
               for a in [2 * math.pi * i / 36 for i in range(37)]]
        register(tube('Pauldron rim ' + s, rim, [(0.018, 0.012)] * 37, 8, cap_start=False, cap_end=False,
                      twist_ref=tilt @ V(0, 0, 1)), 'gold', blend('chest', 'upper_arm.' + s, 0.3), thin=0.7)


def build_flower():
    """The one small dried flower pinned on the breastplate, at the Bastion's right of its centre: five pale, dusty
    petals round a dark rose heart, a short stem with two leaves, held by a little gold clip."""
    phi, z = math.radians(-90 - 24), 1.14
    n = bell_normal(phi, z)
    centre = on_bell(phi, z, 1.0) + n * 0.045
    a = n.cross(V(0, 0, 1)).normalized()      # across the petals' plane
    b = a.cross(n).normalized()               # up the plane
    for k in range(5):
        ang = 2 * math.pi * k / 5 + 0.3
        at = centre + (a * math.cos(ang) + b * math.sin(ang)) * 0.025
        petal = sphere('Petal %d' % k, at, (0.021, 0.021, 0.021), 6, 10)
        for v in petal.data.vertices:          # flattened into the flower's plane
            d = v.co - at
            v.co = at + d - n * d.dot(n) * 0.65
        register(petal, 'petal', fixed('chest'), contour=False)
    register(sphere('Flower heart', centre + n * 0.008, (0.013, 0.013, 0.013), 6, 10), 'heart', fixed('chest'),
             contour=False)
    stem = [centre - b * 0.02, centre - b * 0.056 - a * 0.006 - n * 0.008, centre - b * 0.098 - a * 0.004 - n * 0.016]
    register(tube('Stem', stem, [0.0045, 0.0042, 0.0036], 6), 'stem', fixed('chest'), contour=False)
    for k, (t, side) in enumerate(((0.045, 1), (0.068, -1))):
        at = centre - b * t + a * (0.013 * side) - n * 0.008
        leaf = sphere('Leaf %d' % k, at, (0.012, 0.012, 0.012), 5, 8)
        for v in leaf.data.vertices:
            d = v.co - at
            v.co = at + d - n * d.dot(n) * 0.7 - b * d.dot(b) * 0.45
        register(leaf, 'stem', fixed('chest'), contour=False)
    clip = [centre - b * 0.072 - a * 0.014 - n * 0.01, centre - b * 0.072 + a * 0.014 - n * 0.01]
    register(tube('Flower clip', clip, [0.0055, 0.0055], 6), 'gold', fixed('chest'), contour=False)


def arm_weights(s):
    """Weights along the arm by how far a point lies from the shoulder toward the wrist (Nix's sleeve)."""
    sh = SHOULDER if s == 'L' else mirror_x(SHOULDER)
    wr = WRIST if s == 'L' else mirror_x(WRIST)

    def w(co):
        along = (Vector(co) - sh).dot((wr - sh).normalized()) / (wr - sh).length
        fore = smooth(0.48, 0.56, along)
        return {'upper_arm.' + s: 1 - fore, 'forearm.' + s: fore}
    return w


def build_arms():
    for side, s in ((1, 'L'), (-1, 'R')):
        sh = SHOULDER if side > 0 else mirror_x(SHOULDER)
        el = ELBOW if side > 0 else mirror_x(ELBOW)
        wr = WRIST if side > 0 else mirror_x(WRIST)
        fist = FIST if side > 0 else mirror_x(FIST)
        out = V(side, 0, 0)
        upper = (el - sh).normalized()
        fore = (wr - el).normalized()
        register(tube('Upper arm ' + s, [sh + V(0, 0, 0.02), sh.lerp(el, 0.5), el], [0.072, 0.07, 0.066], 12),
                 'iron-dark', fixed('upper_arm.' + s), occluder=True)
        register(tube('Upper arm plate ' + s, [sh.lerp(el, 0.3), sh.lerp(el, 0.58), sh.lerp(el, 0.82)],
                      [0.088, 0.092, 0.088], 14, cap_start=False, cap_end=False, twist_ref=out), 'banded',
                 fixed('upper_arm.' + s), occluder=True, subdivide=1)
        register(ring_band('Shoulder glow ' + s, sh.lerp(el, 0.16), upper, 0.08, 0.026, 0.0), 'glow',
                 fixed('upper_arm.' + s), contour=False)
        register(sphere('Elbow ' + s, el, (0.07, 0.07, 0.07), 8, 12), 'iron-dark', blend('upper_arm.' + s,
                                                                                         'forearm.' + s, 0.5))
        register(ring_band('Elbow glow ' + s, el + fore * 0.012, fore, 0.074, 0.026, 0.0), 'glow',
                 blend('upper_arm.' + s, 'forearm.' + s, 0.5), contour=False)
        register(tube('Bracer ' + s, [el + fore * 0.05, el.lerp(wr, 0.5), wr - fore * 0.01],
                      [0.104, 0.114, 0.124], 16, cap_start=False, cap_end=False, twist_ref=out), 'bracer',
                 fixed('forearm.' + s), occluder=True, subdivide=1)
        register(ring_band('Wrist glow ' + s, wr + fore * 0.008, fore, 0.09, 0.024, 0.0), 'glow',
                 fixed('forearm.' + s), contour=False)
        # The gauntlet: a great rounded fist, four knuckles down its front, the thumb across them.
        register(sphere('Fist ' + s, fist, (0.118, 0.13, 0.13), 10, 16), 'iron', fixed('hand.' + s), occluder=True,
                 subdivide=1)
        for k, z in enumerate((0.058, 0.019, -0.02, -0.059)):
            register(sphere('Knuckle %s %d' % (s, k), fist + V(0.014 * side, -0.108, z), (0.046, 0.036, 0.022), 6, 10),
                     'iron', fixed('hand.' + s), thin=0.6)
        register(sphere('Thumb ' + s, fist + V(-0.07 * side, -0.08, 0.034), (0.036, 0.046, 0.034), 6, 10), 'iron',
                 fixed('hand.' + s), thin=0.6)
        register(ring_band('Cuff ' + s, wr + fore * 0.03, fore, 0.122, 0.034, 0.0), 'gold', fixed('hand.' + s), thin=0.6)


def build_legs():
    for side, s in ((1, 'L'), (-1, 'R')):
        x = HIP_X * side
        knee = V(x, KNEE.y, KNEE.z)
        ankle = V(x, ANKLE.y, ANKLE.z)
        register(tube('Thigh ' + s, [V(x, 0, HIP_Z + 0.03), V(x, -0.006, 0.57), knee], [0.1, 0.098, 0.09], 12),
                 'iron-dark', fixed('thigh.' + s), occluder=True)
        register(sphere('Knee ' + s, knee + V(0, -0.012, 0), (0.088, 0.086, 0.086), 8, 12), 'iron-dark',
                 blend('thigh.' + s, 'shin.' + s, 0.5), occluder=True)
        shin_dir = (ankle - knee).normalized()
        register(ring_band('Knee glow ' + s, knee + shin_dir * 0.07, shin_dir, 0.085, 0.026, 0.0), 'glow',
                 fixed('shin.' + s), contour=False)
        greave = tube('Greave ' + s, [knee + shin_dir * 0.085, knee.lerp(ankle, 0.6), ankle + V(0, 0, 0.075)],
                      [0.094, 0.1, 0.104], 14, cap_start=False, cap_end=False, twist_ref=V(side, 0, 0))
        register(greave, 'banded', fixed('shin.' + s), occluder=True, subdivide=1)
        register(ring_band('Ankle glow ' + s, ankle + V(0, 0, 0.065), V(0, 0, 1), 0.09, 0.022, 0.0), 'glow',
                 fixed('shin.' + s), contour=False)
        # The boot: a heavy rounded boot on a thick sole, a gold cuff, a strap with a gold buckle on the outer side.
        foot_w = lambda co, s=s: {'foot.' + s: 1.0}
        boot = sphere('Boot ' + s, V(x, -0.05, 0.08), (0.112, 0.168, 0.085), 10, 16)
        for v in boot.data.vertices:
            if v.co.z < 0.04:
                v.co.z = 0.04 - (0.04 - v.co.z) * 0.3
        register(boot, 'iron', foot_w, occluder=True, subdivide=1)
        sole = sphere('Sole ' + s, V(x, -0.05, 0.026), (0.12, 0.176, 0.026), 6, 16)
        register(sole, 'iron-dark', foot_w, occluder=True)
        register(ring_band('Boot cuff ' + s, V(x, -0.004, 0.152), V(0, 0, 1), 0.106, 0.036, 0.0), 'gold', foot_w,
                 thin=0.7)
        strap = [V(x + 0.116 * math.cos(a), -0.05 + 0.15 * math.sin(a), 0.098) for a in
                 [2 * math.pi * i / 24 for i in range(25)]]
        register(tube('Boot strap ' + s, strap, [(0.012, 0.007)] * 25, 6, cap_start=False, cap_end=False,
                      twist_ref=V(0, 0, 1)), 'iron-dark', foot_w, contour=False)
        register(sphere('Boot buckle ' + s, V(x + 0.118 * side, -0.05, 0.098), (0.01, 0.022, 0.016), 5, 8), 'gold',
                 foot_w, contour=False)


# ---------------------------------------------------------------------------------------------------------------------
# The halo: a static arc (the rail, the plate, the brackets, the hubs and their struts) and the running teeth
# ---------------------------------------------------------------------------------------------------------------------
def halo_point(angle, radius, depth=0.0):
    a = math.radians(angle)
    return HALO_C + V(radius * math.cos(a), depth, radius * math.sin(a))


def arc_shell(name, r0, r1, depth, start, end, steps, heat=None):
    """A flat plate along the arc between radii r0 and r1, depth thick: a closed shell with flat faces (iron plate)."""
    rings = []
    for i in range(steps + 1):
        a = lerp(start, end, i / steps)
        rings.append([halo_point(a, r0, -depth / 2), halo_point(a, r1, -depth / 2), halo_point(a, r1, depth / 2),
                      halo_point(a, r0, depth / 2)])
    obj = loft(name, rings, closed=True, cap_start=True, cap_end=True, smooth_shade=False)
    outward(obj)
    if heat is not None:
        attr = obj.data.attributes.new('ember', 'FLOAT', 'POINT')
        for i, v in enumerate(obj.data.vertices):
            r = (Vector((v.co.x, v.co.z)) - Vector((HALO_C.x, HALO_C.z))).length
            attr.data[i].value = heat(r)
    return obj


# Each tooth, from its cutting face (leading, clockwise from the front) back along its slope: the fraction of the pitch
# each sample lies at, and the height of the tooth there (0 at the plate's edge, 1 at the point). The point leans a
# little ahead of the cutting face's root - a hook.
TOOTH = [(0.0, 0.0), (0.035, 1.0), (0.1, 0.8), (0.2, 0.6), (0.33, 0.42), (0.48, 0.27), (0.63, 0.15), (0.78, 0.07),
         (0.9, 0.02)]
TOOTH_LEAN = 0.05          # of the pitch: how far the point leans ahead of its cutting face
TEETH_ROOT = HALO_PLATE[1] - 0.012


def arc_share(angle):
    """1 on the arc away from its ends, falling to 0 just inside each hub, 0 across the open gap below."""
    a = (angle - HALO_ENDS[0]) % 360.0
    span = HALO_ENDS[1] - HALO_ENDS[0]
    into = min(a, span - a) if a <= span else -min(a - span, 360 - a)
    return smooth(-1.0, 12.0, into)


def teeth_layout():
    """Per sample: its angle in the band's own frame (degrees), its height share and whether it is the point."""
    out = []
    for k in range(TEETH):
        for f, h in TOOTH:
            out.append((k * PITCH + f * PITCH, h))
    return out


TEETH_SAMPLES = teeth_layout()


# The cross-section of the strip at each sample: the root, a row part-way out (the ember starts beyond it) and the edge,
# on the front face and back round the back face: (share of the way out to the edge, face).
TEETH_SECTION = [(0.0, -1), (0.55, -1), (1.0, -1), (1.0, 1), (0.55, 1), (0.0, 1)]
TEETH_EDGE = (2, 3)


def teeth_vertices(spin, stand=False):
    """The strip's vertices at a phase; stand: every tooth upright, the gap's too (for fixing the winding)."""
    verts = []
    for base, h in TEETH_SAMPLES:
        angle = base + spin
        c = 1.0 if stand else arc_share(angle)
        lean = -TOOTH_LEAN * PITCH * h * c
        r = TEETH_ROOT + (HALO_TIP - TEETH_ROOT) * h * c
        # Across the gap the strip shrinks to a line (no height, no thickness), so no band joins the hubs below.
        thick = TEETH_DEPTH / 2 * smooth(0.0, 0.2, c)
        for share, d in TEETH_SECTION:
            out = share ** 0.7 if h > 0 else share
            verts.append(halo_point(angle + lean * out, lerp(TEETH_ROOT, r, out), d * thick))
    return verts


def build_teeth():
    """The running teeth: a closed strip round the whole circle; each frame places it at its phase, the teeth sinking
    into the plate near the hubs and lying flat across the gap below."""
    n = len(TEETH_SAMPLES)
    k = len(TEETH_SECTION)
    faces = []
    for i in range(n):
        j = (i + 1) % n
        a, b = k * i, k * j
        for q in range(k):
            q1 = (q + 1) % k
            faces.append((a + q, b + q, b + q1, a + q1))
    # The winding is fixed once with every tooth standing (no degenerate faces), then the frames move the vertices.
    obj = new_object('Halo teeth', teeth_vertices(0.0, stand=True), faces, smooth_shade=False)
    outward(obj)
    heat = obj.data.attributes.new('ember', 'FLOAT', 'POINT')
    for i, (base, h) in enumerate(TEETH_SAMPLES):
        for q in range(k):
            heat.data[k * i + q].value = (0.55 + 0.45 * h) if q in TEETH_EDGE else 0.0
    place(obj, teeth_vertices(0.0))
    return obj


# The whirl: an annulus over the teeth whose 'trail' is bright just behind every point and fades back along a tooth.
WHIRR_STEPS = 10


def whirr_layout():
    out = []
    for k in range(TEETH):
        for i in range(WHIRR_STEPS):
            f = i / WHIRR_STEPS
            behind = (f - 0.035) % 1.0                 # how far behind the point, in pitches
            fade = max(0.0, 1 - behind / 0.75) ** 1.4
            out.append((k * PITCH + f * PITCH, fade))
    return out


WHIRR_SAMPLES = whirr_layout()
WHIRR_RADII = ((HALO_PLATE[1] - 0.004, 0.0), (lerp(TEETH_ROOT, HALO_TIP, 0.55), 0.55), (HALO_TIP + 0.008, 1.0))


def whirr_vertices(spin):
    verts = []
    for base, _ in WHIRR_SAMPLES:
        angle = base + spin
        c = arc_share(angle)
        for r, _ in WHIRR_RADII:
            verts.append(halo_point(angle, WHIRR_RADII[0][0] + (r - WHIRR_RADII[0][0]) * c, -0.002))
    return verts


def build_whirr():
    n = len(WHIRR_SAMPLES)
    rows = len(WHIRR_RADII)
    faces = []
    for i in range(n):
        j = (i + 1) % n
        for q in range(rows - 1):
            faces.append((rows * i + q, rows * i + q + 1, rows * j + q + 1, rows * j + q))
    obj = new_object('Halo whirl', whirr_vertices(0.0), faces, smooth_shade=True)
    trail = obj.data.attributes.new('trail', 'FLOAT', 'POINT')
    for i, (_, fade) in enumerate(WHIRR_SAMPLES):
        for q, (_, share) in enumerate(WHIRR_RADII):
            trail.data[rows * i + q].value = fade * share
    return obj


def place(obj, verts):
    for v, p in zip(obj.data.vertices, verts):
        v.co = p
    obj.data.update()


def build_halo():
    halo = fixed('halo')

    def plate_heat(r):
        return 0.4 if r > HALO_PLATE[1] - 0.004 else 0.0
    register(arc_shell('Halo plate', HALO_PLATE[0], HALO_PLATE[1], HALO_DEPTH, HALO_ENDS[0], HALO_ENDS[1], 66,
                       plate_heat), 'halo-plate', halo)
    register(arc_shell('Halo rail', HALO_RAIL[0], HALO_RAIL[1], HALO_DEPTH * 1.15, HALO_ENDS[0], HALO_ENDS[1], 66),
             'gold-worn', halo, thin=0.8)
    # Brackets across the gap between the rail and the plate, and the rail's spikes pointing in at the head: the big
    # one at the top, two smaller at the shoulders of the arc (the sheet's).
    for k, (angle, spike) in enumerate(((90, 0.07), (30, 0.04), (150, 0.04), (-12, 0.0), (192, 0.0))):
        a = math.radians(angle)
        radial = V(math.cos(a), 0, math.sin(a))
        across = V(-math.sin(a), 0, math.cos(a))
        mid = HALO_C + radial * (HALO_RAIL[1] + HALO_PLATE[0]) / 2
        span = (HALO_PLATE[0] - HALO_RAIL[1]) / 2 + 0.008
        block = tube('Halo bracket %d' % k, [mid - radial * span, mid + radial * span], [(0.018, 0.024)] * 2, 4,
                     twist_ref=V(0, 1, 0))
        register(block, 'gold', halo, thin=0.6)
        if spike:
            root = HALO_C + radial * (HALO_RAIL[0] + 0.004)
            tip = HALO_C + radial * (HALO_RAIL[0] - spike)
            register(tube('Halo spike %d' % k, [root, root.lerp(tip, 0.5), tip],
                          [(0.012, 0.032), (0.011, 0.018), (0.004, 0.003)], 4, twist_ref=V(0, 1, 0)),
                     'gold', halo, thin=0.6)
    register(build_teeth(), 'halo', halo, thin=0.75)
    register(build_whirr(), 'whirr', halo, contour=False)
    # The hubs at the arc's ends: iron drums along the depth with a gold rim, a pale-blue core glowing out of both
    # faces, each on a strut into the upper back.
    for k, angle in enumerate(HALO_ENDS):
        centre = halo_point(angle, HUB_AT)
        register(tube('Hub %d' % k, [centre + V(0, -0.044, 0), centre + V(0, 0.044, 0)], [HUB_RADIUS, HUB_RADIUS], 20,
                      twist_ref=V(0, 0, 1)), 'iron', halo, subdivide=1)
        register(ring_band('Hub rim %d' % k, centre, V(0, 1, 0), HUB_RADIUS + 0.008, 0.03, 0.0), 'gold', halo,
                 thin=0.6)
        register(tube('Hub core %d' % k, [centre + V(0, -0.05, 0), centre + V(0, 0.05, 0)], [0.05, 0.05], 16,
                      twist_ref=V(0, 0, 1)), 'glow', halo, contour=False)
        inner = V(centre.x * 0.55, 0.06, centre.z - 0.02)
        register(tube('Hub strut %d' % k, [centre, centre.lerp(inner, 0.5), inner], [0.045, 0.042, 0.04], 10),
                 'iron-dark', halo)


build_head()
build_torso()
build_arms()
build_legs()
build_halo()

for name, obj in PARTS.items():
    obj.data.materials.append(MATERIALS[MATERIAL_OF[name]])


# ---------------------------------------------------------------------------------------------------------------------
# Rig: the family's skeleton and two-bone IK, a rigid bell on the chest, and the halo on its own bone
# ---------------------------------------------------------------------------------------------------------------------
arm_data = bpy.data.armatures.new('Bastion rig')
RIG = bpy.data.objects.new('Orr Bramm', arm_data)
collection.objects.link(RIG)
bpy.context.view_layer.objects.active = RIG
RIG.select_set(True)
bpy.ops.object.mode_set(mode='EDIT')
eb = arm_data.edit_bones


def bone(name, head, tail, parent=None):
    b = eb.new(name)
    b.head = Vector(head)
    b.tail = Vector(tail)
    if parent:
        b.parent = eb[parent]
    b.use_connect = False
    return b


bone('root', (0, 0, 0), (0, -0.1, 0))
bone('pelvis', (0, 0, HIP_Z), (0, 0, 0.8), 'root')
bone('spine', (0, 0, 0.8), (0, 0, 0.98), 'pelvis')
bone('chest', (0, 0, 0.98), (0, 0, 1.24), 'spine')
bone('neck', (0, 0, 1.24), (0, -0.024, 1.35), 'chest')
bone('head', (0, -0.024, 1.35), (0, -0.024, 1.62), 'neck')
bone('halo', tuple(HALO_C), tuple(HALO_C + V(0, 0, 0.25)), 'chest')
for side, s in ((1, 'L'), (-1, 'R')):
    sh = SHOULDER if side > 0 else mirror_x(SHOULDER)
    el = ELBOW if side > 0 else mirror_x(ELBOW)
    wr = WRIST if side > 0 else mirror_x(WRIST)
    he = HAND_END if side > 0 else mirror_x(HAND_END)
    bone('upper_arm.' + s, sh, el, 'chest')
    bone('forearm.' + s, el, wr, 'upper_arm.' + s)
    bone('hand.' + s, wr, he, 'forearm.' + s)
    bone('thigh.' + s, (HIP_X * side, 0, HIP_Z), (HIP_X * side, KNEE.y, KNEE.z), 'pelvis')
    bone('shin.' + s, (HIP_X * side, KNEE.y, KNEE.z), (HIP_X * side, ANKLE.y, ANKLE.z), 'thigh.' + s)
    bone('foot.' + s, (HIP_X * side, ANKLE.y, ANKLE.z), (HIP_X * side, -0.17, 0.03), 'shin.' + s)
bpy.ops.object.mode_set(mode='OBJECT')
REST = {b.name: b.matrix_local.copy() for b in arm_data.bones}
PARENT = {b.name: (b.parent.name if b.parent else None) for b in arm_data.bones}


def depth(name):
    d = 0
    while PARENT[name]:
        name = PARENT[name]
        d += 1
    return d


ORDER = sorted(REST, key=depth)   # parents before children
for pb in RIG.pose.bones:
    pb.rotation_mode = 'QUATERNION'


def bind(obj):
    weights = {}
    rule = WEIGHTS_OF[obj.name]
    for v in obj.data.vertices:
        for b, w in rule(v.co).items():
            if w > 1e-4:
                weights.setdefault(b, []).append((v.index, w))
    for b, entries in weights.items():
        group = obj.vertex_groups.new(name=b)
        for index, w in entries:
            group.add([index], w, 'REPLACE')
    obj.parent = RIG
    mod = obj.modifiers.new('Rig', 'ARMATURE')
    mod.object = RIG
    mod.use_deform_preserve_volume = False


for obj in PARTS.values():
    bind(obj)


def floor_clamp_group():
    ng = bpy.data.node_groups.new('Lie on the floor', 'GeometryNodeTree')
    ng.interface.new_socket('Geometry', in_out='INPUT', socket_type='NodeSocketGeometry')
    ng.interface.new_socket('Geometry', in_out='OUTPUT', socket_type='NodeSocketGeometry')
    n, l = ng.nodes, ng.links
    gi, go = n.new('NodeGroupInput'), n.new('NodeGroupOutput')
    setp = n.new('GeometryNodeSetPosition')
    pos = n.new('GeometryNodeInputPosition')
    sep = n.new('ShaderNodeSeparateXYZ')
    mx = n.new('ShaderNodeMath')
    mx.operation = 'MAXIMUM'
    mx.inputs[1].default_value = 0.004
    comb = n.new('ShaderNodeCombineXYZ')
    l.new(pos.outputs[0], sep.inputs[0])
    l.new(sep.outputs[0], comb.inputs[0])
    l.new(sep.outputs[1], comb.inputs[1])
    l.new(sep.outputs[2], mx.inputs[0])
    l.new(mx.outputs[0], comb.inputs[2])
    l.new(gi.outputs[0], setp.inputs['Geometry'])
    l.new(comb.outputs[0], setp.inputs['Position'])
    l.new(setp.outputs[0], go.inputs[0])
    return ng


FLOOR = floor_clamp_group()
# The inverted hull's thickness: the family's 0.85 of a texel, at this set's texels.
CONTOUR = 0.85 / PPU


def finish_modifiers(obj):
    levels = SUBDIVIDE.get(obj.name, 0)
    if levels:
        sub = obj.modifiers.new('Smooth', 'SUBSURF')
        sub.levels = sub.render_levels = levels
        sub.quality = 3
    clamp = obj.modifiers.new('Floor', 'NODES')
    clamp.node_group = FLOOR
    if obj.name not in NO_CONTOUR:
        obj.data.materials.append(MATERIALS['outline'])
        hull = obj.modifiers.new('Contour', 'SOLIDIFY')
        hull.thickness = CONTOUR * THIN.get(obj.name, 1.0)
        hull.offset = 1.0
        hull.use_flip_normals = True
        hull.use_rim = False
        hull.use_even_offset = False
        hull.use_quality_normals = False
        hull.material_offset = 1


# ---------------------------------------------------------------------------------------------------------------------
# Posing: BuildBlenderArcanist.py's - deltas are rotations about each bone's head in the rig's rest space, accumulated
# down the hierarchy; the legs and both arms are solved by two-bone IK.
# ---------------------------------------------------------------------------------------------------------------------
def rot(x=0.0, y=0.0, z=0.0):
    """Degrees about the rig's axes: +x pitches a raised bone forward (toward -Y) and swings a hanging one back, +y
    leans a raised bone to the Bastion's left (a hanging one swings to its right), +z turns it to the left."""
    return (Matrix.Rotation(math.radians(z), 3, 'Z') @ Matrix.Rotation(math.radians(y), 3, 'Y')
            @ Matrix.Rotation(math.radians(x), 3, 'X'))


class Pose:
    def __init__(self):
        self.rot = {}
        self.offset = Vector()
        self.shift = {}           # bone -> a translation in its parent's frame (the halo's float)
        self.feet = {}            # 'L'/'R' -> (ankle target, foot pitch degrees, foot yaw degrees[, knee pole])
        self.hands = {}           # 'L'/'R' -> (fist target, 3x3 rotation of the hand, elbow pole)
        self.glow = 1.0           # the joints' pale-blue light
        self.eyes = 1.0
        self.heat = 0.6           # the halo's ember edges
        self.whirr = 0.0          # the strike's smear
        self.spin = 0.0           # the teeth's phase, degrees (they run clockwise from the front: negative)
        self.plate = 0.0          # the gold bands' heat (Molten Guard)
        self.halo = True          # False while the halo is thrown: only its hubs and struts stay on the back

    def add(self, bone_name, m):
        self.rot[bone_name] = m @ self.rot.get(bone_name, Matrix.Identity(3))


def frame_from(direction, hinge):
    y = direction.normalized()
    x = (hinge - y * hinge.dot(y)).normalized()
    z = x.cross(y)
    return Matrix((x, y, z)).transposed()


def two_bone(a, target, l1, l2, pole):
    d = target - a
    dist = min(max(d.length, abs(l1 - l2) + 1e-4), l1 + l2 - 1e-4)
    dn = d.normalized()
    cos_a = (l1 * l1 + dist * dist - l2 * l2) / (2 * l1 * dist)
    sin_a = math.sqrt(max(0.0, 1 - cos_a * cos_a))
    p = pole - dn * pole.dot(dn)
    if p.length < 1e-6:
        p = Vector((0, -1, 0)) - dn * dn.y
    p.normalize()
    middle = a + dn * (l1 * cos_a) + p * (l1 * sin_a)
    end = a + dn * dist
    return middle, end, dn.cross(p).normalized()


def bend_side(a, middle, end):
    """Which way a rest limb bends: the middle joint's offset from the line between its ends (the rest pole)."""
    d = (end - a).normalized()
    off = (middle - a) - d * (middle - a).dot(d)
    return off.normalized()


STRETCH = {'legs': 0.0, 'arms': 0.0}     # the most a target lay beyond its limb's reach (a diagnostic)
# The yaw that cheats the halo toward the camera for the facing being rendered (degrees about the rig's z).
HALO_YAW = [0.0]


class Solver:
    def __init__(self, pose):
        self.pose = pose
        self.G = {}
        self.W = {}

    def place(self, b, W_total=None):
        parent = PARENT[b]
        Gp = self.G[parent] if parent else Matrix.Identity(4)
        Wp = self.W[parent] if parent else Matrix.Identity(3)
        h = REST[b].to_translation()
        if W_total is None:
            R = self.pose.rot.get(b, Matrix.Identity(3))
            if b == 'halo':
                R = rot(z=HALO_YAW[0]) @ R
            W_total = Wp @ R
        else:
            R = Wp.inverted() @ W_total
        D = Matrix.Translation(h) @ R.to_4x4() @ Matrix.Translation(-h)
        if b == 'pelvis':
            D = Matrix.Translation(self.pose.offset) @ D
        if b in self.pose.shift:
            D = Matrix.Translation(self.pose.shift[b]) @ D
        self.G[b] = Gp @ D
        self.W[b] = W_total
        return D

    def solve(self):
        basis_ = {}
        pending = {}
        for b in ORDER:
            side = b[-1] if b[-2:] in ('.L', '.R') else None
            if b.startswith('thigh') and side in self.pose.feet:
                pending.update(self.leg(side))
            if b.startswith('upper_arm') and side in self.pose.hands:
                pending.update(self.arm(side))
            D = self.place(b, pending.get(b))
            basis_[b] = REST[b].inverted() @ D @ REST[b]
        return basis_

    def leg(self, s):
        foot = self.pose.feet[s]
        target, pitch, yaw = foot[:3]
        yawm = rot(z=yaw)
        pole = Vector(foot[3]) if len(foot) > 3 else yawm @ Vector((0, -1, 0.15))
        hip = self.G['pelvis'] @ REST['thigh.' + s].to_translation()
        hip0 = REST['thigh.' + s].to_translation()
        knee0 = REST['shin.' + s].to_translation()
        ankle0 = REST['foot.' + s].to_translation()
        l1 = (knee0 - hip0).length
        l2 = (ankle0 - knee0).length
        STRETCH['legs'] = max(STRETCH['legs'], (Vector(target) - hip).length - (l1 + l2))
        knee, ankle, hinge = two_bone(hip, Vector(target), l1, l2, pole)
        _, _, rest_hinge = two_bone(hip0, ankle0, l1, l2, bend_side(hip0, knee0, ankle0))
        W_thigh = frame_from(knee - hip, hinge) @ frame_from(knee0 - hip0, rest_hinge).transposed()
        W_shin = frame_from(ankle - knee, hinge) @ frame_from(ankle0 - knee0, rest_hinge).transposed()
        W_foot = yawm @ rot(x=pitch)
        return {'thigh.' + s: W_thigh, 'shin.' + s: W_shin, 'foot.' + s: W_foot}

    def arm(self, s):
        target, hand_rot, pole = self.pose.hands[s]
        shoulder = self.G['chest'] @ (REST['upper_arm.' + s].to_translation()
                                      + self.pose.shift.get('upper_arm.' + s, Vector()))
        el0 = REST['forearm.' + s].to_translation()
        wr0 = REST['hand.' + s].to_translation()
        sh0 = REST['upper_arm.' + s].to_translation()
        fist0 = FIST if s == 'L' else mirror_x(FIST)
        l1 = (el0 - sh0).length
        l2 = (wr0 - el0).length
        # The target is the fist; the wrist follows from the hand's own rotation.
        wrist_target = Vector(target) - hand_rot @ (fist0 - wr0)
        STRETCH['arms'] = max(STRETCH['arms'], (wrist_target - shoulder).length - (l1 + l2))
        elbow, wrist, hinge = two_bone(shoulder, wrist_target, l1, l2, Vector(pole))
        _, _, rest_hinge = two_bone(sh0, wr0, l1, l2, bend_side(sh0, el0, wr0))
        W_upper = frame_from(elbow - shoulder, hinge) @ frame_from(el0 - sh0, rest_hinge).transposed()
        W_fore = frame_from(wrist - elbow, hinge) @ frame_from(wr0 - el0, rest_hinge).transposed()
        return {'upper_arm.' + s: W_upper, 'forearm.' + s: W_fore, 'hand.' + s: hand_rot}


def rig_matrix():
    return Matrix.LocRotScale(RIG.location, RIG.rotation_euler, RIG.scale)


TEETH_OBJ = PARTS['Halo teeth']
WHIRR_OBJ = PARTS['Halo whirl']
RING_OBJS = [obj for name, obj in PARTS.items() if name.startswith('Halo ') and obj is not WHIRR_OBJ]


def apply(pose):
    solver = Solver(pose)
    basis_ = solver.solve()
    for b, m in basis_.items():
        RIG.pose.bones[b].matrix_basis = m
    for name, value in (('Joint glow', pose.glow), ('Eye glow', pose.eyes), ('Halo heat', pose.heat),
                        ('Whirr', pose.whirr), ('Plate heat', pose.plate)):
        for node in DRIVEN[name]:
            node.outputs[0].default_value = value
    place(TEETH_OBJ, teeth_vertices(pose.spin))
    place(WHIRR_OBJ, whirr_vertices(pose.spin))
    WHIRR_OBJ.hide_render = pose.whirr <= 0.01 or not pose.halo
    for obj in RING_OBJS:
        obj.hide_render = not pose.halo
    return solver


# ---------------------------------------------------------------------------------------------------------------------
# The clips. Every function returns a Pose for a frame; the stance is shared.
# ---------------------------------------------------------------------------------------------------------------------
LEG = (KNEE - V(HIP_X, 0, HIP_Z)).length + (ANKLE - KNEE).length
REACH = 0.975 * LEG
POLE_OUT = {'L': V(0.75, 0.62, -0.1), 'R': V(-0.75, 0.62, -0.1)}


def fists(p, lift=0.0, fwd=0.0, spread=0.0, swing=0.0, lag=0.0):
    """Both gauntlets hanging at the bell's sides (the design sheet's): raised, brought forward, spread or swung
    (+swing: the left fist forward, the right back) from there; they follow the body's sink and sway."""
    for s, side in (('L', 1), ('R', -1)):
        rest = FIST if side > 0 else mirror_x(FIST)
        target = rest + V(side * (spread - 0.01), -0.035 - fwd - swing * side, 0.02 + lift + 0.01 * abs(swing))
        target = target + V(p.offset.x, p.offset.y, p.offset.z)
        p.hands[s] = (target, rot(x=-24 * swing * side - 10 * fwd - lag), POLE_OUT[s])


def stance(breath=0.0):
    p = Pose()
    # Planted wide and still, a little forward over its feet; the head a little bowed and tilted: solemn, gentle.
    p.add('spine', rot(x=2.5 + 0.6 * breath))
    p.add('chest', rot(x=0.5 - 0.8 * breath))
    p.add('neck', rot(x=5))
    p.add('head', rot(x=5 + 1.6 * breath, y=-5))
    p.offset = V(0, 0, -0.02 + 0.006 * breath)
    p.feet['R'] = (V(-0.185, -0.02, ANKLE_Z), 0, -9)
    p.feet['L'] = (V(0.185, 0.03, ANKLE_Z), 0, 9)
    fists(p, lift=0.004 * breath)
    return p


IDLE_TEETH = 2      # teeth the band runs a loop: the looped clips close exactly


def idle(k, n):
    t = k / n
    b = math.sin(2 * math.pi * t)
    p = stance(b)
    # The halo floats a beat behind the breath and rolls a little; the joints' light breathes; one slow blink.
    p.shift['halo'] = V(0, 0, 0.012 * math.sin(2 * math.pi * t - 1.0))
    p.add('halo', rot(y=1.4 * math.sin(2 * math.pi * t + 0.5)))
    p.spin = -IDLE_TEETH * PITCH * t
    p.glow = 1.0 + 0.12 * math.sin(2 * math.pi * t - 0.6)
    p.eyes = [1.0, 1.0, 1.0, 1.0, 1.0, 0.2, 0.85, 1.0][k % 8]
    p.heat = 0.58 + 0.08 * math.sin(2 * math.pi * t + 1.2)
    return p


def settle_hips(p, nominal):
    """The pelvis's height: the nominal bob, sunk further where a leg could not reach its foot (the inverted pendulum
    of a heavy walk: lowest as a foot lands with the feet spread)."""
    R = p.rot.get('pelvis', Matrix.Identity(3))
    head = V(0, 0, HIP_Z)
    z = nominal
    for s, side in (('L', 1), ('R', -1)):
        hip = head + R @ (V(side * HIP_X, 0, HIP_Z) - head) + V(p.offset.x, p.offset.y, 0)
        ankle = Vector(p.feet[s][0])
        flat = (Vector((hip.x, hip.y)) - Vector((ankle.x, ankle.y))).length
        reachable = ankle.z + math.sqrt(max(0.0, REACH ** 2 - flat ** 2)) - hip.z
        z = min(z, reachable)
    p.offset.z = z


WALK_TEETH = 2


def walk_body(p, phase):
    """The heavy walk's lower body and its weight: distance-driven, two steps a cycle, the right foot landing at 0.
    Each boot is planted flat half the cycle and slides back at the floor's speed, lifted low through its swing and
    put down flat; the hips waddle (turning the stepping side forward, rolling over the planted foot) and sink as the
    feet spread; the bell turns and rolls less than the hips, a beat late."""
    excursion = STRIDE / MODEL_SCALE * DUTY / 2       # design units: the floor's STRIDE at the drawn scale
    for s, offset, x in (('R', 0.0, -0.19), ('L', 0.5, 0.19)):
        q = (phase + offset) % 1.0
        side = 1 if s == 'L' else -1
        if q < DUTY:       # planted: slides back at the floor's speed
            t = q / DUTY
            y = lerp(-excursion, excursion, t)
            z = ANKLE_Z
            pitch = lerp(0, 12, smooth(0.7, 1.0, t))
        else:              # swinging through, low
            t = (q - DUTY) / (1 - DUTY)
            y = lerp(excursion, -excursion, smooth(0.0, 1.0, t))
            z = ANKLE_Z + 0.07 * math.sin(math.pi * t) ** 0.8
            pitch = lerp(14, -4, smooth(0.0, 0.85, t))
        p.feet[s] = (V(x, y, z), pitch, 7 * side)
    swing = math.cos(2 * math.pi * phase)          # +1 as the right foot lands (the right leg forward)
    roll = math.sin(2 * math.pi * phase)           # +1 at the right foot's mid-stance
    late = math.cos(2 * math.pi * (phase - 0.08))
    p.add('pelvis', rot(z=13 * swing, y=-4 * roll))
    p.add('spine', rot(x=4, z=-7 * late, y=1.5 * roll))
    p.add('chest', rot(x=1, z=-2 * late, y=-0.5 * roll))
    p.add('neck', rot(x=4))
    p.add('head', rot(x=5 - 2 * math.cos(4 * math.pi * (phase - 0.12)), z=4 * late, y=-3 + 2 * roll))
    p.offset = V(-0.014 * roll, 0, 0)
    settle_hips(p, -0.03 - 0.012 * (0.5 + 0.5 * math.cos(4 * math.pi * phase)))
    return swing


def walk(k, n):
    phase = k / n
    p = Pose()
    swing = walk_body(p, phase)
    # The fists swing heavily against the legs, a beat late; the halo bobs and rolls after the body.
    lag = math.cos(2 * math.pi * (phase - 0.1))
    fists(p, swing=0.07 * lag, fwd=0.01)
    p.shift['halo'] = V(0, 0, 0.016 * math.cos(4 * math.pi * (phase - 0.2)))
    p.add('halo', rot(y=3 * math.sin(2 * math.pi * (phase - 0.15)), x=-2 * math.cos(4 * math.pi * (phase - 0.2))))
    p.spin = -WALK_TEETH * PITCH * phase
    p.heat = 0.62
    p.glow = 1.05
    return p


# The strike: the Cinder Saw grinds (an aura: every enemy within 2 units, five times a second), so the clip plays over
# 0.13 s and the idle shows between. The body barely moves - it braces, sinks, shudders - and the halo does the work:
# the teeth whirl, their points trail ember smears and the edges flare white-hot. Its last frame is the stance again.
STRIKE_STEP = 0.4 * PITCH
STRIKE_KEYS = [
    dict(sink=0.012, brace=0.6, whirr=0.85, heat=1.35, shudder=1.2, glow=1.15),
    dict(sink=0.02, brace=1.0, whirr=1.0, heat=1.7, shudder=-1.4, glow=1.3),
    dict(sink=0.018, brace=1.0, whirr=1.0, heat=1.55, shudder=1.0, glow=1.25),
    dict(sink=0.01, brace=0.65, whirr=0.8, heat=1.25, shudder=-0.6, glow=1.15),
    dict(sink=0.004, brace=0.25, whirr=0.5, heat=0.95, shudder=0.0, glow=1.05),
]


def brace(p, key):
    p.add('chest', rot(y=key['shudder']))
    p.add('head', rot(x=-4 * key['brace']))
    p.add('halo', rot(y=1.2 * key['shudder']))
    p.shift['halo'] = V(0, 0, 0.008 * key['brace'])
    p.whirr = key['whirr']
    p.heat = key['heat']
    p.glow = key['glow']
    p.eyes = 1.0 + 0.2 * key['brace']


def strike(k, n):
    key = STRIKE_KEYS[k]
    p = stance()
    p.offset.z -= key['sink']
    brace(p, key)
    fists(p, lift=0.05 * key['brace'], fwd=0.05 * key['brace'], spread=-0.025 * key['brace'])
    p.spin = -STRIKE_STEP * k
    return p


WALK_STRIKE_TEETH = 3


def walk_strike(k, n):
    """The walk's legs and weight under the strike's brace and the whirling halo: shown for a strike's duration while
    the Bastion walks, so the stride never stops for the saw."""
    phase = k / n
    p = Pose()
    swing = walk_body(p, phase)
    lag = math.cos(2 * math.pi * (phase - 0.1))
    fists(p, swing=0.035 * lag, fwd=0.05, lift=0.045, spread=-0.02)
    key = dict(STRIKE_KEYS[1])
    key['shudder'] = 1.2 * math.sin(4 * math.pi * phase)
    brace(p, key)
    p.shift['halo'] = V(0, 0, 0.016 * math.cos(4 * math.pi * (phase - 0.2)) + 0.006)
    p.spin = -WALK_STRIKE_TEETH * PITCH * phase
    return p


# Groundbreak, the cast (docs/44's skill for the Bastion; its arms are too short to reach the floor, so it drops its
# whole weight): it rises with its fists flung up and out, then the bell slams down onto the floor, the legs folding
# under it and the fists driven down at its sides, the halo flaring white and whirling; it holds the shock and rises.
CAST_KEYS = [
    dict(drop=-0.035, lean=-7, arms=1.0, slam=0.0, tilt=-10, heat=1.0, whirr=0.0, glow=1.2, spin=0),
    dict(drop=0.3, lean=6, arms=0.0, slam=1.0, tilt=12, heat=2.1, whirr=1.0, glow=1.6, spin=8),
    dict(drop=0.285, lean=5, arms=0.0, slam=0.95, tilt=8, heat=1.8, whirr=0.85, glow=1.45, spin=16),
    dict(drop=0.15, lean=4, arms=0.0, slam=0.5, tilt=2, heat=1.25, whirr=0.4, glow=1.2, spin=22),
    dict(drop=0.05, lean=1, arms=0.0, slam=0.12, tilt=0, heat=0.85, whirr=0.0, glow=1.05, spin=26),
]


# The deepest the hips themselves sink: below it the bell slides down over them (the spine's shift), so the folded legs
# stay inside the bell instead of jutting through its front.
HIP_SINK = 0.17


def sink(p, drop, base=-0.02):
    """Lowers the whole body by drop: the hips down to HIP_SINK, the bell the rest of the way over them."""
    hips = min(drop, HIP_SINK)
    p.offset = V(p.offset.x, p.offset.y, base - hips)
    if drop > hips:
        p.shift['spine'] = V(0, 0, -(drop - hips))


def cast(k, n):
    c = CAST_KEYS[k]
    p = stance()
    sink(p, c['drop'])
    p.add('spine', rot(x=c['lean']))
    p.add('head', rot(x=-0.6 * c['lean'] - 6 * c['arms'] + 4 * c['slam']))
    # The feet stay under the hips for the drop; the knees fold forward inside the bell.
    for s, side in (('L', 1), ('R', -1)):
        p.feet[s] = (V(side * 0.185, -0.02 + 0.05 * (side > 0) + 0.04 * c['slam'], ANKLE_Z), 0,
                     side * (9 + 6 * c['slam']), V(side * 0.2, -1, -0.2))
    # The fists: raised before the face on the rise (both, so it reads from every side), driven down at the sides at
    # the impact.
    for s, side in (('L', 1), ('R', -1)):
        up = V(side * 0.29, -0.27, 1.33)
        down = V(side * 0.6, -0.1, 0.34 - 0.02 - c['drop'] * 0.2)
        rest = (FIST if side > 0 else mirror_x(FIST)) + V(0, -0.035, 0.02 - 0.02 - c['drop'])
        at = rest.lerp(down, c['slam']).lerp(up, c['arms'])
        hand = rot(x=-125 * c['arms'] - 15 * c['slam'], z=-20 * side * c['arms'])
        p.hands[s] = (at, hand, POLE_OUT[s] + V(0, 0, -0.4 * c['arms']))
    p.add('halo', rot(x=c['tilt']))
    p.shift['halo'] = V(0, 0, -0.02 * c['slam'] + 0.015 * c['arms'])
    p.heat, p.whirr, p.glow = c['heat'], c['whirr'], c['glow']
    p.eyes = 1.0 + 0.25 * c['slam']
    p.spin = -c['spin']
    return p


# Molten Guard, skill 1 (docs/69 2.1: +200 armour for 3 s): the wall closes. It plants its boots wide and hunches, the
# pauldrons roll forward and the two gauntlets clash knuckle to knuckle before the chest, elbows out - a barred gate -
# while the halo tips forward over the bowed head as a roof and the gold bands heat to ember. Held, then it opens again.
# Groundbreak drives its fists down and its bell onto the floor; here the bell stays up and the arms are shut.
GUARD_KEYS = [
    dict(shut=0.92, sink=0.04, lean=9, roof=0.75, plate=0.75, heat=1.5, whirr=0.5, glow=1.5, spin=0),
    dict(shut=1.0, sink=0.065, lean=15, roof=1.0, plate=1.0, heat=2.0, whirr=0.9, glow=1.6, spin=8),
    dict(shut=1.0, sink=0.06, lean=14, roof=1.0, plate=1.0, heat=1.8, whirr=0.7, glow=1.45, spin=15),
    dict(shut=0.9, sink=0.05, lean=11, roof=0.8, plate=0.7, heat=1.4, whirr=0.3, glow=1.25, spin=20),
    dict(shut=0.35, sink=0.03, lean=4, roof=0.3, plate=0.25, heat=0.9, whirr=0.0, glow=1.1, spin=24),
]


def guard(k, n):
    c = GUARD_KEYS[k]
    p = stance()
    shut, roof = c['shut'], c['roof']
    sink(p, c['sink'])
    p.add('spine', rot(x=c['lean'] * 0.5))
    p.add('chest', rot(x=c['lean'] * 0.5))
    p.add('head', rot(x=6 * shut, y=5 * shut))
    for s, side in (('L', 1), ('R', -1)):
        p.feet[s] = (V(side * lerp(0.185, 0.25, shut), 0.01 * side + 0.05 * shut, ANKLE_Z), 0,
                     side * lerp(9, 20, shut), V(side * 0.4, -1, -0.2))
        p.shift['upper_arm.' + s] = V(-0.02 * side, -0.13, 0.01) * shut
        rest = (FIST if side > 0 else mirror_x(FIST)) + V(0, -0.035, -c['sink'])
        clash = V(side * 0.12, -0.53, 1.08 - c['sink'])
        p.hands[s] = (rest.lerp(clash, shut), rot(y=88 * side * shut), POLE_OUT[s].lerp(V(side, 0.1, -0.35), shut))
    p.add('halo', rot(x=34 * roof))
    p.shift['halo'] = V(0, -0.1, 0.05) * roof
    p.plate, p.heat, p.whirr, p.glow = c['plate'], c['heat'], c['whirr'], c['glow']
    p.eyes = 1.0 + 0.4 * shut
    p.spin = -c['spin']
    return p


# Halo Cast, skill 3 (docs/69 2.3: the halo thrown 5 units along a line and back). The effect draws the flying halo, so
# the back stands empty while it is away - the two hubs flare at the ends of their struts and nothing spans them - from
# the clip's first frame (the damage lands at the press) until it snaps back on the fifth. Its only lopsided pose: a
# discus throw, the right fist flung out along the heading, the left swept back, the bell wrung round between them.
THROW_KEYS = [
    dict(out=0.85, lean=10, twist=30, glow=1.8, halo=False, back=0.0, heat=0.6, whirr=0.0, spin=0),
    dict(out=1.0, lean=16, twist=42, glow=1.6, halo=False, back=0.0, heat=0.6, whirr=0.0, spin=0),
    dict(out=1.0, lean=15, twist=40, glow=1.4, halo=False, back=0.0, heat=0.6, whirr=0.0, spin=0),
    dict(out=0.72, lean=7, twist=26, glow=1.5, halo=False, back=0.25, heat=0.6, whirr=0.0, spin=0),
    dict(out=0.3, lean=-5, twist=6, glow=1.8, halo=True, back=1.0, heat=2.0, whirr=1.0, spin=6),
    dict(out=0.1, lean=0, twist=2, glow=1.15, halo=True, back=0.3, heat=1.1, whirr=0.3, spin=12),
]


def skill3(k, n):
    c = THROW_KEYS[k]
    p = stance()
    out, back = c['out'], c['back']
    sink(p, 0.05 * out + 0.03 * back)
    p.offset.y = -0.03 * out + 0.03 * back
    p.add('pelvis', rot(z=c['twist'] * 0.25))
    p.add('spine', rot(x=c['lean'] * 0.6, z=c['twist'] * 0.35))
    p.add('chest', rot(x=c['lean'] * 0.4, z=c['twist'] * 0.4))
    p.add('head', rot(x=-0.5 * c['lean'] - 5 * back, z=-c['twist'] * 0.8))
    p.feet['R'] = (V(-0.2, lerp(-0.02, -0.2, out), ANKLE_Z), 0, -4)
    p.feet['L'] = (V(0.21, lerp(0.03, 0.17, out), ANKLE_Z), 0, lerp(9, 30, out))
    p.shift['upper_arm.R'] = V(0, -0.12, 0.02) * out
    hanging = {s: (FIST if s == 'L' else mirror_x(FIST)) + V(0, -0.035, -0.05 * out + 0.05 * back) for s in ('L', 'R')}
    p.hands['R'] = (hanging['R'].lerp(V(-0.2, -0.86, 1.08), out), rot(x=-88 * out), POLE_OUT['R'].lerp(V(-1, 0, -0.3), out))
    p.hands['L'] = (hanging['L'].lerp(V(0.72, 0.42, 0.98), out), rot(x=70 * out, y=-35 * out), POLE_OUT['L'])
    p.halo = c['halo']
    p.add('halo', rot(x=-14 * back))
    p.shift['halo'] = V(0, 0.03, 0.0) * back
    p.heat, p.whirr, p.glow = c['heat'], c['whirr'], c['glow']
    p.eyes = 1.2
    p.spin = -c['spin']
    return p


def hit(k, n):
    """A flinch: the bell rocks back and the head jolts from the blow, the fists fly up and out, the halo jumps and
    rattles, the joints flicker; then back to the stance."""
    amount = [1.0, 0.6, 0.2][k]
    p = stance()
    p.offset = V(0, 0.03 * amount, -0.02 - 0.012 * amount)
    p.add('spine', rot(x=-6 * amount))
    p.add('chest', rot(x=-3 * amount, y=-3 * amount))
    p.add('head', rot(x=-12 * amount, z=10 * amount))
    fists(p, lift=0.08 * amount, spread=0.05 * amount, fwd=-0.03 * amount)
    p.add('halo', rot(x=-9 * amount, y=4 * amount))
    p.shift['halo'] = V(0, 0.02 * amount, 0.025 * amount)
    p.glow = [1.5, 0.7, 1.0][k]
    p.eyes = [0.5, 1.2, 1.0][k]
    p.heat = 0.6 + 0.4 * amount
    p.spin = -[2, 5, 6][k]
    return p


def death(k, n):
    """"The wall... is tired." A stagger back, then the knees go and the Bastion sits down: the bell settles onto the
    floor on its back hem, leaning back so the front of the hem lifts and the boots slide out from under it, the fists
    come to rest on the floor at its sides, the head bows, the saw winds down and cools to iron, and its lights go out.
    A heap that reads from every facing; the root never moves."""
    keys = [  # the body's drop, the recoil, the slump, the feet sliding out, the lights
        dict(drop=0.01, back=1.0, slump=0.0, out=0.0, light=0.75, heat=0.5, spin=4),
        dict(drop=0.13, back=0.35, slump=0.25, out=0.25, light=0.5, heat=0.32, spin=7),
        dict(drop=0.24, back=0.0, slump=0.6, out=0.65, light=0.3, heat=0.16, spin=9),
        dict(drop=0.29, back=0.0, slump=0.88, out=0.95, light=0.12, heat=0.05, spin=10),
        dict(drop=0.3, back=0.0, slump=1.0, out=1.0, light=0.0, heat=0.0, spin=10),
    ]
    c = keys[k]
    p = stance()
    drop, slump, out = c['drop'], c['slump'], c['out']
    p.offset = V(0, 0.035 * c['back'], 0)
    sink(p, drop)
    # Sat down it leans back on its back hem (the front lifts off the floor), the shoulders slumping forward a little.
    p.add('spine', rot(x=-7 * c['back'] - 10 * slump))
    p.add('chest', rot(x=-3 * c['back'] + 4 * slump, y=-2 * slump))
    p.add('neck', rot(x=12 * slump))
    p.add('head', rot(x=-10 * c['back'] + 26 * slump, z=-8 * slump, y=6 * slump))
    for s, side in (('L', 1), ('R', -1)):
        # The legs fold down and back inside the bell (a knee raised would break through its front); only the boots
        # slide out under the lifted front of the hem.
        p.feet[s] = (V(side * lerp(0.185, 0.21, out), lerp(-0.02 + 0.05 * (side > 0), -0.36, out), ANKLE_Z),
                     lerp(0, -20, out), side * lerp(9, 16, out), V(side * 0.2, lerp(-1, 0.4, out), lerp(0.15, -1, out)))
    # The fists hang as the body sinks, then come to rest on the floor beside the bell (its arms reach no lower).
    for s, side in (('L', 1), ('R', -1)):
        hanging = (FIST if side > 0 else mirror_x(FIST)) + V(0, -0.035, -drop)
        floor = V(side * 0.62, -0.1, 0.19)
        at = hanging.lerp(floor, smooth(0.25, 1.0, slump))
        at = at + V(side * 0.04 * c['back'], 0.03 * c['back'], 0.05 * c['back'])
        p.hands[s] = (at, rot(x=-25 * slump, y=8 * side * slump), POLE_OUT[s])
    p.add('halo', rot(x=16 * slump, y=-5 * slump))
    p.shift['halo'] = V(0, 0, -0.03 * slump)
    p.glow, p.eyes = c['light'], c['light'] * (0.6 if k == 0 else 1.0)
    p.heat = c['heat']
    p.spin = -c['spin']
    return p


CLIP_POSES = {'idle': idle, 'walk': walk, 'walk-strike': walk_strike, 'strike': strike, 'cast': cast, 'hit': hit,
              'death': death, 'guard': guard, 'skill3': skill3}


# ---------------------------------------------------------------------------------------------------------------------
# Baked contact occlusion: rays from every vertex in the stance, against the body that does not swing about.
# ---------------------------------------------------------------------------------------------------------------------
def bake_occlusion():
    apply(idle(0, 8))
    bpy.context.view_layer.update()
    deps = bpy.context.evaluated_depsgraph_get()
    verts, polys = [], []
    for obj in OCCLUDERS:
        ev = obj.evaluated_get(deps)
        mesh = ev.to_mesh()
        base = len(verts)
        verts.extend([v.co.copy() for v in mesh.vertices])
        polys.extend([[base + i for i in p.vertices] for p in mesh.polygons])
        ev.to_mesh_clear()
    tree = BVHTree.FromPolygons(verts, polys, all_triangles=False, epsilon=0.0)
    dirs = []
    count = 40
    for i in range(count):
        zc = 1 - (i + 0.5) / count
        r = math.sqrt(max(0.0, 1 - zc * zc))
        a = i * 2.399963
        dirs.append(Vector((r * math.cos(a), r * math.sin(a), zc)))
    reach = 0.14            # Nix's 0.1, for a body 1.3 times the size
    for obj in PARTS.values():
        ev = obj.evaluated_get(deps)
        mesh = ev.to_mesh()
        values = []
        for v in mesh.vertices:
            n = v.normal.normalized()
            t = n.orthogonal().normalized()
            b = n.cross(t)
            origin = v.co + n * 0.005
            occluded = 0.0
            for d in dirs:
                ray = t * d.x + b * d.y + n * d.z
                hit_ = tree.ray_cast(origin, ray, reach)
                if hit_[0] is not None:
                    occluded += (1 - hit_[3] / reach) * d.z
            values.append(occluded)
        ev.to_mesh_clear()
        norm = sum(d.z for d in dirs)
        attr = obj.data.color_attributes.new('occlusion', 'FLOAT_COLOR', 'POINT')
        for i, o in enumerate(values):
            open_ = max(0.0, 1 - 2.0 * o / norm)
            attr.data[i].color = (open_, open_, open_, 1.0)


bake_occlusion()
for obj in PARTS.values():
    finish_modifiers(obj)


# ---------------------------------------------------------------------------------------------------------------------
# Camera, facings and the frame loop: BuildBlenderArcanist.py's
# ---------------------------------------------------------------------------------------------------------------------
RIG.scale = (MODEL_SCALE, MODEL_SCALE, MODEL_SCALE * HEIGHT)
camera_data = bpy.data.cameras.new('Game view: orthographic, 30 degrees down, looking north')
camera_data.type = 'ORTHO'
camera_data.ortho_scale = max(CANVAS, CANVAS_HEIGHT)
camera_data.clip_start = 0.1
camera_data.clip_end = 100
camera = bpy.data.objects.new('Camera', camera_data)
collection.objects.link(camera)
scene.camera = camera
centre = (CANVAS * PPU / 2 - PIVOT[0]) / PPU * RIGHT + (CANVAS_HEIGHT * PPU / 2 - PIVOT[1]) / PPU * UP
camera.location = centre - FORWARD * 20
camera.rotation_euler = (math.pi / 2 - ELEVATION, 0, 0)

# The halo turns a quarter of the way from where the facing leaves it back toward the camera (east and west: about 22
# degrees, so its ring shows; the diagonals about 11; south and north none).
HALO_CHEAT = 0.25


def set_facing(degrees):
    RIG.rotation_euler = (0, 0, math.radians(degrees - 270))
    # The ring's normal is the rig's +y (behind the body): turned by the facing it points (-sin, cos) on the floor.
    turn = math.radians(degrees - 270)
    normal = Vector((-math.sin(turn), math.cos(turn)))
    off = math.degrees(math.atan2(normal.x, abs(normal.y)))        # its angle from the line of sight, signed
    HALO_YAW[0] = HALO_CHEAT * off * (1 if normal.y >= 0 else -1)


def screen(point):
    """A rig-space point on screen, in world units from the floor origin."""
    world = rig_matrix() @ point
    return [round(world.dot(RIGHT), 5), round(world.dot(UP), 5)]


def render_all():
    OUT.mkdir(parents=True, exist_ok=True)
    records = []
    started = time.time()
    for facing, degrees in FACING_SET:
        set_facing(degrees)
        for clip in CLIP_SET:
            frames, fps, loops = CLIPS[clip]
            make = CLIP_POSES[clip]
            shown = [min(int(PREVIEW_FRAME), frames - 1)] if PREVIEW and PREVIEW_FRAME else [0] if PREVIEW else range(frames)
            for k in shown:
                pose = make(k, frames)
                solver = apply(pose)
                bpy.context.view_layer.update()
                path = OUT / facing / ('%s_%d.png' % (clip, k))
                path.parent.mkdir(parents=True, exist_ok=True)
                scene.render.filepath = str(path)
                bpy.ops.render.render(write_still=True)
                records.append(dict(facing=facing, clip=clip, frame=k, file=str(path.relative_to(OUT)).replace('\\', '/'),
                                    halo_centre=screen(solver.G['halo'] @ HALO_C),
                                    fists={s: screen(solver.G['hand.' + s] @ (FIST if s == 'L' else mirror_x(FIST)))
                                           for s in ('L', 'R')},
                                    heat=round(pose.heat, 3), whirr=round(pose.whirr, 3), spin=round(pose.spin, 3),
                                    halo=pose.halo))
                print('BASTION_FRAME', facing, clip, k, '%.1fs' % (time.time() - started), flush=True)
    meta = dict(blender=bpy.app.version_string, ppu=PPU, supersample=SS, canvas=CANVAS, canvas_height=CANVAS_HEIGHT,
                pivot=PIVOT, elevation_degrees=30, height_compensation=HEIGHT, stride=STRIDE, duty=DUTY,
                model_scale=MODEL_SCALE,
                teeth=TEETH, pitch_degrees=PITCH, halo_cheat=HALO_CHEAT,
                clips={c: dict(frames=CLIPS[c][0], fps=CLIPS[c][1], loops=CLIPS[c][2]) for c in CLIPS},
                facings=[f for f, _ in FACINGS], frames=records, preview=PREVIEW,
                stretch=dict(legs=round(STRETCH['legs'], 4), arms=round(STRETCH['arms'], 4)))
    existing = OUT / 'frames.json'
    if existing.exists() and (PREVIEW or wanted_facings or wanted_clips):
        old = json.loads(existing.read_text())
        keep = {(r['facing'], r['clip'], r['frame']): r for r in old.get('frames', [])}
        for r in records:
            keep[(r['facing'], r['clip'], r['frame'])] = r
        meta['frames'] = list(keep.values())
    existing.write_text(json.dumps(meta, indent=1))


def bake_actions():
    """One action per clip on the rig, so the .blend can be scrubbed; the frame loop itself poses directly (the teeth's
    run is geometry, placed per frame, and is not keyed)."""
    RIG.animation_data_create()
    for clip, (frames, fps, loops) in CLIPS.items():
        action = bpy.data.actions.new('Bastion ' + clip)
        action.use_fake_user = True
        RIG.animation_data.action = action
        for k in range(frames):
            apply(CLIP_POSES[clip](k, frames))
            for pb in RIG.pose.bones:
                pb.keyframe_insert('location', frame=k + 1)
                pb.keyframe_insert('rotation_quaternion', frame=k + 1)
                pb.keyframe_insert('scale', frame=k + 1)
    RIG.animation_data.action = bpy.data.actions['Bastion idle']


def budget():
    deps = bpy.context.evaluated_depsgraph_get()
    verts = tris = 0
    for obj in PARTS.values():
        mesh = obj.evaluated_get(deps).to_mesh()
        mesh.calc_loop_triangles()
        verts += len(mesh.vertices)
        tris += len(mesh.loop_triangles)
        obj.evaluated_get(deps).to_mesh_clear()
    return verts, tris


if RENDER:
    render_all()
set_facing(270)
bake_actions()
apply(idle(0, 8))
BLEND.parent.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=str(BLEND), compress=True)
v, t = budget()
print('BASTION_COMPLETE', 'vertices', v, 'triangles', t, 'stretch', STRETCH, flush=True)
