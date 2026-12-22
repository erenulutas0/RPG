"""Nix Vane, the Riftblade (docs/46): a reproducible stylised character, rig, animation and sprite render, on the
one-model route Ilya (BuildBlenderArcanist.py) and the Vanguard (BuildBlenderVanguard.py) proved.

Run with Blender 4.5 LTS, headless (8 to 15 minutes on this machine's CPU, about 1.5-2.5 s a frame):

    blender --background --factory-startup --python Tools/ArtReview/BuildBlenderRiftblade.py -- [options]

Options after the "--":
    --out DIR        raw frames and frames.json (default TestResults/riftblade-render, git-ignored)
    --blend PATH     the saved scene (default ArtDirection/2026-12-06/nix-blender-01/nix-vane.blend)
    --facings LIST   a comma-separated subset of south,south-east,east,north-east,north,north-west,west,south-west
    --clips LIST     a comma-separated subset of idle,walk,walk-strike,strike,cast,hit,death,skill2,skill3
    --samples N      Cycles samples per render pixel (default 10)
    --preview        only the first frame of each clip (--frame N: that frame instead)
    --no-render      build and save the .blend, render nothing

Who it is: the owner's approved design sheet (ArtDirection/2026-12-06/nix-and-new-floors-01/01-nix-vane.png, docs/46
P1). A lean, androgynous courier leaning a little forward as if always mid-errand: a long fitted coat in cool silver-grey
(#A9B0CE), open at the front, its skirt cut into points (two at the front edges, one at each side, two at the back
slit), purple lining; purple-black (#282039) in the shirt, the trousers, the straps, the bracers and the hair - messy,
longer over its right eye; a short cape on the left shoulder only, dark violet with a purple lining, pinned by a silver
brooch; one blood-red scarf (#CF4D64) round the throat, its tail over the right shoulder - the only warm colour, kept
apart for the bleed; a round mirror pendant on a chain at the chest; two daggers held in reverse grip. Two details are
docs/46's, not the sheet's: the daggers are of different lengths (the right hand's long, the left's short; the sheet
draws them alike), and the left boot reaches the knee while the right is short (as docs/46 section 1 and the bible's
"one tall boot" have it).

Nothing here is generated imagery: the geometry is lofted rings and deformed primitives, the vertex weights are
computed from the geometry, the shading is Ilya's toon node group (without the crucible's light) fed by authored
palettes, and every frame is a pose computed by the functions below. One model renders every frame and every facing,
so details cannot drift between frames.

Camera, light, scale and pivot are BuildBlenderArcanist.py's, unchanged: orthographic, looking north and down 30
degrees (the game's 2:1 floor), the rig stretched by 1/cos(30), eight facings by turning the rig with the camera and the
key fixed (the light on the screen's upper left, the long dagger in the right hand, nothing mirrored), 100 texels a
world unit, the floor origin on the same render pixel in every frame. The clips are the game's RenderedMotion with
docs/46 section 5's counts: the cast is Phase Dash's lunge (the hero's skill 1 raises AbilityController.Used, which
plays the Cast clip); since 2026-12-22 skill2 (Quicksilver Flurry, 6 frames) and skill3 (Mirror Riposte, 5) too.
"""
import bpy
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
OUT = Path(option('--out', str(ROOT / 'TestResults/riftblade-render'))).resolve()
BLEND = Path(option('--blend', str(ROOT / 'ArtDirection/2026-12-06/nix-blender-01/nix-vane.blend'))).resolve()
SAMPLES = int(option('--samples', 10))
PREVIEW = bool(option('--preview', False))
PREVIEW_FRAME = option('--frame')
RENDER = not option('--no-render', False)

# ---- The sprite contract: BuildBlenderArcanist.py's, so the frames pack and draw as Ilya's and the Vanguard's ----
PPU = 100
SS = 4
CANVAS = 2.2
CANVAS_HEIGHT = 2.5
PIVOT = (110, 45)
ELEVATION = math.radians(30)
HEIGHT = 1 / math.cos(ELEVATION)
FACINGS = [('south', 270), ('south-east', 315), ('east', 0), ('north-east', 45), ('north', 90),
           ('north-west', 135), ('west', 180), ('south-west', 225)]
# The walk is driven by distance (RenderedCharacterArtSet.StrideLength): a light run, a cycle of two steps covering
# 1.25 floor units (Ilya 1.2 on slightly shorter legs, the Vanguard 1.0). Each foot is planted DUTY of the cycle and
# slides back at the floor's speed, so the feet never skate; the rest is a short flight.
STRIDE = 1.25
DUTY = 0.4
CLIPS = {  # frames, frames a second, loops: RenderedMotion's timings (Ilya's art set), the cast Phase Dash's
    'idle': (8, 5.0, True),
    'walk': (8, 0.0, True),          # driven by distance, not time
    'walk-strike': (8, 0.0, True),   # the walk's legs under the strike's arms
    'strike': (5, 20.0, False),      # the Daggers strike every 0.3 s: the clip plays over 0.195 s of it
    # Phase Dash: 3 floor units in 0.2 s (Ability_PhaseDash), so the lunge's four frames span the travel and the fifth
    # the recovery: 0.25 s.
    'cast': (5, 20.0, False),
    'hit': (3, 20.0, False),
    'death': (5, 9.0, False),
    # The skills' poses (2026-12-22): Quicksilver Flurry and Mirror Riposte.
    'skill2': (6, 15.0, False),      # 0.4 s, the first of the flurry's 3 s
    'skill3': (5, 11.0, False),      # 0.45 s, the first of the riposte's 1.2 s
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
scene.render.resolution_x = int(CANVAS * PPU * SS)
scene.render.resolution_y = int(round(CANVAS_HEIGHT * PPU * SS))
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
# Shading: Ilya's toon group, without the crucible's light (Nix carries no flame)
# ---------------------------------------------------------------------------------------------------------------------
def build_toon_group():
    ng = bpy.data.node_groups.new('Nix toon', 'ShaderNodeTree')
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
    # light, mid, shadow, deep. The coat's mid is docs/46's silver-grey, the darks' near its purple-black (lifted a
    # step so the folds still read on the Foundry's dark stone), the scarf's mid its blood red.
    'coat': ('#C6CBE2', '#A9B0CE', '#747A9C', '#3E4260'),
    'coat-edge': ('#B2B7D0', '#8A90AE', '#5E6382', '#33364C'),
    'lining': ('#8463AE', '#5B3F82', '#3D2A5B', '#211634'),
    'dark': ('#4F4864', '#2C2639', '#1C1826', '#0F0C15'),
    'leather': ('#806A90', '#4B3B5A', '#2D2339', '#160F1D'),
    'cape': ('#7A64A2', '#4A3A66', '#2E2344', '#181127'),
    'cape-edge': ('#9C88C6', '#6D5A94', '#483A68', '#261C3A'),
    'hair': ('#685889', '#3A2F52', '#241D36', '#120E1D'),
    'scarf': ('#F5899B', '#CF4D64', '#8E2A42', '#4A1222'),
    'skin': ('#F7E3D8', '#E2C2B4', '#AA8B8E', '#5E4652'),
    'steel': ('#FBFCFF', '#C9CEE0', '#7E849C', '#3A3E52'),
    'silver': ('#F4F6FF', '#BAC0D6', '#787E98', '#383B4F'),
    'eye': ('#4C3C62', '#2A2040', '#1A1428', '#0E0A16'),
    'lips': ('#C98F96', '#A86C78', '#7A4C5A', '#4A2E3A'),
}
OUTLINE = '#140F1E'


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

    def occlusion(self):
        if self._occlusion is None:
            a = self.nodes.new('ShaderNodeAttribute')
            a.attribute_type = 'GEOMETRY'
            a.attribute_name = 'occlusion'
            sep = self.nodes.new('ShaderNodeSeparateColor')
            self.links.new(a.outputs['Color'], sep.inputs[0])
            self._occlusion = sep.outputs[0]
        return self._occlusion

    def value(self, v):
        node = self.nodes.new('ShaderNodeValue')
        node.outputs[0].default_value = v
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

    def step(self, value, low, high):
        r = self.nodes.new('ShaderNodeMapRange')
        r.interpolation_type = 'SMOOTHSTEP'
        self.links.new(value, r.inputs['Value'])
        r.inputs['From Min'].default_value = low
        r.inputs['From Max'].default_value = high
        return r.outputs['Result']

    def uv(self, layer='UVMap'):
        node = self.nodes.new('ShaderNodeUVMap')
        node.uv_map = layer
        sep = self.nodes.new('ShaderNodeSeparateXYZ')
        self.links.new(node.outputs['UV'], sep.inputs[0])
        return sep.outputs[0], sep.outputs[1]

    def backfacing(self):
        return self.nodes.new('ShaderNodeNewGeometry').outputs['Backfacing']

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


def build_materials():
    m = MATERIALS
    m['outline'] = outline_material()
    for name in ['skin', 'eye', 'dark', 'lips']:
        m[name] = plain(name.title(), name)
    # The boots and straps: a glossier leather a step lighter than the trousers, so the one tall boot reads.
    m['leather'] = plain('Leather', 'leather', spec=0.45, spec_color='#C9B8E0', rim=0.45)
    m['cuff'] = plain('Boot cuff', 'leather', spec=0.5, spec_color='#D8CAEE', rim=0.5, band_shift=0.12)
    m['hair'] = plain('Hair', 'hair', spec=0.25, spec_color='#A894D6', rim=0.5)
    m['steel'] = plain('Dagger steel', 'steel', spec=1.3, spec_color='#FFFFFF', rim=0.6, glint=1.8)
    m['silver'] = plain('Silver', 'silver', spec=1.2, spec_color='#FFFFFF', rim=0.5, glint=1.6)
    m['scarf'] = plain('Blood-red scarf', 'scarf', rim=0.3)

    # The coat's skirt: silver-grey, a slightly darker piping along every edge (the front edges, the back slit and the
    # pointed hem), the purple lining inside.
    s = Shading('Silver coat skirt')
    u, v = s.uv()
    edge = s.math('MAXIMUM', s.math('MAXIMUM', s.math('LESS_THAN', u, 0.022), s.math('GREATER_THAN', u, 0.978)),
                  s.math('LESS_THAN', v, 0.035))
    colour = s.mix(edge, s.toon('coat'), s.toon('coat-edge'))
    m['skirt'] = s.finish(s.mix(s.backfacing(), colour, s.toon('lining', rim=0.0)))

    # The coat's body: the front edges piped, the lining inside.
    s = Shading('Silver coat body')
    u, v = s.uv()
    edge = s.math('MAXIMUM', s.math('LESS_THAN', u, 0.03), s.math('GREATER_THAN', u, 0.97))
    colour = s.mix(edge, s.toon('coat'), s.toon('coat-edge'))
    m['coat'] = s.finish(s.mix(s.backfacing(), colour, s.toon('lining', rim=0.0)))

    # The standing collar and the sleeves: plain silver, lined.
    s = Shading('Silver collar')
    m['collar'] = s.finish(s.mix(s.backfacing(), s.toon('coat', band_shift=0.03), s.toon('lining', rim=0.0)))
    s = Shading('Silver sleeve')
    m['sleeve'] = s.finish(s.mix(s.backfacing(), s.toon('coat'), s.toon('lining', rim=0.0)))

    # The cape: dark violet, a lighter violet piping at its hem so it separates from the coat, a purple lining.
    s = Shading('Violet cape')
    u, v = s.uv()
    colour = s.mix(s.math('LESS_THAN', v, 0.07), s.toon('cape', rim=0.5), s.toon('cape-edge'))
    m['cape'] = s.finish(s.mix(s.backfacing(), colour, s.toon('lining', rim=0.0)))

    # The mirror pendant's face: a pale, cool glass that catches the light (docs/46: "at 80 pixels it is a glint"). Its
    # strength is a Value node the frame loop drives, so the idle can let it flash once.
    s = Shading('Mirror')
    strength, node = s.value(1.0)
    node.name = 'Mirror strength'
    coord = s.nodes.new('ShaderNodeTexCoord')
    sep = s.nodes.new('ShaderNodeSeparateXYZ')
    s.links.new(coord.outputs['Generated'], sep.inputs[0])
    ramp = s.nodes.new('ShaderNodeValToRGB')
    ramp.color_ramp.elements[0].position = 0.25
    ramp.color_ramp.elements[0].color = lin('#8C93C4')
    ramp.color_ramp.elements[1].position = 0.85
    ramp.color_ramp.elements[1].color = lin('#F4F7FF')
    s.links.new(s.math('ADD', s.math('MULTIPLY', sep.outputs[0], 0.5), s.math('MULTIPLY', sep.outputs[2], 0.5)),
                ramp.inputs[0])
    m['mirror'] = s.finish(ramp.outputs[0], strength)

    # The daggers' arcs, on the strike's fast frames: a crescent nearly white along its leading edge and the blade's
    # path, thinning to a see-through lavender toward its tail (the Vanguard's smear, in Nix's colours).
    s = Shading('Dagger smear')
    u, v = s.uv()
    edge = s.nodes.new('ShaderNodeRGB')
    edge.name = 'Smear colour'
    edge.outputs[0].default_value = lin('#F6F7FF')
    tail = s.nodes.new('ShaderNodeRGB')
    tail.name = 'Smear tail'
    tail.outputs[0].default_value = lin('#9D93D6')
    along = s.step(u, 0.0, 0.85)
    across = s.step(v, 0.15, 0.97)
    colour = s.mix(s.math('MULTIPLY', along, across), tail.outputs[0], edge.outputs[0])
    emit = s.nodes.new('ShaderNodeEmission')
    s.links.new(colour, emit.inputs['Color'])
    emit.inputs['Strength'].default_value = 1.0
    body = s.math('MULTIPLY', s.math('POWER', along, 1.05), s.math('MULTIPLY_ADD', across, 0.7, 0.2))
    rim = s.math('MULTIPLY', s.step(v, 0.8, 0.93), s.math('MULTIPLY_ADD', along, 0.7, 0.25))
    alpha = s.math('MINIMUM', s.math('MAXIMUM', body, rim), 0.92)
    transparent = s.nodes.new('ShaderNodeBsdfTransparent')
    mix = s.nodes.new('ShaderNodeMixShader')
    s.links.new(alpha, mix.inputs['Fac'])
    s.links.new(transparent.outputs[0], mix.inputs[1])
    s.links.new(emit.outputs[0], mix.inputs[2])
    s.links.new(mix.outputs[0], s.out.inputs['Surface'])
    m['smear'] = s.mat


build_materials()


# ---------------------------------------------------------------------------------------------------------------------
# Geometry helpers: BuildBlenderArcanist.py's
# ---------------------------------------------------------------------------------------------------------------------
PARTS = {}      # name -> object
OCCLUDERS = []  # bodies that cast the baked contact occlusion (never the swinging hands or blades)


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


def bezier(p0, p1, p2, p3, t):
    u = 1 - t
    return p0 * u ** 3 + p1 * (3 * u * u * t) + p2 * (3 * u * t * t) + p3 * t ** 3


def turn_about_z(obj, centre, degrees):
    """Turns a part's vertices about a vertical axis through centre (a pouch laid along the belt)."""
    c, s = math.cos(math.radians(degrees)), math.sin(math.radians(degrees))
    for v in obj.data.vertices:
        x, y = v.co.x - centre.x, v.co.y - centre.y
        v.co.x, v.co.y = centre.x + x * c - y * s, centre.y + x * s + y * c
    obj.data.update()


def mirror_x(v):
    return Vector((-v.x, v.y, v.z))


# ---- Measurements (design units: metres-like, feet on z = 0, facing -Y, Nix's left is +X). Lean and a little taller
# than Ilya (whose hunch and hood make the height); the head about the Vanguard's helm's top. ----
HIP_Z, KNEE_Z, ANKLE_Z = 0.54, 0.30, 0.055
HIP_X = 0.058
WAIST_Z = 0.60
SHOULDER = V(0.115, 0.008, 0.865)
ELBOW = V(0.142, 0.022, 0.70)
WRIST = V(0.158, 0.0, 0.548)
HAND_END = V(0.162, -0.006, 0.49)
# The fist's centre below the wrist: the IK target for both hands, each holding a dagger.
GRIP = {'L': WRIST + V(0.003, -0.006, -0.036)}
GRIP['R'] = mirror_x(GRIP['L'])
HEAD_C = V(0, -0.016, 1.04)
HEAD_R = 0.1
# The daggers in the rest fist, reverse grip: the blade leaves the fist's little-finger side, below and a little
# behind it (35 degrees back from straight down), the pommel above the thumb. The blade's width lies along the back of
# the hand (outward), so its flat faces the front.
DAGGER_DIR = V(0, math.sin(math.radians(35)), -math.cos(math.radians(35)))
KNUCKLES = {'L': V(1, 0, 0), 'R': V(-1, 0, 0)}
# docs/46: two daggers of DIFFERENT LENGTHS (the design sheet drew them alike). The right hand's is long, the left's
# short; blade lengths from the guard.
BLADE = {'R': 0.27, 'L': 0.165}
BLADE_START = 0.04


# Shirt and coat body: rings of (z, radius x, radius y); the coat's open front narrows toward the waist.
SHIRT = [(0.57, 0.094, 0.074), (0.62, 0.095, 0.073), (0.69, 0.102, 0.076), (0.76, 0.111, 0.078),
         (0.82, 0.113, 0.075), (0.86, 0.09, 0.064), (0.895, 0.046, 0.042)]
COAT = [(0.575, 0.104, 0.085, 14), (0.64, 0.105, 0.083, 22), (0.70, 0.113, 0.086, 36), (0.76, 0.124, 0.088, 50),
        (0.81, 0.131, 0.087, 58), (0.85, 0.12, 0.08, 64), (0.885, 0.074, 0.06, 70)]


def coat_radius(z):
    """The coat body's radii at a height, interpolated between its rings (straps and the belt lie on it)."""
    prof = COAT
    if z <= prof[0][0]:
        return prof[0][1], prof[0][2]
    for (z0, rx0, ry0, _), (z1, rx1, ry1, _) in zip(prof, prof[1:]):
        if z0 <= z <= z1:
            t = (z - z0) / (z1 - z0)
            return lerp(rx0, rx1, t), lerp(ry0, ry1, t)
    return prof[-1][1], prof[-1][2]


def on_coat(phi, z, out=1.06):
    rx, ry = coat_radius(z)
    return V(rx * out * math.cos(phi), 0.002 + ry * out * math.sin(phi), z)


def build_head():
    sphere('Head', HEAD_C, (HEAD_R * 0.92, HEAD_R * 0.97, HEAD_R * 1.05), 14, 24)
    # The visible left eye with a raised brow; the right one lies under the long fringe.
    for side in (-1, 1):
        sphere('Eye ' + ('L' if side > 0 else 'R'), HEAD_C + V(0.035 * side, -0.087, -0.006), (0.0125, 0.008, 0.0145), 6, 10)
    brow = [HEAD_C + V(0.02, -0.093, 0.022), HEAD_C + V(0.036, -0.092, 0.03), HEAD_C + V(0.052, -0.084, 0.026)]
    tube('Brow L', brow, [0.0035] * 3, 6)
    sphere('Nose', HEAD_C + V(0, -0.098, -0.03), (0.012, 0.015, 0.012), 6, 10)
    smirk = [HEAD_C + V(0.02 * math.cos(a) + 0.006, -0.089 + 0.005 * abs(math.cos(a)), -0.06 + 0.007 * math.sin(a))
             for a in [math.radians(x) for x in (200, 225, 255, 285, 315, 340)]]
    tube('Mouth', smirk, [0.0032] * len(smirk), 6)
    tube('Neck', [V(0, 0.004, 0.85), V(0, -0.004, 0.93), V(0, -0.01, 0.985)], [0.036, 0.034, 0.032], 10)


def build_hair():
    """Purple-black, messy and short at the back, a long fringe swept over Nix's right eye. A cap of open arcs round
    the head (the face left open, as Ilya's hood), its nape cut ragged, then tapered locks laid over it."""
    rings = []
    count = 36
    levels = [  # z, radius x, radius y, centre y, front gap (degrees)
        (0.955, 0.088, 0.094, 0.03, 220),
        (0.99, 0.101, 0.106, 0.016, 178),
        (1.03, 0.106, 0.111, 0.004, 150),
        (1.075, 0.104, 0.108, -0.006, 108),
        (1.11, 0.094, 0.098, -0.012, 54),
        (1.14, 0.074, 0.078, -0.014, 0),
        (1.16, 0.044, 0.048, -0.012, 0),
        (1.168, 0.012, 0.014, -0.01, 0),
    ]
    for k, (z, rx, ry, cy, gap) in enumerate(levels):
        g = math.radians(max(gap, 0.01))
        start = math.radians(-90) + g / 2
        end = math.radians(270) - g / 2
        ring = ellipse(0, cy, z, rx, ry, count, start, end, closed=False)
        if k == 0:
            # The nape is cut ragged: short points down the back of the neck.
            for i, p in enumerate(ring):
                a = start + (end - start) * i / (count - 1)
                p.z -= 0.026 * max(0.0, math.sin(5 * a + 0.6)) ** 1.5
        rings.append(ring)
    hair = loft('Hair', rings, closed=False, cap_end=True)
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(hair.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0012)
    bm.to_mesh(hair.data)
    bm.free()
    hair.data.update()
    OCCLUDERS.append(hair)

    def lock(name, points, width, thick=0.011, twist=V(0, -1, 0)):
        n = len(points)
        radii = [(thick * (1 - 0.8 * k / (n - 1)), max(0.0015, width * (1 - (k / (n - 1)) ** 1.4)))
                 for k in range(n)]
        tube(name, points, radii, 8, cap_end=False, twist_ref=twist)

    # The fringe: two long locks from the crown's left, across the brow and down over the right eye to the cheek;
    # a short one falls to the left.
    lock('Fringe 0', [V(0.035, -0.08, 1.13), V(0.0, -0.104, 1.098), V(-0.036, -0.108, 1.05), V(-0.058, -0.1, 1.0),
                      V(-0.07, -0.082, 0.952)], 0.036)
    lock('Fringe 1', [V(0.01, -0.085, 1.135), V(-0.028, -0.104, 1.09), V(-0.062, -0.094, 1.04), V(-0.082, -0.068, 0.99)],
         0.026)
    lock('Fringe 2', [V(0.045, -0.08, 1.12), V(0.07, -0.088, 1.09), V(0.085, -0.07, 1.058)], 0.02)
    lock('Side lock R', [V(-0.083, -0.05, 1.085), V(-0.1, -0.048, 1.03), V(-0.098, -0.036, 0.975), V(-0.088, -0.024, 0.94)],
         0.024, twist=V(-1, 0, 0))
    lock('Side lock L', [V(0.088, -0.044, 1.075), V(0.103, -0.04, 1.035), V(0.1, -0.03, 1.0)], 0.02, twist=V(1, 0, 0))
    # Short locks flicking out of the back and the sides, drooping: the messy silhouette of the sheet without horns.
    for k, (deg, z, reach, drop) in enumerate([(15, 1.07, 0.04, 0.045), (50, 1.09, 0.045, 0.055), (90, 1.095, 0.048, 0.06),
                                               (130, 1.09, 0.045, 0.055), (165, 1.07, 0.04, 0.045), (70, 1.02, 0.035, 0.05),
                                               (110, 1.02, 0.035, 0.05)]):
        a = math.radians(deg)
        out = V(math.cos(a), math.sin(a), 0)
        root = V(0.094 * out.x, 0.098 * out.y - 0.004, z)
        tip = root + out * reach + V(0, 0, -drop)
        lock('Spike %d' % k, [root - out * 0.02, root.lerp(tip, 0.45) + out * 0.006, tip], 0.024, 0.012,
             twist=V(0, 0, 1))
    # Two flat locks laid back over the crown give the top its volume.
    lock('Crown 0', [V(0.024, -0.075, 1.148), V(0.016, -0.015, 1.182), V(0.006, 0.045, 1.168), V(-0.004, 0.092, 1.124)],
         0.042, 0.012, twist=V(0, 0, 1))
    lock('Crown 1', [V(-0.036, -0.06, 1.145), V(-0.042, 0.0, 1.174), V(-0.036, 0.058, 1.155), V(-0.024, 0.1, 1.11)],
         0.036, 0.012, twist=V(0, 0, 1))


def build_body():
    # Shirt (purple-black): closed rings from the hips to the neck, seen in the coat's open front.
    OCCLUDERS.append(loft('Shirt', [ellipse(0, 0.002, z, rx, ry, 28, math.radians(-90), math.radians(270))
                                    for z, rx, ry in SHIRT]))
    # Trousers and boots. docs/46: the left boot reaches the knee, the right is short.
    for side in (-1, 1):
        s = 'L' if side > 0 else 'R'
        x = HIP_X * side
        tube('Leg ' + s, [V(x, 0, HIP_Z + 0.03), V(x, 0, KNEE_Z), V(x, 0.004, ANKLE_Z + 0.02)], [0.05, 0.04, 0.032], 10)
        OCCLUDERS.append(PARTS['Leg ' + s])
        foot = sphere('Foot ' + s, V(x, -0.026, 0.034), (0.037, 0.068, 0.035), 8, 14)
        for v in foot.data.vertices:
            if v.co.z < 0.012:
                v.co.z = 0.012 - (0.012 - v.co.z) * 0.25      # a flat sole
        top = 0.285 if side > 0 else 0.105
        steps = 5 if side > 0 else 2
        path = [V(x, 0.004 * (1 - (k / steps)), lerp(0.045, top, k / steps)) for k in range(steps + 1)]
        tube('Boot ' + s, path, [lerp(0.039, 0.044, k / steps) for k in range(steps + 1)], 12)
        # A folded cuff at the boot's top, and silver buckles on its straps, on the outer side.
        tube('Boot cuff ' + s, [V(x, 0.003, top - 0.02), V(x, 0.002, top + 0.018)], [0.049, 0.052], 12)
        for k, z in enumerate((0.15, 0.22) if side > 0 else (0.075,)):
            tube('Boot strap %s %d' % (s, k), ellipse(x, 0.002, z, 0.047, 0.047, 16) + [V(x + 0.047, 0.002, z)],
                 [(0.006, 0.0045)] * 17, 6, cap_start=False, cap_end=False, twist_ref=V(0, 0, 1))
            sphere('Boot buckle %s %d' % (s, k), V(x + 0.05 * side, -0.008, z), (0.006, 0.011, 0.009), 5, 8)

    # Fitted sleeves of the coat, dark bracers flared at the wrist, bare fists (fingerless gloves).
    for side in (-1, 1):
        s = 'L' if side > 0 else 'R'
        sh = SHOULDER if side > 0 else mirror_x(SHOULDER)
        el = ELBOW if side > 0 else mirror_x(ELBOW)
        wr = WRIST if side > 0 else mirror_x(WRIST)
        tube('Sleeve ' + s, [sh + V(0, 0, 0.014), sh.lerp(el, 0.5), el, el.lerp(wr, 0.5), wr],
             [0.05, 0.046, 0.042, 0.039, 0.036], 12, cap_start=False, cap_end=False)
        tube('Bracer ' + s, [el.lerp(wr, 0.42), el.lerp(wr, 0.75), wr + (wr - el).normalized() * 0.012],
             [0.043, 0.046, 0.052], 12, cap_start=False, cap_end=False)
        sphere('Fist ' + s, GRIP[s], (0.025, 0.026, 0.029), 8, 12)
        sphere('Bracer buckle ' + s, el.lerp(wr, 0.6) + V(0.047 * side, -0.006, 0), (0.006, 0.01, 0.009), 5, 8)


def build_coat():
    # The coat's body: open arcs from the hips to the neck, u from the left front edge round the back to the right.
    rings = []
    for z, rx, ry, gap in COAT:
        g = math.radians(gap)
        rings.append(ellipse(0, 0.002, z, rx, ry, 40, math.radians(-90) + g / 2, math.radians(270) - g / 2,
                             closed=False))
    OCCLUDERS.append(loft('Coat body', rings, closed=False))

    # The standing collar: high, open at the front, flaring a little, its front edges lower than its back.
    rings = []
    for z, r, gap in [(0.87, 0.07, 66), (0.92, 0.074, 68), (0.965, 0.083, 72), (1.0, 0.092, 78)]:
        g = math.radians(gap)
        ring = ellipse(0, 0.012, z, r, r * 0.92, 30, math.radians(-90) + g / 2, math.radians(270) - g / 2, closed=False)
        for i, p in enumerate(ring):
            front = max(0.0, -(p.y - 0.012) / (r * 0.92))
            p.z -= 0.04 * front ** 2 * smooth(0.87, 1.0, z)
        rings.append(ring)
    OCCLUDERS.append(loft('Collar', rings, closed=False))

    # The skirt: two halves meeting at a back seam that opens into a slit; every edge cut to a point - one at each
    # front edge, one at each side, and two at the slit (the design sheet's coat tails). u runs from the front edge
    # to the slit on the left half (and from the slit to the front edge on the right, built mirrored), v from the hem
    # (0) to the waist (1).
    def hem(a):
        """The hem's height at an angle from the front (degrees, both halves alike): points dipping below a base."""
        z = 0.3
        for at, depth, width in ((32, 0.15, 44), (100, 0.085, 30), (180, 0.165, 40)):
            z -= depth * max(0.0, 1 - abs(a - at) / width) ** 1.35
        return z

    def radius(z):
        t = max(0.0, min(1.0, (WAIST_Z + 0.01 - z) / (WAIST_Z + 0.01 - 0.15)))
        return lerp(0.106, 0.218, t ** 0.85), lerp(0.087, 0.172, t ** 0.85)

    count = 30
    fractions = [0.0, 0.1, 0.24, 0.42, 0.62, 0.82, 1.0]
    for side in (1, -1):
        rings = []
        for t in fractions:
            gap = lerp(62, 14, t ** 0.8)          # the front opening, widest at the hem
            slit = lerp(14, 0, smooth(0.0, 0.5, t))   # the back slit, closed from halfway up
            a0, a1 = gap / 2, 180 - slit / 2
            ring = []
            for i in range(count):
                a = lerp(a0, a1, i / (count - 1))
                z = lerp(hem(a), WAIST_Z + 0.012, t)
                rx, ry = radius(z)
                # Vertical folds, deepening toward the hem.
                fold = 1 + 0.06 * (1 - t) ** 1.2 * (0.6 * math.cos(math.radians(a) * 6 + 0.4)
                                                   + 0.4 * math.cos(math.radians(a) * 11 + 1.7))
                phi = math.radians(-90 + a)
                p = V(rx * fold * math.cos(phi), 0.008 * (1 - t) + ry * fold * math.sin(phi), max(z, 0.012))
                ring.append(p if side > 0 else mirror_x(p))
            rings.append(ring if side > 0 else list(reversed(ring)))
        OCCLUDERS.append(loft('Coat skirt ' + ('L' if side > 0 else 'R'), rings, closed=False))

    # The belt over the coat, its silver buckle at the front; a strap from the left shoulder across the front to the
    # right hip and round the back; a second strap across the back only, so the back shows an X (the sheet's rear view);
    # a leather pouch on the right of the back.
    belt = [on_coat(2 * math.pi * i / 36, WAIST_Z, 1.07) for i in range(37)]
    OCCLUDERS.append(tube('Belt', belt, [(0.014, 0.0065)] * 37, 8, cap_start=False, cap_end=False, twist_ref=V(0, 0, 1)))
    sphere('Belt buckle', on_coat(math.radians(-90), WAIST_Z, 1.16), (0.018, 0.008, 0.016), 6, 10)

    def strap_z(phi, high):
        return 0.74 + 0.115 * math.cos(phi - high)

    strap = [on_coat(2 * math.pi * i / 40, strap_z(2 * math.pi * i / 40, 0.0), 1.075) for i in range(41)]
    OCCLUDERS.append(tube('Strap A', strap, [(0.012, 0.0055)] * 41, 8, cap_start=False, cap_end=False,
                          twist_ref=V(0, 0, 1)))
    phis = [math.radians(lerp(12, 168, k / 16)) for k in range(17)]
    OCCLUDERS.append(tube('Strap B', [on_coat(p, strap_z(p, math.pi), 1.085) for p in phis], [(0.012, 0.0055)] * 17, 8,
                          twist_ref=V(0, 0, 1)))
    sphere('Strap buckle', on_coat(math.radians(-60), strap_z(math.radians(-60), 0.0), 1.13), (0.012, 0.007, 0.012), 5, 8)
    phi = math.radians(128)
    at = on_coat(phi, WAIST_Z - 0.04, 1.2)
    pouch = sphere('Pouch', at, (0.042, 0.02, 0.034), 8, 12)
    turn_about_z(pouch, at, math.degrees(phi) - 90)
    sphere('Pouch clasp', on_coat(phi, WAIST_Z - 0.03, 1.36), (0.008, 0.008, 0.008), 5, 8)


def build_cape():
    """The short cape over the left shoulder only: from round the collar's base over the shoulder and the upper arm,
    across the back to just past the spine, its hem lowest over the arm; pinned at the front by a silver brooch."""
    count = 30
    a0, a1 = math.radians(-58), math.radians(108)      # the ellipse's angle from +X (Nix's left), the front is -90
    levels = [  # fraction up (0 hem, 1 top), centre x, centre y, radius x, radius y
        (0.0, 0.07, 0.024, 0.2, 0.128),
        (0.3, 0.064, 0.022, 0.19, 0.122),
        (0.58, 0.052, 0.018, 0.17, 0.11),
        (0.8, 0.036, 0.014, 0.142, 0.097),
        (1.0, 0.016, 0.012, 0.092, 0.08),
    ]
    top = 0.902

    def hem(phi):
        arm = max(0.0, math.cos(phi)) ** 2           # lowest over the arm, at the side
        return 0.715 - 0.07 * arm + 0.012 * math.sin(9 * phi + 0.5) * (0.4 + 0.6 * arm)

    rings = []
    for t, cx, cy, rx, ry in levels:
        ring = []
        for i in range(count):
            phi = lerp(a0, a1, i / (count - 1))
            z = lerp(hem(phi), top, t ** 0.9)
            ring.append(V(cx + rx * math.cos(phi), cy + ry * math.sin(phi), z))
        rings.append(ring)
    OCCLUDERS.append(loft('Cape', rings, closed=False))
    sphere('Brooch', V(0.074, -0.062, 0.872), (0.017, 0.008, 0.017), 8, 12)


def build_scarf_and_pendant():
    """The one warm accent: a blood-red scarf wound round the throat inside the collar, knotted at the right of the
    throat, its tail over the right shoulder and down the back. The mirror pendant on its chain over the shirt."""
    ring = []
    for i in range(29):
        a = 2 * math.pi * i / 28
        front = max(0.0, -math.sin(a))
        ring.append(V(0.064 * math.cos(a), 0.004 + 0.06 * math.sin(a), 0.905 - 0.018 * front + 0.006 * math.sin(3 * a)))
    OCCLUDERS.append(tube('Scarf', ring, [0.024] * 29, 10, cap_start=False, cap_end=False, twist_ref=V(0, 0, 1)))
    sphere('Scarf knot', V(-0.04, -0.062, 0.878), (0.03, 0.026, 0.028), 8, 12)
    tube('Scarf drape', [V(-0.03, -0.072, 0.87), V(-0.02, -0.084, 0.84), V(-0.012, -0.088, 0.81)],
         [(0.01, 0.022), (0.008, 0.02), (0.004, 0.012)], 8, cap_end=False, twist_ref=V(0, -1, 0))
    # The tail's face turns to the front and back (its width upright), so it reads as a ribbon, not a rod.
    tube('Scarf tail', SCARF_PATH, [(0.006, 0.021), (0.006, 0.026), (0.006, 0.029), (0.005, 0.03), (0.005, 0.03),
                                    (0.005, 0.028), (0.004, 0.025), (0.004, 0.018)], 8, twist_ref=V(0, 1, 0))
    chain = [V(0.042, 0.02, 0.9), V(0.05, -0.05, 0.86), V(0.026, -0.082, 0.81), V(0.0, -0.088, 0.79),
             V(-0.026, -0.082, 0.81), V(-0.05, -0.05, 0.86), V(-0.042, 0.02, 0.9)]
    tube('Chain', chain, [0.0032] * len(chain), 5, cap_start=False, cap_end=False)
    centre = V(0, -0.091, 0.768)
    rim = [centre + V(0.021 * math.cos(2 * math.pi * i / 18), 0, 0.023 * math.sin(2 * math.pi * i / 18)) for i in range(19)]
    tube('Pendant rim', rim, [0.0052] * 19, 6, cap_start=False, cap_end=False, twist_ref=V(0, -1, 0))
    sphere('Pendant', centre + V(0, -0.002, 0), (0.019, 0.006, 0.021), 8, 14)


# The tail from the knot at the right of the throat, blown out past the right shoulder (the design sheet's front view)
# and drooping; the clips swing it back with the run and stream it behind the dash.
SCARF_PATH = [V(-0.058, -0.04, 0.892), V(-0.1, -0.012, 0.888), V(-0.15, 0.018, 0.874), V(-0.2, 0.046, 0.846),
              V(-0.246, 0.068, 0.812), V(-0.286, 0.084, 0.778), V(-0.322, 0.094, 0.748), V(-0.352, 0.1, 0.728)]


def build_daggers():
    """Each dagger in its rest fist: a leaf-shaped blade of diamond section (flat-shaded, so its two faces catch the
    light differently and read as steel), a silver guard across it, a dark grip and a silver pommel."""
    for s in ('L', 'R'):
        g, d, k = GRIP[s], DAGGER_DIR, KNUCKLES[s]
        flat = d.cross(k).normalized()
        length = BLADE[s]
        rings = []
        steps = 8
        for i in range(steps + 1):
            t = i / steps
            width = 0.02 * (1 - t ** 1.6) * (1 + 0.25 * math.sin(math.pi * min(1.0, t * 1.6)))
            thick = 0.0085 * (1 - t ** 1.3)
            c = g + d * (BLADE_START + length * t)
            rings.append([c + k * max(width, 0.0008), c + flat * max(thick, 0.0004), c - k * max(width, 0.0008),
                          c - flat * max(thick, 0.0004)])
        loft('Blade ' + s, rings, closed=True, cap_start=True, cap_end=True, smooth_shade=False)
        tube('Guard ' + s, [g + d * 0.036 - k * 0.026, g + d * 0.036, g + d * 0.036 + k * 0.026], [0.0062] * 3, 6)
        tube('Grip ' + s, [g - d * 0.034, g + d * 0.032], [0.0085, 0.0085], 8)
        sphere('Pommel ' + s, g - d * 0.042, (0.011, 0.011, 0.011), 6, 10)


build_head()
build_hair()


# The family's proportions: in review (the line-up beside Ilya and the Vanguard) the head read small against their big
# "dark cute" heads, so the head, the face and the hair grow by HEAD_GROWTH about the top of the neck.
HEAD_GROWTH = 1.16
HEAD_PIVOT = V(0, -0.008, 0.955)


def grow(v):
    return HEAD_PIVOT + (Vector(v) - HEAD_PIVOT) * HEAD_GROWTH


def is_head_part(name):
    return name in ('Head', 'Eye L', 'Eye R', 'Brow L', 'Nose', 'Mouth', 'Hair') or name.startswith(
        ('Fringe', 'Side lock', 'Spike', 'Crown'))


for _name, _obj in PARTS.items():
    if is_head_part(_name):
        for _v in _obj.data.vertices:
            _v.co = grow(_v.co)
        _obj.data.update()

build_body()
build_coat()
build_cape()
build_scarf_and_pendant()
build_daggers()


def material_of(name):
    exact = {
        'Head': 'skin', 'Nose': 'skin', 'Neck': 'skin', 'Fist L': 'skin', 'Fist R': 'skin', 'Eye L': 'eye',
        'Eye R': 'eye', 'Brow L': 'hair', 'Mouth': 'lips', 'Hair': 'hair', 'Shirt': 'dark', 'Coat body': 'coat',
        'Collar': 'collar', 'Cape': 'cape', 'Scarf': 'scarf', 'Scarf knot': 'scarf', 'Scarf drape': 'scarf',
        'Scarf tail': 'scarf', 'Chain': 'silver', 'Pendant rim': 'silver', 'Pendant': 'mirror', 'Brooch': 'silver',
        'Belt': 'leather', 'Belt buckle': 'silver', 'Strap A': 'leather', 'Strap B': 'leather', 'Strap buckle': 'silver',
        'Pouch': 'leather', 'Pouch clasp': 'silver',
    }
    if name in exact:
        return exact[name]
    for prefix, key in (('Fringe', 'hair'), ('Side lock', 'hair'), ('Spike', 'hair'), ('Crown', 'hair'),
                        ('Leg', 'dark'), ('Foot', 'leather'), ('Boot buckle', 'silver'), ('Boot cuff', 'cuff'), ('Boot', 'leather'),
                        ('Sleeve', 'sleeve'), ('Bracer buckle', 'silver'), ('Bracer', 'leather'),
                        ('Coat skirt', 'skirt'), ('Blade', 'steel'), ('Guard', 'silver'), ('Grip', 'leather'),
                        ('Pommel', 'silver')):
        if name.startswith(prefix):
            return key
    raise RuntimeError('No material for ' + name)


for name, obj in PARTS.items():
    obj.data.materials.append(MATERIALS[material_of(name)])
# Small and glinting parts carry no contour: a dark ring round a buckle or the pendant's glass reads as a hole.
NO_CONTOUR = {'Eye L', 'Eye R', 'Brow L', 'Mouth', 'Nose', 'Chain', 'Pendant', 'Belt buckle', 'Strap buckle',
              'Pouch clasp', 'Brooch'} | {n for n in PARTS if 'buckle' in n.lower() or n.startswith('Boot strap')}
SUBDIVIDE = {'Head', 'Hair', 'Shirt', 'Coat body', 'Coat skirt L', 'Coat skirt R', 'Collar', 'Cape', 'Sleeve L',
             'Sleeve R', 'Bracer L', 'Bracer R', 'Fist L', 'Fist R', 'Leg L', 'Leg R', 'Boot L', 'Boot R', 'Foot L',
             'Foot R', 'Scarf', 'Scarf tail', 'Scarf knot', 'Pouch', 'Neck'}
SUBDIVIDE_TWICE = {'Head', 'Hair', 'Coat skirt L', 'Coat skirt R', 'Cape', 'Coat body'}


# ---------------------------------------------------------------------------------------------------------------------
# Rig: BuildBlenderArcanist.py's skeleton and IK, with the coat's four panels, the cape, the scarf's tail and the fringe
# ---------------------------------------------------------------------------------------------------------------------
arm_data = bpy.data.armatures.new('Nix rig')
RIG = bpy.data.objects.new('Nix', arm_data)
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
bone('pelvis', (0, 0, HIP_Z), (0, 0, 0.64), 'root')
bone('spine', (0, 0, 0.64), (0, 0, 0.75), 'pelvis')
bone('chest', (0, 0, 0.75), (0, 0, 0.88), 'spine')
bone('neck', (0, 0, 0.88), (0, -0.006, 0.965), 'chest')
bone('head', (0, -0.006, 0.965), (0, -0.006, 1.2), 'neck')
bone('fringe', tuple(grow(V(0.0, -0.09, 1.12))), tuple(grow(V(-0.06, -0.1, 0.98))), 'head')
for side, s in ((1, 'L'), (-1, 'R')):
    sh = SHOULDER if side > 0 else mirror_x(SHOULDER)
    el = ELBOW if side > 0 else mirror_x(ELBOW)
    wr = WRIST if side > 0 else mirror_x(WRIST)
    he = HAND_END if side > 0 else mirror_x(HAND_END)
    bone('upper_arm.' + s, sh, el, 'chest')
    bone('forearm.' + s, el, wr, 'upper_arm.' + s)
    bone('hand.' + s, wr, he, 'forearm.' + s)
    bone('thigh.' + s, (HIP_X * side, 0, HIP_Z), (HIP_X * side, 0, KNEE_Z), 'pelvis')
    bone('shin.' + s, (HIP_X * side, 0, KNEE_Z), (HIP_X * side, 0.004, ANKLE_Z), 'thigh.' + s)
    bone('foot.' + s, (HIP_X * side, 0.004, ANKLE_Z), (HIP_X * side, -0.08, 0.02), 'shin.' + s)
    bone('coat_front1.' + s, (0.05 * side, -0.08, 0.6), (0.1 * side, -0.13, 0.38), 'pelvis')
    bone('coat_front2.' + s, (0.1 * side, -0.13, 0.38), (0.14 * side, -0.17, 0.16), 'coat_front1.' + s)
    bone('coat_back1.' + s, (0.04 * side, 0.08, 0.6), (0.06 * side, 0.13, 0.38), 'pelvis')
    bone('coat_back2.' + s, (0.06 * side, 0.13, 0.38), (0.07 * side, 0.17, 0.14), 'coat_back1.' + s)
bone('cape1', (0.07, 0.04, 0.88), (0.13, 0.08, 0.78), 'chest')
bone('cape2', (0.13, 0.08, 0.78), (0.17, 0.1, 0.67), 'cape1')
bone('scarf1', tuple(SCARF_PATH[1]), tuple(SCARF_PATH[3]), 'neck')
bone('scarf2', tuple(SCARF_PATH[3]), tuple(SCARF_PATH[5]), 'scarf1')
bone('scarf3', tuple(SCARF_PATH[5]), tuple(SCARF_PATH[7]), 'scarf2')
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


def along_path(path, co):
    """How far along a polyline (0 to 1 by length) the point nearest co lies."""
    best, best_d, total, run = 0.0, None, 0.0, []
    for a, b in zip(path, path[1:]):
        run.append(total)
        total += (b - a).length
    for (a, b), start in zip(zip(path, path[1:]), run):
        ab = b - a
        t = max(0.0, min(1.0, (Vector(co) - a).dot(ab) / ab.length_squared))
        d = (a + ab * t - Vector(co)).length
        if best_d is None or d < best_d:
            best_d, best = d, (start + ab.length * t) / total
    return best


# ---- Weights: computed from the geometry, never painted ----
def weights_for(name, co):
    x, y, z = co
    if name in ('Head', 'Eye L', 'Eye R', 'Nose', 'Mouth', 'Brow L', 'Hair') or name.startswith(('Spike', 'Crown')):
        return {'head': 1.0}
    if name.startswith(('Fringe', 'Side lock')):
        # The locks' tips swing with the fringe bone; their roots stay on the head.
        tip = smooth(grow(V(0, 0, 1.1)).z, grow(V(0, 0, 0.98)).z, z)
        return {'head': 1 - tip, 'fringe': tip}
    if name == 'Neck':
        return {'neck': smooth(0.86, 0.95, z), 'chest': 1 - smooth(0.86, 0.95, z)}
    if name in ('Collar', 'Scarf', 'Scarf knot', 'Scarf drape'):
        neck = smooth(0.86, 0.93, z)
        return {'neck': neck, 'chest': 1 - neck}
    if name == 'Scarf tail':
        t = along_path(SCARF_PATH, co)
        w1, w2, w3 = smooth(0.04, 0.2, t), smooth(0.36, 0.54, t), smooth(0.64, 0.8, t)
        return {'neck': 1 - w1, 'scarf1': w1 * (1 - w2), 'scarf2': w2 * (1 - w3), 'scarf3': w3}
    if name in ('Chain', 'Pendant', 'Pendant rim', 'Brooch'):
        return {'chest': 1.0}
    if name.startswith(('Blade', 'Guard', 'Grip', 'Pommel', 'Fist')):
        return {'hand.' + name[-1]: 1.0}
    if name.startswith(('Sleeve', 'Bracer')):
        s = name[-1]
        sh = SHOULDER if s == 'L' else mirror_x(SHOULDER)
        wr = WRIST if s == 'L' else mirror_x(WRIST)
        along = (Vector(co) - sh).dot((wr - sh).normalized()) / (wr - sh).length
        fore = smooth(0.4, 0.6, along)
        torso = 1 - smooth(-0.05, 0.14, along)
        hand = smooth(0.98, 1.1, along)
        return {'chest': torso, 'upper_arm.' + s: (1 - fore) * (1 - torso),
                'forearm.' + s: fore * (1 - torso) * (1 - hand), 'hand.' + s: hand * (1 - torso)}
    if name.startswith('Leg'):
        s = name[-1]
        shin = smooth(0.33, 0.27, z)
        pelvis = smooth(0.51, 0.57, z)
        return {'shin.' + s: shin, 'thigh.' + s: (1 - shin) * (1 - pelvis), 'pelvis': pelvis}
    if name.startswith('Foot'):
        s = name[-1]
        foot = smooth(0.075, 0.03, z) if z > 0.03 else 1.0
        return {'foot.' + s: foot, 'shin.' + s: 1 - foot}
    if name.startswith(('Boot', 'Boot cuff', 'Boot strap', 'Boot buckle')):
        s = 'L' if x > 0 else 'R'
        foot = smooth(0.08, 0.04, z) if z > 0.04 else 1.0
        return {'foot.' + s: foot, 'shin.' + s: 1 - foot}
    if name in ('Belt', 'Belt buckle', 'Pouch', 'Pouch clasp'):
        return {'pelvis': 1.0}
    if name in ('Shirt', 'Coat body', 'Strap A', 'Strap B', 'Strap buckle'):
        pelvis = smooth(0.66, 0.59, z)
        chest = smooth(0.7, 0.8, z)
        neck = smooth(0.875, 0.9, z)
        return {'pelvis': pelvis, 'spine': (1 - pelvis) * (1 - chest), 'chest': chest * (1 - neck), 'neck': neck}
    if name == 'Cape':
        # The top rides the chest; over the arm it follows the upper arm part of the way (so a raised arm lifts it rather
        # than passing through); the rest hangs on the cape's two bones.
        down = 1 - smooth(0.74, 0.88, z)
        arm = 0.6 * max(0.0, x - 0.06) / 0.2 * smooth(0.86, 0.76, z)
        arm = min(0.6, arm)
        low = smooth(0.79, 0.7, z)
        rest = 1 - arm
        return {'chest': rest * (1 - down), 'cape1': rest * down * (1 - low), 'cape2': rest * down * low,
                'upper_arm.L': arm}
    if name.startswith('Coat skirt'):
        t = (WAIST_Z + 0.012 - z) / (WAIST_Z + 0.012 - 0.15)
        top = 1 - smooth(0.0, 0.22, t)
        upper = 1 - smooth(0.25, 0.7, t)
        s = 'L' if x > 0 else 'R'
        a = math.degrees(math.atan2(abs(x), -y))        # 0 at the front, 180 at the back seam
        front = max(0.0, math.cos(math.radians(a - 40))) ** 2
        back = max(0.0, math.cos(math.radians(a - 150))) ** 2
        total = front + back + 1e-6
        rest = 1 - top
        w = {'pelvis': top}
        for key, share in (('coat_front%d.' + s, front / total), ('coat_back%d.' + s, back / total)):
            w[key % 1] = rest * share * upper
            w[key % 2] = rest * share * (1 - upper)
        return w
    raise RuntimeError('No weights for ' + name)


def bind(obj):
    weights = {}
    for v in obj.data.vertices:
        for b, w in weights_for(obj.name, v.co).items():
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
CONTOUR = 0.0085


def finish_modifiers(obj):
    if obj.name in SUBDIVIDE:
        sub = obj.modifiers.new('Smooth', 'SUBSURF')
        sub.levels = sub.render_levels = 2 if obj.name in SUBDIVIDE_TWICE else 1
        sub.quality = 3
    clamp = obj.modifiers.new('Floor', 'NODES')
    clamp.node_group = FLOOR
    if obj.name not in NO_CONTOUR:
        obj.data.materials.append(MATERIALS['outline'])
        hull = obj.modifiers.new('Contour', 'SOLIDIFY')
        hull.thickness = CONTOUR * (0.6 if obj.name.startswith(('Blade', 'Guard', 'Pommel', 'Grip')) else 1.0)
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
    leans a raised bone to Nix's left (a hanging one swings to its right), +z turns it to the left."""
    return (Matrix.Rotation(math.radians(z), 3, 'Z') @ Matrix.Rotation(math.radians(y), 3, 'Y')
            @ Matrix.Rotation(math.radians(x), 3, 'X'))


class Pose:
    def __init__(self):
        self.rot = {}
        self.offset = Vector()
        self.feet = {}            # 'L'/'R' -> (ankle target, foot pitch degrees, foot yaw degrees)
        self.hands = {}           # 'L'/'R' -> (fist target, 3x3 world rotation of the hand, elbow pole)
        self.mirror = 1.0         # the pendant's glass
        self.smear = {}           # 'L'/'R' -> [(base, tip)] in the rig's space, oldest first

    def add(self, bone_name, m):
        self.rot[bone_name] = m @ self.rot.get(bone_name, Matrix.Identity(3))


def frame_from(direction, hinge):
    y = direction.normalized()
    x = (hinge - y * hinge.dot(y)).normalized()
    z = x.cross(y)
    return Matrix((x, y, z)).transposed()


def basis(d, k):
    d = d.normalized()
    k = (k - d * k.dot(d)).normalized()
    return Matrix((d, k, d.cross(k))).transposed()


def held(s, blade, knuckles):
    """The hand's rotation that points its dagger along `blade` (rig space), the back of the hand turned toward
    `knuckles` as far as the blade allows."""
    return basis(blade, knuckles) @ basis(DAGGER_DIR, KNUCKLES[s]).transposed()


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
            W_total = Wp @ R
        else:
            R = Wp.inverted() @ W_total
        D = Matrix.Translation(h) @ R.to_4x4() @ Matrix.Translation(-h)
        if b == 'pelvis':
            D = Matrix.Translation(self.pose.offset) @ D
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
        target, pitch, yaw = self.pose.feet[s]
        hip = self.G['pelvis'] @ REST['thigh.' + s].to_translation()
        knee0 = REST['shin.' + s].to_translation()
        ankle0 = REST['foot.' + s].to_translation()
        l1 = (knee0 - REST['thigh.' + s].to_translation()).length
        l2 = (ankle0 - knee0).length
        yawm = rot(z=yaw)
        pole = yawm @ Vector((0, -1, 0.15))
        knee, ankle, hinge = two_bone(hip, Vector(target), l1, l2, pole)
        rest_pole = Vector((0, -1, 0.15))
        _, _, rest_hinge = two_bone(REST['thigh.' + s].to_translation(), ankle0, l1, l2, rest_pole)
        thigh_dir0 = knee0 - REST['thigh.' + s].to_translation()
        shin_dir0 = ankle0 - knee0
        W_thigh = frame_from(knee - hip, hinge) @ frame_from(thigh_dir0, rest_hinge).transposed()
        W_shin = frame_from(ankle - knee, hinge) @ frame_from(shin_dir0, rest_hinge).transposed()
        W_foot = yawm @ rot(x=pitch)
        return {'thigh.' + s: W_thigh, 'shin.' + s: W_shin, 'foot.' + s: W_foot}

    def arm(self, s):
        target, hand_rot, pole = self.pose.hands[s]
        shoulder = self.G['chest'] @ REST['upper_arm.' + s].to_translation()
        el0 = REST['forearm.' + s].to_translation()
        wr0 = REST['hand.' + s].to_translation()
        sh0 = REST['upper_arm.' + s].to_translation()
        l1 = (el0 - sh0).length
        l2 = (wr0 - el0).length
        # The target is the fist (the dagger's grip); the wrist follows from the hand's own rotation.
        wrist_target = Vector(target) - hand_rot @ (GRIP[s] - wr0)
        elbow, wrist, hinge = two_bone(shoulder, wrist_target, l1, l2, Vector(pole))
        rest_pole = Vector((0.3 if s == 'L' else -0.3, 1, -0.1))
        _, _, rest_hinge = two_bone(sh0, wr0, l1, l2, rest_pole)
        W_upper = frame_from(elbow - shoulder, hinge) @ frame_from(el0 - sh0, rest_hinge).transposed()
        W_fore = frame_from(wrist - elbow, hinge) @ frame_from(wr0 - el0, rest_hinge).transposed()
        return {'upper_arm.' + s: W_upper, 'forearm.' + s: W_fore, 'hand.' + s: hand_rot}


def rig_matrix():
    return Matrix.LocRotScale(RIG.location, RIG.rotation_euler, RIG.scale)


TIP_REST = {s: GRIP[s] + DAGGER_DIR * (BLADE_START + BLADE[s]) for s in ('L', 'R')}
BASE_REST = {s: GRIP[s] + DAGGER_DIR * BLADE_START for s in ('L', 'R')}


def blade_ends(pose):
    """Each dagger's blade base and tip in the rig's space for a pose: {'L': (base, tip), 'R': ...}."""
    solver = Solver(pose)
    solver.solve()
    return {s: (solver.G['hand.' + s] @ BASE_REST[s], solver.G['hand.' + s] @ TIP_REST[s]) for s in ('L', 'R')}


SMEAR_SAMPLES = 10


def build_smear(s):
    n = SMEAR_SAMPLES + 1
    verts = [V(0, 0, 0)] * (2 * n)
    faces = [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(n - 1)]
    mesh = bpy.data.meshes.new('Dagger smear ' + s)
    mesh.from_pydata([tuple(v) for v in verts], [], faces)
    layer = mesh.uv_layers.new(name='UVMap')
    for poly in mesh.polygons:
        for loop_index in poly.loop_indices:
            index = mesh.loops[loop_index].vertex_index
            layer.data[loop_index].uv = ((index // 2) / (n - 1), float(index % 2))
    mesh.materials.append(MATERIALS['smear'])
    obj = bpy.data.objects.new('Dagger smear ' + s, mesh)
    collection.objects.link(obj)
    obj.parent = RIG
    return obj


SMEARS = {s: build_smear(s) for s in ('L', 'R')}


def apply(pose):
    solver = Solver(pose)
    basis_ = solver.solve()
    for b, m in basis_.items():
        RIG.pose.bones[b].matrix_basis = m
    MATERIALS['mirror'].node_tree.nodes['Mirror strength'].outputs[0].default_value = pose.mirror
    for s, obj in SMEARS.items():
        mesh = obj.data
        sweep = pose.smear.get(s)
        if sweep:
            n = len(sweep)
            for i in range(SMEAR_SAMPLES + 1):
                t = i / SMEAR_SAMPLES
                f = t * (n - 1)
                j = min(int(f), n - 2) if n > 1 else 0
                w = f - j if n > 1 else 0.0
                base = sweep[j][0].lerp(sweep[min(j + 1, n - 1)][0], w)
                tip = sweep[j][1].lerp(sweep[min(j + 1, n - 1)][1], w)
                # A narrow crescent along the tip's path: a third of the blade wide at the blade, a sliver at its tail.
                inner = tip.lerp(base, 0.06 + 0.3 * t ** 1.3)
                mesh.vertices[2 * i].co = inner
                mesh.vertices[2 * i + 1].co = tip + (tip - base).normalized() * 0.015
            obj.hide_render = False
        else:
            for v in mesh.vertices:
                v.co = V(0, 0, 0)
            obj.hide_render = True
        mesh.update()
    return basis_


# ---------------------------------------------------------------------------------------------------------------------
# The clips. Every function returns a Pose for a frame; the stance is shared.
# ---------------------------------------------------------------------------------------------------------------------
def cloth(p, cape=0.0, cape_out=0.0, scarf=0.0, lift=0.0, wave=0.0, fringe=0.0, pitch=0.0):
    """The loose cloth and hair, in degrees: the cape swung back (+) and out to the left; the scarf's tail (blown out
    to the right) swung back (+), lifted (+) or drooping (-), and waving along its length, pitched (pitch, about the
    rig's x) against a body bent over so it still falls; the fringe swung back."""
    p.add('cape1', rot(x=cape * 0.55, y=-cape_out * 0.6))
    p.add('cape2', rot(x=cape * 0.45, y=-cape_out * 0.4))
    p.add('scarf1', rot(x=pitch, z=-scarf * 0.55, y=lift * 0.5 + wave * 0.3))
    p.add('scarf2', rot(z=-scarf * 0.3, y=lift * 0.3 - wave))
    p.add('scarf3', rot(z=-scarf * 0.15, y=lift * 0.2 + wave))
    p.add('fringe', rot(x=fringe))


def guard(p, breath=0.0):
    """The daggers held low in reverse grip, blades down and out past the hips, as on the design sheet."""
    p.hands['R'] = (V(-0.198, -0.07, 0.548 + 0.004 * breath), held('R', V(-0.5, 0.22, -0.84), V(-0.8, -0.55, 0.1)),
                    (-0.7, 0.7, -0.2))
    p.hands['L'] = (V(0.2, -0.045, 0.556 + 0.005 * breath), held('L', V(0.52, 0.3, -0.8), V(0.8, -0.55, 0.1)),
                    (0.7, 0.7, -0.2))


def stance(breath=0.0, sway=0.0):
    p = Pose()
    # Light on its feet and a little forward, as if mid-errand: the weight on the right leg, the hips turned a little,
    # the head cocked (wry).
    p.add('pelvis', rot(x=2, y=-2.5, z=-5))
    p.add('spine', rot(x=5 + 0.5 * breath, y=2))
    p.add('chest', rot(x=6 - 1.2 * breath, z=7))
    p.add('neck', rot(x=4))
    p.add('head', rot(x=-12 + 1.0 * breath, y=-6, z=-3))
    p.offset = V(-0.012 + 0.003 * sway, 0, 0.003 * breath)
    p.feet['R'] = (V(-0.07, -0.035, ANKLE_Z), 0, -12)
    p.feet['L'] = (V(0.088, 0.045, ANKLE_Z), 0, 16)
    guard(p, breath)
    return p


def idle(k, n):
    b = math.sin(2 * math.pi * k / n)
    sway = math.sin(2 * math.pi * k / n + 1.1)
    p = stance(b, sway)
    # A breeze through the idle: the cape and the scarf's tail lift and fall a beat apart; the fringe stirs.
    cloth(p, cape=4 + 3 * sway, cape_out=2 + 2 * b, scarf=24 + 6 * math.sin(2 * math.pi * k / n + 2.2),
          lift=-34 + 6 * sway, wave=10 * math.sin(2 * math.pi * k / n + 0.4), fringe=2 * b)
    # The mirror catches the light once a loop (docs/46: a glint at 80 pixels).
    p.mirror = [1.0, 1.0, 1.25, 1.7, 1.25, 1.0, 1.0, 1.0][k % 8]
    return p


def walk_legs(p, phase, lean=12.0):
    """The run's lower body and its weight: distance-driven, two steps a cycle, the right foot's contact at 0."""
    bob = -0.026 * (0.5 + 0.5 * math.cos(4 * math.pi * (phase - 0.07)))
    p.offset = V(0.006 * math.sin(2 * math.pi * phase), 0, bob - 0.012)
    excursion = STRIDE * DUTY / 2
    for s, offset, x in (('R', 0.0, -0.064), ('L', 0.5, 0.064)):
        q = (phase + offset) % 1.0
        if q < DUTY:       # planted: slides back at the floor's speed
            t = q / DUTY
            y = lerp(-excursion, excursion, t)
            z = ANKLE_Z
            pitch = lerp(-8, 12, smooth(0.6, 1.0, t))
        else:              # swinging through, lifted: a light run
            t = (q - DUTY) / (1 - DUTY)
            y = lerp(excursion, -excursion, smooth(0.0, 1.0, t))
            z = ANKLE_Z + 0.095 * math.sin(math.pi * t) ** 1.1
            pitch = lerp(34, -14, t)
        p.feet[s] = (V(x, y, z), pitch, 0)
    swing = math.cos(2 * math.pi * phase)      # +1 at the right foot's contact (the right leg forward)
    p.add('pelvis', rot(x=3, z=7 * swing))
    p.add('spine', rot(x=lean * 0.45, z=-4 * swing))
    p.add('chest', rot(x=lean * 0.4, z=-6 * swing))
    p.add('neck', rot(x=2))
    p.add('head', rot(x=-lean * 0.7, z=3 * swing))
    # The coat's front panels kick with their legs a moment late; its back panels trail and flutter.
    lag = 2 * math.pi * (phase - 0.07)
    p.add('coat_front1.R', rot(x=-16 * math.cos(lag)))
    p.add('coat_front2.R', rot(x=-12 * math.cos(lag - 0.5)))
    p.add('coat_front1.L', rot(x=16 * math.cos(lag)))
    p.add('coat_front2.L', rot(x=12 * math.cos(lag - 0.5)))
    flutter = math.cos(4 * math.pi * (phase - 0.12))
    for s, sign in (('L', 1), ('R', -1)):
        p.add('coat_back1.' + s, rot(x=14 + 3 * flutter, y=-3 * sign * swing))
        p.add('coat_back2.' + s, rot(x=12 + 7 * flutter))
    cloth(p, cape=16 + 5 * flutter, cape_out=3, scarf=50 + 8 * flutter, lift=4,
          wave=12 * math.cos(4 * math.pi * (phase - 0.25)), fringe=6 + 2 * flutter)
    return swing


def walk(k, n):
    phase = k / n
    p = stance()
    p.rot = {}
    swing = walk_legs(p, phase)
    # The fists swing low against their legs, the blades trailing back along the run.
    p.hands['R'] = (V(-0.19, 0.065 * swing - 0.01, 0.57 + 0.012 * abs(swing)),
                    held('R', V(-0.3, 0.6, -0.74), V(-0.85, -0.4, 0.2)), (-0.7, 0.8, -0.1))
    p.hands['L'] = (V(0.19, -0.065 * swing - 0.01, 0.57 + 0.012 * abs(swing)),
                    held('L', V(0.3, 0.6, -0.74), V(0.85, -0.4, 0.2)), (0.7, 0.8, -0.1))
    p.mirror = 1.1
    return p


# The strike: both daggers crossing in a reverse-grip cut. Each fist sweeps from high on its own side across the body
# and down to the other hip, its blade trailing; the clip begins at the crossing, as the damage has already landed
# (VanguardAnimator.Attacked), then the follow-through, the overshoot, the recoil and the settle.
STRIKE_WINDUP = dict(twist=-8, lean=-4, R=(-0.26, -0.07, 0.83), bR=(-0.35, 0.1, -0.93), L=(0.26, -0.05, 0.82),
                     bL=(0.35, 0.1, -0.93))
STRIKE_KEYS = [
    dict(twist=4, lean=12, R=(0.04, -0.235, 0.69), bR=(-0.62, -0.45, -0.64), L=(-0.05, -0.22, 0.665),
         bL=(0.62, -0.45, -0.64)),   # the crossing: forearms and blades in an X
    dict(twist=8, lean=17, R=(0.15, -0.18, 0.575), bR=(-0.78, -0.2, -0.6), L=(-0.15, -0.17, 0.585),
         bL=(0.78, -0.2, -0.6)),     # the follow-through: each fist at the other hip
    dict(twist=9, lean=15, R=(0.17, -0.13, 0.55), bR=(-0.72, 0.1, -0.68), L=(-0.17, -0.12, 0.56),
         bL=(0.72, 0.1, -0.68)),     # the overshoot
    dict(twist=4, lean=8, R=(-0.04, -0.16, 0.57), bR=(-0.6, 0.15, -0.78), L=(0.04, -0.15, 0.575),
         bL=(0.6, 0.2, -0.77)),      # the recoil: the fists come back past the middle
    dict(twist=1, lean=4, R=(-0.17, -0.1, 0.55), bR=(-0.52, 0.2, -0.83), L=(0.17, -0.08, 0.556),
         bL=(0.52, 0.28, -0.8)),     # the settle, near the guard
]


def lerp_key(a, b, t):
    out = {}
    for key in a:
        if isinstance(a[key], tuple):
            out[key] = tuple(lerp(x, y, t) for x, y in zip(a[key], b[key]))
        else:
            out[key] = lerp(a[key], b[key], t)
    return out


def strike_upper(p, key):
    twist, lean = key['twist'], key['lean']
    p.add('spine', rot(x=lean * 0.45, z=twist * 0.4))
    p.add('chest', rot(x=lean * 0.55, z=twist * 0.6))
    p.add('head', rot(x=-lean * 0.7, z=-twist * 0.6))
    p.hands['R'] = (V(*key['R']), held('R', V(*key['bR']), V(-0.6, -0.8, 0.25)), (-0.9, 0.5, -0.3))
    p.hands['L'] = (V(*key['L']), held('L', V(*key['bL']), V(0.6, -0.8, 0.25)), (0.9, 0.5, -0.3))


def swept(keys_from, keys_to, base_pose):
    """Both blades' sweeps from one key to the next, sampled: {'L': [(base, tip)], 'R': ...} in the rig's space."""
    out = {'L': [], 'R': []}
    for i in range(SMEAR_SAMPLES + 1):
        q = base_pose()
        key = lerp_key(keys_from, keys_to, i / SMEAR_SAMPLES)
        # The fists travel an arc bowed forward, not a straight line, so the cut's crescent curves.
        bow = math.sin(math.pi * i / SMEAR_SAMPLES)
        for s in ('L', 'R'):
            key[s] = (key[s][0], key[s][1] - 0.05 * bow, key[s][2] + 0.02 * bow)
        strike_upper(q, key)
        ends = blade_ends(q)
        for s in ('L', 'R'):
            out[s].append(ends[s])
    return out


def strike_stance():
    p = stance()
    p.feet['R'] = (V(-0.085, -0.1, ANKLE_Z), 0, -14)
    p.feet['L'] = (V(0.09, 0.085, ANKLE_Z), 0, 18)
    p.offset = V(-0.004, -0.01, -0.012)
    return p


def strike(k, n):
    key = STRIKE_KEYS[k]
    p = strike_stance()
    strike_upper(p, key)
    cloth(p, cape=6 + key['lean'] * 0.6, cape_out=4, scarf=30 + key['lean'], lift=-22, wave=8, fringe=4 - key['lean'] * 0.3)
    p.add('coat_back1.L', rot(x=5))
    p.add('coat_back1.R', rot(x=5))
    if k < 3:
        previous = STRIKE_WINDUP if k == 0 else STRIKE_KEYS[k - 1]
        p.smear = swept(previous, key, strike_stance)
        if k == 2:      # the overshoot's smear is the tail of the cut: short
            p.smear = {s: sweep[SMEAR_SAMPLES // 2:] for s, sweep in p.smear.items()}
    return p


def walk_strike(k, n):
    """The run's legs and weight under the cut at the crossing, smears and all: shown for a strike's duration while
    Nix runs, so the stride never stops for an attack."""
    p = walk(k, n)
    strike_upper(p, STRIKE_KEYS[0])
    p.smear = swept(STRIKE_WINDUP, STRIKE_KEYS[0], lambda: walk(k, n))
    return p


# Phase Dash (docs/46), the cast clip: a low lunge along the heading - the coil, the lunge with the back foot leaving
# the floor, the stretch at the peak, the landing's brake and the recovery - the coat, the cape and the scarf streaming
# back. The root stays on the floor origin: the game moves the hero 3 units in 0.2 s.
CAST_KEYS = [
    dict(drop=0.05, lean=20, fwd=0.015, reach=0.15, lift=0.0, stream=0.45, arms=0.4),
    dict(drop=0.085, lean=32, fwd=0.04, reach=0.85, lift=0.45, stream=1.0, arms=1.0),
    dict(drop=0.095, lean=36, fwd=0.05, reach=1.0, lift=1.0, stream=1.15, arms=1.0),
    dict(drop=0.06, lean=18, fwd=0.025, reach=0.55, lift=0.15, stream=0.8, arms=0.6),
    dict(drop=0.02, lean=7, fwd=0.008, reach=0.15, lift=0.0, stream=0.4, arms=0.2),
]


def cast(k, n):
    c = CAST_KEYS[k]
    p = stance()
    p.rot = {}
    lean, reach, lift, stream, arms = c['lean'], c['reach'], c['lift'], c['stream'], c['arms']
    p.offset = V(0, -c['fwd'], -c['drop'])
    p.add('pelvis', rot(x=lean * 0.25))
    p.add('spine', rot(x=lean * 0.4))
    p.add('chest', rot(x=lean * 0.35))
    p.add('neck', rot(x=-lean * 0.2))
    p.add('head', rot(x=-lean * 0.6))
    # The front foot reaches ahead, the knee bent; the back leg stretches behind and its foot leaves the floor.
    p.feet['R'] = (V(-0.07, lerp(-0.05, -0.22, reach), ANKLE_Z), lerp(0, -8, reach), -6)
    p.feet['L'] = (V(0.075, lerp(0.07, 0.3, reach), ANKLE_Z + 0.11 * lift), lerp(0, 55, lift), 6)
    # Both arms swept back and low, the blades trailing along the forearms: speed.
    p.hands['R'] = (V(-0.17, lerp(-0.07, 0.15, arms), lerp(0.55, 0.6, arms)),
                    held('R', V(-0.25, lerp(0.22, 0.85, arms), lerp(-0.84, -0.4, arms)), V(-0.9, 0.2, 0.3)),
                    (-0.7, 0.6, 0.2))
    p.hands['L'] = (V(0.175, lerp(-0.045, 0.16, arms), lerp(0.556, 0.61, arms)),
                    held('L', V(0.25, lerp(0.3, 0.85, arms), lerp(-0.8, -0.4, arms)), V(0.9, 0.2, 0.3)),
                    (0.7, 0.6, 0.2))
    for s, sign in (('L', 1), ('R', -1)):
        p.add('coat_back1.' + s, rot(x=12 + 42 * stream, y=-6 * sign * stream))
        p.add('coat_back2.' + s, rot(x=8 + 26 * stream))
        p.add('coat_front1.' + s, rot(x=10 + 22 * stream, y=-8 * sign * stream))
        p.add('coat_front2.' + s, rot(x=6 + 18 * stream))
    cloth(p, cape=6 + 30 * stream, cape_out=4 * stream, scarf=35 + 50 * stream, lift=6 * stream,
          wave=8 * (1 if k % 2 else -1), fringe=8 + 14 * stream)
    p.mirror = 1.2
    return p


# Quicksilver Flurry, skill 2 (docs/46: for 3 s every strike takes the primed crit; the pendant flares, the blades leave
# silver after-images). The strike crosses the daggers low and narrow; here Nix springs wide open - feet astride, the arms
# flung to a long diagonal, blades out past the hands - and the diagonal flips: right high, left high, right high, both
# wide, each flip drawing its crescents, the coat flaring round. Then it gathers back to the guard.
FLURRY_WINDUP = dict(twist=-22, lean=4, R=(-0.22, 0.02, 0.6), bR=(-0.8, 0.1, -0.6), L=(0.25, -0.08, 1.08),
                     bL=(0.55, -0.1, 0.8))
FLURRY_HIGH_R = dict(twist=20, lean=6, R=(-0.3, -0.13, 1.1), bR=(-0.72, -0.12, 0.69), L=(0.3, -0.02, 0.66),
                     bL=(0.86, 0.12, -0.5))
FLURRY_HIGH_L = dict(twist=-20, lean=8, R=(-0.31, -0.02, 0.64), bR=(-0.86, 0.12, -0.5), L=(0.29, -0.13, 1.1),
                     bL=(0.72, -0.12, 0.69))
FLURRY_OPEN = dict(twist=4, lean=0, R=(-0.35, -0.1, 0.93), bR=(-0.93, -0.12, 0.34), L=(0.35, -0.08, 0.93),
                   bL=(0.93, -0.12, 0.34))
FLURRY_GATHER = dict(twist=2, lean=8, R=(-0.24, -0.1, 0.66), bR=(-0.8, 0.0, -0.6), L=(0.24, -0.08, 0.66),
                     bL=(0.8, 0.0, -0.6))
FLURRY_KEYS = [  # the key, the one it swept from, the drop, how wide the feet stand, the coat's flare, the pendant
    (FLURRY_HIGH_R, FLURRY_WINDUP, 0.03, 0.9, 0.8, 1.8),
    (FLURRY_HIGH_L, FLURRY_HIGH_R, 0.045, 1.0, 1.0, 2.0),
    (FLURRY_HIGH_R, FLURRY_HIGH_L, 0.05, 1.0, 1.0, 2.0),
    (FLURRY_OPEN, FLURRY_HIGH_R, 0.03, 1.0, 0.9, 1.8),
    (FLURRY_GATHER, None, 0.03, 0.7, 0.55, 1.5),
    (STRIKE_KEYS[4], None, 0.01, 0.25, 0.2, 1.2),
]


def flurry_stance(k):
    _, _, drop, wide, _, _ = FLURRY_KEYS[k]
    p = stance()
    p.offset = V(0, 0, -drop)
    p.feet['R'] = (V(lerp(-0.07, -0.19, wide), -0.05, ANKLE_Z), 0, lerp(-12, -32, wide))
    p.feet['L'] = (V(lerp(0.088, 0.19, wide), 0.05, ANKLE_Z), 0, lerp(16, 34, wide))
    return p


def flurry_upper(p, key):
    """The arms flung wide: strike_upper's, with the elbows out and down and the backs of the hands turned up."""
    twist, lean = key['twist'], key['lean']
    p.add('spine', rot(x=lean * 0.45, z=twist * 0.4, y=-twist * 0.25))
    p.add('chest', rot(x=lean * 0.55, z=twist * 0.6, y=-twist * 0.25))
    p.add('head', rot(x=-lean * 0.5, z=-twist * 0.8, y=twist * 0.4))
    p.hands['R'] = (V(*key['R']), held('R', V(*key['bR']), V(-0.3, -0.9, 0.3)), (-0.5, 0.5, -0.6))
    p.hands['L'] = (V(*key['L']), held('L', V(*key['bL']), V(0.3, -0.9, 0.3)), (0.5, 0.5, -0.6))


def flurry_swept(k):
    """swept() for the flurry's arms: the two crescents from the key before to this frame's."""
    key, before = FLURRY_KEYS[k][:2]
    out = {'L': [], 'R': []}
    for i in range(SMEAR_SAMPLES + 1):
        t = i / SMEAR_SAMPLES
        q = flurry_stance(k)
        at = lerp_key(before, key, t)
        for s, side in (('L', 1), ('R', -1)):       # the fists swing out round the body, not through it
            bow = math.sin(math.pi * t)
            at[s] = (at[s][0] + 0.05 * side * bow, at[s][1] - 0.05 * bow, at[s][2])
            at['b' + s] = (at['b' + s][0] + 0.5 * side * bow, at['b' + s][1] - 0.2 * bow, at['b' + s][2])
        flurry_upper(q, at)
        ends = blade_ends(q)
        for s in ('L', 'R'):
            out[s].append(ends[s])
    return out


def skill2(k, n):
    key, before, _, _, flare, mirror = FLURRY_KEYS[k]
    p = flurry_stance(k)
    flurry_upper(p, key)
    swing = 1 if key['twist'] > 0 else -1
    for s, sign in (('L', 1), ('R', -1)):
        p.add('coat_back1.' + s, rot(x=22 * flare, y=-26 * sign * flare, z=-8 * swing * flare))
        p.add('coat_back2.' + s, rot(x=12 * flare, y=-14 * sign * flare))
        p.add('coat_front1.' + s, rot(x=-6 * flare, y=-26 * sign * flare, z=-8 * swing * flare))
        p.add('coat_front2.' + s, rot(y=-14 * sign * flare))
    cloth(p, cape=10 + 16 * flare, cape_out=30 * flare, scarf=24 + 30 * flare, lift=-20 + 30 * flare, wave=12 * swing * flare,
          fringe=6 * flare)
    p.mirror = mirror
    if before is not None:
        p.smear = flurry_swept(k)
    return p


# Mirror Riposte, skill 3 (docs/46: for 1.2 s every blow is turned away and cuts its striker). The one pose that stands
# tall and still, where everything else of Nix's leans in: side-on on straight legs, the weight on the back foot, the long
# dagger upright beside the brow like the mirror's edge - on the first frames with the half-moon its rise drew - the short
# one levelled out behind, the scarf and the coat hanging quiet, the pendant blazing. The pane of glass is the effect's.
RIPOSTE_KEYS = [  # how far into the pose, the rise, the pendant
    (0.85, 0.9, 1.9), (1.0, 1.0, 2.4), (1.0, 1.0, 2.1), (0.85, 0.8, 1.6), (0.3, 0.25, 1.2)]


def riposte(into, rise, sweep=1.0):
    """The pose, `into` it from the stance; sweep under 1 turns the long dagger back down the half-moon it rose along."""
    low = stance()
    p = Pose()
    p.add('pelvis', rot(x=lerp(2, -3, into), y=lerp(-2.5, 0, into), z=lerp(-5, 34, into)))
    p.add('spine', rot(x=lerp(5, -5, into), y=lerp(2, 0, into), z=10 * into))
    p.add('chest', rot(x=lerp(6, -5, into), z=lerp(7, 12, into)))
    p.add('neck', rot(x=lerp(4, 0, into)))
    p.add('head', rot(x=lerp(-12, 4, into), y=lerp(-6, 0, into), z=lerp(-3, -50, into)))
    p.offset = V(0, 0.04 * into, 0.012 * rise)
    p.feet['R'] = (V(-0.03, lerp(-0.035, -0.15, into), ANKLE_Z), 0, lerp(-12, 0, into))
    p.feet['L'] = (V(lerp(0.088, 0.05, into), lerp(0.045, 0.12, into), ANKLE_Z), 0, lerp(16, 70, into))
    fist, turn, pole = low.hands['R']
    up = V(-0.18, -0.32, 0.95)
    angle = math.radians(lerp(-75, 86, into * sweep))
    blade = V(-0.47 * math.cos(angle), -0.88 * math.cos(angle), math.sin(angle))
    p.hands['R'] = (Vector(fist).lerp(up, into), held('R', blade, V(0.79, -0.56, 0.1)), (-0.8, 0.2, -0.6))
    fist, turn, pole = low.hands['L']
    p.hands['L'] = (Vector(fist).lerp(V(0.24, 0.32, 0.88), into),
                    held('L', V(0.52, 0.3, -0.8).lerp(V(0.6, 0.8, 0.2), into), V(0.3, -0.2, 0.9)), (0.8, 0.5, 0.1))
    for s, sign in (('L', 1), ('R', -1)):
        p.add('coat_back1.' + s, rot(x=5 * into))
    cloth(p, cape=6, cape_out=6 * into, scarf=24 + 16 * into, lift=-34 + 14 * into, wave=4, fringe=0)
    return p


def skill3(k, n):
    into, rise, mirror = RIPOSTE_KEYS[k]
    p = riposte(into, rise)
    p.mirror = mirror
    if k < 3:       # the half-moon the blade rose along, whole, then fading up toward the blade
        start = (0.0, 0.15, 0.6)[k]
        p.smear = {'R': [blade_ends(riposte(into, rise, lerp(start, 1.0, i / SMEAR_SAMPLES)))['R']
                         for i in range(SMEAR_SAMPLES + 1)]}
    return p


def hit(k, n):
    """A flinch: the chest snaps back and the head turns from the blow, the hips give, the fists fly up and out, the
    coat, the cape and the scarf whip forward a beat late; then back to the stance."""
    amount = [1.0, 0.65, 0.25][k]
    whip = [0.4, 1.0, 0.45][k]
    p = stance()
    p.offset = V(0, 0.04 * amount, -0.02 * amount)
    p.add('pelvis', rot(x=-6 * amount))
    p.add('spine', rot(x=-12 * amount))
    p.add('chest', rot(x=-14 * amount, y=-5 * amount))
    p.add('head', rot(x=-14 * amount, z=-12 * amount))
    p.hands['R'] = (V(-0.2, -0.07, 0.548) + V(-0.04, 0.03, 0.11) * amount,
                    held('R', V(-0.5, lerp(0.22, -0.2, amount), lerp(-0.84, -0.6, amount)), V(-0.8, -0.55, 0.1)),
                    (-0.7, 0.7, -0.2))
    p.hands['L'] = (V(0.2, -0.045, 0.556) + V(0.04, 0.03, 0.12) * amount,
                    held('L', V(0.52, lerp(0.3, -0.2, amount), lerp(-0.8, -0.6, amount)), V(0.8, -0.55, 0.1)),
                    (0.7, 0.7, -0.2))
    for s in ('L', 'R'):
        p.add('coat_front1.' + s, rot(x=-6 * whip))
        p.add('coat_back1.' + s, rot(x=-8 * amount))
    cloth(p, cape=-10 * whip, scarf=24 - 26 * whip, lift=-30 + 22 * whip, wave=-10 * whip, fringe=-10 * whip)
    return p


def death(k, n):
    """"Tell the mirror I was faster." A stagger back, then the knees go and Nix folds forward onto its hands, the
    daggers laid on the floor still in its fists, the head bowed, the coat pooling, the scarf and the cape falling
    forward. A heap rather than a body laid out, so it reads from every facing; the root never moves."""
    keys = [  # the hips' drop, the recoil, the slump, the hands' fall
        dict(drop=0.0, back=1.0, slump=0.0, fall=0.0),
        dict(drop=0.11, back=0.4, slump=0.2, fall=0.2),
        dict(drop=0.23, back=0.0, slump=0.5, fall=0.5),
        dict(drop=0.31, back=0.0, slump=0.8, fall=0.82),
        dict(drop=0.345, back=0.0, slump=1.0, fall=1.0),
    ]
    c = keys[k]
    p = stance()
    drop, slump, fall = c['drop'], c['slump'], c['fall']
    p.offset = V(0, 0.04 * c['back'] + 0.02 * slump, -drop)
    p.add('pelvis', rot(x=-5 * c['back'] + 12 * slump))
    p.add('spine', rot(x=-10 * c['back'] + 26 * slump))
    p.add('chest', rot(x=-9 * c['back'] + 24 * slump))
    p.add('neck', rot(x=14 * slump))
    p.add('head', rot(x=-10 * c['back'] + 22 * slump, z=8 * slump))
    kneel = smooth(0.06, 0.32, drop)
    for s, x in (('R', -0.072), ('L', 0.078)):
        p.feet[s] = (V(x, lerp(-0.02, 0.16, kneel), lerp(ANKLE_Z, 0.04, kneel)), lerp(0, 75, kneel), 0)
    # The fists come down to the floor ahead, the blades laid flat, pointing out.
    p.hands['R'] = (V(lerp(-0.198, -0.15, fall), lerp(-0.07, -0.25, fall), lerp(0.548 - 0.05 * c['back'], 0.05, fall)),
                    held('R', V(-0.5, lerp(0.22, -0.35, fall), lerp(-0.84, -0.03, fall)),
                         V(-0.8, -0.55, 0.1).lerp(V(-0.35, 0.5, 0.15), fall)),
                    (-0.7, 0.5, 0.1))
    p.hands['L'] = (V(lerp(0.2, 0.14, fall), lerp(-0.045, -0.23, fall), lerp(0.556 - 0.05 * c['back'], 0.05, fall)),
                    held('L', V(0.52, lerp(0.3, -0.3, fall), lerp(-0.8, -0.03, fall)),
                         V(0.8, -0.55, 0.1).lerp(V(0.3, 0.52, 0.15), fall)),
                    (0.7, 0.5, 0.1))
    pool = smooth(0.04, 0.32, drop)
    for s, sign in (('L', 1), ('R', -1)):
        p.add('coat_back1.' + s, rot(x=26 * pool - 10 * slump, y=-12 * sign * pool))
        p.add('coat_back2.' + s, rot(x=30 * pool))
        p.add('coat_front1.' + s, rot(x=-22 * pool, y=-16 * sign * pool))
        p.add('coat_front2.' + s, rot(x=-24 * pool, y=-18 * sign * pool))
    cloth(p, cape=-14 * slump, cape_out=6 * slump, scarf=24 - 20 * slump, lift=-34 - 30 * slump, wave=4,
          fringe=-12 * slump, pitch=-70 * slump)
    p.mirror = lerp(1.0, 0.6, slump)
    return p


CLIP_POSES = {'idle': idle, 'walk': walk, 'walk-strike': walk_strike, 'strike': strike, 'cast': cast, 'hit': hit,
              'death': death, 'skill2': skill2, 'skill3': skill3}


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
    reach = 0.1
    for obj in PARTS.values():
        ev = obj.evaluated_get(deps)
        mesh = ev.to_mesh()
        values = []
        for v in mesh.vertices:
            n = v.normal.normalized()
            t = n.orthogonal().normalized()
            b = n.cross(t)
            origin = v.co + n * 0.004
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
RIG.scale = (1, 1, HEIGHT)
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


def set_facing(degrees):
    RIG.rotation_euler = (0, 0, math.radians(degrees - 270))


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
                apply(pose)
                bpy.context.view_layer.update()
                path = OUT / facing / ('%s_%d.png' % (clip, k))
                path.parent.mkdir(parents=True, exist_ok=True)
                scene.render.filepath = str(path)
                bpy.ops.render.render(write_still=True)
                ends = blade_ends(pose)
                records.append(dict(facing=facing, clip=clip, frame=k, file=str(path.relative_to(OUT)).replace('\\', '/'),
                                    blade_tips={s: screen(ends[s][1]) for s in ('L', 'R')}))
                print('RIFTBLADE_FRAME', facing, clip, k, '%.1fs' % (time.time() - started), flush=True)
    meta = dict(blender=bpy.app.version_string, ppu=PPU, supersample=SS, canvas=CANVAS, canvas_height=CANVAS_HEIGHT,
                pivot=PIVOT, elevation_degrees=30, height_compensation=HEIGHT, stride=STRIDE,
                clips={c: dict(frames=CLIPS[c][0], fps=CLIPS[c][1], loops=CLIPS[c][2]) for c in CLIPS},
                facings=[f for f, _ in FACINGS], frames=records, preview=PREVIEW)
    existing = OUT / 'frames.json'
    if existing.exists() and (PREVIEW or wanted_facings or wanted_clips):
        old = json.loads(existing.read_text())
        keep = {(r['facing'], r['clip'], r['frame']): r for r in old.get('frames', [])}
        for r in records:
            keep[(r['facing'], r['clip'], r['frame'])] = r
        meta['frames'] = list(keep.values())
    existing.write_text(json.dumps(meta, indent=1))


def bake_actions():
    """One action per clip on the rig, so the .blend can be scrubbed; the frame loop itself poses directly."""
    RIG.animation_data_create()
    for clip, (frames, fps, loops) in CLIPS.items():
        action = bpy.data.actions.new('Nix ' + clip)
        action.use_fake_user = True
        RIG.animation_data.action = action
        for k in range(frames):
            apply(CLIP_POSES[clip](k, frames))
            for pb in RIG.pose.bones:
                pb.keyframe_insert('location', frame=k + 1)
                pb.keyframe_insert('rotation_quaternion', frame=k + 1)
                pb.keyframe_insert('scale', frame=k + 1)
    RIG.animation_data.action = bpy.data.actions['Nix idle']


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
bake_actions()
set_facing(270)
apply(idle(0, 8))
BLEND.parent.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=str(BLEND), compress=True)
v, t = budget()
print('RIFTBLADE_COMPLETE', 'vertices', v, 'triangles', t, flush=True)
