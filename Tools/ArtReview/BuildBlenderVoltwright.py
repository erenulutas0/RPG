"""Tess Coil, the Voltwright (docs/44 section 2.5, docs/68 "Voltwright"): a reproducible stylised character, rig,
animation and sprite render, on the one-model route Nix (BuildBlenderRiftblade.py), Ilya (BuildBlenderArcanist.py) and
the Vanguard (BuildBlenderVanguard.py) use.

Run with Blender 4.5 LTS, headless (10 to 20 minutes on this machine's CPU, about 2-3 s a frame):

    blender --background --factory-startup --python Tools/ArtReview/BuildBlenderVoltwright.py -- [options]

Options after the "--":
    --out DIR        raw frames and frames.json (default TestResults/voltwright-render, git-ignored)
    --blend PATH     the saved scene (default ArtDirection/2026-12-06/voltwright-blender-01/tess-coil.blend)
    --facings LIST   a comma-separated subset of south,south-east,east,north-east,north,north-west,west,south-west
    --clips LIST     a comma-separated subset of idle,walk,walk-strike,strike,cast,hit,death,
                     skill2,skill3
    --samples N      Cycles samples per render pixel (default 10)
    --preview        only the first frame of each clip (--frame N: that frame instead)
    --no-render      build and save the .blend, render nothing

Who it is: the owner's approved design sheet (ArtDirection/2026-12-06/three-heroes-01/02-tess-coil.png; the brief in
docs/research/2026-12-06_yeni_karakterler_chatgpt_TR.md section 2). The tower's impatient, brilliant electrical engineer:
lean and quick, leaning forward; curly, voluminous auburn hair tied up in a puff with a copper band; round goggles with
cyan lenses over the eyes; graphite (#292E35) work clothes - a shirt with the sleeves rolled to the elbows, baggy
trousers tucked into heavy boots with copper toe caps, knee pads; a long copper-leather (#B96C47) vest whose skirt is cut
into pointed tails; belts, straps and tool pouches; a long wrench in the right hand. On its back a pack built round a big
spiral copper coil, glowing cyan (#54C9CF) inside, on the left, and a short stubby iron mortar barrel on the right of the
pack's top, its mouth glowing molten orange. PIP, a tiny living spark of cyan light with two dot eyes, sits on the coil's
tip and bobs; it always turns its face to the camera. The bible (docs/44) gives Tess no pronoun: the code and the docs
say "it", as for Nix and Ilya.

Nothing here is generated imagery: the geometry is lofted rings and deformed primitives, the vertex weights are computed
from the geometry, the shading is the family's toon node group fed by authored palettes, and every frame is a pose
computed by the functions below. One model renders every frame and every facing, so details cannot drift between
frames.

Camera, light, scale and pivot are BuildBlenderArcanist.py's, unchanged: orthographic, looking north and down 30 degrees
(the game's 2:1 floor), the rig stretched by 1/cos(30), eight facings by turning the rig with the camera and the key
fixed (the light on the screen's upper left, the wrench in the right hand, the coil on the left of the back, nothing
mirrored), 100 texels a world unit, the floor origin on the same render pixel in every frame. The clips are the game's
RenderedMotion: the strike is the Magma Mortar's shot over the shoulder (the flash, the recoil, the smoke) while the
wrench hand points at the target; the cast is an Overclock - the wrench raised, the coil flaring, arcs round it, Pip
puffed up (docs/44 lists Overclock among Tess's skills; the hero's skill 1 raises AbilityController.Used, which plays
the Cast clip). Glows the sprite cannot hold - Pip's light, the muzzle's flash, the coil's flare - are recorded per
frame in frames.json (where they project and how hard) and laid on as soft halos by PackVoltwrightSprites.py, as Ilya's
crucible is. Two optional clips joined them on 2026-12-22, each the pose of a skill at its press: skill2, the Barrage (down
on one knee, an ear covered, the wrench planted, the mortar thumping out three shells), and skill3, the Coil Anchor (bent
over a small coil on claws, pressed and wrenched into the floor, lightning running out from it).
"""
import bpy
import json
import math
import random
import sys
import time
from pathlib import Path
from mathutils import Matrix, Quaternion, Vector
from mathutils.bvhtree import BVHTree

ROOT = Path(__file__).resolve().parents[2]
ARGV = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []


def option(name, default=None):
    if name in ARGV:
        i = ARGV.index(name)
        return ARGV[i + 1] if i + 1 < len(ARGV) and not ARGV[i + 1].startswith('--') else True
    return default


# Resolved: Blender reads a relative render path against the .blend's folder, not the working directory.
OUT = Path(option('--out', str(ROOT / 'TestResults/voltwright-render'))).resolve()
BLEND = Path(option('--blend', str(ROOT / 'ArtDirection/2026-12-06/voltwright-blender-01/tess-coil.blend'))).resolve()
SAMPLES = int(option('--samples', 10))
PREVIEW = bool(option('--preview', False))
PREVIEW_FRAME = option('--frame')
RENDER = not option('--no-render', False)

# ---- The sprite contract: BuildBlenderArcanist.py's, so the frames pack and draw as Ilya's, Nix's and the Vanguard's ----
PPU = 100
SS = 4
CANVAS = 2.2
CANVAS_HEIGHT = 2.5
PIVOT = (110, 45)
ELEVATION = math.radians(30)
HEIGHT = 1 / math.cos(ELEVATION)
FACINGS = [('south', 270), ('south-east', 315), ('east', 0), ('north-east', 45), ('north', 90),
           ('north-west', 135), ('west', 180), ('south-west', 225)]
# The walk is driven by distance (RenderedCharacterArtSet.StrideLength): a quick, light run with the pack's weight, a
# cycle of two steps covering 1.2 floor units (Nix 1.25, Ilya 1.2). Each foot is planted DUTY of the cycle and slides
# back at the floor's speed, so the feet never skate; the rest is a short flight.
STRIDE = 1.2
DUTY = 0.42
CLIPS = {  # frames, frames a second, loops: RenderedMotion's timings
    'idle': (8, 5.0, True),
    'walk': (8, 0.0, True),          # driven by distance, not time
    'walk-strike': (8, 0.0, True),   # the walk's legs under the shot
    # The Magma Mortar fires every 1.8 s; RenderedCharacterFrames.StrikeSeconds plays the strike over 0.25 s of it (its
    # cap), so the shot's five frames run at 20 a second, as Nix's and Ilya's.
    'strike': (5, 20.0, False),
    'cast': (5, 14.0, False),        # Overclock: 0.36 s, Ilya's cast timing
    'hit': (3, 20.0, False),
    'death': (5, 9.0, False),
    'skill2': (6, 14.0, False),      # the Barrage: 0.43 s, the damage lands at the press (its first frame)
    'skill3': (6, 14.0, False),      # the Coil Anchor: the same clock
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
# Shading: the family's toon group (Ilya's, without the crucible's light; Nix's unchanged)
# ---------------------------------------------------------------------------------------------------------------------
def build_toon_group():
    ng = bpy.data.node_groups.new('Tess toon', 'ShaderNodeTree')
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
    # light, mid, shadow, deep. The brief's colours are the mid values where they name one: the vest's copper leather
    # #B96C47; graphite #292E35 sits a step under the cloth's mid, lifted (as Nix's darks were) so the folds still read
    # on the Foundry's dark stone.
    'graphite': ('#626A75', '#3D444E', '#292E35', '#15181D'),
    'graphite-light': ('#757D88', '#4E5560', '#353A43', '#1B1E23'),
    'lining': ('#5C4A44', '#3F322E', '#2A211F', '#161010'),
    'copper-leather': ('#D48E66', '#B96C47', '#7C432D', '#42221A'),
    'copper-edge': ('#C98962', '#9A5636', '#683623', '#361A12'),
    'copper': ('#F6C29B', '#CC8452', '#8E4E2F', '#4C2618'),
    'leather': ('#7A665D', '#51423B', '#332926', '#1A1312'),
    'glove': ('#5F504B', '#3D312E', '#271F1D', '#130E0D'),
    'iron': ('#8C929B', '#60656E', '#3D4148', '#1E2024'),
    'steel': ('#DCE1E7', '#9CA3AD', '#60666F', '#2F3238'),
    'hair': ('#BE6440', '#8C3D25', '#5E2419', '#2F100B'),
    'brow': ('#8A3E27', '#6A2C1D', '#4A1D14', '#26100B'),
    'skin': ('#F8DDC9', '#E3B99E', '#AB806E', '#5C3D37'),
    'lips': ('#B86A5E', '#8F4A40', '#66332D', '#3C1D1A'),
    'pip-eye': ('#1E4C52', '#12363B', '#0C262A', '#061517'),
    'pupil': ('#20353A', '#132428', '#0C181B', '#060C0E'),
    'smoke': ('#D6D0CC', '#A9A19E', '#77706F', '#433E3E'),
}
OUTLINE = '#16100F'   # a warm ink, near the family's (Nix #140F1E, Ilya #160F17): copper and graphite, not violet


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

    def noise(self, scale, detail=2.0):
        coord = self.nodes.new('ShaderNodeTexCoord')
        tex = self.nodes.new('ShaderNodeTexNoise')
        tex.inputs['Scale'].default_value = scale
        tex.inputs['Detail'].default_value = detail
        self.links.new(coord.outputs['Generated'], tex.inputs['Vector'])
        return tex.outputs['Fac']

    def facing(self, blend=0.5):
        node = self.nodes.new('ShaderNodeLayerWeight')
        node.inputs['Blend'].default_value = blend
        return node.outputs['Facing']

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
# The emissive materials whose strength the frame loop drives (Pose.glow): material key -> glow key.
GLOWING = {}


def build_materials():
    m = MATERIALS
    m['outline'] = outline_material()
    for name in ['skin', 'lips', 'pip-eye', 'pupil']:
        m[name] = plain(name.title(), name)
    m['brow'] = plain('Brow', 'brow')
    # The work clothes: graphite, with a strong cool rim so the dark cloth keeps its edge on the dark stone.
    m['graphite'] = plain('Graphite cloth', 'graphite', rim=0.55)
    m['kerchief'] = plain('Graphite kerchief and cuffs', 'graphite-light', rim=0.5)
    m['leather'] = plain('Leather', 'leather', spec=0.4, spec_color='#E8D2C4', rim=0.45)
    m['cuff'] = plain('Boot cuff', 'leather', spec=0.45, spec_color='#F0DCCD', rim=0.5, band_shift=0.12)
    m['glove'] = plain('Glove', 'glove', spec=0.3, spec_color='#D8C4B8', rim=0.45)
    m['hair'] = plain('Hair', 'hair', spec=0.3, spec_color='#FFC09A', rim=0.5)
    m['copper'] = plain('Copper', 'copper', spec=1.1, spec_color='#FFE6CC', rim=0.55, glint=1.4)
    m['iron'] = plain('Iron', 'iron', spec=0.7, spec_color='#F2F4F8', rim=0.5, glint=0.8)
    m['steel'] = plain('Wrench steel', 'steel', spec=1.2, spec_color='#FFFFFF', rim=0.6, glint=1.6)
    m['smoke'] = plain('Smoke', 'smoke', rim=0.6)
    m['pad'] = plain('Copper leather pad', 'copper-leather', spec=0.35, spec_color='#FFD9BC', rim=0.45)

    # The vest's skirt: copper leather, a darker piping along every edge (the front edges, the back slit and the pointed
    # tails), lined with a dark leather inside.
    s = Shading('Copper vest skirt')
    u, v = s.uv()
    edge = s.math('MAXIMUM', s.math('MAXIMUM', s.math('LESS_THAN', u, 0.025), s.math('GREATER_THAN', u, 0.975)),
                  s.math('LESS_THAN', v, 0.04))
    colour = s.mix(edge, s.toon('copper-leather', spec=0.3, spec_color='#FFD9BC'), s.toon('copper-edge'))
    m['skirt'] = s.finish(s.mix(s.backfacing(), colour, s.toon('lining', rim=0.0)))
    s = Shading('Copper vest body')
    u, v = s.uv()
    edge = s.math('MAXIMUM', s.math('LESS_THAN', u, 0.035), s.math('GREATER_THAN', u, 0.965))
    colour = s.mix(edge, s.toon('copper-leather', spec=0.3, spec_color='#FFD9BC'), s.toon('copper-edge'))
    m['vest'] = s.finish(s.mix(s.backfacing(), colour, s.toon('lining', rim=0.0)))
    s = Shading('Copper collar')
    m['collar'] = s.finish(s.mix(s.backfacing(), s.toon('copper-leather', band_shift=0.03), s.toon('lining', rim=0.0)))
    s = Shading('Graphite sleeve')
    m['sleeve'] = s.finish(s.mix(s.backfacing(), s.toon('graphite', rim=0.55), s.toon('lining', rim=0.0)))

    # The glows. Their strength is a Value node the frame loop drives (Pose.glow): the coil's pulse and flare, Pip's,
    # the lenses', the mortar's mouth, the flash and the arcs.
    def emissive(key, glow, core, edge, by, scale=20.0, edge_at=0.0, core_at=0.8):
        s = Shading('Glow ' + key)
        strength, node = s.value(1.0)
        node.name = 'Glow strength'
        ramp = s.nodes.new('ShaderNodeValToRGB')
        ramp.color_ramp.elements[0].position = edge_at
        ramp.color_ramp.elements[0].color = lin(edge)
        ramp.color_ramp.elements[1].position = core_at
        ramp.color_ramp.elements[1].color = lin(core)
        if by == 'noise':
            s.links.new(s.noise(scale, 3.0), ramp.inputs[0])
        else:   # by the facing: a hot centre toward the camera, the colour at the rim - a ball of light, not a dot
            s.links.new(s.math('SUBTRACT', 1.0, s.facing(0.55)), ramp.inputs[0])
        m[key] = s.finish(ramp.outputs[0], strength)
        GLOWING[key] = glow

    # The coil's core: cyan, banded by a fine noise so it reads as current rather than a lamp.
    emissive('coil-core', 'coil', '#E6FFFF', '#38AEB6', 'noise', 9.0, 0.38, 0.68)
    emissive('pip', 'pip', '#CFFBFC', '#33BCC5', 'facing', edge_at=0.15, core_at=0.7)
    emissive('lens', 'lens', '#D2FBFC', '#3AA8B0', 'facing', edge_at=0.25, core_at=0.85)
    emissive('vial', 'coil', '#C8FAFC', '#2E9AA2', 'facing', edge_at=0.2, core_at=0.9)
    emissive('molten', 'molten', '#FFE48A', '#E0501A', 'noise', 24.0, 0.3, 0.7)
    emissive('flash', 'flash', '#FFF8DA', '#FF9A34', 'facing', edge_at=0.15, core_at=0.7)
    emissive('shell', 'flash', '#FFF0B0', '#FF7A24', 'facing', edge_at=0.2, core_at=0.8)
    emissive('arc', 'arc', '#FFFFFF', '#9CF4F7', 'noise', 40.0, 0.3, 0.6)
    emissive('spark', 'pip', '#DFFDFE', '#4FD2DA', 'noise', 40.0, 0.3, 0.6)


build_materials()


# ---------------------------------------------------------------------------------------------------------------------
# Geometry helpers: BuildBlenderRiftblade.py's, with a lathe, a rounded box and many spheres in one mesh
# ---------------------------------------------------------------------------------------------------------------------
PARTS = {}      # name -> object
OCCLUDERS = []  # bodies that cast the baked contact occlusion (never the swinging hands, the wrench or the glows)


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


def sphere_mesh(centre, radii, rings, segments, base=0):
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
            faces.append((base + j * segments + i, base + j * segments + i1, base + (j + 1) * segments + i1,
                          base + (j + 1) * segments + i))
    for i in range(segments):
        i1 = (i + 1) % segments
        faces.append((base + bottom, base + i1, base + i))
        faces.append((base + top, base + (rings - 2) * segments + i, base + (rings - 2) * segments + i1))
    return verts, faces


def sphere(name, centre, radii, rings=12, segments=20):
    verts, faces = sphere_mesh(centre, radii, rings, segments)
    return new_object(name, verts, faces)


def blobs(name, items, rings=7, segments=12):
    """Many spheres in one mesh (the curls, the puff, the smoke): items are (centre, radii)."""
    verts, faces = [], []
    for centre, radii in items:
        v, f = sphere_mesh(centre, radii if not isinstance(radii, (int, float)) else (radii,) * 3, rings, segments,
                           len(verts))
        verts += v
        faces += f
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


def lathe(name, profile, centre, axis=Vector((0, 0, 1)), count=18, cap_start=False, cap_end=False):
    """Rings of (radius, height along the axis) about an axis through centre; outward normals."""
    axis = Vector(axis).normalized()
    e1 = axis.orthogonal().normalized()
    e2 = axis.cross(e1)
    rings = [[centre + axis * h + (e1 * math.cos(2 * math.pi * i / count) + e2 * math.sin(2 * math.pi * i / count)) * r
              for i in range(count)] for r, h in profile]
    return loft(name, rings, closed=True, cap_start=cap_start, cap_end=cap_end)


def rounded_box(name, centre, half, power=4.0, count=28):
    """A box with rounded edges: superellipse sections, the top and bottom pulled in to a rounded rim."""
    rings = []
    for t in (-1.0, -0.93, -0.7, -0.3, 0.3, 0.7, 0.93, 1.0):
        s = max(0.62, (1 - abs(t) ** power) ** (1 / power))
        ring = []
        for i in range(count):
            a = 2 * math.pi * i / count
            c, sn = math.cos(a), math.sin(a)
            ring.append(V(centre.x + half.x * s * math.copysign(abs(c) ** (2 / power), c),
                          centre.y + half.y * s * math.copysign(abs(sn) ** (2 / power), sn),
                          centre.z + half.z * t))
        rings.append(ring)
    return loft(name, rings, cap_start=True, cap_end=True)


def ring_round(name, centre, axis, radius, thick, count=20):
    """A torus-like band: a tube round a circle about an axis."""
    axis = Vector(axis).normalized()
    e1 = axis.orthogonal().normalized()
    e2 = axis.cross(e1)
    path = [centre + (e1 * math.cos(2 * math.pi * i / count) + e2 * math.sin(2 * math.pi * i / count)) * radius
            for i in range(count + 1)]
    return tube(name, path, [thick] * (count + 1), 8, cap_start=False, cap_end=False, twist_ref=axis)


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


def zigzag(a, b, kinks, jitter, rng, bow=Vector()):
    """A lightning path from a to b: kinks points jittered across the line, bowed out by bow at the middle."""
    d = b - a
    side = d.orthogonal().normalized()
    other = d.normalized().cross(side)
    pts = [a]
    for k in range(1, kinks):
        t = k / kinks
        p = a + d * t + bow * math.sin(math.pi * t)
        p += side * rng.uniform(-jitter, jitter) + other * rng.uniform(-jitter, jitter)
        pts.append(p)
    pts.append(b)
    return pts


def mirror_x(v):
    return Vector((-v.x, v.y, v.z))


# ---- Measurements (design units: metres-like, feet on z = 0, facing -Y, Tess's left is +X). Nix's lean frame; Tess
# about Nix's height, the hair puff and Pip a little above it. ----
HIP_Z, KNEE_Z, ANKLE_Z = 0.54, 0.30, 0.055
HIP_X = 0.06
WAIST_Z = 0.60
SHOULDER = V(0.117, 0.008, 0.865)
ELBOW = V(0.144, 0.022, 0.70)
WRIST = V(0.158, 0.0, 0.548)
HAND_END = V(0.162, -0.006, 0.49)
# The fist's centre below the wrist: the IK target for both hands (the right one holds the wrench).
GRIP = {'L': WRIST + V(0.003, -0.006, -0.036)}
GRIP['R'] = mirror_x(GRIP['L'])
HEAD_C = V(0, -0.016, 1.04)
HEAD_R = 0.1
# The wrench in the rest fist: its shaft leaves the fist downward and a little forward, held near the handle's end; its
# flat faces the front (the jaw's C reads from the camera). The left hand's rest direction is straight down.
WRENCH_DIR = V(0, -math.sin(math.radians(10)), -math.cos(math.radians(10)))
REST_DIR = {'R': WRENCH_DIR, 'L': V(0, 0, -1)}
KNUCKLES = {'L': V(1, 0, 0), 'R': V(-1, 0, 0)}
WRENCH_REACH = 0.30      # from the grip to where the shaft meets the head
WRENCH_JAW = 0.036       # the jaw's radius

SHIRT = [(0.57, 0.094, 0.074), (0.62, 0.095, 0.073), (0.69, 0.101, 0.076), (0.76, 0.11, 0.078),
         (0.82, 0.112, 0.075), (0.86, 0.09, 0.064), (0.895, 0.046, 0.042)]
VEST = [(0.575, 0.104, 0.085, 26), (0.64, 0.105, 0.083, 38), (0.70, 0.112, 0.086, 50), (0.76, 0.122, 0.088, 58),
        (0.81, 0.129, 0.087, 62), (0.85, 0.119, 0.08, 66), (0.885, 0.074, 0.06, 72)]


def vest_radius(z):
    """The vest body's radii at a height, interpolated between its rings (straps lie on it)."""
    prof = VEST
    if z <= prof[0][0]:
        return prof[0][1], prof[0][2]
    for (z0, rx0, ry0, _), (z1, rx1, ry1, _) in zip(prof, prof[1:]):
        if z0 <= z <= z1:
            t = (z - z0) / (z1 - z0)
            return lerp(rx0, rx1, t), lerp(ry0, ry1, t)
    return prof[-1][1], prof[-1][2]


def on_vest(phi, z, out=1.06):
    rx, ry = vest_radius(z)
    return V(rx * out * math.cos(phi), 0.002 + ry * out * math.sin(phi), z)


def skirt_radius(z):
    t = max(0.0, min(1.0, (WAIST_Z + 0.01 - z) / (WAIST_Z + 0.01 - 0.15)))
    return lerp(0.106, 0.198, t ** 0.85), lerp(0.087, 0.158, t ** 0.85)


def on_skirt(phi, z, out=1.05):
    rx, ry = skirt_radius(z)
    return V(rx * out * math.cos(phi), 0.004 + ry * out * math.sin(phi), z)


# ---- The pack: the coil on the left of the back, the mortar on the right of its top, Pip on the coil's tip ----
PACK_C = V(-0.012, 0.138, 0.745)
PACK_HALF = V(0.082, 0.042, 0.105)
COIL_BASE = V(0.112, 0.206, 0.665)
COIL_TOP = V(0.136, 0.218, 0.99)
COIL_TURNS = 3.25
COIL_R = (0.088, 0.072)
COIL_WIRE = 0.021
COIL_MID = COIL_BASE.lerp(COIL_TOP, 0.5)
PIP_SEAT = V(0.178, 0.232, 1.105)
PIP_R = 0.044
PIP_C = PIP_SEAT + V(0, 0, PIP_R + 0.004)
# The mortar: a pivot on the pack's top right; at rest the stubby barrel points up and back over the right shoulder
# blade (the sheet's travel position); firing, it tips forward to a high lob, almost upright.
MORTAR_PIVOT = V(-0.102, 0.212, 0.9)
AIM_REST = V(-0.3, 0.55, 0.78).normalized()
AIM_FIRE = V(-0.3, -0.34, 0.89).normalized()
BARREL = 0.2             # the mouth's distance along the barrel from the pivot
BORE = 1.18              # the barrel's girth against the first sketch's (the sheet's barrel is nearly the coil's width)
MUZZLE_REST = MORTAR_PIVOT + AIM_REST * BARREL
MUZZLE_FIRE = MORTAR_PIVOT + AIM_FIRE * (BARREL + 0.01)
FIRE_TURN = AIM_REST.rotation_difference(AIM_FIRE)


def build_head():
    sphere('Head', HEAD_C, (HEAD_R * 0.92, HEAD_R * 0.97, HEAD_R * 1.05), 14, 24)
    sphere('Nose', HEAD_C + V(0, -0.1, -0.028), (0.012, 0.014, 0.011), 6, 10)
    # A wide, sharp grin (the sheet's): a curve dipping at its middle, one corner higher.
    grin = [HEAD_C + V(0.028 * math.cos(a), -0.088 + 0.006 * abs(math.cos(a)), -0.064 + 0.009 * math.sin(a)
                       + 0.004 * math.cos(a))
            for a in [math.radians(x) for x in (195, 220, 250, 270, 290, 320, 345)]]
    tube('Mouth', grin, [0.0034] * len(grin), 6)
    for side in (-1, 1):
        s = 'L' if side > 0 else 'R'
        sphere('Ear ' + s, HEAD_C + V(0.088 * side, 0.01, -0.012), (0.012, 0.02, 0.026), 6, 10)
    # The brows over the goggles, the left one cocked (amused, determined).
    for side, lift in ((1, 0.008), (-1, 0.0)):
        s = 'L' if side > 0 else 'R'
        brow = [HEAD_C + V(0.016 * side, -0.093, 0.047 + lift * 0.4), HEAD_C + V(0.036 * side, -0.09, 0.054 + lift),
                HEAD_C + V(0.056 * side, -0.08, 0.047 + lift * 0.6)]
        tube('Brow ' + s, brow, [0.0042] * 3, 6)
    tube('Neck', [V(0, 0.004, 0.85), V(0, -0.004, 0.93), V(0, -0.01, 0.985)], [0.036, 0.034, 0.032], 10)


def build_goggles():
    """Round goggles over the eyes: copper rims, cyan lenses that glow a little (the brief's cyan in the goggles), a
    dark pupil behind each glass, a bridge over the nose and a strap round the head under the curls."""
    # Round the head from one lens's outer rim to the other's, under the curls.
    strap = ellipse(0, -0.012, 1.044, 0.1, 0.104, 30, math.radians(-90 + 34), math.radians(270 - 34), closed=False)
    tube('Goggle strap', strap, [(0.008, 0.005)] * len(strap), 6, cap_start=False, cap_end=False,
         twist_ref=V(0, 0, 1))
    for side in (-1, 1):
        s = 'L' if side > 0 else 'R'
        centre = HEAD_C + V(0.037 * side, -0.094, 0.006)
        normal = V(0.36 * side, -0.93, 0.06).normalized()
        u_axis = (V(1, 0, 0) - normal * normal.x).normalized()
        v_axis = normal.cross(u_axis)
        r = 0.026
        rim = [centre + (u_axis * math.cos(2 * math.pi * i / 18) + v_axis * math.sin(2 * math.pi * i / 18)) * r
               for i in range(19)]
        tube('Goggle rim ' + s, rim, [0.0085] * len(rim), 6, cap_start=False, cap_end=False, twist_ref=normal)
        lens = [centre + normal * 0.002 + (u_axis * math.cos(2 * math.pi * i / 18) + v_axis * math.sin(2 * math.pi * i / 18))
                * (r * 0.95) for i in range(18)]
        loft('Lens ' + s, [lens, [centre + normal * 0.007] * 18], closed=True)
        sphere('Pupil ' + s, centre + normal * 0.0085 - v_axis * 0.002 + u_axis * 0.002 * -side, (0.0075, 0.0075, 0.0085),
               6, 10)
    bridge = [HEAD_C + V(-0.012, -0.108, 0.01), HEAD_C + V(0, -0.112, 0.014), HEAD_C + V(0.012, -0.108, 0.01)]
    tube('Goggle bridge', bridge, [0.0055] * 3, 6)


def cap_levels():
    # z, radius x, radius y, centre y, front gap (degrees): a voluminous cap, the face left open.
    return [(0.958, 0.092, 0.098, 0.032, 210), (0.995, 0.103, 0.109, 0.018, 176), (1.035, 0.107, 0.113, 0.006, 150),
            (1.078, 0.105, 0.11, -0.004, 112), (1.112, 0.095, 0.1, -0.01, 60), (1.142, 0.076, 0.082, -0.012, 0),
            (1.162, 0.046, 0.05, -0.01, 0), (1.17, 0.012, 0.014, -0.008, 0)]


def cap_point(degrees, z, out=1.0):
    levels = cap_levels()
    z = max(levels[0][0], min(levels[-1][0], z))
    for (z0, rx0, ry0, cy0, _), (z1, rx1, ry1, cy1, _) in zip(levels, levels[1:]):
        if z0 <= z <= z1:
            t = (z - z0) / (z1 - z0)
            rx, ry, cy = lerp(rx0, rx1, t), lerp(ry0, ry1, t), lerp(cy0, cy1, t)
            a = math.radians(degrees)
            return V(rx * out * math.cos(a), cy + ry * out * math.sin(a), z)
    raise ValueError(z)


def build_hair():
    """Curly, voluminous auburn hair: a cap of open arcs round the head (the face left open, as Nix's), covered in
    round curls; a fringe of curls over the brow; ringlets beside the face and at the nape; tied up on the crown into a
    big puff of curls with a copper band."""
    rings = []
    count = 36
    for z, rx, ry, cy, gap in cap_levels():
        g = math.radians(max(gap, 0.01))
        rings.append(ellipse(0, cy, z, rx, ry, count, math.radians(-90) + g / 2, math.radians(270) - g / 2,
                             closed=False))
    hair = loft('Hair', rings, closed=False, cap_end=True)
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(hair.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0012)
    bm.to_mesh(hair.data)
    bm.free()
    hair.data.update()
    OCCLUDERS.append(hair)

    rng = random.Random(11)
    curls = []
    rows = [  # z, first angle, last angle, step, radius (degrees from +X; the front is -90)
        (0.968, 20, 160, 23, 0.025), (1.0, -10, 190, 24, 0.027), (1.04, -14, 194, 25, 0.028),
        (1.08, -32, 212, 26, 0.027), (1.114, -58, 238, 28, 0.026), (1.142, -90, 270, 45, 0.024)]
    for z, a0, a1, step, r in rows:
        a = a0
        while a <= a1 + 1e-6:
            jitter = rng.uniform(-5, 5)
            p = cap_point(a + jitter, z + rng.uniform(-0.006, 0.006), 0.97 + rng.uniform(0.0, 0.05))
            rr = r * rng.uniform(0.85, 1.12)
            curls.append((p, (rr, rr, rr * 0.92)))
            a += step
    # The fringe: curls tumbling over the brow above the goggles, and two framing the cheeks.
    for a, z, r, out in [(-126, 1.112, 0.023, 1.0), (-108, 1.12, 0.022, 1.0), (-90, 1.123, 0.023, 1.0),
                         (-72, 1.12, 0.021, 1.0), (-54, 1.11, 0.022, 1.0), (-144, 1.055, 0.022, 1.02),
                         (-36, 1.058, 0.021, 1.02)]:
        p = cap_point(a, z, out)
        curls.append((p, (r, r * 0.9, r)))
    OCCLUDERS.append(blobs('Curls', curls, 7, 12))

    # Ringlets: springs of hair beside the face and at the nape.
    for k, (a, z0, z1) in enumerate([(-150, 1.03, 0.935), (-30, 1.03, 0.945), (60, 0.985, 0.915), (120, 0.985, 0.91),
                                     (90, 0.98, 0.905)]):
        top = cap_point(a, z0, 1.05)
        out = V(math.cos(math.radians(a)), math.sin(math.radians(a)), 0)
        side = V(-out.y, out.x, 0)
        path = []
        for i in range(17):
            t = i / 16
            th = 2 * math.pi * 2.2 * t
            r = 0.011 * (1 - 0.3 * t)
            path.append(top + out * (0.008 + r * math.cos(th)) + side * (r * math.sin(th)) + V(0, 0, (z1 - z0) * t))
        tube('Ringlet %d' % k, path, [0.0105 * (1 - 0.45 * i / 16) for i in range(17)], 7, twist_ref=V(0, 0, 1))

    # The puff: the curls tied up at the back of the crown, a copper band round its root.
    centre = PUFF_C
    items = [(centre, (0.044, 0.042, 0.04))]
    for k in range(9):
        a = 2 * math.pi * k / 9 + 0.3
        up = 0.3 + 0.5 * ((k * 7) % 9) / 9
        d = V(math.cos(a) * math.cos(up), math.sin(a) * math.cos(up) * 0.9 + 0.2, math.sin(up))
        rr = rng.uniform(0.025, 0.032)
        items.append((centre + d.normalized() * 0.04, (rr, rr, rr * 0.95)))
    for k in range(6):   # stray curls springing out of the puff
        a = 2 * math.pi * k / 6 + 0.8
        d = V(math.cos(a), math.sin(a) * 0.8 + 0.35, 0.45 + 0.25 * math.sin(3 * a))
        items.append((centre + d.normalized() * 0.066, 0.016))
    OCCLUDERS.append(blobs('Puff', items, 7, 12))
    ring_round('Hair band', centre + V(0, -0.024, -0.034), V(0, -0.6, 1), 0.026, 0.009, 18)


PUFF_C = V(0.0, 0.068, 1.165)

build_head()
build_goggles()
build_hair()

# The family's proportions (Nix's HEAD_GROWTH): the head, the face, the goggles and the hair grow by HEAD_GROWTH about
# the top of the neck, so the head reads as big as Nix's, Ilya's and the Vanguard's.
HEAD_GROWTH = 1.16
HEAD_PIVOT = V(0, -0.008, 0.955)
HEAD_PARTS = {name for name in PARTS if name != 'Neck'}


def grow(v):
    return HEAD_PIVOT + (Vector(v) - HEAD_PIVOT) * HEAD_GROWTH


for _name in HEAD_PARTS:
    _obj = PARTS[_name]
    for _v in _obj.data.vertices:
        _v.co = grow(_v.co)
    _obj.data.update()


def build_body():
    # The shirt (graphite): closed rings from the hips to the neck, seen in the vest's open front; a kerchief bunched
    # round the throat.
    OCCLUDERS.append(loft('Shirt', [ellipse(0, 0.002, z, rx, ry, 28, math.radians(-90), math.radians(270))
                                    for z, rx, ry in SHIRT]))
    ring = []
    for i in range(29):
        a = 2 * math.pi * i / 28
        front = max(0.0, -math.sin(a))
        ring.append(V(0.062 * math.cos(a), 0.004 + 0.058 * math.sin(a), 0.9 - 0.02 * front))
    OCCLUDERS.append(tube('Kerchief', ring, [0.026] * 29, 10, cap_start=False, cap_end=False, twist_ref=V(0, 0, 1)))
    sphere('Kerchief fold', V(0, -0.064, 0.862), (0.04, 0.024, 0.032), 8, 12)

    # Baggy work trousers tucked into heavy boots, knee pads, a pocket on the right thigh.
    for side in (-1, 1):
        s = 'L' if side > 0 else 'R'
        x = HIP_X * side
        tube('Leg ' + s, [V(x, 0, HIP_Z + 0.03), V(x * 1.04, -0.004, 0.42), V(x, 0, KNEE_Z), V(x, 0.004, 0.19),
                          V(x, 0.004, ANKLE_Z + 0.03)], [0.056, 0.059, 0.05, 0.05, 0.042], 12)
        OCCLUDERS.append(PARTS['Leg ' + s])
        sphere('Knee pad ' + s, V(x, -0.046, 0.302), (0.036, 0.02, 0.044), 8, 12)
        sphere('Knee stud ' + s, V(x, -0.066, 0.302), (0.009, 0.006, 0.009), 5, 8)
        foot = sphere('Foot ' + s, V(x, -0.03, 0.037), (0.043, 0.078, 0.039), 8, 14)
        for v in foot.data.vertices:
            if v.co.z < 0.014:
                v.co.z = 0.014 - (0.014 - v.co.z) * 0.25      # a flat, thick sole
        sphere('Toe cap ' + s, V(x, -0.084, 0.033), (0.034, 0.026, 0.026), 6, 10)
        top = 0.205
        path = [V(x, 0.004 * (1 - k / 4), lerp(0.045, top, k / 4)) for k in range(5)]
        tube('Boot ' + s, path, [lerp(0.046, 0.051, k / 4) for k in range(5)], 12)
        tube('Boot cuff ' + s, [V(x, 0.003, top - 0.022), V(x, 0.002, top + 0.016)], [0.055, 0.058], 12)
        for k, z in enumerate((0.09, 0.15)):
            tube('Boot strap %s %d' % (s, k), ellipse(x, 0.002, z, 0.053, 0.053, 16) + [V(x + 0.053, 0.002, z)],
                 [(0.0065, 0.0045)] * 17, 6, cap_start=False, cap_end=False, twist_ref=V(0, 0, 1))
            sphere('Boot buckle %s %d' % (s, k), V(x + 0.056 * side, -0.008, z), (0.006, 0.011, 0.009), 5, 8)
    at = V(-HIP_X - 0.055, -0.008, 0.41)
    sphere('Thigh pocket', at, (0.018, 0.032, 0.04), 8, 12)
    sphere('Thigh pocket flap', at + V(-0.006, -0.002, 0.03), (0.016, 0.03, 0.012), 6, 10)

    # Sleeves rolled to the elbows (graphite), bare forearms, leather bracers with a copper band, fingerless gloves; a
    # copper-leather pad over each shoulder.
    for side in (-1, 1):
        s = 'L' if side > 0 else 'R'
        sh = SHOULDER if side > 0 else mirror_x(SHOULDER)
        el = ELBOW if side > 0 else mirror_x(ELBOW)
        wr = WRIST if side > 0 else mirror_x(WRIST)
        tube('Sleeve ' + s, [sh + V(0, 0, 0.014), sh.lerp(el, 0.5), el, el.lerp(wr, 0.1)],
             [0.05, 0.048, 0.046, 0.046], 12, cap_start=False, cap_end=False)
        tube('Rolled cuff ' + s, [el.lerp(wr, 0.0), el.lerp(wr, 0.17)], [0.052, 0.051], 12)
        tube('Forearm ' + s, [el.lerp(wr, 0.1), wr], [0.031, 0.026], 10)
        tube('Bracer ' + s, [el.lerp(wr, 0.46), el.lerp(wr, 0.78), wr + (wr - el).normalized() * 0.012],
             [0.034, 0.037, 0.041], 12, cap_start=False, cap_end=False)
        mid = el.lerp(wr, 0.62)
        ring_round('Bracer band ' + s, mid, (wr - el), 0.039, 0.0055, 16)
        sphere('Glove ' + s, GRIP[s], (0.025, 0.026, 0.029), 8, 12)
        sphere('Shoulder pad ' + s, V(0.115 * side, 0.004, 0.888), (0.062, 0.066, 0.03), 8, 14)
        sphere('Pad rivet ' + s, V(0.142 * side, -0.03, 0.897), (0.007, 0.007, 0.007), 5, 8)


def build_vest():
    # The vest's body: open arcs from the hips to the neck, u from the left front edge round the back to the right.
    rings = []
    for z, rx, ry, gap in VEST:
        g = math.radians(gap)
        rings.append(ellipse(0, 0.002, z, rx, ry, 40, math.radians(-90) + g / 2, math.radians(270) - g / 2,
                             closed=False))
    OCCLUDERS.append(loft('Vest body', rings, closed=False))

    # The standing collar: high and flared, open at the front, its front edges lower than its back.
    rings = []
    for z, r, gap in [(0.87, 0.072, 70), (0.92, 0.078, 74), (0.965, 0.09, 84), (1.0, 0.102, 96)]:
        g = math.radians(gap)
        ring = ellipse(0, 0.014, z, r, r * 0.92, 30, math.radians(-90) + g / 2, math.radians(270) - g / 2, closed=False)
        for p in ring:
            front = max(0.0, -(p.y - 0.014) / (r * 0.92))
            p.z -= 0.045 * front ** 2 * smooth(0.87, 1.0, z)
        rings.append(ring)
    OCCLUDERS.append(loft('Collar', rings, closed=False))

    # The skirt: two halves meeting at a back seam that opens into a slit; every edge cut to a point - a short one at
    # each front edge, a long tail at each side and the longest two at the slit (the sheet's coat tails, to mid-shin).
    def hem(a):
        z = 0.37
        for at, depth, width in ((30, 0.045, 40), (96, 0.14, 32), (170, 0.205, 36)):
            z -= depth * max(0.0, 1 - abs(a - at) / width) ** 1.3
        return z

    count = 30
    fractions = [0.0, 0.1, 0.24, 0.42, 0.62, 0.82, 1.0]
    for side in (1, -1):
        rings = []
        for t in fractions:
            gap = lerp(84, 26, t ** 0.8)          # the front opening, widest at the hem
            slit = lerp(16, 0, smooth(0.0, 0.5, t))   # the back slit, closed from halfway up
            a0, a1 = gap / 2, 180 - slit / 2
            ring = []
            for i in range(count):
                a = lerp(a0, a1, i / (count - 1))
                z = lerp(hem(a), WAIST_Z + 0.012, t)
                rx, ry = skirt_radius(z)
                fold = 1 + 0.05 * (1 - t) ** 1.2 * (0.6 * math.cos(math.radians(a) * 6 + 0.4)
                                                   + 0.4 * math.cos(math.radians(a) * 11 + 1.7))
                phi = math.radians(-90 + a)
                p = V(rx * fold * math.cos(phi), 0.008 * (1 - t) + ry * fold * math.sin(phi), max(z, 0.012))
                ring.append(p if side > 0 else mirror_x(p))
            rings.append(ring if side > 0 else list(reversed(ring)))
        OCCLUDERS.append(loft('Vest skirt ' + ('L' if side > 0 else 'R'), rings, closed=False))

    # The belt at the waist, its copper buckle at the front; a tool belt slung lower over the skirt, higher on the left
    # hip, with pouches - a cyan vial in the front-left one, tool handles in the right one, two on the back.
    belt = [on_vest(2 * math.pi * i / 36, WAIST_Z, 1.07) for i in range(37)]
    OCCLUDERS.append(tube('Belt', belt, [(0.014, 0.0065)] * 37, 8, cap_start=False, cap_end=False, twist_ref=V(0, 0, 1)))
    sphere('Belt buckle', on_vest(math.radians(-90), WAIST_Z, 1.16), (0.019, 0.008, 0.016), 6, 10)

    def tool_z(phi):
        return 0.535 + 0.022 * math.cos(phi)          # higher on the left (+X)

    tool = [on_skirt(2 * math.pi * i / 40, tool_z(2 * math.pi * i / 40), 1.05) for i in range(41)]
    OCCLUDERS.append(tube('Tool belt', tool, [(0.013, 0.006)] * 41, 8, cap_start=False, cap_end=False,
                          twist_ref=V(0, 0, 1)))
    sphere('Tool buckle', on_skirt(math.radians(-70), tool_z(math.radians(-70)), 1.14), (0.013, 0.007, 0.012), 5, 8)
    for name, deg, size in [('Pouch FL', -48, (0.03, 0.018, 0.034)), ('Pouch R', -152, (0.032, 0.02, 0.038)),
                            ('Pouch BL', 62, (0.038, 0.022, 0.04)), ('Pouch BR', 118, (0.036, 0.022, 0.04))]:
        phi = math.radians(deg)
        at = on_skirt(phi, tool_z(phi) - 0.03, 1.22)
        pouch = sphere(name, at, size, 8, 12)
        turn_about_z(pouch, at, deg - 90)
        flap = sphere(name + ' flap', at + V(0, 0, size[2] * 0.75), (size[0] * 1.05, size[1] * 1.1, size[2] * 0.35), 6, 10)
        turn_about_z(flap, at, deg - 90)
    vial = on_skirt(math.radians(-48), tool_z(math.radians(-48)) + 0.012, 1.22)
    tube('Vial', [vial, vial + V(0, 0, 0.04)], [0.008, 0.008], 8)
    tube('Vial cap', [vial + V(0, 0, 0.04), vial + V(0, 0, 0.05)], [0.0095, 0.0095], 8)
    for k, (dx, h) in enumerate([(-0.008, 0.05), (0.01, 0.042)]):
        base = on_skirt(math.radians(-152), tool_z(math.radians(-152)) + 0.005, 1.24) + V(dx, 0, 0)
        tube('Tool handle %d' % k, [base, base + V(0, 0, h)], [0.0065, 0.0055], 8)

    # The pack's straps: from the pack over each shoulder and down the front to the belt, a chest strap across them
    # with a copper buckle.
    for side in (-1, 1):
        s = 'L' if side > 0 else 'R'
        phi = math.radians(-90 + 36 * side)
        path = [V(0.062 * side, 0.112, 0.815), V(0.068 * side, 0.09, 0.885), V(0.074 * side, 0.03, 0.93),
                V(0.08 * side, -0.035, 0.912)] + [on_vest(phi, z, 1.1) for z in (0.85, 0.79, 0.72, 0.65)]
        # The strap's width lies across the body (along x), its thickness on it.
        OCCLUDERS.append(tube('Pack strap ' + s, path, [(0.016, 0.006)] * len(path), 8, twist_ref=V(1, 0, 0)))
        sphere('Strap rivet ' + s, on_vest(phi, 0.85, 1.17), (0.007, 0.006, 0.007), 5, 8)
    a, b = on_vest(math.radians(-54), 0.775, 1.12), on_vest(math.radians(-126), 0.775, 1.12)
    chest = [a.lerp(b, t) + V(0, -0.012 * math.sin(math.pi * t), 0) for t in (0, 0.25, 0.5, 0.75, 1.0)]
    tube('Chest strap', chest, [(0.011, 0.005)] * 5, 8, twist_ref=V(0, 0, 1))
    sphere('Chest buckle', a.lerp(b, 0.5) + V(0, -0.02, 0), (0.016, 0.008, 0.014), 6, 10)


def build_pack():
    """The pack: a leather box between the shoulder blades, the big coil on its left - a copper helix round a cyan core,
    a collar at its root, its lead curling up to the terminal Pip sits on - and the mortar on its top right."""
    OCCLUDERS.append(rounded_box('Pack', PACK_C, PACK_HALF))
    for k, z in enumerate((0.68, 0.81)):
        tube('Pack band %d' % k, [PACK_C + V(-PACK_HALF.x * 1.02, PACK_HALF.y * 1.05, z - PACK_C.z),
                                  PACK_C + V(PACK_HALF.x * 1.02, PACK_HALF.y * 1.05, z - PACK_C.z)], [(0.009, 0.004)] * 2,
             6, twist_ref=V(0, 0, 1))
    axis = (COIL_TOP - COIL_BASE)
    a = axis.normalized()
    e1 = (V(1, 0, 0) - a * a.x).normalized()
    e2 = a.cross(e1)
    lathe('Coil collar', [(0.098, -0.03), (0.104, -0.022), (0.104, 0.008), (0.096, 0.016), (0.052, 0.016)], COIL_BASE, a,
          24, cap_start=True)
    tube('Coil collar strap', [COIL_BASE + V(0, 0, -0.012) + (e1 * math.cos(t) + e2 * math.sin(t)) * 0.107
                               for t in [2 * math.pi * i / 24 for i in range(25)]],
         [(0.012, 0.004)] * 25, 6, cap_start=False, cap_end=False, twist_ref=a)
    lathe('Coil core', [(0.048, -0.01), (0.048, 0.1), (0.044, 0.2), (0.041, axis.length + 0.004)], COIL_BASE, a, 16,
          cap_end=True)
    # The helix: its last turn ends on the coil's outer (left) side, where the lead rises to Pip.
    phase = -2 * math.pi * COIL_TURNS
    path = []
    samples = 130
    for i in range(samples + 1):
        t = i / samples
        r = lerp(COIL_R[0], COIL_R[1], t)
        th = 2 * math.pi * COIL_TURNS * t + phase
        path.append(COIL_BASE + axis * t + (e1 * math.cos(th) + e2 * math.sin(th)) * r)
    tube('Coil', path, [COIL_WIRE] * len(path), 10, cap_start=True, cap_end=False)
    lathe('Coil cap', [(0.05, -0.006), (0.056, 0.0), (0.056, 0.014), (0.03, 0.022)], COIL_TOP, a, 18, cap_end=True)
    end = path[-1]
    tangent = (path[-1] - path[-3]).normalized()
    lead = [bezier(end, end + tangent * 0.05 + V(0, 0, 0.02), PIP_SEAT + V(0.018, 0.012, -0.07), PIP_SEAT, t / 14)
            for t in range(15)]
    tube('Coil lead', lead, [lerp(COIL_WIRE, 0.013, t / 14) for t in range(15)], 10, cap_start=False, cap_end=False)
    lathe('Pip terminal', [(0.012, -0.012), (0.016, -0.002), (0.022, 0.004), (0.02, 0.008)], PIP_SEAT, V(0, 0, 1), 14,
          cap_end=True)

    # The mortar: a short iron post up from the pack's corner to a yoke, the stubby barrel on trunnions - a rounded
    # breech, copper bands, a flared muzzle - its bore glowing molten.
    post_foot = PACK_C + V(-PACK_HALF.x * 0.6, PACK_HALF.y * 0.9, PACK_HALF.z * 0.85)
    tube('Mortar post', [post_foot, MORTAR_PIVOT - AIM_REST * 0.02], [0.016, 0.014], 10)
    side = AIM_REST.cross(V(0, 0, 1)).normalized()
    for k, sgn in enumerate((-1, 1)):
        sphere('Trunnion %d' % k, MORTAR_PIVOT + AIM_REST * 0.03 + side * 0.066 * sgn, (0.013, 0.013, 0.013), 6, 10)
    b = BORE
    lathe('Mortar barrel', [(0.012 * b, -0.022), (0.036 * b, -0.016), (0.05 * b, 0.0), (0.054 * b, 0.03),
                            (0.051 * b, 0.155), (0.058 * b, 0.163), (0.061 * b, 0.183), (0.057 * b, BARREL),
                            (0.044 * b, BARREL), (0.042 * b, BARREL - 0.018)],
          MORTAR_PIVOT, AIM_REST, 22, cap_start=True)
    for k, h in enumerate((0.045, 0.12)):
        lathe('Barrel band %d' % k, [(0.054 * b, h - 0.012), (0.058 * b, h - 0.006), (0.058 * b, h + 0.006),
                                     (0.054 * b, h + 0.012)], MORTAR_PIVOT, AIM_REST, 22)
    lathe('Mortar mouth', [(0.043 * b, BARREL - 0.02), (0.001, BARREL - 0.014)], MORTAR_PIVOT, AIM_REST, 16)

    # The shot's parts, shown only on the strike's frames (Pose.show): the flash at the mouth, big then small, and the
    # molten shell just leaving it; the smoke rises where the fired muzzle was.
    def burst(name, radius, spikes, reach):
        rng = random.Random(len(name))
        centre = MUZZLE_REST + AIM_REST * (radius * 0.55)
        e1_ = AIM_REST.orthogonal().normalized()
        e2_ = AIM_REST.cross(e1_)
        sphere(name, centre, (radius, radius, radius), 8, 14)
        for k in range(spikes):
            ang = 2 * math.pi * k / spikes + rng.uniform(-0.2, 0.2)
            d = (AIM_REST * rng.uniform(0.7, 1.3) + (e1_ * math.cos(ang) + e2_ * math.sin(ang)) * 0.75).normalized()
            length = reach * rng.uniform(0.7, 1.15)
            tube('%s spike %d' % (name, k), [centre + d * radius * 0.5, centre + d * (radius + length * 0.55),
                                             centre + d * (radius + length)],
                 [radius * 0.42, radius * 0.22, 0.0015], 6)
        tube(name + ' spike up', [centre, centre + AIM_REST * (radius + reach * 1.2)], [radius * 0.5, 0.002], 8)

    burst('Flash big', 0.05, 7, 0.085)
    burst('Flash small', 0.032, 5, 0.05)
    sphere('Shell', MUZZLE_REST + AIM_REST * 0.15, (0.03, 0.03, 0.03), 8, 12)
    up = V(0, 0, 1)
    blobs('Smoke', [(MUZZLE_FIRE + up * 0.03, 0.034), (MUZZLE_FIRE + V(0.024, 0.006, 0.05), 0.028),
                    (MUZZLE_FIRE + V(-0.022, -0.004, 0.056), 0.026), (MUZZLE_FIRE + V(0.002, 0.004, 0.082), 0.024)],
          7, 12)


def build_pip():
    """Pip: a little ball of cyan light with two dark dot eyes, crackling with five short sparks. Its bone turns its
    face to the camera in every facing."""
    sphere('Pip', PIP_C, (PIP_R, PIP_R, PIP_R * 0.96), 12, 20)
    for side in (-1, 1):
        sphere('Pip eye ' + ('L' if side > 0 else 'R'), PIP_C + V(0.012 * side, -PIP_R * 0.9, 0.006),
               (0.0058, 0.004, 0.0085), 6, 10)
    rng = random.Random(5)
    for k, deg in enumerate((20, 70, 115, 160, 250)):
        a = math.radians(deg)
        d = V(math.cos(a) * 0.9, 0.15 * math.sin(3 * a), math.sin(a) * 0.9 + 0.25).normalized()
        if deg == 250:
            d = V(-0.2, 0.3, -0.9).normalized()
        start = PIP_C + d * (PIP_R * 0.9)
        tube('Pip spark %d' % k, zigzag(start, start + d * 0.036, 3, 0.007, rng), [0.0052, 0.0042, 0.0036, 0.002], 6)


def build_arcs():
    """The Overclock's arcs (and the death's short circuit): lightning round the coil, shown only where Pose.show
    names them."""
    rng = random.Random(23)
    a = (COIL_TOP - COIL_BASE).normalized()
    e1 = (V(1, 0, 0) - a * a.x).normalized()
    e2 = a.cross(e1)

    def around(t, ang, r):
        return COIL_BASE.lerp(COIL_TOP, t) + (e1 * math.cos(ang) + e2 * math.sin(ang)) * r

    arcs = [
        (around(0.95, 0.2, 0.09), PIP_C + V(0.02, 0.0, -0.02), V(0.04, 0, 0)),          # the coil to Pip
        (around(0.1, 0.4, 0.11), around(0.75, -0.6, 0.12), V(0.05, 0.02, 0)),           # up the coil's outside
        (around(0.55, 2.4, 0.1), MUZZLE_REST + V(0.02, -0.02, -0.06), V(0, 0.03, 0.03)),  # the coil to the mortar
        (PIP_C + V(0.03, 0.01, 0.02), PIP_C + V(0.1, 0.03, 0.08), V(0, 0, 0.02)),        # off Pip into the air
        (around(0.3, 1.6, 0.11), around(0.95, 1.3, 0.1), V(0, 0.04, 0)),                # up the coil's back
        (around(0.05, -0.3, 0.1), around(-0.45, 0.2, 0.16), V(0.03, 0, 0)),             # down off the coil's root
    ]
    for k, (p0, p1, bow) in enumerate(arcs):
        path = zigzag(p0, p1, 6, 0.016, rng, bow)
        tube('Arc %d' % k, path, [0.0088] * len(path), 6)


def build_wrench():
    """The long wrench in the right hand: a flat steel bar with a leather grip near its end, a round pommel, a neck
    widening into an open C-jaw. Built along the rest fist's wrench direction; its flat faces the front."""
    g, d, k = GRIP['R'], WRENCH_DIR, KNUCKLES['R']
    tube('Wrench bar', [g - d * 0.058, g + d * 0.12, g + d * WRENCH_REACH], [(0.0145, 0.0075)] * 3, 8, twist_ref=k)
    tube('Wrench grip', [g - d * 0.045, g + d * 0.045], [(0.0175, 0.0115)] * 2, 8, twist_ref=k)
    sphere('Wrench pommel', g - d * 0.066, (0.016, 0.016, 0.016), 6, 10)
    c = g + d * (WRENCH_REACH + WRENCH_JAW + 0.012)
    tube('Wrench neck', [g + d * (WRENCH_REACH - 0.03), g + d * (WRENCH_REACH + 0.006)],
         [(0.016, 0.009), (0.026, 0.01)], 8, twist_ref=k)
    jaw = [c + (d * math.cos(math.radians(a)) + k * math.sin(math.radians(a))) * WRENCH_JAW for a in range(42, 319, 12)]
    tube('Wrench jaw', jaw, [(0.0095, 0.0145)] * len(jaw), 8, twist_ref=d.cross(k))
    sphere('Wrench worm', c - d * WRENCH_JAW * 0.6 + k * 0.026, (0.01, 0.01, 0.01), 6, 10)


ANCHOR_SIZE = 1.2
ANCHOR_AT = V(0.0, -0.37, 0.0)     # where the Coil Anchor stands on the floor, ahead of the feet


def build_salvo():
    """The Barrage's shells in the air over the muzzle, three stations up the lob, each a molten ball on a tail of fire;
    shown only on its frames. They ride the mortar."""
    for name, start, side, radius, tail in (('near', 0.23, 0.02, 0.055, 0.14), ('mid', 0.44, -0.035, 0.053, 0.19),
                                            ('far', 0.64, 0.03, 0.05, 0.2)):
        across = AIM_REST.cross(V(0, 0, 1)).normalized()
        c = MUZZLE_REST + AIM_REST * start + across * side
        sphere('Salvo ' + name, c, (radius,) * 3, 8, 14)
        tube('Salvo %s tail' % name, [c, c - AIM_REST * tail * 0.5, c - AIM_REST * tail],
             [radius * 0.85, radius * 0.5, 0.002], 8)


def build_anchor():
    """The Coil Anchor: a small copper coil round a cyan core on three iron claws, a hexagonal head for the wrench; and the
    lightning running out over the floor from it, two sets. Shown only on its frames."""
    a = ANCHOR_AT
    lathe('Anchor spike', [(0.004, 0.0), (0.02, 0.05), (0.05, 0.085), (0.062, 0.1), (0.062, 0.12), (0.05, 0.128)], a,
          V(0, 0, 1), 16, cap_end=True)
    for k in range(3):
        t = math.radians(90 + 120 * k)
        d = V(math.cos(t), math.sin(t), 0)
        tube('Anchor claw %d' % k, [a + d * 0.05 + V(0, 0, 0.1), a + d * 0.105 + V(0, 0, 0.095), a + d * 0.14 + V(0, 0, 0.012)],
             [0.017, 0.015, 0.007], 8, twist_ref=V(-d.y, d.x, 0))
    lathe('Anchor core', [(0.042, 0.12), (0.042, 0.26)], a, V(0, 0, 1), 14, cap_end=True)
    path = []
    for i in range(71):
        t = i / 70
        th = 2 * math.pi * 2.5 * t
        path.append(a + V(math.cos(th) * 0.062, math.sin(th) * 0.062, lerp(0.135, 0.255, t)))
    tube('Anchor coil', path, [0.0125] * len(path), 8)
    lathe('Anchor cap', [(0.05, 0.256), (0.056, 0.262), (0.056, 0.274), (0.03, 0.28)], a, V(0, 0, 1), 16, cap_end=True)
    lathe('Anchor head', [(0.034, 0.278), (0.034, 0.318), (0.026, 0.324)], a, V(0, 0, 1), 6, cap_end=True)
    rng = random.Random(41)
    for group, turn in (('A', 0.0), ('B', 29.0)):
        for k in range(6):
            t = math.radians(turn + 60 * k)
            d = V(math.cos(t), math.sin(t), 0)
            reach = (0.34, 0.26)[k % 2]
            path = [q if i == 0 else V(q.x, q.y, 0.014) for i, q in
                    enumerate(zigzag(a + d * 0.1 + V(0, 0, 0.05), a + d * reach + V(0, 0, 0.014), 6, 0.026, rng))]
            tube('Floor arc %s %d' % (group, k), path, [lerp(0.011, 0.005, i / (len(path) - 1)) for i in range(len(path))], 6)


build_body()
build_vest()
build_pack()
build_pip()
build_arcs()
build_wrench()
build_salvo()
build_anchor()

TOGGLED = [n for n in PARTS if n.startswith(('Flash', 'Shell', 'Smoke', 'Arc ', 'Salvo', 'Anchor', 'Floor arc'))]


def material_of(name):
    exact = {
        'Head': 'skin', 'Nose': 'skin', 'Neck': 'skin', 'Ear L': 'skin', 'Ear R': 'skin', 'Mouth': 'lips',
        'Brow L': 'brow', 'Brow R': 'brow', 'Goggle strap': 'leather', 'Goggle bridge': 'copper',
        'Lens L': 'lens', 'Lens R': 'lens', 'Pupil L': 'pupil', 'Pupil R': 'pupil', 'Hair': 'hair', 'Curls': 'hair',
        'Puff': 'hair', 'Hair band': 'copper', 'Shirt': 'graphite', 'Kerchief': 'kerchief', 'Kerchief fold': 'kerchief',
        'Thigh pocket': 'leather', 'Thigh pocket flap': 'leather', 'Vest body': 'vest', 'Collar': 'collar',
        'Belt': 'leather', 'Belt buckle': 'copper', 'Tool belt': 'leather', 'Tool buckle': 'copper', 'Vial': 'vial',
        'Vial cap': 'copper', 'Chest strap': 'leather', 'Chest buckle': 'copper', 'Pack': 'leather',
        'Coil collar': 'iron', 'Coil collar strap': 'leather', 'Coil core': 'coil-core', 'Coil': 'copper',
        'Coil cap': 'copper', 'Coil lead': 'copper', 'Pip terminal': 'copper', 'Mortar post': 'iron',
        'Mortar barrel': 'iron', 'Mortar mouth': 'molten', 'Shell': 'shell', 'Smoke': 'smoke', 'Pip': 'pip',
        'Pip eye L': 'pip-eye', 'Pip eye R': 'pip-eye', 'Wrench grip': 'leather',
        'Salvo near': 'shell', 'Salvo mid': 'shell', 'Salvo far': 'shell', 'Anchor core': 'coil-core',
        'Anchor coil': 'copper', 'Anchor cap': 'copper', 'Anchor head': 'steel',
    }
    if name in exact:
        return exact[name]
    for prefix, key in (('Ringlet', 'hair'), ('Goggle rim', 'copper'), ('Leg', 'graphite'), ('Knee stud', 'copper'),
                        ('Knee pad', 'leather'), ('Foot', 'leather'), ('Toe cap', 'copper'),
                        ('Boot buckle', 'copper'), ('Boot cuff', 'cuff'), ('Boot', 'leather'), ('Sleeve', 'sleeve'),
                        ('Rolled cuff', 'kerchief'), ('Forearm', 'skin'), ('Bracer band', 'copper'),
                        ('Bracer', 'leather'), ('Glove', 'glove'), ('Shoulder pad', 'pad'), ('Pad rivet', 'copper'),
                        ('Vest skirt', 'skirt'), ('Pouch', 'leather'), ('Tool handle', 'copper'),
                        ('Pack strap', 'leather'), ('Strap rivet', 'copper'), ('Pack band', 'copper'),
                        ('Trunnion', 'copper'), ('Barrel band', 'copper'), ('Flash', 'flash'), ('Pip spark', 'spark'),
                        ('Arc', 'arc'), ('Wrench', 'steel'), ('Salvo', 'flash'), ('Floor arc', 'arc'), ('Anchor', 'iron')):
        if name.startswith(prefix):
            return key
    raise RuntimeError('No material for ' + name)


for name, obj in PARTS.items():
    obj.data.materials.append(MATERIALS[material_of(name)])
# Small, glinting and glowing parts carry no contour: a dark ring round a buckle, a lens or a spark reads as a hole.
NO_CONTOUR = {'Nose', 'Mouth', 'Brow L', 'Brow R', 'Lens L', 'Lens R', 'Pupil L', 'Pupil R', 'Goggle bridge',
              'Belt buckle', 'Tool buckle', 'Chest buckle', 'Coil core', 'Mortar mouth', 'Pip', 'Pip eye L', 'Pip eye R',
              'Shell', 'Vial'} | {n for n in PARTS if n.startswith(('Boot buckle', 'Boot strap', 'Knee stud', 'Pad rivet',
                                                                   'Strap rivet', 'Flash', 'Pip spark', 'Arc ',
                                                                   'Tool handle', 'Salvo', 'Floor arc',
                                                                   'Anchor core'))}
SUBDIVIDE = {'Head', 'Hair', 'Curls', 'Puff', 'Shirt', 'Vest body', 'Vest skirt L', 'Vest skirt R', 'Collar',
             'Sleeve L', 'Sleeve R', 'Glove L', 'Glove R', 'Leg L', 'Leg R', 'Boot L', 'Boot R', 'Foot L', 'Foot R',
             'Kerchief', 'Kerchief fold', 'Neck', 'Pack', 'Coil', 'Coil lead', 'Pip', 'Knee pad L', 'Knee pad R',
             'Shoulder pad L', 'Shoulder pad R', 'Pouch FL', 'Pouch R', 'Pouch BL', 'Pouch BR', 'Toe cap L', 'Toe cap R',
             'Mortar barrel', 'Smoke', 'Forearm L', 'Forearm R', 'Rolled cuff L', 'Rolled cuff R', 'Thigh pocket'}
SUBDIVIDE_TWICE = {'Head', 'Hair', 'Vest skirt L', 'Vest skirt R', 'Vest body'}


# ---------------------------------------------------------------------------------------------------------------------
# Rig: Nix's skeleton and IK, with the vest's four panels, the hair's puff, the mortar, the smoke and Pip
# ---------------------------------------------------------------------------------------------------------------------
arm_data = bpy.data.armatures.new('Tess rig')
RIG = bpy.data.objects.new('Tess', arm_data)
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
PUFF_ROOT = grow(PUFF_C + V(0, -0.024, -0.04))
bone('puff', tuple(PUFF_ROOT), tuple(PUFF_ROOT + V(0, 0.02, 0.08)), 'head')
bone('mortar', tuple(MORTAR_PIVOT), tuple(MORTAR_PIVOT + AIM_REST * BARREL), 'chest')
bone('smoke', tuple(MUZZLE_FIRE), tuple(MUZZLE_FIRE + V(0, 0, 0.06)), 'chest')
bone('pip', tuple(PIP_C), tuple(PIP_C + V(0, 0, 0.05)), 'chest')
bone('anchor', tuple(ANCHOR_AT), tuple(ANCHOR_AT + V(0, 0, 0.1)), 'root')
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
    bone('coat_front1.' + s, (0.05 * side, -0.08, 0.6), (0.1 * side, -0.13, 0.4), 'pelvis')
    bone('coat_front2.' + s, (0.1 * side, -0.13, 0.4), (0.13 * side, -0.16, 0.3), 'coat_front1.' + s)
    bone('coat_back1.' + s, (0.04 * side, 0.08, 0.6), (0.06 * side, 0.13, 0.38), 'pelvis')
    bone('coat_back2.' + s, (0.06 * side, 0.13, 0.38), (0.07 * side, 0.16, 0.14), 'coat_back1.' + s)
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


# ---- Weights: computed from the geometry, never painted ----
CHEST_PARTS = ('Pack', 'Coil', 'Pip terminal', 'Mortar post', 'Arc ')
MORTAR_PARTS = ('Mortar barrel', 'Barrel band', 'Mortar mouth', 'Trunnion', 'Flash', 'Shell', 'Salvo')


def weights_for(name, co):
    x, y, z = co
    if name.startswith(('Anchor', 'Floor arc')):
        return {'anchor': 1.0}
    if name in ('Puff', 'Hair band'):
        return {'puff': 1.0}
    if name in HEAD_PARTS:
        return {'head': 1.0}
    if name == 'Neck':
        return {'neck': smooth(0.86, 0.95, z), 'chest': 1 - smooth(0.86, 0.95, z)}
    if name in ('Collar', 'Kerchief', 'Kerchief fold'):
        neck = smooth(0.86, 0.93, z)
        return {'neck': neck, 'chest': 1 - neck}
    if name.startswith(MORTAR_PARTS):
        return {'mortar': 1.0}
    if name == 'Smoke':
        return {'smoke': 1.0}
    if name.startswith('Pip') and name != 'Pip terminal':
        return {'pip': 1.0}
    if name in ('Shirt', 'Vest body', 'Chest strap', 'Chest buckle') or name.startswith(('Pack strap', 'Strap rivet')):
        pelvis = smooth(0.66, 0.59, z)
        chest = smooth(0.7, 0.8, z)
        neck = smooth(0.875, 0.9, z) * (1 - smooth(0.05, 0.1, y))
        return {'pelvis': pelvis, 'spine': (1 - pelvis) * (1 - chest), 'chest': chest * (1 - neck), 'neck': neck}
    if name.startswith(CHEST_PARTS):
        return {'chest': 1.0}
    if name.startswith(('Wrench', 'Glove')):
        return {'hand.' + name[-1] if name.startswith('Glove') else 'hand.R': 1.0}
    if name.startswith(('Shoulder pad', 'Pad rivet')):
        s = name[-1]
        return {'chest': 0.55, 'upper_arm.' + s: 0.45}
    if name.startswith(('Sleeve', 'Bracer', 'Rolled cuff', 'Forearm')):
        s = name[-1]
        sh = SHOULDER if s == 'L' else mirror_x(SHOULDER)
        wr = WRIST if s == 'L' else mirror_x(WRIST)
        along = (Vector(co) - sh).dot((wr - sh).normalized()) / (wr - sh).length
        fore = smooth(0.4, 0.6, along)
        torso = 1 - smooth(-0.05, 0.14, along)
        hand = smooth(0.98, 1.1, along)
        return {'chest': torso, 'upper_arm.' + s: (1 - fore) * (1 - torso),
                'forearm.' + s: fore * (1 - torso) * (1 - hand), 'hand.' + s: hand * (1 - torso)}
    if name.startswith(('Leg', 'Knee', 'Thigh pocket')):
        s = name[-1] if name.startswith(('Leg', 'Knee')) else 'R'
        shin = smooth(0.33, 0.27, z)
        pelvis = smooth(0.51, 0.57, z)
        return {'shin.' + s: shin, 'thigh.' + s: (1 - shin) * (1 - pelvis), 'pelvis': pelvis}
    if name.startswith(('Foot', 'Toe cap')):
        s = name[-1]
        foot = smooth(0.075, 0.03, z) if z > 0.03 else 1.0
        return {'foot.' + s: foot, 'shin.' + s: 1 - foot}
    if name.startswith('Boot'):
        s = 'L' if x > 0 else 'R'
        foot = smooth(0.08, 0.04, z) if z > 0.04 else 1.0
        return {'foot.' + s: foot, 'shin.' + s: 1 - foot}
    if name.startswith(('Belt', 'Tool', 'Pouch', 'Vial')):
        return {'pelvis': 1.0}
    if name.startswith('Vest skirt'):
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
THIN_CONTOUR = ('Wrench', 'Coil lead', 'Ringlet', 'Goggle', 'Hair band', 'Pack band', 'Trunnion', 'Bracer band',
                'Barrel band', 'Pip terminal', 'Coil cap', 'Toe cap', 'Smoke')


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
        hull.thickness = CONTOUR * (0.6 if obj.name.startswith(THIN_CONTOUR) else 1.0)
        hull.offset = 1.0
        hull.use_flip_normals = True
        hull.use_rim = False
        hull.use_even_offset = False
        hull.use_quality_normals = False
        hull.material_offset = 1


# ---------------------------------------------------------------------------------------------------------------------
# Posing: Nix's - deltas are rotations about each bone's head in the rig's rest space, accumulated down the hierarchy;
# the legs and both arms are solved by two-bone IK. Added: a move and a scale per bone (the mortar's recoil, the smoke,
# Pip's bob and puff), Pip's facing in the rig's space (toward the camera), and the parts a frame shows.
# ---------------------------------------------------------------------------------------------------------------------
def rot(x=0.0, y=0.0, z=0.0):
    """Degrees about the rig's axes: +x pitches a raised bone forward (toward -Y) and swings a hanging one back, +y
    leans a raised bone to Tess's left (a hanging one swings to its right), +z turns it to the left."""
    return (Matrix.Rotation(math.radians(z), 3, 'Z') @ Matrix.Rotation(math.radians(y), 3, 'Y')
            @ Matrix.Rotation(math.radians(x), 3, 'X'))


GLOW_DEFAULT = {'coil': 1.0, 'pip': 1.0, 'lens': 1.0, 'molten': 1.0, 'flash': 1.0, 'arc': 1.0}


class Pose:
    def __init__(self):
        self.rot = {}
        self.offset = Vector()
        self.move = {}            # bone -> translation in its parent's rest space
        self.scale = {}           # bone -> uniform scale about its head
        self.feet = {}            # 'L'/'R' -> (ankle target, foot pitch degrees, foot yaw degrees)
        self.hands = {}           # 'L'/'R' -> (fist target, 3x3 rotation of the hand, elbow pole)
        self.glow = dict(GLOW_DEFAULT)
        self.show = set()         # the toggled parts (flash, shell, smoke, arcs) this frame shows
        self.pip_tilt = 0.0       # Pip's nod and wobble, degrees, on top of facing the camera
        self.pip_turn = 0.0
        self.anchor_glow = 1.0    # the halo round the planted anchor, on the frames its lightning runs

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


def held(s, along, knuckles):
    """The hand's rotation that points its wrench (or, for the left hand, its fingers) along `along` (rig space), the
    back of the hand turned toward `knuckles` as far as that allows."""
    return basis(along, knuckles) @ basis(REST_DIR[s], KNUCKLES[s]).transposed()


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


# The rig's turn about z for the facing being rendered (degrees; set_facing writes it): Pip counter-turns it to face the
# camera.
RIG_YAW = [0.0]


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
        s = self.pose.scale.get(b)
        if s is not None:
            D = D @ Matrix.Translation(h) @ Matrix.Diagonal((s, s, s, 1)) @ Matrix.Translation(-h)
        if b in self.pose.move:
            D = Matrix.Translation(self.pose.move[b]) @ D
        if b == 'pelvis':
            D = Matrix.Translation(self.pose.offset) @ D
        self.G[b] = Gp @ D
        self.W[b] = W_total
        return D

    def solve(self):
        basis_ = {}
        pending = {}
        # Pip faces the camera: its rotation in the rig's space undoes the facing's turn, then tips its face up toward
        # the camera's 30 degrees and adds the clip's nod and wobble.
        yaw = (RIG_YAW[0] + 180) % 360 - 180
        pending['pip'] = rot(z=-yaw + self.pose.pip_turn) @ rot(x=-24 + self.pose.pip_tilt)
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
        # The target is the fist (the wrench's grip); the wrist follows from the hand's own rotation.
        wrist_target = Vector(target) - hand_rot @ (GRIP[s] - wr0)
        elbow, wrist, hinge = two_bone(shoulder, wrist_target, l1, l2, Vector(pole))
        rest_pole = Vector((0.3 if s == 'L' else -0.3, 1, -0.1))
        _, _, rest_hinge = two_bone(sh0, wr0, l1, l2, rest_pole)
        W_upper = frame_from(elbow - shoulder, hinge) @ frame_from(el0 - sh0, rest_hinge).transposed()
        W_fore = frame_from(wrist - elbow, hinge) @ frame_from(wr0 - el0, rest_hinge).transposed()
        return {'upper_arm.' + s: W_upper, 'forearm.' + s: W_fore, 'hand.' + s: hand_rot}


def rig_matrix():
    return Matrix.LocRotScale(RIG.location, RIG.rotation_euler, RIG.scale)


def glow_points(pose):
    """Where the glows sit in the rig's space for a pose: Pip's centre, the muzzle and the coil's middle."""
    solver = Solver(pose)
    solver.solve()
    G = solver.G
    return {'pip': G['pip'] @ PIP_C, 'muzzle': G['mortar'] @ (MUZZLE_REST + AIM_REST * 0.03),
            'coil': G['chest'] @ COIL_MID, 'anchor': G['anchor'] @ (ANCHOR_AT + V(0, 0, 0.12))}


def apply(pose):
    solver = Solver(pose)
    basis_ = solver.solve()
    for b, m in basis_.items():
        RIG.pose.bones[b].matrix_basis = m
    for key, glow in GLOWING.items():
        MATERIALS[key].node_tree.nodes['Glow strength'].outputs[0].default_value = pose.glow.get(glow, 1.0)
    for name in TOGGLED:
        PARTS[name].hide_render = not any(name == shown or name.startswith(shown + ' ') for shown in pose.show)
    return basis_


# ---------------------------------------------------------------------------------------------------------------------
# The clips. Every function returns a Pose for a frame; the stance is shared.
# ---------------------------------------------------------------------------------------------------------------------
def rest_hands(p, breath=0.0):
    """The wrench hanging from the right fist, a little out from the leg, its jaw by the knee; the left hand open and
    loose at the side, a little out (the sheet's)."""
    p.hands['R'] = (V(-0.192, -0.05, 0.558 + 0.004 * breath), held('R', V(-0.26, -0.2, -0.94), V(-0.9, 0.25, 0.0)),
                    (-0.7, 0.7, -0.2))
    p.hands['L'] = (V(0.205, -0.03, 0.572 + 0.005 * breath), held('L', V(0.24, -0.12, -0.96), V(0.9, 0.3, 0.1)),
                    (0.7, 0.7, -0.2))


def stance(breath=0.0, sway=0.0):
    p = Pose()
    # Lean and quick, leaning forward: the weight on the right leg, the hips turned a little, the head up and cocked
    # (sharp, amused).
    p.add('pelvis', rot(x=3, y=-2, z=-6))
    p.add('spine', rot(x=7 + 0.5 * breath, y=2))
    p.add('chest', rot(x=8 - 1.2 * breath, z=6))
    p.add('neck', rot(x=2))
    p.add('head', rot(x=-14 + 1.0 * breath, y=5, z=-4))
    p.offset = V(-0.012 + 0.003 * sway, 0, 0.003 * breath - 0.004)
    p.feet['R'] = (V(-0.075, -0.03, ANKLE_Z), 0, -14)
    p.feet['L'] = (V(0.09, 0.05, ANKLE_Z), 0, 18)
    rest_hands(p, breath)
    return p


def pip_life(p, k, n, bob=0.012, wobble=8.0, beat=1.0):
    """Pip bobs over the coil's tip and wobbles: a full bob each loop (beat a loop)."""
    a = 2 * math.pi * beat * k / n
    p.move['pip'] = V(0.003 * math.sin(a + 1.3), 0, bob * math.sin(a))
    p.pip_tilt = wobble * math.sin(a + 0.7)
    p.pip_turn = 10 * math.sin(a + 2.1)


def idle(k, n):
    b = math.sin(2 * math.pi * k / n)
    sway = math.sin(2 * math.pi * k / n + 1.1)
    p = stance(b, sway)
    p.add('puff', rot(x=2 * b, y=2 * sway))
    pip_life(p, k, n)
    # The coil hums: its glow and Pip's swell and ease a beat apart.
    p.glow['coil'] = 1.0 + 0.18 * math.sin(2 * math.pi * k / n + 1.0)
    p.glow['pip'] = 1.0 + 0.15 * math.sin(2 * math.pi * k / n + 2.4)
    return p


def walk_legs(p, phase, lean=14.0):
    """The run's lower body and its weight: distance-driven, two steps a cycle, the right foot's contact at 0."""
    bob = -0.026 * (0.5 + 0.5 * math.cos(4 * math.pi * (phase - 0.07)))
    p.offset = V(0.006 * math.sin(2 * math.pi * phase), 0, bob - 0.012)
    excursion = STRIDE * DUTY / 2
    for s, offset, x in (('R', 0.0, -0.066), ('L', 0.5, 0.066)):
        q = (phase + offset) % 1.0
        if q < DUTY:       # planted: slides back at the floor's speed
            t = q / DUTY
            y = lerp(-excursion, excursion, t)
            z = ANKLE_Z
            pitch = lerp(-8, 12, smooth(0.6, 1.0, t))
        else:              # swinging through, lifted: a light run
            t = (q - DUTY) / (1 - DUTY)
            y = lerp(excursion, -excursion, smooth(0.0, 1.0, t))
            z = ANKLE_Z + 0.09 * math.sin(math.pi * t) ** 1.1
            pitch = lerp(32, -14, t)
        p.feet[s] = (V(x, y, z), pitch, 0)
    swing = math.cos(2 * math.pi * phase)      # +1 at the right foot's contact (the right leg forward)
    p.add('pelvis', rot(x=3, z=7 * swing))
    p.add('spine', rot(x=lean * 0.45, z=-4 * swing))
    p.add('chest', rot(x=lean * 0.4, z=-6 * swing))
    p.add('neck', rot(x=2))
    p.add('head', rot(x=-lean * 0.7, z=3 * swing))
    # The vest's front tails kick with their legs a moment late; its back tails trail and flutter.
    lag = 2 * math.pi * (phase - 0.07)
    p.add('coat_front1.R', rot(x=-14 * math.cos(lag)))
    p.add('coat_front2.R', rot(x=-10 * math.cos(lag - 0.5)))
    p.add('coat_front1.L', rot(x=14 * math.cos(lag)))
    p.add('coat_front2.L', rot(x=10 * math.cos(lag - 0.5)))
    flutter = math.cos(4 * math.pi * (phase - 0.12))
    for s, sign in (('L', 1), ('R', -1)):
        p.add('coat_back1.' + s, rot(x=15 + 3 * flutter, y=-3 * sign * swing))
        p.add('coat_back2.' + s, rot(x=13 + 7 * flutter))
    # The puff bounces with each step, Pip rides the run a beat late, trailing back.
    p.add('puff', rot(x=-6 + 5 * flutter))
    p.move['pip'] = V(0, 0.01, 0.012 * math.cos(4 * math.pi * (phase - 0.2)))
    p.pip_tilt = 10 + 6 * flutter
    p.pip_turn = 6 * swing
    return swing


def walk(k, n):
    phase = k / n
    p = stance()
    p.rot = {}
    swing = walk_legs(p, phase)
    # The wrench arm swings short (it is heavy), the wrench trailing back; the free arm pumps.
    p.hands['R'] = (V(-0.19, 0.05 * swing - 0.02, 0.57 + 0.01 * abs(swing)),
                    held('R', V(-0.22, 0.5 + 0.12 * swing, -0.84), V(-0.9, -0.2, 0.2)), (-0.7, 0.8, -0.1))
    p.hands['L'] = (V(0.185, -0.08 * swing - 0.01, 0.6 + 0.025 * abs(swing)),
                    held('L', V(0.15, 0.25 - 0.4 * swing, -0.9), V(0.9, -0.2, 0.2)), (0.7, 0.8, -0.1))
    p.glow['coil'] = 1.08
    return p


# The strike: the Magma Mortar fires over the right shoulder. The clip begins at the shot, as the damage has already
# been dealt (VanguardAnimator.Attacked): the barrel tipped forward to its lob with the big flash and the molten shell
# leaving its mouth, the body kicked down by the recoil, the wrench hand pointing at the target; then the barrel's
# recoil with a small flash and the first smoke, the smoke rising as the barrel and the body recover, and the settle.
STRIKE_KEYS = [
    dict(aim=1.0, recoil=0.026, flash='Flash big', smoke=0.0, kick=1.0, point=1.0, molten=2.4),
    dict(aim=1.0, recoil=0.04, flash='Flash small', smoke=0.35, kick=0.75, point=1.0, molten=1.9),
    dict(aim=0.92, recoil=0.016, flash=None, smoke=0.7, kick=0.4, point=0.85, molten=1.5),
    dict(aim=0.55, recoil=0.004, flash=None, smoke=1.0, kick=0.15, point=0.45, molten=1.2),
    dict(aim=0.18, recoil=0.0, flash=None, smoke=0.0, kick=0.0, point=0.1, molten=1.05),
]


def aim_mortar(p, aim, recoil):
    turn = Quaternion().slerp(FIRE_TURN, aim)
    p.rot['mortar'] = turn.to_matrix()
    p.move['mortar'] = -(turn @ AIM_REST) * recoil


def strike_upper(p, key, legs=True):
    kick, point = key['kick'], key['point']
    aim_mortar(p, key['aim'], key['recoil'])
    if key['flash']:
        p.show.add(key['flash'])
        if key['flash'] == 'Flash big':
            p.show.add('Shell')
    if key['smoke'] > 0:
        p.show.add('Smoke')
        p.scale['smoke'] = lerp(0.55, 1.35, key['smoke'])
        p.move['smoke'] = V(0, 0.01 * key['smoke'], 0.05 * key['smoke'])
    p.glow['molten'] = key['molten']
    p.glow['flash'] = 1.6 if key['flash'] == 'Flash big' else 1.2
    # The recoil drives the right shoulder down and back; the head stays on the target.
    p.add('spine', rot(x=-3 * kick, z=4 * point))
    p.add('chest', rot(x=-7 * kick, y=-4 * kick, z=6 * point))
    p.add('head', rot(x=8 * kick, z=-8 * point))
    if legs:
        p.offset = p.offset + V(0, 0.008 * kick, -0.016 * kick)
    # The wrench hand points the way the shell flies: the arm out ahead, the wrench up and forward like a pointer.
    rest = (V(-0.192, -0.05, 0.558), V(-0.26, -0.2, -0.94), V(-0.9, 0.25, 0.0))
    aimed = (V(-0.13, -0.27, 0.79), V(-0.12, -0.82, 0.56), V(-0.9, 0.05, -0.3))
    p.hands['R'] = (rest[0].lerp(aimed[0], point), held('R', rest[1].lerp(aimed[1], point), rest[2].lerp(aimed[2], point)),
                    (-0.9, 0.4, -0.3))
    # The left hand grabs the pack's strap at the chest against the kick.
    braced = (V(0.06, -0.125, 0.79), V(-0.2, 0.2, -0.95), V(0.6, -0.8, 0.0))
    loose = (V(0.205, -0.03, 0.572), V(0.24, -0.12, -0.96), V(0.9, 0.3, 0.1))
    grab = min(1.0, point * 1.2)
    p.hands['L'] = (loose[0].lerp(braced[0], grab), held('L', loose[1].lerp(braced[1], grab), loose[2].lerp(braced[2], grab)),
                    (0.8, 0.5, -0.4))


def strike_stance():
    p = stance()
    p.feet['R'] = (V(-0.085, -0.08, ANKLE_Z), 0, -14)
    p.feet['L'] = (V(0.092, 0.075, ANKLE_Z), 0, 18)
    p.offset = V(-0.006, 0.0, -0.01)
    return p


def strike(k, n):
    key = STRIKE_KEYS[k]
    p = strike_stance()
    strike_upper(p, key)
    pip_life(p, k, n, bob=0.008)
    # The shot jolts Pip up off its perch, and it settles back.
    p.move['pip'] = p.move['pip'] + V(0, 0, [0.026, 0.018, 0.008, 0.003, 0.0][k])
    p.pip_tilt += [14, 8, 3, 0, 0][k]
    p.add('puff', rot(x=[-8, -5, 3, 2, 0][k]))
    for s in ('L', 'R'):
        p.add('coat_back1.' + s, rot(x=4 + 3 * key['kick']))
    return p


def walk_strike(k, n):
    """The run's legs and weight under the shot: the barrel tipped to fire with the big flash, the wrench pointing -
    shown for a strike's 0.25 s while Tess runs, so the stride never stops for a shot."""
    p = walk(k, n)
    key = dict(STRIKE_KEYS[0])
    key['kick'] = 0.6
    strike_upper(p, key, legs=False)
    return p


# Overclock, the cast clip: a wind-up (knees bent, the wrench drawn back, the coil brightening), then Tess straightens
# and thrusts the wrench up and forward as the coil flares and arcs crawl round it and Pip puffs up, a held peak with
# other arcs, and the come-down. The root stays on the floor origin.
CAST_KEYS = [
    dict(crouch=0.6, up=0.0, flare=1.7, arcs=(), pip=1.15, chest=10),
    dict(crouch=0.0, up=1.0, flare=3.0, arcs=('Arc 0', 'Arc 1', 'Arc 2', 'Arc 5'), pip=1.55, chest=-7),
    dict(crouch=0.08, up=1.0, flare=2.6, arcs=('Arc 1', 'Arc 3', 'Arc 4'), pip=1.45, chest=-8),
    dict(crouch=0.25, up=0.5, flare=1.8, arcs=('Arc 0',), pip=1.2, chest=0),
    dict(crouch=0.1, up=0.12, flare=1.3, arcs=(), pip=1.05, chest=5),
]


def cast(k, n):
    c = CAST_KEYS[k]
    p = stance()
    crouch, up = c['crouch'], c['up']
    p.offset = V(-0.01, 0.01 * crouch, -0.055 * crouch)
    p.add('spine', rot(x=c['chest'] * 0.4))
    p.add('chest', rot(x=c['chest'] * 0.6 - 3 * up, z=-4 * up))
    p.add('head', rot(x=-10 * up + 6 * crouch, z=4 * up))
    p.feet['R'] = (V(-0.09, -0.06, ANKLE_Z), 0, -18)
    p.feet['L'] = (V(0.1, 0.06, ANKLE_Z), 0, 20)
    # The wrench: drawn down and back on the wind-up, thrust high and forward at the peak.
    low = (V(-0.17, 0.1, 0.5), V(-0.3, 0.75, -0.6), V(-0.9, 0.0, 0.3))
    high = (V(-0.135, -0.13, 1.03), V(-0.12, -0.58, 0.8), V(-0.95, 0.0, 0.25))
    rest = (V(-0.192, -0.05, 0.558), V(-0.26, -0.2, -0.94), V(-0.9, 0.25, 0.0))
    if k == 0:
        pos, along, knuckles = low
    else:
        t = up
        pos, along, knuckles = (rest[0].lerp(high[0], t), rest[1].lerp(high[1], t), rest[2].lerp(high[2], t))
    p.hands['R'] = (pos, held('R', along, knuckles), (-0.8, 0.6, -0.2) if k else (-0.7, 0.8, -0.1))
    # The free fist pulled down by the hip at the peak (a "yes!").
    fist = (V(0.19, -0.04, 0.62), V(0.1, -0.3, -0.95), V(0.9, -0.3, 0.2))
    loose = (V(0.205, -0.03, 0.572), V(0.24, -0.12, -0.96), V(0.9, 0.3, 0.1))
    t = max(up, 0.5 * crouch)
    p.hands['L'] = (loose[0].lerp(fist[0], t), held('L', loose[1].lerp(fist[1], t), loose[2].lerp(fist[2], t)),
                    (0.7, 0.7, -0.2))
    p.glow['coil'] = c['flare']
    p.glow['pip'] = 1.0 + 0.6 * (c['pip'] - 1) / 0.55
    p.glow['lens'] = 1.0 + 0.5 * (c['flare'] - 1)
    p.glow['arc'] = 1.6
    p.show.update(c['arcs'])
    p.scale['pip'] = c['pip']
    p.move['pip'] = V(0, 0, 0.03 * (c['pip'] - 1) / 0.55)
    p.pip_tilt = [4, -10, -6, 2, 0][k]
    p.add('puff', rot(x=[4, -8, -6, 2, 0][k]))
    for s, sign in (('L', 1), ('R', -1)):
        p.add('coat_back1.' + s, rot(x=4 + 10 * up, y=-3 * sign * up))
        p.add('coat_front1.' + s, rot(x=-4 * crouch, y=-5 * sign * up))
    return p


# The Barrage (skill 2): three shells thumped out one after another. Not the strike's upright shot: Tess drops to one knee
# under the pack, plants the wrench as a prop, claps a hand over an ear and lets the mortar go - low body, a tall plume of
# molten shells over it, the most in the air on the third frame.
BARRAGE_KEYS = [
    dict(low=1.0, kick=1.0, flash='Flash big', shells=('Salvo near',), smoke=0.0, recoil=0.03, aim=1.0, molten=2.4, ear=1.0),
    dict(low=1.0, kick=0.6, flash='Flash big', shells=('Salvo near', 'Salvo mid'), smoke=0.0, recoil=0.016, aim=1.0, molten=2.4, ear=1.0),
    dict(low=1.0, kick=1.0, flash='Flash big', shells=('Salvo near', 'Salvo mid', 'Salvo far'), smoke=0.0, recoil=0.035, aim=1.0,
         molten=2.4, ear=1.0),
    dict(low=0.95, kick=0.4, flash=None, shells=(), smoke=0.75, recoil=0.012, aim=0.95, molten=1.7, ear=0.9),
    dict(low=0.5, kick=0.1, flash=None, shells=(), smoke=1.0, recoil=0.0, aim=0.6, molten=1.3, ear=0.35),
    dict(low=0.12, kick=0.0, flash=None, shells=(), smoke=0.0, recoil=0.0, aim=0.2, molten=1.05, ear=0.0),
]
BARRAGE_LOB = V(-0.12, -0.3, 0.95).normalized()
REST_WRENCH = (V(-0.192, -0.05, 0.558), V(-0.26, -0.2, -0.94), V(-0.9, 0.25, 0.0))
REST_LEFT = (V(0.205, -0.03, 0.572), V(0.24, -0.12, -0.96), V(0.9, 0.3, 0.1))


def between(a, b, t):
    return [u.lerp(v, t) for u, v in zip(a, b)]


def skill2(k, n):
    c = BARRAGE_KEYS[k]
    p = stance()
    low, kick = c['low'], c['kick']
    p.offset = V(-0.01, 0.02 * low, -0.2 * low - 0.014 * kick)
    p.add('spine', rot(x=3 * low + 4 * kick))
    p.add('chest', rot(x=4 * low + 4 * kick, y=-3 * kick))
    p.add('head', rot(x=8 * low + 5 * kick, y=7 * low, z=6 * low))
    p.feet['R'] = (V(-0.075, -0.03, ANKLE_Z).lerp(V(-0.1, 0.2, 0.075), low), 62 * low, -14)
    p.feet['L'] = (V(0.09, 0.05, ANKLE_Z).lerp(V(0.13, -0.13, ANKLE_Z), low), 0, lerp(18, 22, low))
    pos, along, knuckles = between(REST_WRENCH, (V(-0.27, -0.2, 0.42), V(-0.16, -0.22, -0.96), V(-0.9, 0.2, 0.1)), low)
    p.hands['R'] = (pos, held('R', along, knuckles), (-0.9, 0.5, 0.1))
    pos, along, knuckles = between(REST_LEFT, (V(0.17, -0.1, 0.835), V(-0.1, -0.1, 1.0), V(1.0, 0.1, 0.1)), c['ear'])
    p.hands['L'] = (pos, held('L', along, knuckles), (0.9, 0.1, -0.35))
    if c['aim'] >= 1.0:
        # Fired nearly straight up, however the body bends: the lob that drops three shells on one point.
        solver = Solver(p)
        solver.solve()
        turn = solver.W['chest'].inverted() @ AIM_REST.rotation_difference(BARRAGE_LOB).to_matrix()
        p.rot['mortar'] = turn
        p.move['mortar'] = -(turn @ AIM_REST) * c['recoil']
    else:
        aim_mortar(p, c['aim'] * 0.5, c['recoil'])
    if c['flash']:
        p.show.add(c['flash'])
    p.show.update(c['shells'])
    if c['smoke'] > 0:
        p.show.add('Smoke')
        p.scale['smoke'] = lerp(0.7, 1.6, c['smoke'])
        p.move['smoke'] = V(0, 0.01 * c['smoke'], 0.05 * c['smoke'])
    p.glow['molten'] = c['molten']
    p.glow['flash'] = 1.6
    pip_life(p, k, n, bob=0.006)
    p.move['pip'] = p.move['pip'] + V(0, 0, 0.022 * kick)
    p.pip_tilt += 12 * kick
    p.add('puff', rot(x=[-8, 4, -8, 5, 2, 0][k]))
    for s, sign in (('L', 1), ('R', -1)):
        p.add('coat_back1.' + s, rot(x=14 * low + 4 * kick, y=-7 * sign * low))
        p.add('coat_front1.' + s, rot(x=-16 * low, y=-8 * sign * low))
    return p


# The Coil Anchor (skill 3): the coil planted at the feet. Tess folds over it in a wide squat, the free hand pressing its cap
# down, the wrench on its head swung round, the wrench's bar out to the side and never across the face; the
# lightning leaves along the floor. The game's ring marks the anchor's life after the clip.
ANCHOR_KEYS = [
    dict(low=1.0, turn=0.0, arcs=('Floor arc A',), glow=1.0, core=2.6, hold=1.0, sink=0.0),
    dict(low=1.0, turn=0.6, arcs=('Floor arc A', 'Floor arc B'), glow=1.6, core=3.0, hold=1.0, sink=0.012),
    dict(low=1.0, turn=1.0, arcs=('Floor arc B',), glow=1.4, core=2.8, hold=1.0, sink=0.02),
    dict(low=0.95, turn=1.0, arcs=('Floor arc A',), glow=1.0, core=2.2, hold=1.0, sink=0.02),
    dict(low=0.5, turn=0.0, arcs=(), glow=0.0, core=1.6, hold=0.0, sink=0.02),
    dict(low=0.14, turn=0.0, arcs=(), glow=0.0, core=1.0, hold=0.0, sink=None),
]


def skill3(k, n):
    c = ANCHOR_KEYS[k]
    p = stance()
    low = c['low']
    p.offset = V(0.0, 0.06 * low, -0.17 * low)
    p.add('pelvis', rot(x=14 * low))
    p.add('spine', rot(x=12 * low))
    p.add('chest', rot(x=12 * low, z=-8 * low * (1 - c['turn'])))
    p.add('neck', rot(x=-8 * low))
    p.add('head', rot(x=-14 * low, z=5 * low))
    p.feet['R'] = (V(-0.075, -0.03, ANKLE_Z).lerp(V(-0.19, -0.02, ANKLE_Z), low), 0, lerp(-14, -34, low))
    p.feet['L'] = (V(0.09, 0.05, ANKLE_Z).lerp(V(0.19, 0.05, ANKLE_Z), low), 0, lerp(18, 38, low))
    if c['hold'] > 0:
        head = ANCHOR_AT + V(0, 0, 0.3 * ANCHOR_SIZE - c['sink'])
        a = math.radians(lerp(144, 162, c['turn']))       # the bar's bearing from the anchor: her right, swung round to the front
        out = V(math.cos(a), math.sin(a), 0.16).normalized()
        reach = WRENCH_REACH + WRENCH_JAW + 0.012
        p.hands['R'] = (head + out * reach, held('R', -out, V(0, 0, 1)), (-0.9, 0.5, 0.3))
        p.hands['L'] = (head + V(0.03, 0.015, 0.075), held('L', V(-0.35, -0.6, -0.7), V(0.5, -0.4, 0.75)), (0.9, 0.5, 0.2))
    else:
        t = low * 1.2
        pos, along, knuckles = between(REST_WRENCH, (V(-0.28, -0.22, 0.45), V(-0.5, -0.5, -0.7), V(-0.9, 0.2, 0.2)), t)
        p.hands['R'] = (pos, held('R', along, knuckles), (-0.7, 0.7, -0.2))
        pos, along, knuckles = between(REST_LEFT, (V(0.17, -0.26, 0.5), V(0.1, -0.6, -0.8), V(0.8, 0.2, 0.4)), t)
        p.hands['L'] = (pos, held('L', along, knuckles), (0.7, 0.7, -0.2))
    if c['sink'] is not None:
        p.show.add('Anchor')
        p.scale['anchor'] = ANCHOR_SIZE
        p.move['anchor'] = V(0, 0, -c['sink'])
    p.show.update(c['arcs'])
    p.anchor_glow = c['glow']
    p.glow['coil'] = c['core']
    p.glow['arc'] = 1.6
    p.glow['lens'] = 1.0 + 0.4 * (c['core'] - 1)
    pip_life(p, k, n, bob=0.006)
    p.scale['pip'] = [1.25, 1.35, 1.3, 1.15, 1.05, 1.0][k]
    p.glow['pip'] = [1.3, 1.5, 1.4, 1.2, 1.0, 1.0][k]
    p.add('puff', rot(x=[8, 4, 2, 0, -3, 0][k]))
    for s, sign in (('L', 1), ('R', -1)):
        p.add('coat_back1.' + s, rot(x=10 * low, y=-9 * sign * low))
        p.add('coat_front1.' + s, rot(x=-14 * low, y=-13 * sign * low))
    return p


def hit(k, n):
    """A flinch: the chest snaps back and the head turns from the blow, the hips give, the arms fly up and out, the
    tails whip forward a beat late, the coil flickers and Pip jumps; then back to the stance."""
    amount = [1.0, 0.65, 0.25][k]
    whip = [0.4, 1.0, 0.45][k]
    p = stance()
    p.offset = V(0, 0.04 * amount, -0.02 * amount)
    p.add('pelvis', rot(x=-6 * amount))
    p.add('spine', rot(x=-12 * amount))
    p.add('chest', rot(x=-14 * amount, y=-5 * amount))
    p.add('head', rot(x=-14 * amount, z=-12 * amount))
    p.hands['R'] = (V(-0.192, -0.05, 0.558) + V(-0.05, 0.03, 0.1) * amount,
                    held('R', V(-0.26, -0.2, -0.94).lerp(V(-0.55, -0.35, -0.75), amount), V(-0.9, 0.25, 0.0)),
                    (-0.7, 0.7, -0.2))
    p.hands['L'] = (V(0.205, -0.03, 0.572) + V(0.05, 0.03, 0.12) * amount,
                    held('L', V(0.24, -0.12, -0.96).lerp(V(0.6, -0.3, -0.7), amount), V(0.9, 0.3, 0.1)),
                    (0.7, 0.7, -0.2))
    for s in ('L', 'R'):
        p.add('coat_front1.' + s, rot(x=-6 * whip))
        p.add('coat_back1.' + s, rot(x=-8 * amount))
    p.add('puff', rot(x=-10 * whip))
    p.move['pip'] = V(0, -0.004 * whip, [0.03, 0.022, 0.008][k])
    p.pip_tilt = [16, 10, 4][k]
    p.scale['pip'] = [1.2, 1.1, 1.0][k]
    p.glow['coil'] = [0.55, 1.4, 1.1][k]
    p.glow['pip'] = [1.4, 1.2, 1.0][k]
    return p


def death(k, n):
    """"Grounding! I said grounding!" A jolt back with a short circuit crackling off the coil, then the knees go and
    Tess folds forward onto its hands, the wrench laid on the floor still in its fist, the head bowed; the coil's light
    dies and Pip dims and sinks onto the coil's tip. A heap rather than a body laid out, so it reads from every facing;
    the root never moves."""
    keys = [  # the hips' drop, the recoil, the slump, the hands' fall, the light left in the coil and Pip
        dict(drop=0.0, back=1.0, slump=0.0, fall=0.0, light=1.6),
        dict(drop=0.11, back=0.4, slump=0.2, fall=0.2, light=0.8),
        dict(drop=0.23, back=0.0, slump=0.5, fall=0.5, light=0.5),
        dict(drop=0.31, back=0.0, slump=0.8, fall=0.82, light=0.3),
        dict(drop=0.345, back=0.0, slump=1.0, fall=1.0, light=0.2),
    ]
    c = keys[k]
    p = stance()
    drop, slump, fall = c['drop'], c['slump'], c['fall']
    p.offset = V(0, 0.04 * c['back'] + 0.02 * slump, -drop)
    p.add('pelvis', rot(x=-5 * c['back'] + 12 * slump))
    p.add('spine', rot(x=-10 * c['back'] + 26 * slump))
    p.add('chest', rot(x=-9 * c['back'] + 22 * slump))
    p.add('neck', rot(x=14 * slump))
    p.add('head', rot(x=-12 * c['back'] + 22 * slump, z=8 * slump))
    kneel = smooth(0.06, 0.32, drop)
    for s, x in (('R', -0.074), ('L', 0.08)):
        p.feet[s] = (V(x, lerp(-0.02, 0.16, kneel), lerp(ANKLE_Z, 0.04, kneel)), lerp(0, 75, kneel), 0)
    # The hands come down to the floor ahead; the wrench laid flat, pointing out.
    p.hands['R'] = (V(lerp(-0.192, -0.15, fall), lerp(-0.05, -0.25, fall), lerp(0.558 - 0.05 * c['back'], 0.05, fall)),
                    held('R', V(-0.26, -0.2, -0.94).lerp(V(-0.92, 0.12, -0.03), fall),
                         V(-0.9, 0.25, 0.0).lerp(V(-0.2, 0.3, 0.9), fall)),
                    (-0.7, 0.5, 0.1))
    p.hands['L'] = (V(lerp(0.205, 0.14, fall), lerp(-0.03, -0.23, fall), lerp(0.572 - 0.05 * c['back'], 0.05, fall)),
                    held('L', V(0.24, -0.12, -0.96).lerp(V(0.3, -0.5, -0.4), fall), V(0.9, 0.3, 0.1)),
                    (0.7, 0.5, 0.1))
    pool = smooth(0.04, 0.32, drop)
    for s, sign in (('L', 1), ('R', -1)):
        p.add('coat_back1.' + s, rot(x=24 * pool - 10 * slump, y=-12 * sign * pool))
        p.add('coat_back2.' + s, rot(x=28 * pool))
        p.add('coat_front1.' + s, rot(x=-20 * pool, y=-14 * sign * pool))
        p.add('coat_front2.' + s, rot(x=-20 * pool, y=-16 * sign * pool))
    p.add('puff', rot(x=10 * slump))
    if k < 2:
        p.show.update(('Arc 1', 'Arc 5') if k == 0 else ('Arc 4',))
    p.glow['arc'] = 1.4
    p.glow['coil'] = c['light']
    p.glow['pip'] = lerp(0.45, 1.3, (c['light'] - 0.2) / 1.3)
    p.glow['lens'] = lerp(0.55, 1.0, min(1.0, c['light']))
    p.scale['pip'] = lerp(1.0, 0.72, slump)
    p.move['pip'] = V(0, 0, 0.012 * c['back'] - 0.02 * slump)
    p.pip_tilt = 20 * slump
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
    RIG_YAW[0] = degrees - 270


def screen(point):
    """A rig-space point on screen, in world units from the floor origin."""
    world = rig_matrix() @ point
    return [round(world.dot(RIGHT), 5), round(world.dot(UP), 5)]


def glow_record(pose):
    """The halos the packer lays on: where each glow projects and how hard it shines this frame."""
    at = glow_points(pose)
    out = {'pip': dict(at=screen(at['pip']), strength=round(pose.glow['pip'] * pose.scale.get('pip', 1.0), 4))}
    if 'Flash big' in pose.show or 'Flash small' in pose.show:
        out['muzzle'] = dict(at=screen(at['muzzle']), strength=1.0 if 'Flash big' in pose.show else 0.55)
    if any(name.startswith('Floor arc') for name in pose.show):
        # The packer lays halos over the figure: seen from behind, the body stands between, so the anchor's fades with it.
        behind = smooth(0.0, 0.37, (rig_matrix() @ at['anchor']).y)
        out['anchor'] = dict(at=screen(at['anchor']), strength=round(pose.anchor_glow * (1 - 0.85 * behind), 4))
    if pose.glow['coil'] > 1.25:
        out['coil'] = dict(at=screen(at['coil']), strength=round(pose.glow['coil'], 4))
    return out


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
                records.append(dict(facing=facing, clip=clip, frame=k, file=str(path.relative_to(OUT)).replace('\\', '/'),
                                    glows=glow_record(pose)))
                print('VOLTWRIGHT_FRAME', facing, clip, k, '%.1fs' % (time.time() - started), flush=True)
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
        action = bpy.data.actions.new('Tess ' + clip)
        action.use_fake_user = True
        RIG.animation_data.action = action
        for k in range(frames):
            apply(CLIP_POSES[clip](k, frames))
            for pb in RIG.pose.bones:
                pb.keyframe_insert('location', frame=k + 1)
                pb.keyframe_insert('rotation_quaternion', frame=k + 1)
                pb.keyframe_insert('scale', frame=k + 1)
    RIG.animation_data.action = bpy.data.actions['Tess idle']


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
print('VOLTWRIGHT_COMPLETE', 'vertices', v, 'triangles', t, flush=True)
