"""Sable Quill, the Beaconkeeper: a reproducible stylised character, rig, animation and sprite render, on the one-model
route Ilya (BuildBlenderArcanist.py), the Vanguard (BuildBlenderVanguard.py) and Nix (BuildBlenderRiftblade.py) proved.

Run with Blender 4.5 LTS, headless (about 15 minutes on this machine's CPU, 2-3 s a frame):

    blender --background --factory-startup --python Tools/ArtReview/BuildBlenderBeaconkeeper.py -- [options]

Options after the "--":
    --out DIR        raw frames and frames.json (default TestResults/beaconkeeper-render, git-ignored)
    --blend PATH     the saved scene (default ArtDirection/2026-12-06/beaconkeeper-blender-01/sable-quill.blend)
    --facings LIST   a comma-separated subset of south,south-east,east,north-east,north,north-west,west,south-west
    --clips LIST     a comma-separated subset of idle,walk,walk-strike,strike,cast,hit,death,
                     skill2,skill3
    --samples N      Cycles samples per render pixel (default 10)
    --preview        only the first frame of each clip (--frame N: that frame instead)
    --literal        the design sheet's flat accents and the family's rim, without the readability measures (a
                     comparison for the review)
    --lighter-black  as shipped but with the black's mid and lit steps lifted (#2D2A35, #4E4959): the rejected
                     variant, for the same comparison
    --no-render      build and save the .blend, render nothing

Who it is: the owner's approved design sheet (ArtDirection/2026-12-06/three-heroes-01/03-sable-quill.png; the brief is
docs/research/2026-12-06_yeni_karakterler_chatgpt_TR.md section 3). Tall, lean and very upright, calm and watchful. A
hood shaped like a lantern cowl, a small iron lantern for its finial, its lining ochre, shadowing the upper face; a long
dark braid over the right shoulder; a quill behind the left ear. A layered soot-black (#1F1D24) coat: a ragged
shoulder capelet, a long skirt cut into points with ochre (#C9963A) under-panels showing between them, and an ochre
front panel carrying a beacon tower; a sea-green (#3E8F8A) sash knotted at the left hip, its tails hanging; belts, a
quiver strap, bracers, tall buckled boots. A tall asymmetric longbow of forge-blackened iron, taller than Sable, held
in the right hand, its string a thin glowing ember line; a quiver of sea-green-fletched arrows on the back, their
fletching fanned over the left shoulder; a small lantern hanging at the right hip. Sable draws with the left hand.

The readability measures (the figure is mostly black, and the Foundry's floor is a dark violet stone): the black stays
the sheet's #1F1D24 - measured on the stone, a lighter black melts into it more, not less (docs/68) - and carries a
strong cool rim on its lit edges; the ochre and the sea-green are a step brighter than the sheet's; the ochre piping on
the capelet and the skirt's hem is wider; and three small lights - the hood's lantern, the hip lantern and the ember
string - glow. --literal renders the sheet's flat accents, narrow piping and the family's rim for comparison.

Nothing here is generated imagery: the geometry is lofted rings and deformed primitives, the vertex weights are
computed from the geometry, the shading is the family's toon node group fed by authored palettes, and every frame is a
pose computed by the functions below. One model renders every frame and every facing, so details cannot drift.

Camera, light, scale and pivot are BuildBlenderArcanist.py's, unchanged: orthographic, looking north and down 30
degrees (the game's 2:1 floor), the rig stretched by 1/cos(30), eight facings by turning the rig with the camera and the
key fixed (the light on the screen's upper left, the bow in the right hand, nothing mirrored), 100 texels a world unit,
the floor origin on the same render pixel in every frame. The canvas is 0.2 unit taller than Nix's (2.7), for the cast's
bow raised overhead. The clips are the game's RenderedMotion: the strike is the Forge Bow's draw and loose (its interval
is 1.2 s, so RenderedCharacterFrames.StrikeSeconds plays it over 0.25 s), the cast the bow raised skyward and its string
struck to a blaze, as a beacon is lit. Two optional clips joined them on 2026-12-22, each the pose of a skill at its press:
skill2, the Piercing Volley (a deep lunge, one heavy ember arrow loosed along a straight line of both arms), and skill3,
the Scatter Shot (a wide crouch, the bow laid flat, three arrows loosed as a fan).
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
OUT = Path(option('--out', str(ROOT / 'TestResults/beaconkeeper-render'))).resolve()
BLEND = Path(option('--blend', str(ROOT / 'ArtDirection/2026-12-06/beaconkeeper-blender-01/sable-quill.blend'))).resolve()
SAMPLES = int(option('--samples', 10))
PREVIEW = bool(option('--preview', False))
PREVIEW_FRAME = option('--frame')
RENDER = not option('--no-render', False)
LITERAL = bool(option('--literal', False))
LIGHTER_BLACK = bool(option('--lighter-black', False))

# ---- The sprite contract: BuildBlenderArcanist.py's, so the frames pack and draw as the family's ----
PPU = 100
SS = 4
CANVAS = 2.2
CANVAS_HEIGHT = 2.7      # Nix's 2.5 and 0.2 more: the cast raises the bow overhead (the packer trims every frame)
PIVOT = (110, 45)
ELEVATION = math.radians(30)
HEIGHT = 1 / math.cos(ELEVATION)
FACINGS = [('south', 270), ('south-east', 315), ('east', 0), ('north-east', 45), ('north', 90),
           ('north-west', 135), ('west', 180), ('south-west', 225)]
# The walk is driven by distance (RenderedCharacterArtSet.StrideLength): a long, light stride, a cycle of two steps
# covering 1.35 floor units on Sable's long legs (Nix 1.25, Ilya 1.2, the Vanguard 1.0). Each foot is planted DUTY of
# the cycle and slides back at the floor's speed, so the feet never skate.
STRIDE = 1.35
DUTY = 0.42
CLIPS = {  # frames, frames a second, loops: RenderedMotion's timings (the family's)
    'idle': (8, 5.0, True),
    'walk': (8, 0.0, True),          # driven by distance, not time
    'walk-strike': (8, 0.0, True),   # the walk's legs under the loose
    'strike': (5, 20.0, False),      # the Forge Bow shoots every 1.2 s: StrikeSeconds plays the clip over 0.25 s
    'cast': (5, 14.0, False),        # the bow raised skyward, lit like a beacon: 0.36 s, as Ilya's and the Vanguard's
    'hit': (3, 20.0, False),
    'death': (5, 9.0, False),
    'skill2': (6, 14.0, False),      # the Piercing Volley: 0.43 s, the damage lands at the press (its first frame)
    'skill3': (6, 14.0, False),      # the Scatter Shot: the same clock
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
# Shading: the family's toon group (Ilya's, as Nix uses it)
# ---------------------------------------------------------------------------------------------------------------------
def build_toon_group():
    ng = bpy.data.node_groups.new('Sable toon', 'ShaderNodeTree')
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

# light, mid, shadow, deep. The black is the sheet's soot (#1F1D24 its mid) in both renders: on the Foundry's stone (its
# median about #403E49) a darker black stands apart from the floor, and a lighter one melts into it (docs/68 measures
# both). What carries the read is the strong cool rim on the black cloth, the ochre and the sea-green a step brighter
# than the sheet's mid values, the wider ochre piping and the lights. --literal keeps the sheet's accents, the narrow
# piping and the family's rim.
LIFTED = {
    'ochre': ('#F6CB70', '#DAA748', '#9E6F28', '#5A3D14'),
    'sea': ('#86D8CB', '#50AAA1', '#2F716C', '#173B3A'),
    'fletch': ('#A2E6D9', '#5FBDB2', '#367E78', '#1B403D'),
}
LITERAL_PALETTE = {
    'ochre': ('#DDAA4C', '#C9963A', '#8C6424', '#4E3512'),
    'sea': ('#56A49E', '#3E8F8A', '#2A6460', '#163634'),
    'fletch': ('#56A49E', '#3E8F8A', '#2A6460', '#163634'),
}
SOOT_RIM = 0.35 if LITERAL else 1.6
PIPING = {'skirt': 0.035, 'capelet': 0.07} if LITERAL else {'skirt': 0.06, 'capelet': 0.13}
PALETTES = dict(LITERAL_PALETTE if LITERAL else LIFTED)
PALETTES.update({
    'soot': ('#4E4959', '#2D2A35', '#1F1D24', '#100E14') if LIGHTER_BLACK else ('#2C2933', '#1F1D24', '#17151B', '#0C0B0F'),
    'ochre-lining': ('#C99A45', '#A0742E', '#6E4C1C', '#3C280E'),
    'leather': ('#6E5F69', '#403641', '#272029', '#130F14'),
    'bronze': ('#E8C07E', '#AE854C', '#6E502B', '#382814'),
    'quiver': ('#86694A', '#563F2C', '#37291E', '#1C150F'),
    'iron': ('#827C8E', '#46414E', '#28252E', '#121016'),
    'hair': ('#5E4D57', '#322830', '#1F191F', '#0F0B0F'),
    'skin': ('#F5DDCC', '#DEBDA9', '#A8857C', '#5E4448'),
    'skin-shade': ('#4C3D48', '#362B35', '#291F28', '#1A141A'),
    'feather': ('#F2F8F5', '#C3DAD3', '#82A098', '#40524E'),
    'wood': ('#8C6C4C', '#5C4532', '#3B2C1F', '#1E160F'),
    'lips': ('#B98A86', '#9A6C6C', '#6E4C52', '#402C34'),
})
OUTLINE = '#140F1E'
GLOW_RAMP = [(0.0, '#2A1408'), (0.25, '#8A3A12'), (0.5, '#FF8A3A'), (0.75, '#FFC56A'), (1.0, '#FFF3D2')]
LANTERN_RAMP = [(0.0, '#20140C'), (0.25, '#7A4A16'), (0.5, '#FFB54A'), (0.75, '#FFD98A'), (1.0, '#FFF6DC')]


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

    def value(self, v, name):
        node = self.nodes.new('ShaderNodeValue')
        node.name = name
        node.outputs[0].default_value = v
        return node.outputs[0]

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

    def generated(self):
        coord = self.nodes.new('ShaderNodeTexCoord')
        sep = self.nodes.new('ShaderNodeSeparateXYZ')
        self.links.new(coord.outputs['Generated'], sep.inputs[0])
        return sep.outputs[0], sep.outputs[1], sep.outputs[2]

    def box(self, u, v, u0, u1, v0, v1):
        """1 inside the UV rectangle, 0 outside."""
        inside_u = self.math('MULTIPLY', self.math('GREATER_THAN', u, u0), self.math('LESS_THAN', u, u1))
        inside_v = self.math('MULTIPLY', self.math('GREATER_THAN', v, v0), self.math('LESS_THAN', v, v1))
        return self.math('MULTIPLY', inside_u, inside_v)

    def ramp(self, level, stops):
        node = self.nodes.new('ShaderNodeValToRGB')
        elements = node.color_ramp.elements
        while len(elements) < len(stops):
            elements.new(0.5)
        for element, (position, hexstr) in zip(elements, stops):
            element.position = position
            element.color = lin(hexstr)
        self.links.new(level, node.inputs[0])
        return node.outputs[0]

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

    def finish_alpha(self, colour, alpha):
        e = self.nodes.new('ShaderNodeEmission')
        self.links.new(colour, e.inputs['Color'])
        e.inputs['Strength'].default_value = 1.0
        transparent = self.nodes.new('ShaderNodeBsdfTransparent')
        mix = self.nodes.new('ShaderNodeMixShader')
        self.links.new(alpha, mix.inputs['Fac'])
        self.links.new(transparent.outputs[0], mix.inputs[1])
        self.links.new(e.outputs[0], mix.inputs[2])
        self.links.new(mix.outputs[0], self.out.inputs['Surface'])
        return self.mat


def plain(name, palette, **kw):
    s = Shading(name)
    return s.finish(s.toon(palette, **kw))


def lined(name, outside, inside='ochre-lining', **kw):
    """A cloth whose inside (its backfaces) shows the ochre lining."""
    s = Shading(name)
    return s.finish(s.mix(s.backfacing(), s.toon(outside, **kw), s.toon(inside, rim=0.0)))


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
# The levels the frame loop drives (a Value node each): 0.5 is the normal glow, 1 white-hot, 0 out.
GLOWS = {'lantern': 0.5, 'hip lantern': 0.5, 'string': 0.5, 'halo': 0.0, 'flare': 0.0}


def build_materials():
    m = MATERIALS
    m['outline'] = outline_material()
    for name in ['leather', 'hair', 'lips', 'wood']:
        m[name] = plain(name.title(), name)
    m['leather'] = plain('Leather', 'leather', spec=0.35, spec_color='#C8B8C8', rim=0.6)
    m['hair'] = plain('Hair', 'hair', spec=0.3, spec_color='#B89AA8', rim=0.6)
    m['bronze'] = plain('Bronze', 'bronze', spec=1.0, spec_color='#FFF0C8', rim=0.5, glint=1.2)
    m['iron'] = plain('Forge iron', 'iron', spec=0.9, spec_color='#E8E2F0', rim=0.75, glint=1.4)
    m['quiver'] = plain('Quiver', 'quiver', spec=0.5, spec_color='#F0D8B0', rim=0.6)
    m['feather'] = plain('Quill feather', 'feather', rim=0.3)
    m['fletch'] = plain('Fletching', 'fletch', rim=0.4)
    m['sea'] = plain('Sea-green sash', 'sea', rim=0.45)
    m['ochre'] = plain('Ochre', 'ochre', rim=0.4)
    m['trousers'] = plain('Trousers', 'soot', rim=SOOT_RIM * 0.8)
    m['soot'] = lined('Soot cloth', 'soot', rim=SOOT_RIM)
    m['sleeve'] = lined('Soot sleeve', 'soot', 'soot', rim=SOOT_RIM)

    # The coat's skirt and the capelet: soot, an ochre piping along the ragged hem (v near 0), the lining ochre.
    for key, name in (('skirt', 'Soot skirt'), ('capelet', 'Soot capelet')):
        band = PIPING[key]
        s = Shading(name)
        u, v = s.uv()
        edge = s.math('LESS_THAN', v, band)
        colour = s.mix(edge, s.toon('soot', rim=SOOT_RIM), s.toon('ochre', rim=0.4))
        m[key] = s.finish(s.mix(s.backfacing(), colour, s.toon('ochre-lining', rim=0.0)))

    # The ochre under-skirt whose points show between the black ones.
    m['underskirt'] = lined('Ochre under-skirt', 'ochre', 'ochre-lining', rim=0.4)

    # The hood: soot outside, the ochre lining inside; the lining reads at the face opening.
    m['hood'] = lined('Lantern hood', 'soot', 'ochre-lining', rim=SOOT_RIM)
    m['hood rim'] = plain('Hood rim (ochre)', 'ochre', rim=0.3, band_shift=-0.05)

    # The face under the hood: the skin below the nose, the hood's shadow above it (the sheet's shadowed upper face).
    s = Shading('Skin, shaded by the hood')
    _, _, gz = s.generated()
    shade = s.step(gz, 0.41, 0.47)
    m['face'] = s.finish(s.mix(shade, s.toon('skin', rim=0.2), s.toon('skin-shade', rim=0.0)))
    m['skin'] = plain('Skin', 'skin', rim=0.2)

    # The front panel: ochre, the beacon tower in soot near its foot (u across, v from the point (0) to the belt (1)).
    s = Shading('Ochre panel with the beacon tower')
    u, v = s.uv()
    tower = s.box(u, v, 0.3, 0.7, 0.2, 0.47)
    for c0, c1 in ((0.26, 0.38), (0.45, 0.55), (0.62, 0.74)):     # the battlements
        tower = s.math('MAXIMUM', tower, s.box(u, v, c0, c1, 0.47, 0.52))
    # The flame over it: a narrowing tongue.
    flame_w = s.math('MULTIPLY', s.math('SUBTRACT', 0.68, v), 1.3)
    flame = s.math('MULTIPLY', s.math('LESS_THAN', s.math('ABSOLUTE', s.math('SUBTRACT', u, 0.5)), flame_w),
                   s.box(u, v, 0.0, 1.0, 0.55, 0.68))
    mark = s.math('MAXIMUM', tower, flame)
    colour = s.mix(mark, s.toon('ochre', rim=0.4), s.toon(('#4A4250', '#2D2A35', '#1F1D24', '#100E14'), rim=0.0))
    m['panel'] = s.finish(s.mix(s.backfacing(), colour, s.toon('ochre-lining', rim=0.0)))

    # The glowing parts: a colour ramp on a level the frame loop drives (GLOWS), emitted at strength 1.
    for key, name, stops in (('lantern', 'Lantern panes', LANTERN_RAMP), ('hip lantern', 'Hip lantern panes', LANTERN_RAMP),
                             ('string', 'Ember string', GLOW_RAMP)):
        s = Shading(name)
        m[key] = s.finish(s.ramp(s.value(GLOWS[key], key + ' level'), stops))

    # The string's halo on the loose, and the flare (the ember burst at the loose and at the cast's blaze): see-through.
    s = Shading('Ember halo')
    level = s.value(GLOWS['halo'], 'halo level')
    facing = s.nodes.new('ShaderNodeLayerWeight')
    facing.inputs['Blend'].default_value = 0.5
    core = s.math('POWER', s.math('SUBTRACT', 1.0, facing.outputs['Facing']), 2.0)
    m['halo'] = s.finish_alpha(s.rgb('#FFB060'), s.math('MULTIPLY', s.math('MULTIPLY', core, level), 0.75, clamp=True))
    s = Shading('Ember flare')
    level = s.value(GLOWS['flare'], 'flare level')
    u, v = s.uv()
    colour = s.mix(s.step(u, 0.15, 0.85), s.rgb('#FFF4D8'), s.rgb('#FF7A2A'))
    alpha = s.math('MULTIPLY', s.math('SUBTRACT', 1.0, s.math('MULTIPLY', s.step(u, 0.3, 1.0), 0.85)), level, clamp=True)
    m['flare'] = s.finish_alpha(colour, alpha)
    # The fire arrow's head: an ember point.
    s = Shading('Fire arrowhead')
    m['arrowhead'] = s.finish(s.rgb('#FFB35A'))


build_materials()


def set_glow(key, level):
    node = MATERIALS[key].node_tree.nodes[key + ' level']
    node.outputs[0].default_value = level


# ---------------------------------------------------------------------------------------------------------------------
# Geometry helpers: BuildBlenderArcanist.py's
# ---------------------------------------------------------------------------------------------------------------------
PARTS = {}      # name -> object
OCCLUDERS = []  # bodies that cast the baked contact occlusion (never the swinging arms, the bow or the cloth tails)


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


def ellipse(cx, cy, z, rx, ry, count, start=0.0, end=2 * math.pi, closed=True):
    pts = []
    steps = count if closed else count - 1
    for i in range(count):
        a = start + (end - start) * i / steps
        pts.append(Vector((cx + rx * math.cos(a), cy + ry * math.sin(a), z)))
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


def frames_along(path, twist_ref):
    """Parallel-transported (normal, binormal) frames along a polyline, starting from twist_ref."""
    out = []
    prev_normal = None
    for k, p in enumerate(path):
        tangent = (path[min(k + 1, len(path) - 1)] - path[max(k - 1, 0)]).normalized()
        if prev_normal is None:
            normal = (twist_ref - tangent * twist_ref.dot(tangent))
            if normal.length < 1e-6:
                normal = Vector((1, 0, 0)) - tangent * tangent.x
            normal.normalize()
        else:
            normal = (prev_normal - tangent * prev_normal.dot(tangent))
            if normal.length < 1e-6:
                normal = prev_normal.copy()
            normal.normalize()
        prev_normal = normal
        out.append((tangent, normal, tangent.cross(normal)))
    return out


def tube_rings(path, radii, count, twist_ref):
    rings = []
    for p, r, (_, normal, binormal) in zip(path, radii, frames_along(path, twist_ref)):
        rx, ry = (r, r) if isinstance(r, (int, float)) else r
        rings.append([p + normal * (rx * math.cos(2 * math.pi * i / count)) + binormal * (ry * math.sin(2 * math.pi * i / count))
                      for i in range(count)])
    return rings


def tube(name, path, radii, count=10, closed=True, cap_start=True, cap_end=True, twist_ref=Vector((0, -1, 0)),
         smooth_shade=True):
    """A tube along a polyline with a radius per point (rx, ry or r); its frames are transported to stay untwisted.
    rx lies along twist_ref (made perpendicular to the path), ry across it."""
    return loft(name, tube_rings(path, radii, count, twist_ref), closed=closed, cap_start=cap_start, cap_end=cap_end,
                smooth_shade=smooth_shade)


def lathe(name, profile, centre, count=16, cap_start=False, cap_end=False, sides_offset=0.0):
    """Rings of (radius, height) about a vertical axis through centre."""
    rings = [[centre + Vector((r * math.cos(2 * math.pi * i / count + sides_offset),
                               r * math.sin(2 * math.pi * i / count + sides_offset), h)) for i in range(count)]
             for r, h in profile]
    return loft(name, rings, closed=True, cap_start=cap_start, cap_end=cap_end)


def bezier(p0, p1, p2, p3, t):
    u = 1 - t
    return p0 * u ** 3 + p1 * (3 * u * u * t) + p2 * (3 * u * t * t) + p3 * t ** 3


def turn_about_z(obj, centre, degrees):
    c, s = math.cos(math.radians(degrees)), math.sin(math.radians(degrees))
    for v in obj.data.vertices:
        x, y = v.co.x - centre.x, v.co.y - centre.y
        v.co.x, v.co.y = centre.x + x * c - y * s, centre.y + x * s + y * c
    obj.data.update()


def mirror_x(v):
    return Vector((-v.x, v.y, v.z))


# ---- Measurements (design units: metres-like, feet on z = 0, facing -Y, Sable's left is +X). Tall and lean: longer
# legs and a higher shoulder than Nix (0.925 against 0.865), the head the family's large "dark cute" one. ----
HIP_Z, KNEE_Z, ANKLE_Z = 0.585, 0.325, 0.058
HIP_X = 0.056
WAIST_Z = 0.655
SHOULDER = V(0.118, 0.008, 0.925)
ELBOW = V(0.148, 0.024, 0.748)
WRIST = V(0.162, 0.002, 0.592)
HAND_END = V(0.166, -0.004, 0.532)
GRIP = {'L': WRIST + V(0.003, -0.006, -0.036)}
GRIP['R'] = mirror_x(GRIP['L'])
HEAD_C = V(0, -0.016, 1.12)
HEAD_R = 0.106

# The bow, in the right fist's rest frame: its long axis BOW_U (up), its back BOW_B (the side away from the string,
# toward the target when it shoots), BOW_L across it. Asymmetric: the upper limb 0.9 from the grip, the lower 0.55 -
# 1.45 units of iron, taller than Sable's 1.43 to the lantern's ring.
BOW_U = V(0, 0, 1)
BOW_B = V(0, -1, 0)
BOW_L = BOW_U.cross(BOW_B)
BOW_UPPER, BOW_LOWER = 0.9, 0.55
BRACE = 0.14          # how far the limbs bend back toward the string (the string lies about 0.1 behind the grip)
NOCK_AT = 0.93        # the nocks, as a share of each limb


def bow_curve(s):
    """The bow's centre line at s along it (positive up the upper limb) in the hand's rest frame: the limbs bend back
    toward the string, their last tenth flicks forward again (recurved tips), with a faint wave in the iron."""
    length = BOW_UPPER if s >= 0 else BOW_LOWER
    t = abs(s) / length
    b = -BRACE * t ** 1.8 + 0.055 * smooth(0.84, 1.0, t) ** 1.5 + 0.007 * math.sin(t * math.pi * 3.0)
    return GRIP['R'] + BOW_U * s + BOW_B * b


NOCK_REST = {'up': bow_curve(BOW_UPPER * NOCK_AT), 'low': bow_curve(-BOW_LOWER * NOCK_AT)}
# Where the arrow crosses the bow: just above the grip, on the side toward the archer's face (+BOW_L).
ARROW_REST = GRIP['R'] + BOW_U * 0.045 + BOW_L * 0.024 + BOW_B * 0.004
# The string's nocking point at rest: on the straight string, level with the arrow rest.
_su = (ARROW_REST - NOCK_REST['low']).dot(BOW_U) / (NOCK_REST['up'] - NOCK_REST['low']).dot(BOW_U)
STRING_REST = NOCK_REST['low'].lerp(NOCK_REST['up'], _su)
ARROW_LENGTH = 0.5


# Coat body: closed rings of (z, radius x, radius y) from the waist to the neck.
COAT = [(0.615, 0.1, 0.082), (0.68, 0.101, 0.08), (0.75, 0.107, 0.083), (0.82, 0.117, 0.086), (0.875, 0.121, 0.084),
        (0.915, 0.104, 0.074), (0.95, 0.064, 0.054)]


def coat_radius(z):
    prof = COAT
    if z <= prof[0][0]:
        return prof[0][1], prof[0][2]
    for (z0, rx0, ry0), (z1, rx1, ry1) in zip(prof, prof[1:]):
        if z0 <= z <= z1:
            t = (z - z0) / (z1 - z0)
            return lerp(rx0, rx1, t), lerp(ry0, ry1, t)
    return prof[-1][1], prof[-1][2]


def on_coat(phi, z, out=1.06):
    rx, ry = coat_radius(z)
    return V(rx * out * math.cos(phi), 0.002 + ry * out * math.sin(phi), z)


def build_head():
    sphere('Head', HEAD_C, (HEAD_R * 0.9, HEAD_R * 0.96, HEAD_R * 1.04), 14, 24)
    sphere('Nose', HEAD_C + V(0, -0.097, -0.028), (0.011, 0.014, 0.012), 6, 10)
    mouth = [HEAD_C + V(0.018 * math.cos(a), -0.091 + 0.004 * abs(math.cos(a)), -0.061 + 0.004 * math.sin(a))
             for a in [math.radians(x) for x in (200, 230, 270, 310, 340)]]
    tube('Mouth', mouth, [0.0028] * len(mouth), 6)
    tube('Neck', [V(0, 0.004, 0.9), V(0, -0.004, 0.97), V(0, -0.01, 1.03)], [0.036, 0.034, 0.032], 10)
    # A soot cowl wound round the throat under the hood (the sheet's scarf).
    OCCLUDERS.append(loft('Cowl', [ellipse(0, -0.004, z, rx, ry, 24) for z, rx, ry in
                                   ((0.925, 0.082, 0.074), (0.965, 0.074, 0.068), (1.0, 0.064, 0.06), (1.022, 0.054, 0.052))],
                          closed=True))


def hood_levels():
    """The hood's rings: (z, radius x, radius y, centre y, front gap in degrees). A bell: flared over the shoulders,
    round the head opening at the front, closing over the brow, then narrowing steadily to the lantern's collar (the
    sheet's cowl, not a capsule)."""
    return [
        (0.935, 0.178, 0.16, 0.03, 98),
        (0.985, 0.16, 0.148, 0.018, 112),
        (1.035, 0.146, 0.141, 0.008, 116),
        (1.085, 0.136, 0.135, 0.0, 110),
        (1.13, 0.124, 0.126, -0.006, 92),
        (1.168, 0.108, 0.114, -0.008, 60),
        (1.2, 0.088, 0.096, -0.008, 0),
        (1.23, 0.064, 0.068, 0.004, 0),
        (1.258, 0.042, 0.044, 0.012, 0),
        (1.282, 0.028, 0.028, 0.018, 0),
    ]


LANTERN_C = V(0, 0.018, 1.282)


def build_hood():
    rings = []
    count = 40
    levels = hood_levels()
    for z, rx, ry, cy, gap in levels:
        g = math.radians(max(gap, 0.01))
        start = math.radians(-90) + g / 2
        end = math.radians(270) - g / 2
        ring = ellipse(0, cy, z, rx, ry, count, start, end, closed=False)
        if z < 0.95:
            # Its lower edge lies in soft points over the capelet.
            for i, p in enumerate(ring):
                a = start + (end - start) * i / (count - 1)
                p.z -= 0.022 * max(0.0, math.sin(4 * a + 0.4)) ** 2
        rings.append(ring)
    hood = loft('Hood', rings, closed=False, cap_end=True)
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(hood.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0012)
    bm.to_mesh(hood.data)
    bm.free()
    hood.data.update()
    OCCLUDERS.append(hood)
    # The ochre rim along the face opening, from the left of the chin up over the brow and down the right.
    left, right = [], []
    for z, rx, ry, cy, gap in levels:
        if gap <= 0:
            break
        a = math.radians(-90) + math.radians(gap) / 2
        left.append(V(rx * math.cos(a), cy + ry * math.sin(a) - 0.004, z))
        right.append(V(-rx * math.cos(a), cy + ry * math.sin(a) - 0.004, z))
    z6, rx6, ry6, cy6, _ = next(level for level in levels if level[4] <= 0)
    brow = V(0, cy6 - ry6 * 0.99 - 0.004, z6 - 0.012)
    path = left + [brow] + list(reversed(right))
    tube('Hood rim', path, [0.011] * len(path), 8, twist_ref=V(0, -1, 0))


def build_lantern_finial():
    """A small iron lantern crowning the hood: a collar, six glowing panes between six posts, a pointed roof and a
    hanging ring."""
    c = LANTERN_C
    lathe('Lantern collar', [(0.036, -0.006), (0.04, 0.004), (0.036, 0.014)], c, 12, cap_end=True)
    body0, body1 = 0.014, 0.068
    lathe('Lantern panes', [(0.028, body0), (0.03, (body0 + body1) / 2), (0.028, body1)], c, 6, cap_start=True,
          cap_end=True, sides_offset=math.radians(30))
    for k in range(6):
        a = math.radians(60 * k)
        tube('Lantern post %d' % k, [c + V(0.031 * math.cos(a), 0.031 * math.sin(a), body0 - 0.002),
                                     c + V(0.033 * math.cos(a), 0.033 * math.sin(a), body1 + 0.002)], [0.0042] * 2, 5)
    for h in (body0, body1):
        lathe('Lantern band %.3f' % h, [(0.033, h - 0.004), (0.035, h), (0.033, h + 0.004)], c, 12)
    lathe('Lantern roof', [(0.046, body1 + 0.004), (0.03, body1 + 0.018), (0.012, body1 + 0.034), (0.002, body1 + 0.044)],
          c, 6, cap_start=True, sides_offset=math.radians(30))
    ring = [c + V(0.013 * math.cos(2 * math.pi * i / 16), 0, body1 + 0.058 + 0.013 * math.sin(2 * math.pi * i / 16))
            for i in range(17)]
    tube('Lantern ring', ring, [0.0042] * 17, 6, cap_start=False, cap_end=False, twist_ref=V(0, 1, 0))


def build_hair_and_quill():
    """Two dark locks framing the face inside the hood; the long braid from behind the right ear over the right
    shoulder and down the chest, tied with an ochre band; a pale quill tucked behind the left ear."""
    for side in (-1, 1):
        s = 'L' if side > 0 else 'R'
        tube('Lock ' + s, [V(0.06 * side, -0.07, 1.19), V(0.082 * side, -0.082, 1.12), V(0.086 * side, -0.078, 1.05),
                           V(0.078 * side, -0.072, 1.0)], [(0.012, 0.02), (0.011, 0.02), (0.009, 0.016), (0.004, 0.008)],
             8, cap_end=False, twist_ref=V(1, 0, 0))
    braid = []
    for k in range(25):
        t = k / 24
        braid.append(bezier(BRAID[0], BRAID[1], BRAID[2], BRAID[3], t))
    radii = []
    for k in range(25):
        t = k / 24
        r = lerp(0.024, 0.016, t)
        r *= 1 + 0.22 * abs(math.sin(t * math.pi * 7.5))      # the plaits
        radii.append((r, r * 0.8))
    tube('Braid', braid, radii, 10, twist_ref=V(0, -1, 0))
    end = BRAID[3]
    tube('Braid tie', [end + V(0, 0, 0.012), end - V(0, 0, 0.01)], [0.018, 0.017], 10)
    tube('Braid tuft', [end - V(0, 0, 0.008), end - V(-0.004, 0.004, 0.04), end - V(-0.006, 0.006, 0.062)],
         [0.016, 0.012, 0.002], 8)
    # The quill: the bare shaft from inside the hood, then the vane, pointing up and back past the hood's left side.
    base, tip = V(0.09, -0.02, 1.12), V(0.178, 0.05, 1.265)
    shaft = [base.lerp(tip, k / 10) for k in range(11)]
    vane = []
    for k in range(11):
        t = k / 10
        w = 0.0025 if t < 0.35 else 0.017 * math.sin(math.pi * min(1.0, (t - 0.35) / 0.65)) ** 0.7 + 0.002
        vane.append((0.0028, w))
    tube('Quill', shaft, vane, 8, twist_ref=V(-0.5, 0.4, 0.2))


# The braid: from behind the right ear over the right shoulder, down the front of the chest to the belt.
BRAID = [V(-0.075, -0.03, 1.07), V(-0.12, -0.08, 0.95), V(-0.088, -0.13, 0.84), V(-0.074, -0.128, 0.72)]


def build_body():
    # Trousers and the tall buckled boots to the knee.
    for side in (-1, 1):
        s = 'L' if side > 0 else 'R'
        x = HIP_X * side
        tube('Leg ' + s, [V(x, 0, HIP_Z + 0.03), V(x, 0, KNEE_Z), V(x, 0.004, ANKLE_Z + 0.02)], [0.05, 0.04, 0.032], 10)
        OCCLUDERS.append(PARTS['Leg ' + s])
        foot = sphere('Foot ' + s, V(x, -0.028, 0.034), (0.036, 0.07, 0.035), 8, 14)
        for v in foot.data.vertices:
            if v.co.z < 0.012:
                v.co.z = 0.012 - (0.012 - v.co.z) * 0.25      # a flat sole
        top = 0.302        # just under the knee, so the bent knee never folds the cuff
        steps = 6
        path = [V(x, 0.004 * (1 - (k / steps)), lerp(0.045, top, k / steps)) for k in range(steps + 1)]
        tube('Boot ' + s, path, [lerp(0.039, 0.045, k / steps) for k in range(steps + 1)], 12)
        tube('Boot cuff ' + s, [V(x, 0.003, top - 0.018), V(x, 0.002, top + 0.02)], [0.05, 0.054], 12)
        for k, z in enumerate((0.1, 0.17, 0.24)):
            tube('Boot strap %s %d' % (s, k), ellipse(x, 0.002, z, 0.047, 0.047, 16) + [V(x + 0.047, 0.002, z)],
                 [(0.0065, 0.0045)] * 17, 6, cap_start=False, cap_end=False, twist_ref=V(0, 0, 1))
            sphere('Boot buckle %s %d' % (s, k), V(x + 0.05 * side, -0.01, z), (0.007, 0.011, 0.009), 5, 8)

    # Sleeves of the coat, dark bracers buckled on the forearms, gloved fists.
    for side in (-1, 1):
        s = 'L' if side > 0 else 'R'
        sh = SHOULDER if side > 0 else mirror_x(SHOULDER)
        el = ELBOW if side > 0 else mirror_x(ELBOW)
        wr = WRIST if side > 0 else mirror_x(WRIST)
        tube('Sleeve ' + s, [sh + V(0, 0, 0.014), sh.lerp(el, 0.5), el, el.lerp(wr, 0.5), wr],
             [0.05, 0.046, 0.042, 0.039, 0.036], 12, cap_start=False, cap_end=False)
        tube('Bracer ' + s, [el.lerp(wr, 0.3), el.lerp(wr, 0.7), wr + (wr - el).normalized() * 0.014],
             [0.044, 0.047, 0.051], 12, cap_start=False, cap_end=False)
        for k, f in enumerate((0.42, 0.78)):
            sphere('Bracer buckle %s %d' % (s, k), el.lerp(wr, f) + V(0.048 * side, -0.008, 0), (0.006, 0.01, 0.008), 5, 8)
        sphere('Fist ' + s, GRIP[s], (0.025, 0.026, 0.029), 8, 12)


def skirt_radius(z):
    t = max(0.0, min(1.0, (WAIST_Z + 0.01 - z) / (WAIST_Z + 0.01 - 0.18)))
    return lerp(0.106, 0.188, t ** 0.9), lerp(0.088, 0.152, t ** 0.9)


def build_coat():
    OCCLUDERS.append(loft('Coat body', [ellipse(0, 0.002, z, rx, ry, 36, math.radians(-90), math.radians(270))
                                        for z, rx, ry in COAT], closed=True))

    # The skirt: two halves meeting at a back seam that opens into a short slit, open at the front from the waist; the
    # hem cut into ragged points (u from the front edge round to the slit on the left half, mirrored on the right; v
    # from the hem (0) to the waist (1)).
    def hem(a):
        z = 0.265
        for at, depth, width in ((22, 0.07, 16), (56, 0.06, 14), (92, 0.085, 16), (128, 0.06, 14), (164, 0.09, 16)):
            z -= depth * max(0.0, 1 - abs(a - at) / width) ** 1.2
        return z

    count = 46
    fractions = [0.0, 0.1, 0.24, 0.42, 0.62, 0.82, 1.0]
    for side in (1, -1):
        rings = []
        for t in fractions:
            gap = lerp(52, 6, t ** 0.7)
            slit = lerp(14, 0, smooth(0.0, 0.45, t))
            a0, a1 = gap / 2, 180 - slit / 2
            ring = []
            for i in range(count):
                a = lerp(a0, a1, i / (count - 1))
                z = lerp(hem(a), WAIST_Z + 0.012, t)
                rx, ry = skirt_radius(z)
                fold = 1 + 0.05 * (1 - t) ** 1.2 * (0.6 * math.cos(math.radians(a) * 7 + 0.4)
                                                    + 0.4 * math.cos(math.radians(a) * 13 + 1.7))
                phi = math.radians(-90 + a)
                p = V(rx * fold * math.cos(phi), 0.008 * (1 - t) + ry * fold * math.sin(phi), max(z, 0.012))
                ring.append(p if side > 0 else mirror_x(p))
            rings.append(ring if side > 0 else list(reversed(ring)))
        OCCLUDERS.append(loft('Coat skirt ' + ('L' if side > 0 else 'R'), rings, closed=False))

    # The ochre under-skirt: just inside the black, its points between the black ones and a little longer.
    def under_hem(a):
        z = 0.235
        for at, depth, width in ((38, 0.07, 14), (74, 0.075, 14), (110, 0.07, 14), (146, 0.08, 14), (180, 0.06, 12)):
            z -= depth * max(0.0, 1 - abs(a - at) / width) ** 1.2
        return z

    for side in (1, -1):
        rings = []
        for t in (0.0, 0.15, 0.35, 0.6):
            gap = lerp(56, 40, t)
            a0, a1 = gap / 2, 180
            ring = []
            for i in range(count):
                a = lerp(a0, a1, i / (count - 1))
                z = lerp(under_hem(a), 0.45, t)
                rx, ry = skirt_radius(z)
                phi = math.radians(-90 + a)
                p = V(rx * 0.95 * math.cos(phi), 0.006 + ry * 0.95 * math.sin(phi), max(z, 0.012))
                ring.append(p if side > 0 else mirror_x(p))
            rings.append(ring if side > 0 else list(reversed(ring)))
        loft('Under-skirt ' + ('L' if side > 0 else 'R'), rings, closed=False)

    # The ochre front panel at the left of the opening, the beacon tower on it; its foot cut in two points.
    a_panel = 30.0
    half_w = 0.05
    rows = []
    for k in range(9):
        t = k / 8                                   # 0 at the point, 1 at the belt
        z = lerp(0.215, WAIST_Z - 0.005, t)
        rx, ry = skirt_radius(z)
        r_mean = (rx + ry) / 2
        row = []
        for i in range(5):
            w = lerp(-half_w, half_w, i / 4)
            a = a_panel + math.degrees(w / r_mean)
            phi = math.radians(-90 + a)
            dz = 0.0 if k else -0.035 * (1 - abs(abs(i - 2) - 1))   # two points at the foot
            row.append(V(rx * 1.07 * math.cos(phi), ry * 1.07 * math.sin(phi) - 0.004, z + dz))
        rows.append(row)
    verts, faces, uvs = [], [], []
    for k, row in enumerate(rows):
        verts.extend(row)
    for k in range(len(rows) - 1):
        for i in range(4):
            faces.append((k * 5 + i, k * 5 + i + 1, (k + 1) * 5 + i + 1, (k + 1) * 5 + i))
            uvs.append([(i / 4, k / 8), ((i + 1) / 4, k / 8), ((i + 1) / 4, (k + 1) / 8), (i / 4, (k + 1) / 8)])
    new_object('Front panel', verts, faces, uvs)

    # The belt over the coat, its bronze buckle at the front; a hip belt slanting from the left hip down to the right,
    # where the lantern hangs; the quiver's strap from the left shoulder across the chest to the right hip and round.
    belt = [on_coat(2 * math.pi * i / 36, WAIST_Z, 1.08) for i in range(37)]
    OCCLUDERS.append(tube('Belt', belt, [(0.015, 0.0065)] * 37, 8, cap_start=False, cap_end=False, twist_ref=V(0, 0, 1)))
    sphere('Belt buckle', on_coat(math.radians(-90), WAIST_Z, 1.17), (0.02, 0.008, 0.018), 6, 10)

    def hip_z(phi):
        return 0.6 + 0.035 * math.cos(phi)

    hip = []
    for i in range(37):
        phi = 2 * math.pi * i / 36
        rx, ry = skirt_radius(hip_z(phi))
        hip.append(V(rx * 1.04 * math.cos(phi), 0.003 + ry * 1.04 * math.sin(phi), hip_z(phi)))
    tube('Hip belt', hip, [(0.012, 0.006)] * 37, 8, cap_start=False, cap_end=False, twist_ref=V(0, 0, 1))
    phi = math.radians(-60)
    rx, ry = skirt_radius(hip_z(phi))
    sphere('Hip buckle', V(rx * 1.1 * math.cos(phi), ry * 1.1 * math.sin(phi), hip_z(phi)), (0.013, 0.007, 0.013), 5, 8)

    def strap_z(phi):
        return 0.8 + 0.115 * math.cos(phi)

    strap = [on_coat(2 * math.pi * i / 40, strap_z(2 * math.pi * i / 40), 1.08) for i in range(41)]
    OCCLUDERS.append(tube('Quiver strap', strap, [(0.013, 0.006)] * 41, 8, cap_start=False, cap_end=False,
                          twist_ref=V(0, 0, 1)))
    sphere('Strap buckle', on_coat(math.radians(-70), strap_z(math.radians(-70)), 1.15), (0.013, 0.007, 0.013), 5, 8)

    # The sea-green sash under the belt, knotted at the left front, its two tails hanging down the left side.
    sash = []
    for i in range(37):
        phi = 2 * math.pi * i / 36
        rx, ry = coat_radius(0.62)
        sash.append(V(rx * 1.1 * math.cos(phi), 0.002 + ry * 1.12 * math.sin(phi), 0.622 + 0.008 * math.sin(3 * phi)))
    OCCLUDERS.append(tube('Sash', sash, [(0.02, 0.008)] * 37, 8, cap_start=False, cap_end=False, twist_ref=V(0, 0, 1)))
    sphere('Sash knot', SASH_KNOT, (0.026, 0.02, 0.024), 8, 12)
    for k, path in enumerate(SASH_TAILS):
        n = len(path)
        tube('Sash tail %d' % k, path, [(0.0045, lerp(0.024, 0.03, j / (n - 1)) * (1 - 0.5 * smooth(0.8, 1.0, j / (n - 1))))
                                        for j in range(n)], 8, twist_ref=V(1, -0.6, 0))


SASH_KNOT = V(0.084, -0.07, 0.618)
SASH_TAILS = [
    [V(0.09, -0.074, 0.6), V(0.112, -0.07, 0.53), V(0.126, -0.064, 0.45), V(0.134, -0.058, 0.37), V(0.138, -0.054, 0.3)],
    [V(0.1, -0.066, 0.6), V(0.13, -0.05, 0.54), V(0.148, -0.036, 0.47), V(0.158, -0.026, 0.41), V(0.162, -0.02, 0.36)],
]


def build_capelet():
    """The ragged shoulder capelet under the hood: open at the front, its hem cut into points, lowest over the arms,
    piped and lined in ochre."""
    count = 48
    gap = math.radians(64)
    a0, a1 = math.radians(-90) + gap / 2, math.radians(270) - gap / 2
    levels = [  # fraction up (0 hem, 1 top), centre y, radius x, radius y
        (0.0, 0.018, 0.212, 0.168),
        (0.3, 0.016, 0.2, 0.158),
        (0.6, 0.014, 0.178, 0.142),
        (0.82, 0.014, 0.152, 0.124),
        (1.0, 0.016, 0.12, 0.104),
    ]
    top = 0.965

    def hem(phi):
        arm = abs(math.cos(phi)) ** 2
        base = 0.795 - 0.045 * arm
        points = 0.03 * max(0.0, math.sin(9 * phi + 0.7)) ** 3
        return base - points

    rings = []
    for t, cy, rx, ry in levels:
        ring = []
        for i in range(count):
            phi = lerp(a0, a1, i / (count - 1))
            z = lerp(hem(phi), top, t ** 0.85)
            ring.append(V(rx * math.cos(phi), cy + ry * math.sin(phi), z))
        rings.append(ring)
    OCCLUDERS.append(loft('Capelet', rings, closed=False))
    sphere('Capelet clasp', V(0.0, -0.104, 0.925), (0.016, 0.008, 0.016), 8, 12)


# The quiver on the back: its mouth behind the left shoulder, its foot at the right of the lower back.
QUIVER_TOP = V(0.112, 0.225, 1.03)
QUIVER_FOOT = V(-0.07, 0.155, 0.64)


def build_quiver():
    axis = (QUIVER_TOP - QUIVER_FOOT).normalized()
    path = [QUIVER_FOOT.lerp(QUIVER_TOP, k / 8) for k in range(9)]
    tube('Quiver', path, [lerp(0.036, 0.043, k / 8) for k in range(9)], 14, cap_start=True, cap_end=False,
         twist_ref=V(0, -1, 0))
    OCCLUDERS.append(PARTS['Quiver'])
    for k, f in enumerate((0.08, 0.5, 0.97)):
        c = QUIVER_FOOT.lerp(QUIVER_TOP, f)
        r = lerp(0.036, 0.043, f) + 0.004
        tube('Quiver band %d' % k, [c - axis * 0.01, c + axis * 0.01], [r, r], 14, cap_start=False, cap_end=False)
    # Seven arrows fanned out of the mouth, their sea-green fletching over the left shoulder.
    side = axis.cross(V(0, 1, 0)).normalized()
    back = side.cross(axis).normalized()
    for k in range(7):
        spread = (k - 3) / 3
        direction = (axis + side * 0.16 * spread + back * 0.08 * math.sin(k * 2.1)).normalized()
        base = QUIVER_TOP - axis * 0.12 + side * 0.022 * spread + back * 0.012 * math.cos(k * 1.7)
        length = 0.2 + 0.03 * math.sin(k * 1.3)
        tip = base + direction * length
        tube('Quiver arrow %d' % k, [base, tip], [0.0045, 0.0045], 5)
        for j, turn in enumerate((0.0, math.pi / 2)):
            across = (side * math.cos(turn + 0.3 * k) + back * math.sin(turn + 0.3 * k)).normalized()
            vane = [tip - direction * lerp(0.085, 0.008, i / 6) for i in range(7)]
            widths = [(0.0022, 0.013 * math.sin(math.pi * (0.15 + 0.85 * i / 6)) ** 0.6 + 0.003) for i in range(7)]
            tube('Fletching %d %d' % (k, j), vane, widths, 6, twist_ref=across)


HIP_HOOK = V(-0.152, 0.07, 0.6)


def build_hip_lantern():
    """A small lantern on a short chain at the right hip, glowing as the hood's does."""
    c = HIP_HOOK + V(-0.006, 0.006, -0.085)
    tube('Hip chain', [HIP_HOOK, HIP_HOOK.lerp(c + V(0, 0, 0.05), 0.5), c + V(0, 0, 0.05)], [0.003] * 3, 5)
    lathe('Hip lantern panes', [(0.02, 0.0), (0.022, 0.02), (0.02, 0.04)], c, 6, cap_start=True, cap_end=True,
          sides_offset=math.radians(30))
    for k in range(6):
        a = math.radians(60 * k)
        tube('Hip lantern post %d' % k, [c + V(0.022 * math.cos(a), 0.022 * math.sin(a), -0.002),
                                         c + V(0.022 * math.cos(a), 0.022 * math.sin(a), 0.042)], [0.0034] * 2, 5)
    lathe('Hip lantern cap', [(0.03, 0.04), (0.016, 0.052), (0.003, 0.06)], c, 6, cap_start=True,
          sides_offset=math.radians(30))
    lathe('Hip lantern foot', [(0.026, -0.008), (0.026, 0.0)], c, 6, cap_start=True, cap_end=True,
          sides_offset=math.radians(30))


def build_bow():
    """The Forge Bow: forge-blackened iron, asymmetric (the grip a little below the middle of its 1.45 units), its limbs
    bent back toward the string, recurved at the tips, knuckled, with iron spurs on its back; the grip bound in
    leather. Built in the right fist's rest frame; the string, drawn or not, is built each frame (apply())."""
    count_up, count_low = 34, 22
    samples = [-BOW_LOWER * (1 - k / count_low) for k in range(count_low)] + \
              [BOW_UPPER * k / count_up for k in range(count_up + 1)]
    path = [bow_curve(s) for s in samples]
    radii = []
    for s in samples:
        length = BOW_UPPER if s >= 0 else BOW_LOWER
        t = abs(s) / length
        r = 0.018 * (1 - 0.62 * t ** 1.15)
        for tk in ((0.3, 0.56, 0.8) if s >= 0 else (0.42, 0.76)):
            r *= 1 + 0.3 * math.exp(-((t - tk) / 0.028) ** 2)
        r = max(r, 0.0024) if t < 0.985 else 0.0016
        radii.append((r * 1.15, r * 0.85))
    tube('Bow', path, radii, 10, twist_ref=BOW_L)
    # Iron spurs on the back at the knuckles, pointing back and toward the tips.
    for s, size in ((0.3 * BOW_UPPER, 0.034), (0.56 * BOW_UPPER, 0.032), (0.8 * BOW_UPPER, 0.028),
                    (-0.42 * BOW_LOWER, 0.028), (-0.76 * BOW_LOWER, 0.026)):
        at = bow_curve(s)
        out = (BOW_B * 0.8 + BOW_U * (0.6 if s > 0 else -0.6)).normalized()
        base = at + BOW_B * 0.008
        tube('Bow spur %.2f' % s, [base, base + out * size * 0.55, base + out * size], [0.0085, 0.005, 0.0008], 6)
    # The hooked tips: a last barb past each nock, curling back.
    for s, sign in ((BOW_UPPER, 1), (-BOW_LOWER, -1)):
        at = bow_curve(s)
        tube('Bow barb %s' % ('up' if sign > 0 else 'low'),
             [at, at + BOW_B * 0.016 + BOW_U * 0.012 * sign, at + BOW_B * 0.03 + BOW_U * 0.006 * sign],
             [0.004, 0.003, 0.0006], 6)
    g = GRIP['R']
    tube('Bow grip', [g - BOW_U * 0.065, g + BOW_U * 0.065], [(0.0235, 0.019), (0.0235, 0.019)], 10, twist_ref=BOW_L)
    for k, h in enumerate((-0.066, 0.066)):
        tube('Bow grip band %d' % k, [g + BOW_U * (h - 0.006), g + BOW_U * (h + 0.006)], [(0.026, 0.021)] * 2, 10,
             twist_ref=BOW_L)


build_head()
build_hood()
build_lantern_finial()
build_hair_and_quill()
build_body()
build_coat()
build_capelet()
build_quiver()
build_hip_lantern()
build_bow()


def material_of(name):
    exact = {
        'Head': 'face', 'Nose': 'skin', 'Neck': 'skin', 'Fist L': 'leather', 'Fist R': 'leather', 'Mouth': 'lips',
        'Hood': 'hood', 'Hood rim': 'hood rim', 'Cowl': 'soot', 'Coat body': 'soot', 'Capelet': 'capelet', 'Capelet clasp': 'bronze',
        'Braid': 'hair', 'Braid tie': 'ochre', 'Braid tuft': 'hair', 'Quill': 'feather', 'Belt': 'leather',
        'Belt buckle': 'bronze', 'Hip belt': 'leather', 'Hip buckle': 'bronze', 'Quiver strap': 'leather',
        'Strap buckle': 'bronze', 'Sash': 'sea', 'Sash knot': 'sea', 'Front panel': 'panel', 'Quiver': 'quiver',
        'Lantern panes': 'lantern', 'Hip lantern panes': 'hip lantern', 'Bow': 'iron', 'Bow grip': 'leather',
        'Hip chain': 'iron', 'Lantern ring': 'iron', 'Lantern roof': 'iron', 'Lantern collar': 'iron',
        'Hip lantern cap': 'iron', 'Hip lantern foot': 'iron',
    }
    if name in exact:
        return exact[name]
    for prefix, key in (('Lock', 'hair'), ('Leg', 'trousers'), ('Foot', 'leather'), ('Boot buckle', 'bronze'),
                        ('Boot cuff', 'leather'), ('Boot', 'leather'), ('Sleeve', 'sleeve'), ('Bracer buckle', 'bronze'),
                        ('Bracer', 'leather'), ('Coat skirt', 'skirt'), ('Under-skirt', 'underskirt'),
                        ('Sash tail', 'sea'), ('Quiver band', 'bronze'), ('Quiver arrow', 'wood'),
                        ('Fletching', 'fletch'), ('Lantern post', 'iron'), ('Lantern band', 'iron'),
                        ('Hip lantern post', 'iron'), ('Bow spur', 'iron'), ('Bow barb', 'iron'),
                        ('Bow grip band', 'bronze')):
        if name.startswith(prefix):
            return key
    raise RuntimeError('No material for ' + name)


for name, obj in PARTS.items():
    obj.data.materials.append(MATERIALS[material_of(name)])
# Small, glowing and glinting parts carry no contour: a dark ring round a buckle or a lantern's pane reads as a hole.
GLOWING = {'Lantern panes', 'Hip lantern panes'}
NO_CONTOUR = {'Nose', 'Mouth', 'Hip chain', 'Lantern ring'} | GLOWING | \
    {n for n in PARTS if 'buckle' in n.lower() or n.startswith(('Boot strap', 'Lantern post', 'Lantern band',
                                                                 'Hip lantern post', 'Capelet clasp'))}
THIN_CONTOUR = ('Bow', 'Arrow', 'Quiver arrow', 'Fletching', 'Quill', 'Lock', 'Braid tuft', 'Sash tail', 'Lantern', 'Hip lantern')
SUBDIVIDE = {'Head', 'Hood', 'Cowl', 'Coat body', 'Coat skirt L', 'Coat skirt R', 'Under-skirt L', 'Under-skirt R', 'Capelet',
             'Sleeve L', 'Sleeve R', 'Bracer L', 'Bracer R', 'Fist L', 'Fist R', 'Leg L', 'Leg R', 'Boot L', 'Boot R',
             'Foot L', 'Foot R', 'Sash', 'Sash knot', 'Neck', 'Braid', 'Quiver', 'Front panel'}
SUBDIVIDE_TWICE = {'Head', 'Hood', 'Coat skirt L', 'Coat skirt R', 'Capelet', 'Coat body'}


# ---------------------------------------------------------------------------------------------------------------------
# Rig: BuildBlenderArcanist.py's skeleton and IK, with the skirt's four panels, the sash's tails, the braid, the hip
# lantern and the bow's two limbs (they flex as the string is drawn)
# ---------------------------------------------------------------------------------------------------------------------
arm_data = bpy.data.armatures.new('Sable rig')
RIG = bpy.data.objects.new('Sable', arm_data)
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
bone('pelvis', (0, 0, HIP_Z), (0, 0, 0.68), 'root')
bone('spine', (0, 0, 0.68), (0, 0, 0.79), 'pelvis')
bone('chest', (0, 0, 0.79), (0, 0, 0.93), 'spine')
bone('neck', (0, 0, 0.93), (0, -0.006, 1.02), 'chest')
bone('head', (0, -0.006, 1.02), (0, -0.006, 1.3), 'neck')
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
    bone('skirt_front1.' + s, (0.05 * side, -0.08, 0.64), (0.1 * side, -0.12, 0.44), 'pelvis')
    bone('skirt_front2.' + s, (0.1 * side, -0.12, 0.44), (0.14 * side, -0.15, 0.2), 'skirt_front1.' + s)
    bone('skirt_back1.' + s, (0.04 * side, 0.08, 0.64), (0.06 * side, 0.12, 0.44), 'pelvis')
    bone('skirt_back2.' + s, (0.06 * side, 0.12, 0.44), (0.07 * side, 0.15, 0.18), 'skirt_back1.' + s)
bone('sash1', tuple(SASH_TAILS[0][0]), tuple(SASH_TAILS[0][2]), 'pelvis')
bone('sash2', tuple(SASH_TAILS[0][2]), tuple(SASH_TAILS[0][4]), 'sash1')
bone('braid1', tuple(BRAID[1]), tuple(BRAID[2]), 'chest')
bone('braid2', tuple(BRAID[2]), tuple(BRAID[3] - V(0, 0, 0.06)), 'braid1')
bone('lantern', tuple(HIP_HOOK), tuple(HIP_HOOK + V(0, 0, -0.1)), 'pelvis')
bone('bow_up', tuple(GRIP['R'] + BOW_U * 0.07), tuple(NOCK_REST['up']), 'hand.R')
bone('bow_low', tuple(GRIP['R'] - BOW_U * 0.07), tuple(NOCK_REST['low']), 'hand.R')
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


BRAID_PATH = [bezier(BRAID[0], BRAID[1], BRAID[2], BRAID[3], k / 24) for k in range(25)]
HEAD_PARTS = ('Head', 'Nose', 'Mouth', 'Quill', 'Lantern')
SKIRT_PARTS = ('Coat skirt', 'Under-skirt', 'Front panel')


# ---- Weights: computed from the geometry, never painted ----
def weights_for(name, co):
    x, y, z = co
    if name.startswith(HEAD_PARTS) or name.startswith('Lock'):
        return {'head': 1.0}
    if name in ('Hood', 'Hood rim'):
        # The cowl's lower edge lies on the shoulders and follows the chest; above the chin it is the head's.
        head = smooth(0.99, 1.06, z)
        neck = smooth(0.94, 0.99, z) * (1 - head)
        return {'head': head, 'neck': neck, 'chest': 1 - head - neck}
    if name in ('Neck', 'Cowl'):
        return {'neck': smooth(0.92, 1.0, z), 'chest': 1 - smooth(0.92, 1.0, z)}
    if name in ('Braid', 'Braid tie', 'Braid tuft'):
        t = along_path(BRAID_PATH, co) if name == 'Braid' else 1.0
        w1, w2 = smooth(0.18, 0.42, t), smooth(0.55, 0.8, t)
        neck = 1 - smooth(0.0, 0.2, t)
        return {'neck': neck, 'chest': (1 - neck) * (1 - w1), 'braid1': w1 * (1 - w2), 'braid2': w2}
    if name in ('Coat body', 'Quiver strap', 'Strap buckle'):
        pelvis = smooth(0.71, 0.64, z)
        chest = smooth(0.75, 0.85, z)
        neck = smooth(0.93, 0.96, z)
        return {'pelvis': pelvis, 'spine': (1 - pelvis) * (1 - chest), 'chest': chest * (1 - neck), 'neck': neck}
    if name.startswith(('Quiver', 'Fletching')) or name == 'Capelet clasp':
        return {'chest': 1.0}
    if name == 'Capelet':
        # The top rides the chest; over each arm it follows the upper arm part of the way, so a raised arm lifts it.
        arm = min(0.65, 0.65 * max(0.0, abs(x) - 0.07) / 0.12 * smooth(0.9, 0.8, z))
        s = 'L' if x > 0 else 'R'
        return {'chest': 1 - arm, 'upper_arm.' + s: arm}
    if name.startswith(('Bow', 'Fist')):
        if name.startswith('Fist'):
            return {'hand.' + name[-1]: 1.0}
        s_along = (Vector(co) - GRIP['R']).dot(BOW_U)
        up = smooth(0.06, 0.22, s_along)
        low = smooth(-0.05, -0.16, s_along)
        return {'hand.R': 1 - up - low, 'bow_up': up, 'bow_low': low}
    if name.startswith(('Sleeve', 'Bracer')):
        s = 'L' if x > 0 else 'R'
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
        shin = smooth(0.355, 0.295, z)
        pelvis = smooth(0.555, 0.615, z)
        return {'shin.' + s: shin, 'thigh.' + s: (1 - shin) * (1 - pelvis), 'pelvis': pelvis}
    if name.startswith('Foot'):
        s = name[-1]
        foot = smooth(0.075, 0.03, z) if z > 0.03 else 1.0
        return {'foot.' + s: foot, 'shin.' + s: 1 - foot}
    if name.startswith('Boot'):
        s = 'L' if x > 0 else 'R'
        foot = smooth(0.08, 0.04, z) if z > 0.04 else 1.0
        return {'foot.' + s: foot, 'shin.' + s: 1 - foot}
    if name.startswith(('Hip chain', 'Hip lantern')):
        return {'lantern': 1.0}
    if name in ('Belt', 'Belt buckle', 'Hip belt', 'Hip buckle', 'Sash', 'Sash knot'):
        return {'pelvis': 1.0}
    if name.startswith('Sash tail'):
        t = along_path(SASH_TAILS[int(name[-1])], co)
        w1, w2 = smooth(0.05, 0.3, t), smooth(0.45, 0.7, t)
        return {'pelvis': 1 - w1, 'sash1': w1 * (1 - w2), 'sash2': w2}
    if name.startswith(SKIRT_PARTS):
        t = (WAIST_Z + 0.012 - z) / (WAIST_Z + 0.012 - 0.18)
        top = 1 - smooth(0.0, 0.22, t)
        upper = 1 - smooth(0.25, 0.7, t)
        s = 'L' if x > 0 else 'R'
        a = math.degrees(math.atan2(abs(x), -y))        # 0 at the front, 180 at the back seam
        front = max(0.0, math.cos(math.radians(a - 40))) ** 2
        back = max(0.0, math.cos(math.radians(a - 150))) ** 2
        total = front + back + 1e-6
        rest = 1 - top
        w = {'pelvis': top}
        for key, share in (('skirt_front%d.' + s, front / total), ('skirt_back%d.' + s, back / total)):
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


def finish_modifiers(obj, contour=True):
    if obj.name in SUBDIVIDE:
        sub = obj.modifiers.new('Smooth', 'SUBSURF')
        sub.levels = sub.render_levels = 2 if obj.name in SUBDIVIDE_TWICE else 1
        sub.quality = 3
    clamp = obj.modifiers.new('Floor', 'NODES')
    clamp.node_group = FLOOR
    if contour and obj.name not in NO_CONTOUR:
        obj.data.materials.append(MATERIALS['outline'])
        hull = obj.modifiers.new('Contour', 'SOLIDIFY')
        hull.thickness = CONTOUR * (0.55 if obj.name.startswith(THIN_CONTOUR) else 1.0)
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
    leans a raised bone to Sable's left (a hanging one swings to its right), +z turns it to the left."""
    return (Matrix.Rotation(math.radians(z), 3, 'Z') @ Matrix.Rotation(math.radians(y), 3, 'Y')
            @ Matrix.Rotation(math.radians(x), 3, 'X'))


class Pose:
    def __init__(self):
        self.rot = {}
        self.offset = Vector()
        self.feet = {}            # 'L'/'R' -> (ankle target, foot pitch degrees, foot yaw degrees)
        self.hands = {}           # 'L'/'R' -> (fist target, 3x3 rig-space rotation of the hand, elbow pole)
        self.draw = 0.0           # how far the string is drawn to the left fist (0 braced, 1 full draw)
        self.flex = 0.0           # the limbs' bend toward the string, in degrees
        self.arrow = False        # an arrow nocked on the string, pointing through the arrow rest
        self.burst = None         # (rig-space point, size): the ember burst at the loose
        self.arrow_scale = 1.0    # the Scatter Shot's arrows are drawn larger, so three read at the phone's size
        self.fan = ()             # more arrows on the string: degrees off the nocked one, across the bow's plane
        self.heavy = False        # the nocked arrow is the Piercing Volley's: longer, thicker, its shaft burning
        self.spray = 0.0          # the Scatter Shot's flash: a fan of ember streaks this long off the arrow rest
        self.lance = 0.0          # the Piercing Volley's: one ember streak this long
        self.glow = dict(GLOWS)   # the glow levels: lantern, hip lantern, string, halo, flare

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


def bow_held(up, back):
    """The right hand's rotation that turns the bow's long axis along `up` and its back toward `back` (rig space)."""
    return basis(Vector(up), Vector(back)) @ basis(BOW_U, BOW_B).transposed()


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
        # The target is the fist; the wrist follows from the hand's own rotation.
        wrist_target = Vector(target) - hand_rot @ (GRIP[s] - wr0)
        elbow, wrist, hinge = two_bone(shoulder, wrist_target, l1, l2, Vector(pole))
        rest_pole = Vector((0.3 if s == 'L' else -0.3, 1, -0.1))
        _, _, rest_hinge = two_bone(sh0, wr0, l1, l2, rest_pole)
        W_upper = frame_from(elbow - shoulder, hinge) @ frame_from(el0 - sh0, rest_hinge).transposed()
        W_fore = frame_from(wrist - elbow, hinge) @ frame_from(wr0 - el0, rest_hinge).transposed()
        return {'upper_arm.' + s: W_upper, 'forearm.' + s: W_fore, 'hand.' + s: hand_rot}


def rig_matrix():
    return Matrix.LocRotScale(RIG.location, RIG.rotation_euler, RIG.scale)


def bow_points(pose, solver=None):
    """The bow's nocks, the arrow rest and the string's nocking point (drawn by pose.draw toward the left fist) in the
    rig's space for a pose."""
    if solver is None:
        pose.add('bow_up', rot(x=-pose.flex))
        pose.add('bow_low', rot(x=pose.flex))
        solver = Solver(pose)
        solver.solve()
    up = solver.G['bow_up'] @ NOCK_REST['up']
    low = solver.G['bow_low'] @ NOCK_REST['low']
    rest = solver.G['hand.R'] @ ARROW_REST
    braced = solver.G['hand.R'] @ STRING_REST
    fist = solver.G['hand.L'] @ GRIP['L']
    middle = braced.lerp(fist, pose.draw)
    return dict(up=up, low=low, rest=rest, middle=middle, grip=solver.G['hand.R'] @ GRIP['R'])


STRING_SAMPLES = 7


def dynamic_mesh(name, verts, faces, material, uvs=None):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(v) for v in verts], [], faces)
    if uvs is not None:
        layer = mesh.uv_layers.new(name='UVMap')
        for poly in mesh.polygons:
            for loop_index in poly.loop_indices:
                layer.data[loop_index].uv = uvs[mesh.loops[loop_index].vertex_index]
    for poly in mesh.polygons:
        poly.use_smooth = True
    mesh.materials.append(material)
    obj = bpy.data.objects.new(name, mesh)
    collection.objects.link(obj)
    obj.parent = RIG
    return obj


def tube_topology(points, count):
    faces = []
    for j in range(points - 1):
        for i in range(count):
            i1 = (i + 1) % count
            faces.append((j * count + i, j * count + i1, (j + 1) * count + i1, (j + 1) * count + i))
    uvs = [(j / (points - 1), i / count) for j in range(points) for i in range(count)]
    return faces, uvs


STRING_POINTS = 2 * STRING_SAMPLES + 1
_faces, _uvs = tube_topology(STRING_POINTS, 6)
STRING = dynamic_mesh('Ember string', [V(0, 0, 0)] * (STRING_POINTS * 6), _faces, MATERIALS['string'], _uvs)
HALO = dynamic_mesh('Ember string halo', [V(0, 0, 0)] * (STRING_POINTS * 6), _faces, MATERIALS['halo'], _uvs)


def build_loose_arrow():
    """The nocked arrow, along +Y from its nock at the origin: a dark shaft, sea-green fletching, an ember head."""
    shaft = [V(0, 0, 0), V(0, ARROW_LENGTH - 0.03, 0)]
    a = tube('Arrow shaft', shaft, [0.0055, 0.0055], 6, twist_ref=V(0, 0, 1))
    h = tube('Arrowhead', [V(0, ARROW_LENGTH - 0.035, 0), V(0, ARROW_LENGTH - 0.02, 0), V(0, ARROW_LENGTH + 0.012, 0)],
             [0.007, 0.0105, 0.0008], 6, twist_ref=V(0, 0, 1))
    vanes = []
    for j, across in enumerate((V(1, 0, 0), V(0, 0, 1))):
        path = [V(0, lerp(0.012, 0.095, i / 6), 0) for i in range(7)]
        widths = [(0.0022, 0.014 * math.sin(math.pi * (0.15 + 0.85 * (1 - i / 6))) ** 0.6 + 0.003) for i in range(7)]
        vanes.append(tube('Arrow fletching %d' % j, path, widths, 6, twist_ref=across))
    objects = [a, h] + vanes
    for obj, mat in zip(objects, ['wood', 'arrowhead', 'fletch', 'fletch']):
        obj.data.materials.append(MATERIALS[mat])
        del PARTS[obj.name]
        obj.parent = RIG
        attr = obj.data.color_attributes.new('occlusion', 'FLOAT_COLOR', 'POINT')
        for i in range(len(obj.data.vertices)):
            attr.data[i].color = (1.0, 1.0, 1.0, 1.0)
    return objects


ARROW = build_loose_arrow()


def arrow_copies():
    """The Scatter Shot's two further arrows: the nocked one's meshes, linked."""
    copies = []
    for n in range(2):
        copies.append([])
        for obj in ARROW:
            twin = obj.copy()
            twin.name = 'Fan %d %s' % (n, obj.name)
            collection.objects.link(twin)
            twin.hide_render = True
            copies[-1].append(twin)
    return copies


HEAVY_LENGTH = 0.74


def build_heavy_arrow():
    """The Piercing Volley's arrow, along +Y from its nock: a burning shaft, a long barbed ember head, big fletching."""
    e = HEAVY_LENGTH
    objects = [
        (tube('Heavy shaft', [V(0, 0, 0), V(0, e - 0.09, 0)], [0.0095, 0.0095], 8, twist_ref=V(0, 0, 1)), 'string'),
        (tube('Heavy head', [V(0, e - 0.115, 0), V(0, e - 0.1, 0), V(0, e - 0.075, 0), V(0, e + 0.03, 0)],
              [0.008, 0.03, 0.024, 0.001], 8, twist_ref=V(0, 0, 1)), 'arrowhead')]
    for j, across in enumerate((V(1, 0, 0), V(0, 0, 1))):
        path = [V(0, lerp(0.015, 0.15, i / 6), 0) for i in range(7)]
        widths = [(0.003, 0.026 * math.sin(math.pi * (0.15 + 0.85 * (1 - i / 6))) ** 0.6 + 0.004) for i in range(7)]
        objects.append((tube('Heavy fletching %d' % j, path, widths, 6, twist_ref=across), 'fletch'))
    for obj, mat in objects:
        obj.data.materials.append(MATERIALS[mat])
        del PARTS[obj.name]
        obj.parent = RIG
        obj.hide_render = True
        attr = obj.data.color_attributes.new('occlusion', 'FLOAT_COLOR', 'POINT')
        for i in range(len(obj.data.vertices)):
            attr.data[i].color = (1.0, 1.0, 1.0, 1.0)
    return [obj for obj, _ in objects]


FAN = arrow_copies()
HEAVY = build_heavy_arrow()


def build_burst():
    """The ember burst at the loose: thin spikes in every direction from a point, white-hot at the root."""
    verts, faces, uvs = [], [], []
    count = 14
    for k in range(count):
        zc = 1 - (k + 0.5) / count * 2
        r = math.sqrt(max(0.0, 1 - zc * zc))
        a = k * 2.399963
        d = V(r * math.cos(a), r * math.sin(a), zc)
        length = 1.0 if k % 2 else 0.6
        side = d.orthogonal().normalized()
        side2 = d.cross(side)
        base = len(verts)
        for s in (side, side2, -side, -side2):
            verts.append(s * 0.12)
            uvs.append((0.0, 0.5))
        verts.append(d * length)
        uvs.append((1.0, 0.5))
        for i in range(4):
            faces.append((base + i, base + (i + 1) % 4, base + 4))
    return dynamic_mesh('Ember burst', verts, faces, MATERIALS['flare'], uvs)


BURST = build_burst()


def build_streaks(name, streaks):
    """Flat ember streaks from the origin along +Y, spread in the XY plane: (degrees off +Y, length, half width)."""
    verts, faces, uvs = [], [], []
    for degrees, length, width in streaks:
        a = math.radians(degrees)
        d, side, up = V(math.sin(a), math.cos(a), 0), V(math.cos(a), -math.sin(a), 0), V(0, 0, 1)
        base = len(verts)
        verts.append(d * 0.1)
        uvs.append((0.0, 0.5))
        for offset in (side * width, up * width, -side * width, -up * width):
            verts.append(d * length * 0.3 + offset)
            uvs.append((0.25, 0.5))
        verts.append(d * length)
        uvs.append((1.0, 0.5))
        for i in range(4):
            j = (i + 1) % 4
            faces.append((base, base + 1 + j, base + 1 + i))
            faces.append((base + 1 + i, base + 1 + j, base + 5))
    obj = dynamic_mesh(name, verts, faces, MATERIALS['flare'], uvs)
    obj.hide_render = True
    return obj


SPRAY = build_streaks('Scatter streaks', [(-56, 0.8, 0.04), (-28, 0.95, 0.045), (0, 1.0, 0.045), (28, 0.95, 0.045), (56, 0.8, 0.04)])
LANCE = build_streaks('Volley streak', [(0, 1.0, 0.075), (90, 0.26, 0.03), (-90, 0.26, 0.03)])


def apply(pose):
    pose.add('bow_up', rot(x=-pose.flex))
    pose.add('bow_low', rot(x=pose.flex))
    solver = Solver(pose)
    basis_ = solver.solve()
    for b, m in basis_.items():
        RIG.pose.bones[b].matrix_basis = m
    for key, level in pose.glow.items():
        set_glow(key, level)
    points = bow_points(pose, solver)
    # The string: from the upper nock to the nocking point and on to the lower nock, a thin ember core; its halo on
    # the loose a soft wider glow round it.
    path = [points['up'].lerp(points['middle'], k / STRING_SAMPLES) for k in range(STRING_SAMPLES)] + \
           [points['middle'].lerp(points['low'], k / STRING_SAMPLES) for k in range(STRING_SAMPLES + 1)]
    for obj, radius in ((STRING, 0.0048 + 0.0022 * max(0.0, pose.glow['string'] - 0.5)), (HALO, 0.016)):
        rings = tube_rings(path, [radius] * len(path), 6, (points['rest'] - points['grip']).normalized())
        for i, p in enumerate([p for ring in rings for p in ring]):
            obj.data.vertices[i].co = p
        obj.data.update()
    HALO.hide_render = pose.glow['halo'] <= 0.0
    # The nocked arrow: its nock on the string, through the arrow rest.
    direction = (points['rest'] - points['middle']).normalized()
    across = direction.cross(V(0, 0, 1))
    if across.length < 1e-4:
        across = V(1, 0, 0)
    across.normalize()
    upish = across.cross(direction).normalized()
    m = Matrix((across, direction, upish)).transposed().to_4x4()
    m.translation = points['middle']
    if pose.arrow_scale != 1.0:
        m = m @ Matrix.Scale(pose.arrow_scale, 4)
    for obj in ARROW:
        obj.matrix_basis = m
        obj.hide_render = not pose.arrow or pose.heavy
    for obj in HEAVY:
        obj.matrix_basis = m
        obj.hide_render = not (pose.arrow and pose.heavy)
    # A fan spreads along the bow, in the plane of its long axis and the arrow, about the nock.
    long_axis = points['up'] - points['low']
    long_axis = (long_axis - direction * long_axis.dot(direction)).normalized()
    flat = Matrix((long_axis, direction, long_axis.cross(direction))).transposed().to_4x4()
    flat.translation = points['middle']
    for n, twins in enumerate(FAN):
        for obj in twins:
            obj.hide_render = not (pose.arrow and n < len(pose.fan))
            if n < len(pose.fan):
                obj.matrix_basis = flat @ Matrix.Rotation(math.radians(pose.fan[n]), 4, 'Z') @ \
                    Matrix.Scale(pose.arrow_scale, 4)
    # The streaks leave straight ahead of the bow's back (a loosed string's own line tilts with the bow's cant).
    ahead = solver.W['hand.R'] @ BOW_B
    long_axis = solver.W['hand.R'] @ BOW_U
    flat = Matrix((long_axis, ahead, long_axis.cross(ahead))).transposed().to_4x4()
    flat.translation = points['rest']
    for obj, size in ((SPRAY, pose.spray), (LANCE, pose.lance)):
        obj.hide_render = size <= 0.0
        if size > 0.0:
            obj.matrix_basis = flat @ Matrix.Scale(size, 4)
    if pose.burst:
        at, size = pose.burst
        BURST.matrix_basis = Matrix.Translation(at) @ Matrix.Scale(size, 4)
        BURST.hide_render = False
    else:
        BURST.hide_render = True
    return basis_, points


# ---------------------------------------------------------------------------------------------------------------------
# The clips. Every function returns a Pose for a frame; the stance is shared.
# ---------------------------------------------------------------------------------------------------------------------
def cloth(p, back=0.0, front=0.0, sash=0.0, sash_out=0.0, braid=0.0, braid_side=0.0, lantern=0.0, lantern_side=0.0,
          pitch=0.0):
    """The loose parts, in degrees: the skirt's back panels trailing (+), its front panels kicking (+ forward), the
    sash's tails swung back (+) and out to the left, the braid swung forward off the chest (+) and sideways, the hip
    lantern swung back (+) and out, and the hanging parts pitched against a body bent over so they still fall."""
    for s in ('L', 'R'):
        p.add('skirt_back1.' + s, rot(x=back * 0.6))
        p.add('skirt_back2.' + s, rot(x=back * 0.4))
        p.add('skirt_front1.' + s, rot(x=-front * 0.6))
        p.add('skirt_front2.' + s, rot(x=-front * 0.4))
    p.add('sash1', rot(x=sash * 0.6 + pitch, y=-sash_out * 0.6))
    p.add('sash2', rot(x=sash * 0.4, y=-sash_out * 0.4))
    p.add('braid1', rot(x=-braid * 0.6 + pitch * 0.6, y=braid_side * 0.5))
    p.add('braid2', rot(x=-braid * 0.4 + pitch * 0.4, y=braid_side * 0.3))
    p.add('lantern', rot(x=lantern + pitch, y=lantern_side))


REST_FIST = V(-0.245, -0.165, 0.62)
REST_BOW = (V(-0.05, 0.05, 1), V(-0.38, -0.925, 0))


def bow_rest_hand(p, breath=0.0):
    """The bow upright at the front right, held out at the grip, its lower tip above the floor, the string toward
    the body, as on the design sheet; held clear of the skirt's flare and of the hood."""
    p.hands['R'] = (REST_FIST + V(0, 0, 0.003 * breath), bow_held(*REST_BOW), (-0.7, 0.6, -0.2))


def free_hand(p, breath=0.0):
    p.hands['L'] = (V(0.19, -0.012, 0.612 + 0.003 * breath), Matrix.Identity(3), (0.6, 0.8, -0.1))


def stance(breath=0.0, sway=0.0):
    p = Pose()
    # Very upright and still: the weight on the left leg, the hips turned a touch, the hood level and watchful.
    p.add('pelvis', rot(x=0, y=1.5, z=4))
    p.add('spine', rot(x=-1 + 0.4 * breath, y=-1))
    p.add('chest', rot(x=-2 - 0.9 * breath, z=-4))
    p.add('neck', rot(x=1))
    p.add('head', rot(x=3 + 0.8 * breath, y=1.5, z=3))
    p.offset = V(0.008 + 0.002 * sway, 0, 0.002 * breath)
    p.feet['R'] = (V(-0.074, -0.024, ANKLE_Z), 0, -8)
    p.feet['L'] = (V(0.068, 0.03, ANKLE_Z), 0, 10)
    bow_rest_hand(p, breath)
    free_hand(p, breath)
    return p


def idle(k, n):
    b = math.sin(2 * math.pi * k / n)
    sway = math.sin(2 * math.pi * k / n + 1.1)
    p = stance(b, sway)
    # The updraft: the skirt's back stirs, the sash's tails lift a beat later, the braid and the lantern sway a little.
    cloth(p, back=3 + 2 * sway, front=1 * b, sash=4 + 5 * math.sin(2 * math.pi * k / n + 2.2),
          sash_out=3 + 3 * math.sin(2 * math.pi * k / n + 0.6), braid=1 * sway, braid_side=-2 * b,
          lantern=3 * math.sin(2 * math.pi * k / n + 0.3), lantern_side=2 * math.sin(2 * math.pi * k / n + 1.9))
    # The lanterns breathe; the string's embers too, a beat apart.
    p.glow['lantern'] = 0.5 + 0.06 * math.sin(2 * math.pi * k / n * 2 + 0.5)
    p.glow['hip lantern'] = 0.5 + 0.06 * math.sin(2 * math.pi * k / n * 2 + 2.0)
    p.glow['string'] = 0.5 + 0.05 * math.sin(2 * math.pi * k / n + 1.0)
    return p


def walk_legs(p, phase, lean=6.0):
    """The stride's lower body and its weight: distance-driven, two steps a cycle, the right foot's contact at 0."""
    bob = -0.02 * (0.5 + 0.5 * math.cos(4 * math.pi * (phase - 0.07)))
    p.offset = V(0.005 * math.sin(2 * math.pi * phase), 0, bob - 0.008)
    excursion = STRIDE * DUTY / 2
    for s, offset, x in (('R', 0.0, -0.062), ('L', 0.5, 0.062)):
        q = (phase + offset) % 1.0
        if q < DUTY:       # planted: slides back at the floor's speed
            t = q / DUTY
            y = lerp(-excursion, excursion, t)
            z = ANKLE_Z
            pitch = lerp(-8, 12, smooth(0.6, 1.0, t))
        else:              # swinging through, lifted
            t = (q - DUTY) / (1 - DUTY)
            y = lerp(excursion, -excursion, smooth(0.0, 1.0, t))
            z = ANKLE_Z + 0.085 * math.sin(math.pi * t) ** 1.1
            pitch = lerp(32, -14, t)
        p.feet[s] = (V(x, y, z), pitch, 0)
    swing = math.cos(2 * math.pi * phase)      # +1 at the right foot's contact (the right leg forward)
    p.add('pelvis', rot(x=2, z=6 * swing))
    p.add('spine', rot(x=lean * 0.45, z=-3 * swing))
    p.add('chest', rot(x=lean * 0.4, z=-5 * swing))
    p.add('neck', rot(x=1))
    p.add('head', rot(x=-lean * 0.6, z=2 * swing))
    lag = 2 * math.pi * (phase - 0.07)
    p.add('skirt_front1.R', rot(x=-14 * math.cos(lag)))
    p.add('skirt_front2.R', rot(x=-10 * math.cos(lag - 0.5)))
    p.add('skirt_front1.L', rot(x=14 * math.cos(lag)))
    p.add('skirt_front2.L', rot(x=10 * math.cos(lag - 0.5)))
    flutter = math.cos(4 * math.pi * (phase - 0.12))
    for s, sign in (('L', 1), ('R', -1)):
        p.add('skirt_back1.' + s, rot(x=12 + 3 * flutter, y=-3 * sign * swing))
        p.add('skirt_back2.' + s, rot(x=10 + 6 * flutter))
    p.add('sash1', rot(x=22 + 6 * flutter, y=-6))
    p.add('sash2', rot(x=14 + 8 * math.cos(4 * math.pi * (phase - 0.25))))
    p.add('braid1', rot(x=-4 - 3 * flutter, y=3 * swing))
    p.add('braid2', rot(x=-3 - 2 * flutter))
    p.add('lantern', rot(x=18 + 8 * flutter, y=6 * swing))
    return swing


def walk(k, n):
    phase = k / n
    p = stance()
    p.rot = {}
    swing = walk_legs(p, phase)
    # The bow carried in the right hand, its top tipped forward, swinging only a little; the left fist swings free.
    p.hands['R'] = (V(-0.265, 0.025 * swing - 0.04, 0.615 + 0.008 * abs(swing)),
                    bow_held(V(-0.03, -0.16 - 0.04 * swing, 0.99), V(-0.4, -0.92, 0.0)), (-0.7, 0.6, -0.2))
    p.hands['L'] = (V(0.19, -0.075 * swing - 0.005, 0.62 + 0.012 * abs(swing)), Matrix.Identity(3), (0.6, 0.8, -0.1))
    p.glow['string'] = 0.52
    return p


# The shot. Sable is left-handed: the bow in the right hand, drawn with the left, the arrows over the left shoulder. To
# loose it turns side-on, the bow arm toward the target (-Y), the head turned back to sight along the arrow; the bow
# canted out a little so its curve shows. The clip begins at full draw as the shot fires (the damage lands as the clip
# starts, as for the family's strikes): the draw, the loose with the string flashing, the follow-through, the bow
# lowering, the settle back toward the rest.
AIM_FIST = V(-0.036, -0.4, 0.885)
AIM_BOW = (V(-0.26, 0.0, 0.966), V(0.0, -1.0, 0.0))
ANCHOR = V(-0.046, -0.075, 0.935)
STRIKE_KEYS = [
    dict(twist=60, fist=AIM_FIST, up=AIM_BOW[0], back=AIM_BOW[1], draw_hand=ANCHOR, draw=1.0, flex=11, arrow=True,
         string=0.72, halo=0.0, burst=0.0),                                               # the full draw: the shot
    dict(twist=62, fist=AIM_FIST + V(0, -0.012, 0.006), up=AIM_BOW[0], back=AIM_BOW[1], draw_hand=V(-0.03, 0.07, 0.99),
         draw=0.0, flex=-3, arrow=False, string=1.0, halo=1.0, burst=1.0),               # the loose: the flash
    dict(twist=60, fist=AIM_FIST + V(0, 0.0, -0.012), up=AIM_BOW[0], back=AIM_BOW[1], draw_hand=V(0.02, 0.06, 0.94),
         draw=0.0, flex=1, arrow=False, string=0.75, halo=0.45, burst=0.45),             # the follow-through
    dict(twist=30, fist=V(-0.16, -0.24, 0.77), up=V(-0.15, -0.28, 0.95), back=V(-0.3, -0.95, 0.0),
         draw_hand=V(0.13, -0.06, 0.72), draw=0.0, flex=0, arrow=False, string=0.6, halo=0.0, burst=0.0),  # lowering
    dict(twist=8, fist=V(-0.24, -0.15, 0.625), up=V(-0.06, 0.02, 1.0), back=V(-0.4, -0.92, 0.0),
         draw_hand=V(0.18, -0.03, 0.63), draw=0.0, flex=0, arrow=False, string=0.54, halo=0.0, burst=0.0),  # the settle
]


def shot_upper(p, key, head=True):
    """The upper body of a shot (the strike's keys, the walk strike's loose): the torso turned side-on, the bow arm
    out, the draw hand at its key, the string, the flex and the glows."""
    twist = key['twist']
    p.add('spine', rot(z=twist * 0.35))
    p.add('chest', rot(x=-2, z=twist * 0.65))
    if head:
        p.add('neck', rot(z=-twist * 0.35))
        p.add('head', rot(x=4, z=-twist * 0.5, y=-3 * twist / 60))
    p.hands['R'] = (V(*key['fist']), bow_held(key['up'], key['back']), (-0.5, 0.5, -0.7))
    p.hands['L'] = (V(*key['draw_hand']), Matrix.Identity(3), (0.6, 0.75, 0.25))
    p.draw, p.flex, p.arrow = key['draw'], key['flex'], key['arrow']
    p.glow['string'] = key['string']
    p.glow['halo'] = key['halo']
    p.glow['flare'] = key['burst']


def strike_stance():
    p = stance()
    # Side-on to the target, the feet apart, the right foot leading.
    p.add('pelvis', rot(z=18))
    p.feet['R'] = (V(-0.05, -0.085, ANKLE_Z), 0, 28)
    p.feet['L'] = (V(0.085, 0.07, ANKLE_Z), 0, 52)
    p.offset = V(0.004, 0.0, -0.01)
    return p


def posed_bow(p):
    """bow_points for a pose still being built, solved on a copy (bow_points adds the flex to the pose it solves)."""
    probe = Pose()
    probe.rot = dict(p.rot)
    probe.offset = p.offset
    probe.feet = dict(p.feet)
    probe.hands = dict(p.hands)
    probe.draw = p.draw
    return bow_points(probe)


def burst_at(p, key):
    """The ember burst just ahead of the arrow rest, on the loose."""
    if key['burst'] <= 0:
        return
    points = posed_bow(p)
    ahead = (points['rest'] - points['middle']).normalized()
    p.burst = (points['rest'] + ahead * 0.04, 0.09 * (0.6 + 0.4 * key['burst']))


def strike(k, n):
    key = STRIKE_KEYS[k]
    p = strike_stance()
    if k < 3:
        shot_upper(p, key)
    else:
        # Turning back from the shot: the torso unwinds, the head with it.
        twist = key['twist']
        p.add('spine', rot(z=twist * 0.35))
        p.add('chest', rot(x=-2, z=twist * 0.65))
        p.add('neck', rot(z=-twist * 0.3))
        p.add('head', rot(x=3, z=-twist * 0.45))
        p.hands['R'] = (V(*key['fist']), bow_held(key['up'], key['back']), (-0.6, 0.7, -0.3))
        p.hands['L'] = (V(*key['draw_hand']), Matrix.Identity(3), (0.6, 0.8, -0.1))
        p.glow['string'] = key['string']
    cloth(p, back=4 + (2 if k == 1 else 0), sash=6, sash_out=4, braid=-2 if k == 1 else 0, lantern=4 if k < 2 else 2)
    burst_at(p, key)
    return p


def walk_strike(k, n):
    """The stride's legs and weight under the loose, flash and all: shown for a strike's duration while Sable walks,
    so the stride never stops for a shot."""
    p = walk(k, n)
    key = dict(STRIKE_KEYS[1])
    key['twist'] = 48
    shot_upper(p, key)
    burst_at(p, key)
    return p


# The cast: the bow raised skyward as Sable lit the beacons. The bow swings up before it, rises overhead upright in the
# right fist, the left hand strikes the string and the ember line blazes from tip to tip - a flare at the upper tip, the
# hood's lantern flaring with it - then the bow comes down. The root never moves.
CAST_KEYS = [
    dict(fist=V(-0.15, -0.22, 0.93), up=V(-0.04, -0.06, 1), back=V(-0.35, -0.94, 0), draw_hand=V(0.02, -0.17, 0.86),
         draw=0.0, lean=-2, look=-4, string=0.62, halo=0.0, burst=0.0, lantern=0.62),     # the swing up
    dict(fist=V(-0.17, -0.09, 1.14), up=V(0.03, 0.02, 1), back=V(-0.3, -0.95, 0), draw_hand=V(-0.1, -0.03, 1.08),
         draw=0.35, lean=-6, look=-12, string=0.8, halo=0.3, burst=0.0, lantern=0.75),    # overhead, the string struck
    dict(fist=V(-0.17, -0.09, 1.16), up=V(0.03, 0.02, 1), back=V(-0.3, -0.95, 0), draw_hand=V(-0.02, 0.02, 0.98),
         draw=0.0, lean=-7, look=-14, string=1.0, halo=1.0, burst=1.0, lantern=1.0),      # the blaze: the beacon lit
    dict(fist=V(-0.17, -0.09, 1.15), up=V(0.03, 0.02, 1), back=V(-0.3, -0.95, 0), draw_hand=V(0.08, 0.0, 0.96),
         draw=0.0, lean=-6, look=-11, string=0.86, halo=0.55, burst=0.5, lantern=0.88),   # held, burning down
    dict(fist=V(-0.2, -0.17, 0.82), up=V(-0.05, 0.03, 1), back=V(-0.38, -0.925, 0), draw_hand=V(0.15, -0.04, 0.7),
         draw=0.0, lean=-2, look=-4, string=0.6, halo=0.0, burst=0.0, lantern=0.66),     # lowering
]


def cast(k, n):
    c = CAST_KEYS[k]
    p = stance()
    p.offset = V(0.006, 0.01, -0.004)
    p.add('spine', rot(x=c['lean'] * 0.4, z=6))
    p.add('chest', rot(x=c['lean'] * 0.6, z=8))
    p.add('neck', rot(x=c['look'] * 0.3, z=-5))
    p.add('head', rot(x=c['look'] * 0.7, z=-6))
    p.hands['R'] = (c['fist'], bow_held(c['up'], c['back']), (-0.8, 0.4, -0.3))
    p.hands['L'] = (c['draw_hand'], Matrix.Identity(3), (0.7, 0.3, -0.4))
    p.draw = c['draw']
    p.flex = 6 * c['draw'] - (2 if k == 2 else 0)
    p.glow['string'] = c['string']
    p.glow['halo'] = c['halo']
    p.glow['flare'] = c['burst']
    p.glow['lantern'] = c['lantern']
    p.glow['hip lantern'] = 0.5 + 0.4 * (c['lantern'] - 0.5)
    cloth(p, back=4 + 4 * c['burst'], sash=5 + 6 * c['burst'], sash_out=4, braid=-2, lantern=3)
    if c['burst'] > 0:
        points = posed_bow(p)
        tip = points['up'] + (points['up'] - points['grip']).normalized() * 0.03
        p.burst = (tip, 0.15 * (0.55 + 0.45 * c['burst']))
    return p


def hit(k, n):
    """A flinch: the chest snaps back and the hood turns from the blow, the hips give, the bow jolts out and tilts, the
    skirt, the sash and the braid whip forward a beat late; then back to the stance."""
    amount = [1.0, 0.65, 0.25][k]
    whip = [0.4, 1.0, 0.45][k]
    p = stance()
    p.offset = V(0, 0.038 * amount, -0.018 * amount)
    p.add('pelvis', rot(x=-5 * amount))
    p.add('spine', rot(x=-10 * amount))
    p.add('chest', rot(x=-12 * amount, y=-4 * amount))
    p.add('head', rot(x=-12 * amount, z=-10 * amount))
    p.hands['R'] = (REST_FIST + V(-0.045, 0.03, 0.03) * amount,
                    bow_held(REST_BOW[0] + V(-0.22, 0.1, 0) * amount, REST_BOW[1]), (-0.7, 0.6, -0.2))
    p.hands['L'] = (V(0.19, -0.012, 0.612) + V(0.05, 0.02, 0.1) * amount, Matrix.Identity(3), (0.6, 0.8, -0.1))
    cloth(p, back=-6 * amount, front=6 * whip, sash=-12 * whip, sash_out=6 * whip, braid=10 * whip, lantern=-14 * whip)
    p.glow['string'] = 0.5 + 0.15 * amount
    return p


def death(k, n):
    """"Someone has to light the way." A stagger back, then the knees go and Sable kneels, the bow planted upright
    before it, then slumps forward against the bow, the hood bowed; the hood's lantern, the hip lantern and the string
    go dark. Compact and upright, so it reads from every facing; the root never moves."""
    keys = [  # the hips' drop, the recoil, the slump, the lights
        dict(drop=0.0, back=1.0, slump=0.0, plant=0.0, light=0.45),
        dict(drop=0.14, back=0.35, slump=0.15, plant=0.6, light=0.38),
        dict(drop=0.26, back=0.0, slump=0.4, plant=1.0, light=0.3),
        dict(drop=0.3, back=0.0, slump=0.75, plant=1.0, light=0.15),
        dict(drop=0.315, back=0.0, slump=1.0, plant=1.0, light=0.0),
    ]
    c = keys[k]
    p = stance()
    drop, slump, plant = c['drop'], c['slump'], c['plant']
    p.offset = V(0, 0.035 * c['back'] + 0.03 * slump, -drop)
    p.add('pelvis', rot(x=-5 * c['back'] + 6 * slump))
    p.add('spine', rot(x=-9 * c['back'] + 9 * slump))
    p.add('chest', rot(x=-8 * c['back'] + 9 * slump, z=-6 * slump))
    p.add('neck', rot(x=6 * slump))
    p.add('head', rot(x=-8 * c['back'] + 12 * slump, z=10 * slump, y=-8 * slump))
    kneel = smooth(0.06, 0.3, drop)
    for s, x in (('R', -0.07), ('L', 0.072)):
        p.feet[s] = (V(x, lerp(-0.02, 0.17, kneel), lerp(ANKLE_Z, 0.04, kneel)), lerp(0, 78, kneel), 0)
    # The bow planted upright before Sable, its lower tip on the floor; the right fist on the grip, the left hand
    # coming to rest over it as Sable slumps against the bow.
    fist = REST_FIST.lerp(V(-0.12, -0.26, 0.565), plant) + V(-0.03, 0.02, 0.05) * c['back']
    p.hands['R'] = (fist, bow_held(REST_BOW[0].lerp(V(0.02, 0.1, 1), plant), REST_BOW[1].lerp(V(-0.2, -0.98, 0), plant)),
                    (-0.7, 0.6, -0.3))
    p.hands['L'] = (V(0.19, -0.012, 0.612).lerp(V(-0.06, -0.22, 0.6), smooth(0.2, 0.8, slump)) + V(0.04, 0.02, 0.08) * c['back'],
                    Matrix.Identity(3), (0.7, 0.5, -0.2))
    pool = smooth(0.04, 0.3, drop)
    for s, sign in (('L', 1), ('R', -1)):
        p.add('skirt_back1.' + s, rot(x=24 * pool - 8 * slump, y=-10 * sign * pool))
        p.add('skirt_back2.' + s, rot(x=28 * pool))
        p.add('skirt_front1.' + s, rot(x=-20 * pool, y=-14 * sign * pool))
        p.add('skirt_front2.' + s, rot(x=-22 * pool, y=-16 * sign * pool))
    p.add('sash1', rot(x=-6 * slump - 20 * pool, y=-8 * pool))
    p.add('sash2', rot(x=-10 * pool))
    p.add('braid1', rot(x=-10 * slump))
    p.add('braid2', rot(x=-6 * slump))
    p.add('lantern', rot(x=-14 * slump - 10 * pool))
    p.glow['lantern'] = c['light']
    p.glow['hip lantern'] = c['light']
    p.glow['string'] = c['light']
    return p


# The Piercing Volley (skill 2): the hunter's big shot down the whole line. The strike stands tall with its hands by the
# face; this one drops into a long lunge and lays both arms along the arrow's line - at the press the heavy arrow at full
# draw, burning; loosed, the draw hand flung straight back - with the bow canted far out, clear of the hood from the front.
VOLLEY_BOW = (V(-0.72, 0.0, 0.7), V(0.0, -1.0, 0.0))
VOLLEY_KEYS = [
    dict(twist=66, lunge=1.0, lean=-7, fist=V(-0.05, -0.43, 0.775), up=VOLLEY_BOW[0], back=VOLLEY_BOW[1],
         draw_hand=V(-0.045, 0.03, 0.8), draw=1.0, flex=15, arrow=True, string=0.95, halo=0.5, burst=0.0, lance=0.0),
    dict(twist=74, lunge=1.0, lean=3, fist=V(-0.05, -0.46, 0.765), up=VOLLEY_BOW[0], back=VOLLEY_BOW[1],
         draw_hand=V(0.02, 0.33, 0.85), draw=0.0, flex=-4, arrow=False, string=1.0, halo=1.0, burst=1.0, lance=0.56),
    dict(twist=74, lunge=1.0, lean=5, fist=V(-0.05, -0.465, 0.75), up=VOLLEY_BOW[0], back=VOLLEY_BOW[1],
         draw_hand=V(0.03, 0.34, 0.83), draw=0.0, flex=0, arrow=False, string=0.85, halo=0.6, burst=0.6, lance=0.46),
    dict(twist=72, lunge=0.95, lean=4, fist=V(-0.05, -0.455, 0.745), up=VOLLEY_BOW[0], back=VOLLEY_BOW[1],
         draw_hand=V(0.05, 0.32, 0.78), draw=0.0, flex=0, arrow=False, string=0.7, halo=0.25, burst=0.0, lance=0.0),
    dict(twist=40, lunge=0.5, lean=1, fist=V(-0.17, -0.3, 0.7), up=V(-0.4, -0.12, 0.9), back=V(-0.25, -0.97, 0),
         draw_hand=V(0.17, 0.1, 0.68), draw=0.0, flex=0, arrow=False, string=0.58, halo=0.0, burst=0.0, lance=0.0),
    dict(twist=10, lunge=0.12, lean=0, fist=V(-0.235, -0.18, 0.625), up=V(-0.12, 0.02, 1.0), back=V(-0.38, -0.925, 0),
         draw_hand=V(0.185, -0.01, 0.62), draw=0.0, flex=0, arrow=False, string=0.52, halo=0.0, burst=0.0, lance=0.0),
]


def skill_glows(p, key):
    p.draw, p.flex, p.arrow = key['draw'], key['flex'], key['arrow']
    p.glow['string'] = key['string']
    p.glow['halo'] = key['halo']
    p.glow['flare'] = max(key['burst'], 0.55 if key.get('lance') or key.get('spray') else 0.0)
    p.glow['lantern'] = 0.5 + 0.35 * key['halo']


def skill2(k, n):
    c = VOLLEY_KEYS[k]
    p = stance()
    lunge, twist = c['lunge'], c['twist']
    p.offset = V(0.006, -0.02 * lunge, -0.135 * lunge)
    p.add('pelvis', rot(z=30 * lunge))
    p.add('spine', rot(x=c['lean'] * 0.4, z=twist * 0.25))
    p.add('chest', rot(x=c['lean'] * 0.6, z=twist * 0.75 - 26 * lunge))
    p.add('neck', rot(z=-twist * 0.35))
    p.add('head', rot(x=4, z=-twist * 0.55))
    p.feet['R'] = (V(-0.074, -0.024, ANKLE_Z).lerp(V(-0.05, -0.29, ANKLE_Z), lunge), 0, lerp(-8, 6, lunge))
    p.feet['L'] = (V(0.068, 0.03, ANKLE_Z).lerp(V(0.075, 0.26, ANKLE_Z + 0.015), lunge), 22 * lunge, lerp(10, 58, lunge))
    p.hands['R'] = (c['fist'], bow_held(c['up'], c['back']), (-0.5, 0.4, -0.7))
    p.hands['L'] = (c['draw_hand'], Matrix.Identity(3), (0.6, 0.6, 0.3) if k == 0 else (0.7, 0.2, -0.3))
    p.heavy = True
    p.lance = c['lance']
    skill_glows(p, c)
    kick = [0.0, 1.0, 0.7, 0.4, 0.1, 0.0][k]
    cloth(p, back=6 + 26 * lunge + 8 * kick, front=20 * lunge, sash=8 + 22 * kick, sash_out=6 + 6 * kick,
          braid=-4 * kick, lantern=10 * kick)
    burst_at(p, c)
    return p


# The Scatter Shot (skill 3): a fan of arrows at arm's length. A wide, low crouch squared to the crowd, the bow laid flat
# across the body - the only clip with it level, a bar wider than Sable's stance from the front and the back - three arrows
# splayed on the string at the press; loosed, a fan of ember streaks and the free arm flung wide.
SCATTER_BOW = (V(-1.0, 0.0, 0.16), V(0.0, -0.95, -0.3))
SCATTER_KEYS = [
    dict(low=1.0, lean=9, twist=20, fist=V(0.0, -0.37, 0.72), up=SCATTER_BOW[0], back=SCATTER_BOW[1],
         draw_hand=V(0.02, -0.12, 0.745), draw=1.0, flex=12, arrow=True, string=0.8, halo=0.2, burst=0.0, spray=0.0),
    dict(low=1.0, lean=13, twist=-6, fist=V(-0.02, -0.4, 0.7), up=SCATTER_BOW[0], back=SCATTER_BOW[1],
         draw_hand=V(0.4, 0.02, 0.86), draw=0.0, flex=-4, arrow=False, string=1.0, halo=1.0, burst=0.8, spray=0.56),
    dict(low=1.0, lean=12, twist=-8, fist=V(-0.02, -0.4, 0.69), up=SCATTER_BOW[0], back=SCATTER_BOW[1],
         draw_hand=V(0.41, 0.04, 0.84), draw=0.0, flex=0, arrow=False, string=0.85, halo=0.6, burst=0.4, spray=0.44),
    dict(low=0.95, lean=10, twist=-6, fist=V(-0.03, -0.38, 0.69), up=SCATTER_BOW[0], back=SCATTER_BOW[1],
         draw_hand=V(0.39, 0.04, 0.76), draw=0.0, flex=0, arrow=False, string=0.7, halo=0.2, burst=0.0, spray=0.0),
    dict(low=0.5, lean=5, twist=0, fist=V(-0.17, -0.27, 0.67), up=V(-0.62, 0.0, 0.78), back=V(-0.2, -0.97, -0.1),
         draw_hand=V(0.28, 0.0, 0.66), draw=0.0, flex=0, arrow=False, string=0.58, halo=0.0, burst=0.0, spray=0.0),
    dict(low=0.12, lean=1, twist=0, fist=V(-0.235, -0.18, 0.625), up=V(-0.14, 0.04, 1.0), back=V(-0.38, -0.925, 0),
         draw_hand=V(0.2, -0.01, 0.615), draw=0.0, flex=0, arrow=False, string=0.52, halo=0.0, burst=0.0, spray=0.0),
]


def skill3(k, n):
    c = SCATTER_KEYS[k]
    p = stance()
    low, twist = c['low'], c['twist']
    p.offset = V(0.004, 0.03 * low, -0.115 * low)
    p.add('spine', rot(x=c['lean'] * 0.5, z=twist * 0.4))
    p.add('chest', rot(x=c['lean'] * 0.5, z=twist * 0.6))
    p.add('neck', rot(z=-twist * 0.3))
    p.add('head', rot(x=-c['lean'] * 0.6, z=-twist * 0.6))
    p.feet['R'] = (V(-0.074, -0.024, ANKLE_Z).lerp(V(-0.2, -0.07, ANKLE_Z), low), 0, lerp(-8, -28, low))
    p.feet['L'] = (V(0.068, 0.03, ANKLE_Z).lerp(V(0.2, 0.06, ANKLE_Z), low), 0, lerp(10, 34, low))
    p.hands['R'] = (c['fist'], bow_held(c['up'], c['back']), (-0.8, 0.2, -0.4))
    p.hands['L'] = (c['draw_hand'], Matrix.Identity(3), (0.8, 0.4, 0.1) if k == 0 else (0.5, 0.6, -0.5))
    p.fan, p.arrow_scale = (-24, 24), 1.35
    p.spray = c['spray']
    skill_glows(p, c)
    kick = [0.0, 1.0, 0.7, 0.4, 0.1, 0.0][k]
    cloth(p, back=5 + 9 * low + 6 * kick, front=10 * low, sash=8 + 10 * kick, sash_out=8 + 16 * kick, braid=4 * kick,
          lantern=8 * kick, lantern_side=6 * kick)
    for s, sign in (('L', 1), ('R', -1)):      # the skirt opens over the wide stance
        p.add('skirt_front1.' + s, rot(y=-13 * sign * low))
        p.add('skirt_back1.' + s, rot(y=-11 * sign * low))
    burst_at(p, c)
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
            # The glowing panes are never darkened; everything else by what closes over it.
            open_ = 1.0 if obj.name in GLOWING else max(0.0, 1 - 2.0 * o / norm)
            attr.data[i].color = (open_, open_, open_, 1.0)


bake_occlusion()
for obj in PARTS.values():
    finish_modifiers(obj)
for obj in ARROW:
    finish_modifiers(obj, contour=obj.name != 'Arrowhead')
for obj in HEAVY:
    finish_modifiers(obj, contour=obj.name.startswith('Heavy fletching'))
for twins in FAN:       # the meshes are the nocked arrow's, outline material and all; each copy needs its own modifiers
    for obj, source in zip(twins, ARROW):
        for mod in list(obj.modifiers):
            obj.modifiers.remove(mod)
        clamp = obj.modifiers.new('Floor', 'NODES')
        clamp.node_group = FLOOR
        if source.name != 'Arrowhead':
            hull = obj.modifiers.new('Contour', 'SOLIDIFY')
            hull.thickness = CONTOUR * 0.55
            hull.offset = 1.0
            hull.use_flip_normals = True
            hull.use_rim = False
            hull.material_offset = 1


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
                _, points = apply(pose)
                bpy.context.view_layer.update()
                path = OUT / facing / ('%s_%d.png' % (clip, k))
                path.parent.mkdir(parents=True, exist_ok=True)
                scene.render.filepath = str(path)
                bpy.ops.render.render(write_still=True)
                records.append(dict(facing=facing, clip=clip, frame=k, file=str(path.relative_to(OUT)).replace('\\', '/'),
                                    bow_tips={'top': screen(points['up']), 'bottom': screen(points['low'])}))
                print('BEACONKEEPER_FRAME', facing, clip, k, '%.1fs' % (time.time() - started), flush=True)
    meta = dict(blender=bpy.app.version_string, ppu=PPU, supersample=SS, canvas=CANVAS, canvas_height=CANVAS_HEIGHT,
                pivot=PIVOT, elevation_degrees=30, height_compensation=HEIGHT, stride=STRIDE, literal=LITERAL,
                lighter_black=LIGHTER_BLACK,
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
        action = bpy.data.actions.new('Sable ' + clip)
        action.use_fake_user = True
        RIG.animation_data.action = action
        for k in range(frames):
            apply(CLIP_POSES[clip](k, frames))
            for pb in RIG.pose.bones:
                pb.keyframe_insert('location', frame=k + 1)
                pb.keyframe_insert('rotation_quaternion', frame=k + 1)
                pb.keyframe_insert('scale', frame=k + 1)
    RIG.animation_data.action = bpy.data.actions['Sable idle']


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
print('BEACONKEEPER_COMPLETE', 'vertices', v, 'triangles', t, flush=True)
