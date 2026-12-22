"""Floor 2's own horde bodies (docs/44 floor 2, docs/49): the five enemies the Quicksilver Vaults had only as recoloured
foundry golems, rebuilt as things of glass, silver and quicksilver - posed and rendered, pose for pose and canvas for
canvas, into the sets they replace (Assets/_Project/Art/Characters/<Set>/Ice, EnemyArtSet.Frosted).

    blender --background --python Tools/ArtReview/BuildBlenderIceHorde.py -- --creature NAME [options]
    python Tools/ArtReview/PackIceHordeSprites.py

Options after the "--":
    --creature NAME  mite, runner, grunt, tank or captain
    --out DIR        raw frames, glow masks and frames.json (default TestResults/ice-horde-render, git-ignored)
    --frames LIST    a comma-separated subset of the frame names (front-idle, rear-windup, dying-front-3, death-cool, ...)
    --samples N      Cycles samples per render pixel (default 10)

Who they are. The vaults' keepers stored names in quicksilver; when it froze, what it had been stored in got up:

    mite     a bead of loose quicksilver skittering on six glass splinters. It strikes by throwing a spike of itself.
    runner   the Faceless Clerk: a lean runner in a torn dark robe, a blank silver mask with one violet tear (the
             Keepers' closed eye and drop), the ledger still strapped to its back, glass nibs for fingers.
    grunt    an alchemist's construct: a flask belly of glowing quicksilver in an iron cage, its silver stopper for a
             head, fists of raw glass. Killed, the flask bursts and the cage falls round the spill.
    tank     a vat that walked away: iron staves and hoops under a crust of rime and icicles, brimming with quicksilver,
             fists of strapped ice. Killed, it topples and pours out.
    captain  the Mirror-Crowned: taller, silver-breasted, a long coat, a fan of mirror shards standing behind a blank
             mirror face. The crown is the brightest thing in the crowd.

They are the Mirror Sentry's family (silver plate, black iron, one violet light, a dark outline), not its twins: it
alone is a knight with a shield and cyan crystals. Their light is the floor's enemy violet (#8B6CE8), and no cyan is
laid on them, so they stay apart from the scenery and the marks.

The camera, the toon shading, the skeleton, the walks and the falls are the foundry golems': this file runs
BuildBlenderFoundryEnemies.py up to its list of enemies and adds bodies, so the ice horde moves as the sets it replaces
did. Each frame is rendered on the replaced sprite's own canvas and pivot (read from the foundry set's picture and
.meta), with a margin the packer checks is empty. Nothing here is generated imagery.
"""
import re
import struct
import sys
from pathlib import Path

_HERE = Path(__file__).resolve().parent
_SOURCE = (_HERE / 'BuildBlenderFoundryEnemies.py').read_text(encoding='utf-8')
_CUT = _SOURCE.index('# The enemies\n')
exec(compile(_SOURCE[:_CUT], str(_HERE / 'BuildBlenderFoundryEnemies.py'), 'exec'))  # noqa: S102 - our own file

import numpy as np  # noqa: E402
from mathutils import Quaternion  # noqa: E402

CREATURE = option('--creature', 'grunt')
OUT = Path(option('--out', str(ROOT / 'TestResults/ice-horde-render'))) / CREATURE
SAMPLES = int(option('--samples', 10))
WANTED = option('--frames')
scene.cycles.samples = SAMPLES
MARGIN = 8                      # texels rendered beyond the contract canvas on every side

# folder, sprite stem, the separator the set's names use, passing frames or not, own-death drawings, the facings, size,
# and how far the figure is raised on the screen (texels) so its feet stand where the replaced ones did
SPECS = {
    'mite': dict(folder='CinderMite', stem='CHR_Mite', sep='_', passing=False, dying=7, scale=0.97, raised=14.5, raised_rear=3,
                 facings={'front': 238, 'rear': 128}, remains=('death_break', 'death_embers')),
    'runner': dict(folder='Runner', stem='CHR_Runner', sep='-', passing=True, dying=5, scale=1.1, raised=0,
                   facings={'front': 230, 'rear': 130}, look=(-10, 26), remains=('death-collapse', 'death-cool')),
    'grunt': dict(folder='SlagBrute', stem='CHR_Grunt', sep='-', passing=True, dying=6, scale=0.92, raised=2,
                  facings={'front': 245, 'rear': 120}, remains=('death-collapse', 'death-cool')),
    'tank': dict(folder='Tank', stem='CHR_Tank', sep='-', passing=True, dying=5, scale=1.0, raised=0,
                 facings={'front': 245, 'rear': 120}, remains=('death-collapse', 'death-cool')),
    'captain': dict(folder='GruntCaptain', stem='CHR_Captain', sep='-', passing=True, dying=7, scale=0.95, raised=2,
                    facings={'front': 245, 'rear': 120}, remains=('death-collapse', 'death-cool')),
}
SPEC = SPECS[CREATURE]
SCALE = SPEC['scale']
RIG.root.scale = (SCALE, SCALE, SCALE * HEIGHT)

# ---------------------------------------------------------------------------------------------------------------------
# Materials: the foundry's toon group in the vaults' colours, and three of their own - quicksilver, glass, violet light
# ---------------------------------------------------------------------------------------------------------------------
PALETTES.update({
    # The Mirror Sentry's silver plate and black iron, spread to the golems' five values.
    'mask': ('#F4F6FC', '#D3DAE8', '#A5AFC2', '#69738A', '#33394F'),
    'silver': ('#DCE3F0', '#A9B3C3', '#7B8698', '#4A5368', '#22263A'),
    'iron': ('#7C88A0', '#4E586C', '#323949', '#1F2431', '#10121A'),
    'staves': ('#7D86A3', '#5A627E', '#414762', '#2B2F47', '#181A2B'),
    # Raw glass: lilac, never the scenery's cyan ice.
    'glass': ('#F6F1FF', '#CBC0F2', '#9C8FD8', '#675AAE', '#372D70'),
    # The clerk's robe and the captain's coat: violet black, light enough to stand off the slate floor.
    'robe': ('#B9B1E0', '#8780B4', '#625B8C', '#423C66', '#25203E'),
    'lining': ('#6A6392', '#4C4670', '#373255', '#25213C', '#161326'),
    'rime': ('#F7FAFF', '#D3DCEE', '#A2AECB', '#6C779B', '#414868'),
})
OUTLINE = '#120F1A'
VIOLET, VIOLET_CORE, VIOLET_EDGE = '#A588FF', '#F1EAFF', '#6B4CCB'
GLOWING = []                    # materials whose light a death puts out


def node_math(s, op, a, b=None, c=None, clamp=False):
    m = s.nodes.new('ShaderNodeMath')
    m.operation = op
    m.use_clamp = clamp
    for i, value in enumerate((a, b, c)):
        if value is None:
            continue
        if isinstance(value, (int, float)):
            m.inputs[i].default_value = value
        else:
            s.links.new(value, m.inputs[i])
    return m.outputs[0]


def node_dot(s, a, v):
    d = s.nodes.new('ShaderNodeVectorMath')
    d.operation = 'DOT_PRODUCT'
    s.links.new(a, d.inputs[0])
    d.inputs[1].default_value = v
    return d.outputs['Value']


def node_ramp(s, fac, stops, mode='LINEAR'):
    r = s.nodes.new('ShaderNodeValToRGB')
    r.color_ramp.interpolation = mode
    e = r.color_ramp.elements
    while len(e) < len(stops):
        e.new(0.5)
    for i, (at, colour) in enumerate(stops):
        e[i].position = at
        e[i].color = lin(colour)
    s.links.new(fac, r.inputs[0])
    return r.outputs[0]


def node_mix(s, fac, a, b, kind='MIX'):
    m = s.nodes.new('ShaderNodeMixRGB')
    m.blend_type = kind
    for socket, value in (('Fac', fac), ('Color1', a), ('Color2', b)):
        if isinstance(value, str):
            m.inputs[socket].default_value = lin(value)
        elif isinstance(value, (int, float)):
            m.inputs[socket].default_value = value
        else:
            s.links.new(value, m.inputs[socket])
    return m.outputs['Color']


def life(s):
    v = s.nodes.new('ShaderNodeValue')
    v.name = 'Lava strength'
    v.outputs[0].default_value = 1.0
    GLOWING.append(v)
    return v.outputs[0]


def reflection(s, wobble=0.12, scale=5.0):
    """Where a liquid mirror's normal looks on the screen, -1 below to 1 above and to the upper left, wobbled so the
    reflected bands run like poured metal."""
    normal = s.nodes.new('ShaderNodeNewGeometry').outputs['Normal']
    noise = s.nodes.new('ShaderNodeTexNoise')
    noise.inputs['Scale'].default_value = scale
    noise.inputs['Detail'].default_value = 1.0
    coords = s.nodes.new('ShaderNodeTexCoord')
    s.links.new(coords.outputs['Object'], noise.inputs['Vector'])
    up = node_dot(s, normal, tuple(0.92 * UP - 0.38 * RIGHT))
    return node_math(s, 'MULTIPLY_ADD', node_math(s, 'SUBTRACT', noise.outputs['Fac'], 0.5), wobble * 4, up), normal


# A hall reflected in liquid metal: a violet floor light under a dark horizon, silver above it, white on top.
CHROME = [(0.0, '#1B1636'), (0.16, '#4B3C93'), (0.28, '#9D86EE'), (0.36, '#5B529A'), (0.43, '#23223C'), (0.5, '#2F3350'),
          (0.57, '#7E89A6'), (0.7, '#B4BED3'), (0.82, '#E3E8F5'), (0.93, '#FFFFFF')]


# The same metal lying flat under the camera, where only the ripples turn it: dark violet with silver runs.
CHROME_FLAT = [(0.0, '#1B1636'), (0.5, '#4B3C93'), (0.74, '#2A2550'), (0.81, '#6A56C0'), (0.86, '#38335C'), (0.905, '#8088A8'),
               (0.95, '#CDD5E8'), (0.99, '#FFFFFF')]


def mercury_material(name, scale=5.0, wobble=0.12, light=0.12, stops=CHROME):
    s = Shading(name)
    at, normal = reflection(s, wobble, scale)
    colour = node_ramp(s, node_math(s, 'MULTIPLY_ADD', at, 0.5, 0.5), stops)
    half = node_math(s, 'MAXIMUM', node_dot(s, normal, tuple(HALF)), 0.0)
    glint = node_math(s, 'GREATER_THAN', node_math(s, 'POWER', half, 60.0), 0.5)
    colour = node_mix(s, glint, colour, '#FFFFFF')
    alive = life(s)
    dull = node_mix(s, 0.45, colour, '#3A3C52')
    return s.finish(node_mix(s, node_math(s, 'MULTIPLY_ADD', alive, 0.8, 0.2, clamp=True), dull, colour),
                    node_math(s, 'MULTIPLY', alive, light))


def flask_material(name, fill=0.045):
    """The flask: glowing quicksilver up to a level that slops as it walks (the 'Tilt' node), dark violet glass over it,
    a lit meniscus between, a pale rim where the glass turns away and one window glint."""
    s = Shading(name)
    alive = life(s)
    at, normal = reflection(s, 0.2, 7.0)
    swirl = node_ramp(s, node_math(s, 'MULTIPLY_ADD', at, 0.5, 0.5),
                      [(0.0, '#3A2A86'), (0.18, '#8464EA'), (0.33, '#CDBCFF'), (0.43, '#7D60D8'), (0.5, '#4A3A8C'),
                       (0.58, '#A992F2'), (0.68, '#E9E3FF'), (0.78, '#B7A4F4'), (0.9, '#FFFFFF')])
    swirl = node_mix(s, alive, '#3B3560', swirl)
    coords = s.nodes.new('ShaderNodeTexCoord')
    sep = s.nodes.new('ShaderNodeSeparateXYZ')
    s.links.new(coords.outputs['Object'], sep.inputs[0])
    tilt = s.nodes.new('ShaderNodeValue')
    tilt.name = 'Tilt'
    tilt.outputs[0].default_value = 0.0
    level = node_math(s, 'MULTIPLY_ADD', sep.outputs[0], tilt.outputs[0], sep.outputs[2])
    wet = node_math(s, 'LESS_THAN', level, fill)
    line = node_math(s, 'LESS_THAN', node_math(s, 'ABSOLUTE', node_math(s, 'SUBTRACT', level, fill)), 0.012)
    glass = node_ramp(s, node_math(s, 'MULTIPLY_ADD', at, 0.5, 0.5),
                      [(0.0, '#1B1636'), (0.5, '#332A66'), (0.75, '#51459A'), (0.95, '#8A7CD0')])
    colour = node_mix(s, wet, glass, swirl)
    colour = node_mix(s, node_math(s, 'MULTIPLY', line, alive), colour, '#FFFFFF')
    facing = s.nodes.new('ShaderNodeLayerWeight')
    facing.inputs['Blend'].default_value = 0.4
    rim = node_math(s, 'MULTIPLY', node_math(s, 'GREATER_THAN', facing.outputs['Facing'], 0.62), 0.55)
    colour = node_mix(s, rim, colour, '#CFC4F6')
    half = node_math(s, 'MAXIMUM', node_dot(s, normal, tuple(HALF)), 0.0)
    colour = node_mix(s, node_math(s, 'GREATER_THAN', node_math(s, 'POWER', half, 45.0), 0.5), colour, '#FFFFFF')
    return s.finish(colour, node_math(s, 'MULTIPLY', node_math(s, 'MULTIPLY_ADD', wet, 0.4, 0.08), alive))


def glass_material(name, light=0.1):
    """Raw glass: the toon planes, a pale edge where a facet turns away, and violet light deep inside it."""
    s = Shading(name)
    alive = life(s)
    colour = s.toon('glass', spec=0.9, spec_color='#FFFFFF', glint=1.0, soft=0.15, facet=0.16, brush=0.1, rim=0.6, band_shift=0.05)
    facing = s.nodes.new('ShaderNodeLayerWeight')
    facing.inputs['Blend'].default_value = 0.5
    heart = node_math(s, 'MULTIPLY', node_math(s, 'SUBTRACT', 1.0, facing.outputs['Facing']), 0.22)
    colour = node_mix(s, node_math(s, 'MULTIPLY', heart, alive), colour, '#8B6CE8')
    return s.finish(colour, node_math(s, 'MULTIPLY', alive, light))


def mirror_material(name):
    """A crown shard's face: the Sentry's pale silver-violet mirror with its diagonal sheen."""
    s = Shading(name)
    alive = life(s)
    coords = s.nodes.new('ShaderNodeTexCoord')
    sep = s.nodes.new('ShaderNodeSeparateXYZ')
    s.links.new(coords.outputs['Object'], sep.inputs[0])
    slant = node_math(s, 'MULTIPLY_ADD', sep.outputs[0], 0.8, sep.outputs[2])
    wave = node_math(s, 'FRACT', node_math(s, 'MULTIPLY', slant, 4.6))
    colour = node_ramp(s, wave, [(0.0, '#C2B8F0'), (0.35, '#DCD4FA'), (0.5, '#FFFFFF'), (0.62, '#F0ECFF'), (0.68, '#B3A8E6'),
                                 (1.0, '#C2B8F0')])
    dull = node_mix(s, 0.6, colour, '#4A4868')
    return s.finish(node_mix(s, alive, dull, colour), node_math(s, 'MULTIPLY', alive, 0.12))


def violet_material(name, core=VIOLET_CORE, hot=VIOLET, edge=VIOLET_EDGE, bloom=0.7):
    s = Shading(name)
    alive = life(s)
    facing = s.nodes.new('ShaderNodeLayerWeight')
    facing.inputs['Blend'].default_value = 0.5
    colour = node_ramp(s, facing.outputs['Facing'], [(0.08, core), (0.35, hot), (0.75, edge)])
    return s.finish(node_mix(s, alive, '#2A2048', colour), node_math(s, 'MULTIPLY', alive, bloom))


MATERIALS.clear()
MATERIALS.update({
    'outline': outline_material(),
    'silver': plain('Silver', 'silver', spec=0.7, spec_color='#FFFFFF', glint=0.8, soft=0.5, facet=0.03, brush=0.1, rim=0.6),
    'iron': plain('Black iron', 'iron', spec=0.5, spec_color='#AAB6CC', soft=0.3, facet=0.03, brush=0.15, rim=0.6),
    'staves': plain('Vat staves', 'staves', spec=0.25, spec_color='#AAB6CC', soft=0.2, facet=0.1, brush=0.2, rim=0.5),
    'mask': plain('Mask silver', 'mask', spec=0.6, spec_color='#FFFFFF', glint=0.6, soft=0.6, facet=0.0, rim=0.6),
    'rivet': plain('Silver stud', 'silver', spec=1.0, spec_color='#FFFFFF', glint=1.0, soft=1.0, facet=0.0),
    'robe': plain('Robe', 'robe', soft=0.7, facet=0.022, brush=0.16, rim=1.0),
    'lining': plain('Lining', 'lining', soft=0.7, facet=0.04, rim=0.3),
    'rime': plain('Rime', 'rime', spec=0.4, spec_color='#FFFFFF', soft=0.4, facet=0.08, brush=0.08, rim=0.4),
    'glass': glass_material('Raw glass'),
    'mirror': mirror_material('Mirror'),
    'mercury': mercury_material('Quicksilver'),
    'pool': mercury_material('Quicksilver pool', scale=8.0, wobble=0.42, light=0.1, stops=CHROME_FLAT),
    'flask': flask_material('Flask of quicksilver'),
    'lava': violet_material('Violet light'),            # the foundry's helpers name their seams 'lava'
    'eye': violet_material('Violet eye', core='#FFFFFF', hot='#D9CBFF', edge='#8B6CE8', bloom=1.0),
})

# ---------------------------------------------------------------------------------------------------------------------
# Shapes the golems did not need. A part built here rides a joint like the rocks; a 'live' part is redrawn every pose.
# ---------------------------------------------------------------------------------------------------------------------
LIVE = []                       # (object, function of (pose, G) returning its vertices in design space)
STICKS = []                     # (object, function of (pose, G) returning its two ends, its width)
DEBRIS = []                     # glass shards seen only once something has burst
BURSTS = set()                  # parts gone once it has


def mesh_part(name, verts, faces, material, smooth_faces=True, contour=True):
    bm = bmesh.new()
    vs = [bm.verts.new(tuple(v)) for v in verts]
    for f in faces:
        bm.faces.new([vs[i] for i in f])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    obj = mesh_object(name, bm)
    finish(obj, material, contour=contour, smooth_faces=smooth_faces, seed=name_seed(name))
    return obj


def turned(name, segment, centre, profile, material, rot_=(0, 0, 0), count=16, squash=1.0, smooth_faces=True, contour=True):
    """A lathed part: profile of (radius, height) from the bottom up, closed on the axis where a radius is 0."""
    verts, faces = [], []
    rings = []
    for r, z in profile:
        if r <= 1e-6:
            rings.append([len(verts)])
            verts.append((0, 0, z))
        else:
            rings.append(list(range(len(verts), len(verts) + count)))
            verts += [(r * math.cos(2 * math.pi * i / count), r * squash * math.sin(2 * math.pi * i / count), z)
                      for i in range(count)]
    for a, b in zip(rings, rings[1:]):
        for i in range(count):
            j = (i + 1) % count
            if len(a) == 1 and len(b) > 1:
                faces.append((a[0], b[j], b[i]))
            elif len(b) == 1 and len(a) > 1:
                faces.append((a[i], a[j], b[0]))
            elif len(a) > 1:
                faces.append((a[i], a[j], b[j], b[i]))
    obj = mesh_part(name, verts, faces, material, smooth_faces, contour)
    place(obj, segment, centre, rot_)
    return obj


def tube(name, segment, points, radius, material, count=8, flat=1.0, contour=True):
    """A bar bent along points (rest design space), its ends capped; flat < 1 makes it a strap."""
    pts = [Vector(p) for p in points]
    verts, faces = [], []
    centre = sum(pts, Vector()) / len(pts)
    for k, p in enumerate(pts):
        t = (pts[min(k + 1, len(pts) - 1)] - pts[max(k - 1, 0)]).normalized()
        out = p - Vector((0, 0.0, centre.z))
        out = out - t * out.dot(t)
        out = out.normalized() if out.length > 1e-4 else t.orthogonal().normalized()
        side = t.cross(out)
        r = radius[k] if isinstance(radius, (list, tuple)) else radius
        for i in range(count):
            a = 2 * math.pi * i / count
            verts.append(p + side * (r * math.cos(a)) + out * (r * flat * math.sin(a)))
    for k in range(len(pts) - 1):
        for i in range(count):
            j = (i + 1) % count
            faces.append((k * count + i, k * count + j, (k + 1) * count + j, (k + 1) * count + i))
    faces += [tuple(range(count)), tuple((len(pts) - 1) * count + i for i in range(count))]
    obj = mesh_part(name, verts, faces, material, contour=contour)
    place(obj, segment, (0, 0, 0), (0, 0, 0))
    return obj


def splinter_mesh(name, material='glass', sides=5, belly=0.3, seed=1, blunt=0.0):
    """A splinter of unit length along z and about unit radius at its belly: a crystal's prism run out to a point."""
    rng = random.Random(seed)
    ring = [(math.cos(2 * math.pi * i / sides + 0.3), math.sin(2 * math.pi * i / sides + 0.3)) for i in range(sides)]
    ring = [(x * rng.uniform(0.85, 1.1), y * rng.uniform(0.85, 1.1)) for x, y in ring]
    verts = [(x * 0.55, y * 0.55, 0.0) for x, y in ring] + [(x, y, belly + rng.uniform(-0.05, 0.05)) for x, y in ring]
    verts += [(x * blunt, y * blunt, 1.0) for x, y in ring] if blunt else [(0, 0, 1.0)]
    faces = [tuple(range(sides))]
    for i in range(sides):
        j = (i + 1) % sides
        faces.append((i, j, sides + j, sides + i))
        faces.append((sides + i, sides + j, 2 * sides + j, 2 * sides + i) if blunt else (sides + i, sides + j, 2 * sides))
    if blunt:
        faces.append(tuple(2 * sides + i for i in range(sides)))
    return mesh_part(name, verts, faces, material, smooth_faces=False)


def along(a, b, width, depth=None):
    a, b = Vector(a), Vector(b)
    axis = b - a
    q = Vector((0, 0, 1)).rotation_difference(axis.normalized())
    return Matrix.Translation(a) @ q.to_matrix().to_4x4() @ Matrix.Diagonal((width, depth or width, axis.length, 1))


def shard(name, segment, a, b, width, depth=None, material='glass', **kw):
    """A splinter standing from a to b on a joint. Its shape is baked, so its rest transform stays rigid."""
    obj = splinter_mesh(name, material, seed=name_seed(name), **kw)
    M = along(a, b, width, depth)
    origin = Matrix.Translation(M.to_translation())
    obj.data.transform(origin.inverted() @ M)
    place(obj, segment, tuple(M.to_translation()), (0, 0, 0))
    return obj


def debris(count, size, material='glass'):
    for k in range(count):
        rng = random.Random(900 + k)
        obj = splinter_mesh('Debris %d' % k, material, sides=4, belly=rng.uniform(0.25, 0.5), seed=900 + k)
        r = size * rng.uniform(0.6, 1.25)
        obj.data.transform(Matrix.Diagonal((r * 0.33, r * 0.2, r, 1)))
        obj.parent = RIG.root
        DEBRIS.append(obj)


def live(name, make, faces, material, smooth_faces=True, contour=True, count=None):
    verts = [(0, 0, 0)] * count
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([(i * 1e-3, (i % 7) * 1e-3, (i % 3) * 1e-3) for i in range(len(verts))], [], faces)
    obj = bpy.data.objects.new(name, mesh)
    collection.objects.link(obj)
    finish(obj, material, contour=contour, smooth_faces=smooth_faces, seed=name_seed(name))
    obj.parent = RIG.root
    LIVE.append((obj, make))
    return obj


def grid_faces(rows, columns, closed=True, first=0):
    faces = []
    for k in range(rows - 1):
        for i in range(columns if closed else columns - 1):
            j = (i + 1) % columns
            faces.append((first + k * columns + i, first + k * columns + j, first + (k + 1) * columns + j,
                          first + (k + 1) * columns + i))
    return faces


# ---- The spill: a pool of quicksilver on the floor, its edge lobed, its skin rippled so the bands run in it ----
POOL_RINGS, POOL_SIDES = 9, 40


def pool(name='Pool', seed=5):
    rng = random.Random(seed)
    waves = [(n, rng.uniform(0.05, 0.13), rng.uniform(0, 6.28)) for n in (2, 3, 5, 7)]

    def make(pose, G):
        spill = getattr(pose, 'spill', None)
        verts = []
        if not spill:
            return [(0, 0, -5 - i * 1e-4) for i in range(POOL_RINGS * POOL_SIDES + 1)]
        (cx, cy), rx, ry = spill
        for k in range(POOL_RINGS):
            f = 1 - k / POOL_RINGS
            for i in range(POOL_SIDES):
                a = 2 * math.pi * i / POOL_SIDES
                edge = 1 + sum(w * math.sin(n * a + p) for n, w, p in waves)
                x, y = rx * f * edge * math.cos(a), ry * f * edge * math.sin(a)
                h = 0.016 * (1 - f ** 6) + 0.0035 * (1 - f) * math.sin(x * 23 + 2 * math.sin(y * 17))
                verts.append((cx + x, cy + y, 0.002 + h))
        verts.append((cx, cy, 0.018))
        turn = Matrix.Rotation(-math.radians(pose.degrees - 270), 3, 'Z')      # laid out on the screen's floor axes
        return [tuple(turn @ Vector(v)) for v in verts]
    faces = grid_faces(POOL_RINGS, POOL_SIDES)
    last = (POOL_RINGS - 1) * POOL_SIDES
    faces += [(last + i, last + (i + 1) % POOL_SIDES, POOL_RINGS * POOL_SIDES) for i in range(POOL_SIDES)]
    return live(name, make, faces, 'pool', count=POOL_RINGS * POOL_SIDES + 1)


def splash(count=11):
    """The crown a burst throws up: spikes of quicksilver leaning out of the pool (pose.splash: its radius and height)."""
    def ends(pose, G, k):
        crown = getattr(pose, 'splash', None)
        if not crown:
            return None
        rng = random.Random(300 + k)
        a = 2 * math.pi * (k + rng.uniform(-0.2, 0.2)) / count
        d = Vector((math.cos(a), math.sin(a), 0))
        low = d * crown[0]
        return low, low + d * crown[0] * 0.7 + Vector((0, 0, crown[1] * rng.uniform(0.6, 1.15)))
    for k in range(count):
        o = splinter_mesh('Splash %d' % k, 'mercury', sides=8, belly=0.12, seed=300 + k)
        for poly in o.data.polygons:
            poly.use_smooth = True
        o.parent = RIG.root
        STICKS.append((o, lambda pose, G, k=k: ends(pose, G, k), 0.045))


# ---- Cloth: a skirt hung from the hips, pushed out by the legs under it, trailing against the run, torn at its hem ----
def skirt(name, material, columns, rows, waist, length, flare, tear, joint='pelvis', open_front=0.0, seed=3, hem=None,
          lift=0.0):
    rng = random.Random(seed)
    tears = [rng.uniform(1 - tear, 1.0) if i % 2 else rng.uniform(1.0 - tear * 0.2, 1 + tear * 0.35) for i in range(columns)]
    ripple = [rng.uniform(-1, 1) for _ in range(columns)]

    def legs(G):
        out = []
        for s in ('L', 'R'):
            if 'thigh.' + s in G:
                out.append([G['thigh.' + s] @ RIG.joint['thigh.' + s], G['shin.' + s] @ RIG.joint['shin.' + s],
                            G['foot.' + s] @ RIG.joint['foot.' + s]])
        return out

    def make(pose, G):
        W = G[joint]
        top = W @ Vector((waist[0], waist[1], waist[2] + lift))
        back, sway, fall = getattr(pose, 'cloth', (0.0, 0.0, 0.0))     # trailing back, sideways, how far it hangs with the body
        R = W.to_3x3()
        hang = Vector((sway, back, -1)).normalized().lerp(R @ Vector((sway, back, -1)).normalized(), fall).normalized()
        ax = R @ Vector((1, 0, 0))
        ay = hang.cross(ax).normalized()
        ax = ay.cross(hang).normalized()
        if ay.dot(R @ Vector((0, 1, 0))) < 0:
            ay = -ay
        limbs = legs(G)
        fallen = [0.0] * columns
        verts = []
        for k in range(rows):
            t = k / (rows - 1)
            for i in range(columns):
                gap = open_front
                a = -math.pi / 2 + gap / 2 + (2 * math.pi - gap) * i / (columns - 1 if gap else columns)
                d = ax * math.cos(a) + ay * math.sin(a)
                reach = t * length * (lerp(1.0, tears[i], t ** 2))
                r = lerp(waist[3], waist[3] + flare, t ** 0.8) * (1 + 0.1 * ripple[i] * t)
                ry = waist[4] / waist[3]
                radius = r * math.sqrt(math.cos(a) ** 2 + (ry * math.sin(a)) ** 2)
                centre = top + hang * reach
                for limb in limbs:
                    for p, q in zip(limb, limb[1:]):
                        dz = (q - p).dot(hang)
                        if abs(dz) < 1e-5:
                            continue
                        u = (centre - p).dot(hang) / dz
                        if 0 <= u <= 1:
                            at = p.lerp(q, u) - centre
                            along_d = at.dot(d)
                            if 0 < along_d < 0.8 * length and along_d > 0.75 * at.length:
                                radius = max(radius, along_d + 0.05 * (1 - 0.3 * t))
                radius = max(radius, fallen[i] * 0.985)           # cloth hangs from what it lies on: no tucking under a knee
                fallen[i] = radius
                v = centre + d * radius
                v.z = max(v.z, 0.008 + 0.012 * (i % 2))
                verts.append(tuple(v))
        return verts
    obj = live(name, make, grid_faces(rows, columns, closed=not open_front), material, count=rows * columns)
    if hem:
        def hem_make(pose, G):
            v = make(pose, G)
            out = []
            for i in range(columns):
                lo, hi = Vector(v[(rows - 1) * columns + i]), Vector(v[(rows - 2) * columns + i])
                up = (hi - lo).normalized()
                c = Vector((sum(p[0] for p in v[-columns:]) / columns, sum(p[1] for p in v[-columns:]) / columns, lo.z))
                o = (lo - c).normalized() * 0.006
                out += [tuple(lo + o), tuple(lo + up * hem + o * 1.4)]
            return out
        faces = [(2 * i, 2 * ((i + 1) % columns), 2 * ((i + 1) % columns) + 1, 2 * i + 1)
                 for i in range(columns - 1 if open_front else columns)]
        live(name + ' hem', hem_make, faces, 'silver', contour=False, count=2 * columns)
    return obj


def streamer(name, material, joint, root, length, width, droop=0.4, seed=0, rows=7):
    """A torn strip flying from a joint, against the run and down, waving."""
    rng = random.Random(seed + 40)
    phase = rng.uniform(0, 6)

    def make(pose, G):
        fly = getattr(pose, 'fly', 0.6)
        start = G[joint] @ Vector(root)
        wave = getattr(pose, 'wave', 0.0) + phase
        verts = []
        at = Vector(start)
        for k in range(rows):
            t = k / (rows - 1)
            way = Vector((0.25 * math.sin(wave + 4 * t), 1.0 * fly, -droop * (1.6 - fly) - 0.5 * t * (1 - fly)
                          + 0.35 * math.sin(wave + 5 * t + 1))).normalized()
            if k:
                at = at + way * (length / (rows - 1))
            if at.z < 0.02:
                at.z = 0.02
            w = width * (1 - 0.35 * t) * (0.35 if k == rows - 1 else 1)
            side = Vector((1, 0, 0.5 * math.sin(wave + 3 * t)))
            for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                verts.append(tuple(at + side * (w * x) + way.cross(side).normalized() * (0.006 * y)))
        return verts
    faces = grid_faces(rows, 4) + [(0, 1, 2, 3), tuple((rows - 1) * 4 + i for i in (3, 2, 1, 0))]
    return live(name, make, faces, material, count=rows * 4)


# ---------------------------------------------------------------------------------------------------------------------
# The Faceless Clerk (runner)
# ---------------------------------------------------------------------------------------------------------------------
def build_clerk():
    humanoid(RUNNER_JOINTS)
    # The torso of the robe, a rounded yoke over the shoulders, a silver chain of office.
    turned('Robe body', 'spine', (0, 0.0, 0.52), [(0.0, 0.0), (0.082, 0.0), (0.078, 0.05), (0.088, 0.13), (0.108, 0.2),
                                                  (0.1, 0.25), (0.05, 0.285), (0.0, 0.29)], 'robe', count=14, squash=0.82)
    tube('Sash', 'pelvis', [(0.088 * math.cos(a), 0.01 + 0.075 * math.sin(a), 0.545) for a in
                            [2 * math.pi * k / 16 for k in range(17)]], 0.014, 'silver')
    tube('Chain', 'spine', [(-0.085, -0.045, 0.765), (-0.055, -0.088, 0.7), (0.0, -0.1, 0.66), (0.055, -0.088, 0.7),
                            (0.085, -0.045, 0.765)], 0.011, 'silver')
    blob('Seal', 'spine', (0, -0.105, 0.648), (0.024, 0.012, 0.026), (0, 0, 0), 'eye', 2, contour=True)
    # The ledger on its back, strapped, its seal lit.
    slab('Ledger', 'spine', (0.0, 0.112, 0.67), (0.072, 0.028, 0.09), (-6, 8, 0), 'staves', bevel=0.3, seed=51)
    slab('Pages', 'spine', (0.0, 0.112, 0.67), (0.077, 0.016, 0.08), (-6, 8, 0), 'silver', bevel=0.2, seed=52)
    blob('Ledger seal', 'spine', (0.0, 0.145, 0.672), (0.026, 0.01, 0.028), (-6, 8, 0), 'eye', 2)
    # The cowl, its dark mouth, and the mask standing out of it: blank silver, one violet tear.
    turned('Cowl', 'head', (0, -0.115, 0.765), [(0.0, -0.02), (0.075, -0.015), (0.096, 0.035), (0.092, 0.09), (0.062, 0.135),
                                                (0.022, 0.165), (0.0, 0.172)], 'robe', (-14, 0, 0), 14, 1.0)
    blob('Cowl light', 'head', (0, -0.178, 0.828), (0.082, 0.042, 0.096), (-6, 0, 0), 'lava', 2)
    blob('Mask', 'head', (0, -0.2, 0.824), (0.073, 0.042, 0.091), (-6, 0, 0), 'mask', 3, contour=True)
    slab('Mask brow', 'head', (0, -0.238, 0.85), (0.044, 0.006, 0.006), (0, 0, 0), 'iron', bevel=0.3, contour=False)
    blob('Tear', 'head', (0.024, -0.236, 0.808), (0.017, 0.012, 0.036), (0, 0, 0), 'eye', 2)
    for side, s in ((1, 'L'), (-1, 'R')):
        # Wide sleeves off thin silver wrists, three glass nibs a hand.
        blob('Shoulder ' + s, 'upper_arm.' + s, (0.105 * side, -0.045, 0.755), (0.05, 0.052, 0.045), (0, 0, 0), 'robe', 2,
             contour=True)
        sleeve('Sleeve ' + s, 'upper_arm.' + s, RUNNER_JOINTS['shoulder'], RUNNER_JOINTS['elbow'], side, 0.036, 0.046)
        sleeve('Cuff ' + s, 'forearm.' + s, RUNNER_JOINTS['elbow'], (0.147, 0.115, 0.51), side, 0.04, 0.064)
        blob('Hand ' + s, 'fist.' + s, (0.146 * side, 0.12, 0.5), (0.024, 0.024, 0.026), (0, 0, 0), 'silver', 2, contour=True)
        for k, (dx, dy) in enumerate(((-0.022, 0.0), (0.003, 0.02), (0.026, 0.0))):
            shard('Nib %s %d' % (s, k), 'fist.' + s, ((0.146 + dx * 0.6) * side, 0.12 + dy * 0.5, 0.49),
                  ((0.146 + dx * 1.7) * side, 0.15 + dy, 0.385), 0.0135)
        tube('Thigh ' + s, 'thigh.' + s, [mirror(RUNNER_JOINTS['hip'], side), mirror(RUNNER_JOINTS['knee'], side)],
             [0.045, 0.03], 'lining')
        blob('Knee ' + s, 'shin.' + s, mirror((0.08, -0.08, 0.3), side), (0.03, 0.03, 0.034), (0, 0, 0), 'silver', 2,
             contour=True)
        tube('Shin ' + s, 'shin.' + s, [mirror(RUNNER_JOINTS['knee'], side), mirror((0.08, 0.0, 0.2), side),
                                        mirror(RUNNER_JOINTS['ankle'], side)], [0.026, 0.028, 0.02], 'iron')
        shard('Foot ' + s, 'foot.' + s, mirror((0.08, 0.075, 0.15), side), mirror((0.08, -0.095, 0.004), side), 0.034, 0.04,
              material='silver', belly=0.55)
    skirt('Robe skirt', 'robe', 18, 6, (0, 0.012, 0.55, 0.084, 0.074), 0.33, 0.075, 0.42, open_front=1.9)
    streamer('Tatter L', 'robe', 'spine', (0.07, 0.07, 0.72), 0.24, 0.036, seed=1)
    streamer('Tatter R', 'robe', 'spine', (-0.07, 0.07, 0.7), 0.2, 0.032, seed=2)
    streamer('Tatter hip', 'lining', 'pelvis', (0.0, 0.08, 0.52), 0.26, 0.04, seed=3)
    pool()


def sleeve(name, segment, a, b, side, r0, r1):
    a, b = mirror(a, side), mirror(b, side)
    axis = (b - a).normalized()
    verts, count = [], 9
    u = axis.orthogonal().normalized()
    v = axis.cross(u)
    for t, r in ((-0.1, r0 * 0.7), (0.15, r0), (0.7, lerp(r0, r1, 0.7)), (1.05, r1), (1.0, r1 * 0.55)):
        c = a.lerp(b, t)
        for i in range(count):
            q = 2 * math.pi * i / count
            verts.append(c + u * (r * math.cos(q)) + v * (r * math.sin(q)))
    faces = grid_faces(5, count) + [tuple(range(count)), tuple(4 * count + i for i in range(count))]
    obj = mesh_part(name, verts, faces, 'robe')
    place(obj, segment, (0, 0, 0), (0, 0, 0))


def clerk_poses():
    poses = runner_poses()
    poses['windup'] = runner_windup()
    for side, s in ((1, 'L'), (-1, 'R')):               # the sleeves are longer than the shard arms were: thrown closer
        poses['strike'].rot['upper_arm.' + s] = swing(74) @ spread(side, 10)
    dress = {'idle': (0.12, 0, 0.0, 0.5), 'step-a': (0.55, 0.05, 1.0, 0.9), 'pass-a': (0.4, 0, 2.6, 1.0),
             'step-b': (0.55, -0.05, 4.1, 0.9), 'pass-b': (0.4, 0, 5.6, 1.0), 'strike': (0.75, 0, 1.6, 1.0),
             'windup': (-0.05, 0, 3.2, 0.25)}
    for name, (back, sway, wave, fly) in dress.items():
        poses[name].cloth, poses[name].wave, poses[name].fly = (back, sway, 0.0), wave, fly
    for k in range(5):
        p = runner_dying(k + 1)
        p.cloth = [(0.1, 0, 0.2), (0.35, 0, 0.4), (0.3, 0, 0.75), (0.1, 0, 1.0), (0.1, 0, 1.0)][k]
        p.wave, p.fly = 1.3 * k, [0.4, 0.9, 1.0, 0.5, 0.3][k]
        if not p.feet:
            on_floor(p, 0)
        if k >= 3:
            p.pile = None
            grow = [0.7, 1.0][k - 3]
            p.spills = {'front': ((-0.42, -0.34), 0.2 * grow, 0.15 * grow), 'rear': ((-0.4, 0.42), 0.2 * grow, 0.15 * grow)}
        poses['dying-%d' % k] = p
    # The remains of the older effect: the robe sunk empty on the spot, the mask on top of it.
    for name, light in (('death-collapse', 0.8), ('death-cool', 0.12)):
        p = runner_stance(0.36, 62)
        p.feet = {}
        p.add('head', rot(x=-20, z=20))
        for side, s in ((1, 'L'), (-1, 'R')):
            p.add('thigh.' + s, swing(80) @ spread(side, 30))
            p.add('shin.' + s, swing(-130))
            p.add('upper_arm.' + s, swing(30) @ spread(side, 50))
        p.cloth, p.wave, p.fly, p.lava = (0.1, 0, 0.0), 2.0, 0.1, light
        p.spill = ((-0.05, -0.06), 0.24, 0.17)
        poses[name] = p
    return poses


# ---------------------------------------------------------------------------------------------------------------------
# The alchemist's construct (grunt)
# ---------------------------------------------------------------------------------------------------------------------
def cage(segment, centre, rx, ry, rz, count, low, high, radius, material='iron', start=0.0):
    """Hoops of iron over a round belly, from a low ring to a high one."""
    cx, cy, cz = centre
    for k in range(count):
        a = 2 * math.pi * (k + start) / count
        points = []
        for j in range(9):
            e = lerp(low, high, j / 8)
            points.append((cx + rx * math.cos(e) * math.cos(a), cy + ry * math.cos(e) * math.sin(a), cz + rz * math.sin(e)))
        tube('Hoop %d' % k, segment, points, radius, material, count=6, flat=0.8)


def fist(name, segment, centre, size, side, seed, spikes=3):
    """A lump of raw glass: a cut boulder, the violet in its heart, splinters standing off its knuckles."""
    rock(name, segment, centre, size, (0, 0, 12 * side), seed, 'glass', boxy=3.0, count=13, merge=17.0, bevel=0.12)
    for k in range(spikes):
        f = (k + 0.5) / spikes * 2 - 1
        a = Vector(centre) + Vector((f * size[0] * 0.6, -size[1] * 0.55, size[2] * 0.25))
        b = a + Vector((f * size[0] * 0.55, -size[1] * 0.62, size[2] * (0.25 - 0.3 * abs(f))))
        shard('%s spike %d' % (name, k), segment, a, b, size[0] * 0.3)


def build_construct():
    humanoid(GRUNT_JOINTS)
    belly = (0, -0.015, 0.545)
    flask = turned('Flask', 'spine', belly, [(0.0, -0.2), (0.09, -0.188), (0.165, -0.14), (0.207, -0.06), (0.212, 0.01),
                                             (0.185, 0.09), (0.12, 0.145), (0.07, 0.175), (0.065, 0.235), (0.0, 0.235)],
                   'flask', count=24, squash=0.94)
    BURSTS.add(flask.name)
    cage('spine', belly, 0.226, 0.215, 0.208, 6, -1.2, 1.0, 0.0165, start=0.0)
    band('Girdle', 'spine', (0, belly[1], belly[2] - 0.105), 0.205, 0.017, 'iron', 24)
    for k in range(6):
        a = 2 * math.pi * k / 6
        blob('Girdle stud %d' % k, 'spine', (0.207 * math.cos(a), belly[1] + 0.207 * math.sin(a), belly[2] - 0.105),
             (0.018, 0.018, 0.018), (0, 0, 0), 'rivet', 1, contour=True)
    band('Neck ring', 'spine', (0, -0.015, 0.712), 0.1, 0.018, 'iron')
    # The hips: an iron cup, a silver boss.
    turned('Hips', 'pelvis', (0, 0.01, 0.29), [(0.0, 0.0), (0.09, 0.0), (0.145, 0.05), (0.135, 0.095), (0.0, 0.1)], 'iron',
           count=12, squash=0.85)
    # The yoke that carries the arms, round the back of the flask.
    tube('Yoke', 'spine', [(-0.28, 0.03, 0.69), (-0.19, 0.12, 0.72), (0, 0.165, 0.735), (0.19, 0.12, 0.72), (0.28, 0.03, 0.69)],
         0.04, 'iron', count=8)
    turned('Pump', 'spine', (0, 0.2, 0.5), [(0.0, 0.0), (0.055, 0.0), (0.062, 0.02), (0.062, 0.15), (0.05, 0.18), (0.0, 0.2)],
           'silver', count=12)
    blob('Pump light', 'spine', (0, 0.262, 0.585), (0.02, 0.012, 0.045), (0, 0, 0), 'eye', 2)
    # The stopper for a head: a silver cap with one violet slit and a glass finial.
    turned('Stopper', 'head', (0, -0.045, 0.725), [(0.0, 0.0), (0.082, 0.0), (0.094, 0.018), (0.09, 0.075), (0.074, 0.108),
                                                   (0.03, 0.125), (0.0, 0.127)], 'silver', (6, 0, 0), 10, smooth_faces=False)
    slab('Slit frame', 'head', (0, -0.132, 0.775), (0.062, 0.014, 0.022), (6, 0, 0), 'iron', bevel=0.3, bend=0.02)
    slab('Slit', 'head', (0, -0.146, 0.776), (0.05, 0.006, 0.0095), (6, 0, 0), 'eye', bevel=0.3, contour=False, bend=0.014)
    shard('Finial', 'head', (0, -0.04, 0.835), (0, -0.02, 0.89), 0.028)
    for side, s in ((1, 'L'), (-1, 'R')):
        turned('Pauldron ' + s, 'upper_arm.' + s, (0.305 * side, 0.01, 0.665), [(0.0, 0.0), (0.138, 0.0), (0.146, 0.026), (0.118, 0.085),
               (0.062, 0.122), (0.0, 0.128)], 'silver', (0, -16 * side, 24), 8, smooth_faces=False)
        for k, f in enumerate((-0.06, 0.03)):
            shard('Pauldron glass %s %d' % (s, k), 'upper_arm.' + s, (0.335 * side, f, 0.755), ((0.4 + 0.02 * k) * side, 1.7 * f, 0.845 + 0.03 * k), 0.032)
        blob('Ball ' + s, 'upper_arm.' + s, (0.3 * side, 0.01, 0.665), (0.09, 0.09, 0.08), (0, 0, 0), 'iron', 2, contour=True)
        tube('Arm ' + s, 'upper_arm.' + s, [(0.31 * side, 0.01, 0.66), (0.38 * side, 0.0, 0.5)], [0.052, 0.045], 'iron')
        blob('Elbow light ' + s, 'upper_arm.' + s, (0.383 * side, 0.0, 0.495), (0.062, 0.062, 0.03), (0, 0, 0), 'lava', 2)
        turned('Cuff ' + s, 'forearm.' + s, (0.402 * side, -0.01, 0.355),
               [(0.0, 0.0), (0.098, 0.0), (0.104, 0.022), (0.082, 0.07), (0.066, 0.125), (0.0, 0.13)], 'silver',
               (0, 8 * side, 0), 10, smooth_faces=False)
        fist('Fist ' + s, 'fist.' + s, (0.42 * side, -0.045, 0.25), (0.138, 0.128, 0.126), side, 116 + side)
        tube('Thigh ' + s, 'thigh.' + s, [(0.115 * side, 0.02, 0.32), (0.13 * side, -0.01, 0.18)], [0.078, 0.064], 'iron')
        blob('Knee ' + s, 'shin.' + s, (0.13 * side, -0.035, 0.185), (0.062, 0.052, 0.055), (0, 0, 0), 'silver', 2, contour=True)
        tube('Shin ' + s, 'shin.' + s, [(0.13 * side, 0.0, 0.18), (0.135 * side, 0.0, 0.07)], [0.058, 0.074], 'iron')
        rock('Foot ' + s, 'foot.' + s, (0.137 * side, -0.04, 0.042), (0.102, 0.124, 0.048), (0, 0, -8 * side), 124 + side,
             'silver', boxy=3.8, count=14)
    debris(9, 0.13)
    pool()
    splash()


def grunt_windup(g, lean=1.0):
    """The striking arm hauled up behind the head, the body turned away over the far leg."""
    p = stance(g, 0.02)
    p.feet['L'] = (Vector((g.foot_x, -g.stride * 0.9, g.ankle_z)), rot(z=g.toe_out))
    p.feet['R'] = (Vector((-g.foot_x, g.stride * 0.7, g.ankle_z)), rot(z=-g.toe_out))
    p.add('spine', rot(x=-7 * lean, y=-7, z=16))
    p.add('head', rot(z=-14, x=6))
    p.add('upper_arm.L', swing(126) @ spread(1, 10))
    p.add('forearm.L', swing(34))
    p.add('upper_arm.R', swing(18) @ spread(-1, 6))
    p.add('forearm.R', swing(24))
    return p


def smash(g):
    """The near fist swung out and down at the target, wide of the body so the blow reads from either side."""
    both = {}
    for facing, (forward, out) in (('front', (40, 58)), ('rear', (74, 4))):
        p = grunt_strike(g)
        p.rot['upper_arm.L'] = swing(forward) @ spread(1, out)
        p.rot['forearm.L'] = swing(14)
        p.rot['upper_arm.R'] = swing(-24) @ spread(-1, 10)
        both[facing] = p
    return both


def crumble(g, count, times, reach, spill, lights):
    """A construct's own death: struck and flaring, then its flask bursts and every part flies, falls and lies flat."""
    out = {}
    for k in range(count):
        p = stance(g, 0.0)
        p.lava = lights[k]
        if times[k] is None:
            p.add('spine', rot(x=-9, y=4))
            p.add('head', rot(x=-16))
            for side, s in ((1, 'L'), (-1, 'R')):
                p.add('upper_arm.' + s, spread(side, 7) @ swing(-10))
        else:
            p.burst = (times[k], reach)
            p.splash = (0.12 + 0.55 * times[k], 0.42 - 1.0 * times[k]) if times[k] < 0.3 else None
            p.spill = ((0.0, 0.06), *[c * smooth(0.0, 0.5, times[k]) for c in spill]) if times[k] > 0.05 else None
        out['dying-%d' % k] = p
    for name, light in (('death-collapse', 0.8), ('death-cool', 0.0)):
        p = stance(g, 0.0)
        p.burst, p.lava = (0.9, tuple(c * 0.84 for c in reach)), light
        p.spill = ((0.0, 0.04), spill[0] * 0.86, spill[1] * 0.86)
        out[name] = p
    return out


def slosh(poses, amount=0.35):
    for name, tilt in (('step-a', amount), ('pass-a', amount * 0.4), ('step-b', -amount), ('pass-b', -amount * 0.4),
                       ('strike', amount), ('windup', -amount), ('dying-0', 0.6)):
        for p in poses[name].values() if isinstance(poses.get(name), dict) else [poses[name]] if name in poses else []:
            p.tilt = tilt


def construct_poses():
    g = Gait(0.135, 0.075, 0.07, 0.06, 0.018, 0.02, 15, 4, 6)
    poses = golem_poses(g, smash)
    poses['windup'] = grunt_windup(g)
    poses.update(crumble(g, 6, [None, 0.1, 0.2, 0.32, 0.5, 0.9], (0.5, 0.3), (0.42, 0.36), [1.5, 1.6, 1.2, 0.9, 0.6, 0.15]))
    slosh(poses)
    return poses


# ---------------------------------------------------------------------------------------------------------------------
# The walking vat (tank)
# ---------------------------------------------------------------------------------------------------------------------
def build_vat():
    humanoid(TANK_JOINTS)
    y0 = 0.02
    # Iron staves, one facet each, bulging as a barrel does; its mouth open, a lit pool brimming in it.
    profile = [(0.0, 0.0), (0.225, 0.0), (0.262, 0.08), (0.29, 0.2), (0.297, 0.32), (0.285, 0.42), (0.285, 0.452),
               (0.248, 0.452), (0.244, 0.4), (0.0, 0.395)]
    turned('Vat', 'spine', (0, y0, 0.33), profile, 'staves', count=16, smooth_faces=False)
    skin = turned('Brim', 'spine', (0, y0, 0.33), [(0.25, 0.418), (0.2, 0.436), (0.1, 0.43), (0.05, 0.44), (0.0, 0.442)], 'pool',
                  count=24, contour=False)
    skin.name = 'Brim'
    blob('Brim light', 'spine', (0.05, y0 + 0.03, 0.768), (0.1, 0.075, 0.016), (0, 0, 20), 'lava', 3)
    for k, (z, r, h, m) in enumerate(((0.375, 0.262, 0.022, 'iron'), (0.545, 0.302, 0.024, 'silver'), (0.735, 0.297, 0.03, 'iron'))):
        band('Hoop %d' % k, 'spine', (0, y0, z), r, h, m, 24)
        for j in range(8):
            a = 2 * math.pi * (j + 0.5) / 8
            blob('Hoop stud %d %d' % (k, j), 'spine', (r * 1.005 * math.cos(a), y0 + r * 1.005 * math.sin(a), z),
                 (0.015, 0.015, 0.015), (0, 0, 0), 'rivet', 1)
    # Rime over the lip: snow heaped on the ring, icicles hanging off it, the longest at the shoulders and the back.
    rng = random.Random(77)
    snow_ring('Snow', 'spine', (0, y0, 0.785), 0.284, 21)
    lumps = 13
    for k in range(lumps):
        a = 2 * math.pi * k / lumps + rng.uniform(-0.1, 0.1)
        front = -math.sin(a) > 0.75
        if not front or k % 2:
            d = Vector((math.cos(a), math.sin(a), 0))
            top = Vector((0, y0, 0.765)) + d * 0.312
            shard('Icicle %d' % k, 'spine', top, top + d * 0.012 - Vector((0, 0, rng.uniform(0.08, 0.13) * (0.6 if front else 1.15))),
                  0.021, material='rime', belly=0.12)
    for k, (a, h) in enumerate(((62, 0.075), (84, 0.11), (103, 0.085), (128, 0.055))):
        a = math.radians(a)
        d = Vector((math.cos(a), math.sin(a), 0))
        at = Vector((0, y0, 0.78)) + d * 0.285
        shard('Rim glass %d' % k, 'spine', at, at + d * 0.05 + Vector((0, 0, h)), 0.036)
    # Its face, on the front staves: a hatch, two violet ports, a tap for a jaw with a drop on it.
    slab('Hatch', 'head', (0, -0.268, 0.63), (0.125, 0.024, 0.068), (7, 0, 0), 'iron', bevel=0.35, seed=71, bend=0.035)
    rivets('head', (0, -0.268, 0.63), 0.125, 0.068, euler((7, 0, 0)), 0.024, 4, 2, inset=0.02, size=0.011, bend=0.035)
    for side, s in ((1, 'L'), (-1, 'R')):
        blob('Port ring ' + s, 'head', (0.052 * side, -0.292, 0.637), (0.044, 0.014, 0.044), (7, 0, -10 * side), 'silver', 2,
             contour=True)
        blob('Port ' + s, 'head', (0.052 * side, -0.303, 0.638), (0.032, 0.011, 0.032), (7, 0, -10 * side), 'eye', 2)
        slab('Port lid ' + s, 'head', (0.056 * side, -0.306, 0.667), (0.046, 0.012, 0.011), (7, 22 * side, -10 * side), 'iron',
             bevel=0.3, seed=73)
    tube('Tap', 'spine', [(0, -0.27, 0.475), (0, -0.345, 0.48), (0, -0.362, 0.44)], [0.026, 0.024, 0.02], 'silver')
    slab('Tap key', 'spine', (0, -0.335, 0.515), (0.04, 0.01, 0.01), (0, 0, 0), 'silver', bevel=0.3)
    blob('Tap drop', 'spine', (0, -0.363, 0.41), (0.018, 0.018, 0.028), (0, 0, 0), 'mercury', 2, contour=True)
    # Its back: a riser pipe between two flanges, a lit gauge.
    tube('Riser', 'spine', [(-0.1, 0.3, 0.42), (-0.1, 0.365, 0.45), (-0.1, 0.365, 0.64), (-0.1, 0.3, 0.68)], 0.032, 'iron')
    turned('Gauge', 'spine', (0.09, 0.315, 0.6), [(0.0, -0.02), (0.062, -0.02), (0.066, 0.0), (0.05, 0.016), (0.0, 0.016)], 'silver',
           (-94, 0, 0), 14)
    blob('Gauge light', 'spine', (0.09, 0.334, 0.602), (0.042, 0.012, 0.042), (0, 0, 0), 'eye', 2)
    turned('Hips', 'pelvis', (0, 0.03, 0.255), [(0.0, 0.0), (0.16, 0.0), (0.215, 0.05), (0.2, 0.1), (0.0, 0.1)], 'iron', count=14,
           squash=0.8)
    for side, s in ((1, 'L'), (-1, 'R')):
        blob('Ball ' + s, 'upper_arm.' + s, (0.335 * side, 0.02, 0.685), (0.108, 0.108, 0.1), (0, 0, 0), 'iron', 2, contour=True)
        dome('Pauldron ' + s, 'upper_arm.' + s, (0.35 * side, 0.015, 0.7), (0.128, 0.128, 0.09), (0, -20 * side, 0), 'silver')
        blob('Snow ' + s, 'upper_arm.' + s, (0.35 * side, 0.03, 0.782), (0.085, 0.08, 0.028), (0, -16 * side, 0), 'rime', 2,
             contour=True)
        tube('Arm ' + s, 'upper_arm.' + s, [(0.36 * side, 0.02, 0.67), (0.43 * side, -0.01, 0.52)], [0.075, 0.07], 'staves')
        band('Arm hoop ' + s, 'upper_arm.' + s, (0.4 * side, 0.005, 0.585), 0.088, 0.018, 'iron')
        blob('Elbow light ' + s, 'upper_arm.' + s, (0.432 * side, -0.01, 0.525), (0.078, 0.078, 0.032), (0, 0, 0), 'lava', 2)
        turned('Forearm ' + s, 'forearm.' + s, (0.455 * side, -0.045, 0.32),
               [(0.0, 0.0), (0.12, 0.0), (0.125, 0.04), (0.105, 0.12), (0.088, 0.18), (0.0, 0.19)], 'staves', (6, 6 * side, 0), 10,
               smooth_faces=False)
        band('Cuff ' + s, 'forearm.' + s, (0.456 * side, -0.046, 0.35), 0.13, 0.022, 'iron')
        # A block of ice in an iron strap.
        rock('Fist ' + s, 'fist.' + s, (0.475 * side, -0.085, 0.21), (0.142, 0.132, 0.125), (0, 0, 10 * side), 340 + side, 'rime',
             boxy=3.8, count=14, merge=16.0, bevel=0.14)
        band('Strap ' + s, 'fist.' + s, (0.475 * side, -0.085, 0.225), 0.146, 0.021, 'iron', 12)
        blob('Strap light ' + s, 'fist.' + s, (0.462 * side, -0.23, 0.225), (0.024, 0.012, 0.024), (0, 0, 0), 'eye', 2)
        tube('Leg ' + s, 'thigh.' + s, [(0.17 * side, 0.03, 0.32), (0.21 * side, -0.02, 0.19)], [0.1, 0.085], 'iron')
        tube('Shin ' + s, 'shin.' + s, [(0.21 * side, -0.02, 0.2), (0.22 * side, 0.0, 0.08)], [0.085, 0.1], 'staves')
        band('Boot hoop ' + s, 'shin.' + s, (0.216 * side, -0.01, 0.115), 0.106, 0.016, 'silver')
        rock('Foot ' + s, 'foot.' + s, (0.22 * side, -0.045, 0.045), (0.12, 0.138, 0.048), (0, 0, -6 * side), 348 + side, 'iron',
             boxy=3.8, count=14)
        blob('Foot rime ' + s, 'foot.' + s, (0.225 * side, -0.12, 0.05), (0.08, 0.055, 0.034), (0, 0, 0), 'rime', 2, contour=True)
    pool()


def snow_ring(name, segment, centre, radius, seed, columns=44, sides=10):
    """Snow lying along the vat's lip: one drift, thick and thin, sagging over the outside."""
    rng = random.Random(seed)
    waves = [(n, rng.uniform(0.12, 0.3), rng.uniform(0, 6.28)) for n in (3, 5, 8, 13)]
    verts = []
    for i in range(columns):
        a = 2 * math.pi * i / columns
        f = 1 + sum(w * math.sin(n * a + p) for n, w, p in waves)
        f = max(0.45, f) * (0.72 if -math.sin(a) > 0.7 else 1.0)
        for j in range(sides):
            q = 2 * math.pi * j / sides
            out, up = math.cos(q), math.sin(q)
            r = radius + 0.012 + 0.04 * out * (0.8 + 0.2 * f)
            z = up * 0.034 * f - (0.03 * f if out > 0.2 and up < 0.1 else 0)
            verts.append((r * math.cos(a), r * math.sin(a), z))
    faces = [(i * sides + j, ((i + 1) % columns) * sides + j, ((i + 1) % columns) * sides + (j + 1) % sides, i * sides + (j + 1) % sides)
             for i in range(columns) for j in range(sides)]
    obj = mesh_part(name, verts, faces, 'rime')
    place(obj, segment, centre, (0, 0, 0))


def vat_poses():
    poses = tank_poses()
    g = Gait(0.2, 0.085, 0.06, 0.045, 0.03, 0.045, 12, 6, 7, toe_out=10)
    poses['windup'] = {'front': tank_windup(g, 'front'), 'rear': tank_windup(g, 'rear')}
    for k in range(5):
        p = tank_dying(k + 1, g)
        p.pile = None
        if not p.feet:
            on_floor(p, 0)
        poses['dying-%d' % k] = p
        if k >= 2:
            grow = [0.35, 0.85, 1.0][k - 2]
            front, rear = (-0.62, -0.62), (-0.72, 0.86)
            p.spills = {'front': (front, 0.42 * grow, 0.42 * grow), 'rear': (rear, 0.4 * grow, 0.36 * grow)}
    for name, light in (('death-collapse', 0.85), ('death-cool', 0.1)):
        p = stance(g, 0.24)
        p.feet['L'] = (Vector((0.26, -0.06, 0.085)), rot(z=30))
        p.feet['R'] = (Vector((-0.26, -0.02, 0.085)), rot(z=-30))
        p.add('spine', rot(x=13, y=6))
        for side, s in ((1, 'L'), (-1, 'R')):
            p.add('upper_arm.' + s, spread(side, -10) @ swing(22))
            p.add('forearm.' + s, spread(side, 4) @ swing(30))
        p.lava = light
        p.offset += Vector((0, 0.05, 0))
        p.spill = ((-0.04, 0.1), 0.42, 0.26)
        poses[name] = p
    return poses


# ---------------------------------------------------------------------------------------------------------------------
# The Mirror-Crowned (captain)
# ---------------------------------------------------------------------------------------------------------------------
CAPTAIN_JOINTS = dict(pelvis=(0, 0.02, 0.44), waist=(0, 0.02, 0.5), neck=(0, -0.02, 0.8), shoulder=(0.23, 0.02, 0.76),
                      elbow=(0.4, 0.02, 0.6), wrist=(0.47, -0.03, 0.43), hip=(0.1, 0.02, 0.41), knee=(0.12, -0.02, 0.24),
                      ankle=(0.13, 0.0, 0.08))


def build_mirror_crowned():
    humanoid(CAPTAIN_JOINTS)
    turned('Breast', 'spine', (0, 0.0, 0.47), [(0.0, 0.0), (0.11, 0.0), (0.115, 0.05), (0.15, 0.13), (0.185, 0.23), (0.175, 0.3),
                                               (0.1, 0.345), (0.0, 0.35)], 'silver', count=12, squash=0.76, smooth_faces=False)
    # The flask it was made from, small now, in an iron ring at its breast.
    turned('Heart ring', 'spine', (0, -0.128, 0.665), [(0.0, -0.02), (0.088, -0.02), (0.094, 0.0), (0.074, 0.02), (0.0, 0.02)],
           'iron', (82, 0, 0), 16)
    flask = blob('Flask', 'spine', (0, -0.142, 0.665), (0.066, 0.045, 0.066), (0, 0, 0), 'flask', 3)
    BURSTS.add(flask.name)
    tube('Gorget', 'spine', [(0.125 * math.cos(a), 0.0 + 0.1 * math.sin(a), 0.795 + 0.016 * math.sin(a)) for a in
                             [2 * math.pi * k / 18 for k in range(19)]], 0.026, 'iron')
    tube('Belt', 'pelvis', [(0.13 * math.cos(a), 0.01 + 0.1 * math.sin(a), 0.495) for a in
                            [2 * math.pi * k / 18 for k in range(19)]], 0.024, 'iron')
    blob('Buckle', 'pelvis', (0, -0.112, 0.495), (0.03, 0.014, 0.026), (0, 0, 0), 'eye', 2, contour=True)
    # The blank mirror face in a silver hood, and the crown: a fan of mirror shards standing behind it.
    turned('Hood', 'head', (0, -0.02, 0.795), [(0.0, 0.0), (0.07, 0.0), (0.086, 0.05), (0.08, 0.11), (0.05, 0.15), (0.0, 0.165)],
           'iron', (4, 0, 0), 12)
    blob('Face', 'head', (0, -0.074, 0.87), (0.07, 0.044, 0.088), (4, 0, 0), 'silver', 3, contour=True)
    slab('Gaze', 'head', (0, -0.118, 0.882), (0.05, 0.006, 0.0095), (4, 0, 0), 'eye', bevel=0.3, contour=False, bend=0.012)
    for k, (a, length, width) in enumerate(((0, 0.215, 0.046), (28, 0.19, 0.042), (-28, 0.19, 0.042), (55, 0.165, 0.037),
                                            (-55, 0.165, 0.037), (82, 0.135, 0.032), (-82, 0.135, 0.032))):
        q = math.radians(a)
        d = Vector((math.sin(q), 0.1, math.cos(q)))
        base = Vector((0, 0.03, 0.875)) + d * 0.07
        crown_shard('Crown %d' % k, 'head', base, d, length, width)
    for k in range(7):
        a = math.radians(-90 + 30 * k)
        blob('Crown stud %d' % k, 'head', (0.078 * math.sin(a), 0.018, 0.875 + 0.078 * math.cos(a)), (0.017, 0.017, 0.017),
             (0, 0, 0), 'rivet', 1, contour=True)
    slab('Spine plate', 'spine', (0, 0.135, 0.66), (0.075, 0.016, 0.12), (-6, 0, 0), 'iron', bevel=0.3, seed=91)
    slab('Spine light', 'spine', (0, 0.154, 0.665), (0.014, 0.006, 0.085), (-6, 0, 0), 'eye', bevel=0.3, contour=False)
    for side, s in ((1, 'L'), (-1, 'R')):
        dome('Pauldron ' + s, 'upper_arm.' + s, (0.265 * side, 0.015, 0.755), (0.13, 0.12, 0.09), (0, -14 * side, 0), 'silver')
        band('Pauldron rim ' + s, 'upper_arm.' + s, (0.265 * side, 0.015, 0.757), 0.124, 0.013, 'iron')
        for k in range(3):
            f = (k - 1) * 0.055
            shard('Pauldron shard %s %d' % (s, k), 'upper_arm.' + s, (0.3 * side, 0.02 + f, 0.8),
                  ((0.375 + 0.02 * (k == 1)) * side, 0.03 + 1.6 * f, 0.885 + 0.03 * (k == 1)), 0.024)
        blob('Ball ' + s, 'upper_arm.' + s, (0.255 * side, 0.015, 0.735), (0.085, 0.085, 0.07), (0, 0, 0), 'iron', 2, contour=True)
        tube('Arm ' + s, 'upper_arm.' + s, [(0.27 * side, 0.02, 0.73), (0.4 * side, 0.02, 0.6)], [0.06, 0.05], 'iron')
        blob('Elbow light ' + s, 'upper_arm.' + s, (0.404 * side, 0.018, 0.595), (0.056, 0.056, 0.028), (0, 0, 0), 'lava', 2)
        turned('Cuff ' + s, 'forearm.' + s, (0.452 * side, -0.015, 0.43),
               [(0.0, 0.0), (0.1, 0.0), (0.106, 0.022), (0.08, 0.08), (0.062, 0.15), (0.0, 0.155)], 'silver', (4, 14 * side, 0), 10,
               smooth_faces=False)
        fist('Fist ' + s, 'fist.' + s, (0.48 * side, -0.055, 0.33), (0.128, 0.118, 0.12), side, 136 + side)
        tube('Thigh ' + s, 'thigh.' + s, [(0.1 * side, 0.02, 0.42), (0.12 * side, -0.02, 0.24)], [0.066, 0.05], 'lining')
        blob('Knee ' + s, 'shin.' + s, (0.12 * side, -0.04, 0.245), (0.05, 0.045, 0.055), (0, 0, 0), 'silver', 2, contour=True)
        tube('Greave ' + s, 'shin.' + s, [(0.12 * side, -0.015, 0.24), (0.128 * side, -0.01, 0.15), (0.13 * side, 0.0, 0.06)],
             [0.045, 0.054, 0.05], 'silver')
        rock('Foot ' + s, 'foot.' + s, (0.133 * side, -0.045, 0.04), (0.078, 0.12, 0.042), (0, 0, -8 * side), 154 + side, 'iron',
             boxy=3.4, count=14)
    skirt('Coat', 'robe', 19, 6, (0, 0.012, 0.5, 0.128, 0.1), 0.42, 0.16, 0.16, open_front=1.5, seed=8, hem=0.022)
    debris(10, 0.13, 'mirror')
    pool()
    splash()


def crown_shard(name, segment, base, d, length, width):
    """A flat blade of mirror in a silver edge: the mirror face proud of both sides, so it shines from behind too."""
    side = Vector((d.z, 0, -d.x)).normalized()
    normal = side.cross(d).normalized()
    outline_ = [(-0.45, 0.0), (0.45, 0.0), (1.0, 0.45), (0.25, 1.0), (-0.9, 0.55)]
    for part, material, grow, thick in ((' edge', 'silver', 1.0, 0.008), ('', 'mirror', 0.74, 0.0125)):
        verts, faces = [], []
        n = len(outline_)
        for h in (-1, 1):
            for x, z in outline_:
                z = 0.5 + (z - 0.5) * (grow if grow == 1.0 else 0.84)
                verts.append(side * (x * grow * width) + d * (z * length) + normal * (h * thick))
        faces = [tuple(range(n)), tuple(n + i for i in reversed(range(n)))]
        faces += [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
        obj = mesh_part(name + part, verts, faces, material, smooth_faces=False, contour=grow == 1.0)
        place(obj, segment, tuple(base), (0, 0, 0))


def crowned_poses():
    g = Gait(0.135, 0.08, 0.085, 0.07, 0.018, 0.018, 16, 3, 7)
    poses = golem_poses(g, smash)
    poses['windup'] = grunt_windup(g)
    for name, cloth in (('idle', (0.05, 0, 0)), ('step-a', (0.3, 0.05, 0)), ('pass-a', (0.2, 0.03, 0)), ('step-b', (0.3, -0.05, 0)),
                        ('pass-b', (0.2, -0.03, 0)), ('strike', (0.42, 0, 0)), ('windup', (0.0, 0.0, 0))):
        for p in poses[name].values() if isinstance(poses[name], dict) else [poses[name]]:
            p.cloth = cloth
    poses.update(crumble(g, 7, [None, 0.09, 0.18, 0.28, 0.42, 0.6, 0.95], (0.54, 0.32), (0.44, 0.38),
                         [1.5, 1.6, 1.3, 1.0, 0.8, 0.5, 0.1]))
    slosh(poses)
    return poses


# ---------------------------------------------------------------------------------------------------------------------
# The bead (mite): no skeleton - its body is a drop drawn per pose, its legs splinters between points
# ---------------------------------------------------------------------------------------------------------------------
BEAD_ROWS, BEAD_SIDES = 13, 20
LEG_ANGLES = (-58, -8, 42)       # degrees off sideways, front to back, the same on both sides


def build_bead():
    RIG.add('body', (0, 0, 0))

    def bead(pose, G):
        b = pose.bead
        if b is None:
            return [(0, 0, -5 - i * 1e-4) for i in range(BEAD_ROWS * BEAD_SIDES)]
        cx, cy, cz, r, flat, tip, tip_back, spike, wob = b
        verts = []
        for k in range(BEAD_ROWS):
            e = math.pi * (k / (BEAD_ROWS - 1)) * 0.998 + 0.003
            for i in range(BEAD_SIDES):
                a = 2 * math.pi * i / BEAD_SIDES
                d = Vector((math.sin(e) * math.cos(a), math.sin(e) * math.sin(a), -math.cos(e)))
                v = Vector((d.x * r * (1 + wob * math.cos(2 * a)), d.y * r * (1 - wob * math.cos(2 * a)), d.z * r * flat))
                rise = max(0.0, d.z) ** 5
                v += Vector((0, tip_back * tip * rise, tip * rise))
                ahead = max(0.0, -d.y * 0.97 + d.z * 0.1) ** 9
                v += Vector((0, -spike * ahead, 0.1 * spike * ahead))
                verts.append((cx + v.x, cy + v.y, cz + v.z))
        return verts
    live('Bead', bead, grid_faces(BEAD_ROWS, BEAD_SIDES) + [tuple(range(BEAD_SIDES)),
                                                          tuple((BEAD_ROWS - 1) * BEAD_SIDES + i for i in range(BEAD_SIDES))],
         'mercury', count=BEAD_ROWS * BEAD_SIDES)
    # Its one eye, a violet slit in a dark socket, and the drop that hangs off its tip.
    for name, material, size, out in (('Socket', 'iron', (0.076, 0.03, 0.052), 0.93), ('Eye', 'eye', (0.055, 0.03, 0.031), 1.0)):
        o = blob(name, 'body', (0, 0, 0), size, (0, 0, 0), material, 2, contour=name == 'Socket')
        PARTS.pop()
        STICKS.append((o, lambda pose, G, out=out: bead_point(pose, out), None))
    o = blob('Tip light', 'body', (0, 0, 0), (0.026, 0.026, 0.032), (0, 0, 0), 'lava', 2)
    PARTS.pop()
    STICKS.append((o, lambda pose, G: bead_tip(pose), None))
    for side in (1, -1):
        for k in range(3):
            for part, w in (('upper', 0.026), ('lower', 0.034)):
                o = splinter_mesh('Leg %s %d %d' % (part, side, k), 'glass', sides=5, belly=0.25 if part == 'lower' else 0.6,
                                  seed=30 + k, blunt=0.7 if part == 'upper' else 0.0)
                STICKS.append((o, lambda pose, G, side=side, k=k, part=part: leg_ends(pose, side, k, part), w))
    for k in range(9):
        rng = random.Random(500 + k)
        o = blob('Drop %d' % k, 'body', (0, 0, 0), (1, 1, 1), (0, 0, 0), 'mercury', 2, contour=True)
        PARTS.pop()
        STICKS.append((o, lambda pose, G, k=k: drop_at(pose, k), None))
    pool()
    splash()
    for o, _, _ in STICKS:
        o.parent = RIG.root


def bead_point(pose, out):
    if pose.bead is None:
        return None
    cx, cy, cz, r, flat, tip, back, spike, wob = pose.bead
    e = math.radians(12)
    y = -math.cos(e) * r * out - 0.0
    if spike > 0.05:                    # the spike leaves from under the eye
        e = math.radians(34)
        y = -math.cos(e) * r * out * 0.97
    return Matrix.Translation((cx, cy + y, cz + math.sin(e) * r * flat)) @ rot(x=-math.degrees(e) * 0.8).to_4x4()


def bead_tip(pose):
    if pose.bead is None or pose.bead[5] <= 0.02:
        return None
    cx, cy, cz, r, flat, tip, back, spike, wob = pose.bead
    return Matrix.Translation((cx, cy + back * tip * 1.02, cz + r * flat + tip * 1.02))


def leg_ends(pose, side, k, part):
    if pose.legs is None:
        # Snapped off: splinters flung out, lying where they fell.
        t, reach = pose.fly_out
        rng = random.Random(70 + k * 4 + (side > 0) * 13 + (part == 'upper') * 29)
        a = math.radians(LEG_ANGLES[k]) + rng.uniform(-0.3, 0.3)
        d = Vector((math.cos(a) * side, math.sin(a), 0))
        far = reach * rng.uniform(0.55, 1.0) * min(1.0, t * 2.2)
        z = max(0.012, 0.16 + 1.5 * t * rng.uniform(0.7, 1.2) - 4.9 * t * t)
        c = d * (0.16 + far) + Vector((0, 0, z))
        spin = rng.uniform(-3, 3) * t * 4 * (z > 0.013) + rng.uniform(0, 3)
        half = 0.075 * Vector((math.cos(spin), math.sin(spin), 0.7 * math.sin(spin * 2) if z > 0.02 else 0.0))
        return c - half, c + half
    cx, cy, cz, r, flat = pose.bead[:5]
    foot, knee_up = pose.legs[(side, k)]
    a = math.radians(LEG_ANGLES[k])
    hip = Vector((cx + math.cos(a) * side * r * 0.8, cy + math.sin(a) * r * 0.8, cz - 0.02))
    knee = hip.lerp(foot, 0.42)
    knee.z = max(hip.z, foot.z) + knee_up
    return (hip, knee + (knee - hip).normalized() * 0.012) if part == 'upper' else (knee, foot)


def drop_at(pose, k):
    if not getattr(pose, 'drops', None):
        return None
    t, reach = pose.drops
    rng = random.Random(500 + k)
    a = 2 * math.pi * (k + rng.uniform(-0.25, 0.25)) / 9
    far = reach * rng.uniform(0.6, 1.0) * min(1.0, 0.25 + t * 1.9)
    z = 0.2 + rng.uniform(1.1, 2.0) * t - 4.9 * t * t
    size = rng.uniform(0.017, 0.036)
    c = Vector((math.cos(a) * far, math.sin(a) * far * 0.9, max(z, size * 0.4)))
    flat = 1.35 if z > size else 0.4
    return Matrix.Translation(c) @ Matrix.Diagonal((size, size, size * flat, 1))


def bead_poses():
    def feet(moves=None, spread_=1.0, up=0.08):
        out = {}
        for side in (1, -1):
            for k in range(3):
                a = math.radians(LEG_ANGLES[k])
                f = Vector((math.cos(a) * side * 0.285 * spread_, math.sin(a) * 0.165 * spread_ + 0.004, 0.0))
                lift = 0.0
                if moves:
                    dy, lift = moves[(side, k)]
                    f += Vector((0, dy, lift))
                out[(side, k)] = (f, up + lift * 0.35)
        return out

    def pose(bead, legs, **more):
        p = Pose()
        p.bead, p.legs = bead, legs
        p.lava = 1.0
        for key, value in more.items():
            setattr(p, key, value)
        return p
    # Tripods: three legs planted and driving back, three lifted and reaching.
    tri = {(1, 0): 1, (-1, 1): 1, (1, 2): 1, (-1, 0): -1, (1, 1): -1, (-1, 2): -1}
    gait = lambda sign: {leg: ((-0.045, 0.05) if s * sign > 0 else (0.025, 0.0)) for leg, s in tri.items()}
    poses = {
        'idle': pose((0, 0.0, 0.138, 0.136, 0.84, 0.058, 1.1, 0, 0), feet()),
        'step-a': pose((0.012, -0.012, 0.132, 0.138, 0.8, 0.065, 1.6, 0, 0.03), feet(gait(1))),
        'step-b': pose((-0.012, -0.012, 0.142, 0.134, 0.84, 0.05, 2.0, 0, -0.03), feet(gait(-1))),
        # Drawn back and flattened, its front legs up; then a spike of itself thrown at the target.
        'windup': pose((0, 0.04, 0.115, 0.152, 0.66, 0.04, 1.6, 0, 0),
                       feet({(1, 0): (-0.05, 0.13), (-1, 0): (-0.05, 0.13), (1, 1): (0.02, 0), (-1, 1): (0.02, 0), (1, 2): (0.01, 0),
                             (-1, 2): (0.01, 0)}, 1.05)),
        'strike': pose((0, -0.01, 0.142, 0.125, 0.84, 0.05, 2.2, 0.19, 0),
                       feet({(1, 0): (-0.06, 0.04), (-1, 0): (-0.06, 0.04), (1, 1): (0.03, 0), (-1, 1): (0.03, 0), (1, 2): (0.015, 0),
                             (-1, 2): (0.015, 0)}, 1.06)),
    }
    # Swells, flattens, bursts: the drops fly, the splinters fall, a mirror of it stays on the floor and goes dull.
    poses['dying-0'] = pose((0, 0, 0.155, 0.152, 0.94, 0.08, 0.2, 0, 0), feet(spread_=1.0), lava=1.6)
    poses['dying-1'] = pose((0, 0, 0.12, 0.175, 0.62, 0.03, 0.0, 0, 0.08), feet(spread_=1.05, up=0.09), lava=1.8)
    for k, (t, light) in enumerate(((0.06, 1.8), (0.13, 1.4), (0.22, 1.1), (0.4, 0.7), (0.6, 0.1))):
        grow = [0.45, 0.65, 0.85, 1.0, 1.0][k]
        poses['dying-%d' % (k + 2)] = pose(None, None, lava=light, fly_out=(t, 0.3), drops=(t, 0.46),
                                           spill=((0, 0.02), 0.3 * grow, 0.26 * grow), splash=[(0.13, 0.26), (0.19, 0.24), (0.24, 0.12), None, None][k])
    for name, light in (('death_break', 0.9), ('death_embers', 0.05)):
        poses[name] = pose(None, None, lava=light, fly_out=(0.6, 0.02), drops=(0.6, 0.19), spill=((0, 0.02), 0.18, 0.17))
    return poses


# ---------------------------------------------------------------------------------------------------------------------
# Posing: the joints, the live parts, and a burst that flies every part off and lays it flat
# ---------------------------------------------------------------------------------------------------------------------
def flat_rest(obj, rng):
    """A turn that lays a part on its broadest side, spun and hardly tilted."""
    points = np.array([tuple(v.co) for v in obj.data.vertices])
    _, axes = np.linalg.eigh(np.cov((points - points.mean(axis=0)).T))
    axis = Vector(axes[:, 0])                           # the direction it is thinnest in
    axis = axis * (1 if axis.z >= 0 else -1) * rng.choice((1, 1, -1))
    lay = axis.rotation_difference(Vector((0, 0, 1)))
    return (Quaternion((0, 0, 1), rng.uniform(0, 6.28)) @ Quaternion((1, 0, 0), rng.uniform(-0.25, 0.25)) @ lay)


def lowest_of(obj, M):
    return min((M @ v.co).z for v in obj.data.vertices)


def fly(obj, M, t, reach, turn, seed):
    """Where a part is t seconds after the burst, from its place M: out and up, down under gravity, and at rest."""
    rng = random.Random(seed)
    local = sum((v.co for v in obj.data.vertices), Vector()) / len(obj.data.vertices)
    at = M @ local
    screen = turn @ at                                  # x across the screen, y into it
    aim = Vector((screen.x * 1.3 + rng.uniform(-0.26, 0.26), screen.y * 0.6 + rng.uniform(-0.3, 0.32), 0))
    if obj.name.startswith(('Crown', 'Face', 'Gaze', 'Stopper', 'Slit')):           # its head falls to the front of the heap
        aim = Vector((aim.x * 0.8, -0.2 + 0.25 * aim.y, 0))
    k = math.hypot(aim.x / reach[0], (aim.y - 0.05) / reach[1])
    if k > 1:
        aim = Vector((aim.x / k, 0.05 + (aim.y - 0.05) / k, 0))
    up = rng.uniform(0.0, 0.7)
    land = (up + math.sqrt(up * up + 2 * 9.8 * max(0.02, at.z))) / 9.8
    u = min(1.0, t / land)
    xy = screen.lerp(aim, 1 - (1 - u) ** 2.2)
    z = at.z + up * t - 4.9 * t * t
    q = M.to_quaternion().slerp(flat_rest(obj, rng), smooth(0.0, 1.0, u))
    N = Matrix.Translation(turn.inverted() @ Vector((xy.x, xy.y, max(z, 0) if u < 1 else 0))) @ q.to_matrix().to_4x4() @ Matrix.Translation(-local)
    low = lowest_of(obj, N)
    bed = 0.012
    if u >= 1 or low < bed:
        N = Matrix.Translation(Vector((0, 0, bed - low))) @ N
    return N


def raised(facing):
    return SPEC['raised'] + (SPEC.get('raised_rear', 0) if facing == 'rear' else 0)


def show(pose, degrees, facing):
    pose.degrees = degrees
    if hasattr(pose, 'spills'):
        pose.spill = pose.spills[facing]
    RIG.root.rotation_euler = (0, 0, math.radians(degrees - 270))
    RIG.root.location = UP * (raised(facing) / PPU)
    if facing == 'rear' and getattr(pose, 'bead', None) and not hasattr(pose, 'upright'):
        # Its tip leans back, which from behind is towards the camera and hides it: there it stands up instead.
        cx, cy, cz, r, flat, tip, back, spike, wob = pose.bead
        pose.bead = (cx, cy, cz, r, flat, tip + 0.02, min(back, 0.25), spike, wob)
        pose.upright = True
    if facing == 'front' and 'look' in SPEC and not hasattr(pose, 'looked'):      # the mask turned a little to the camera
        pose.add('head', rot(x=SPEC['look'][0], z=SPEC['look'][1]))
        pose.looked = True
    G, _ = solve(pose)
    turn = Matrix.Rotation(math.radians(degrees - 270), 3, 'Z')
    burst = getattr(pose, 'burst', None)
    for s, empty in RIG.empty.items():
        empty.matrix_basis = Matrix.Identity(4) if burst else G[s]
    for n, (obj, segment, rest) in enumerate(PARTS):
        obj.hide_render = bool(burst) and (obj.name in BURSTS or obj.data.materials[0] in (MATERIALS['lava'],))
        if burst and not obj.hide_render:
            # Parts bolted together (one seed a joint and kind) keep near each other, as rubble does.
            obj.matrix_basis = fly(obj, G[segment] @ rest, burst[0], burst[1], turn, name_seed(obj.name))
        else:
            obj.matrix_basis = rest
    for k, obj in enumerate(DEBRIS):
        obj.hide_render = not burst
        if burst:
            rng = random.Random(k)
            a = rng.uniform(0, 6.28)
            M = Matrix.Translation((0.13 * math.cos(a), 0.13 * math.sin(a), 0.55 + rng.uniform(-0.1, 0.1))) @ \
                Quaternion((rng.uniform(-1, 1), rng.uniform(-1, 1), 0.2), rng.uniform(0, 3)).to_matrix().to_4x4()
            obj.matrix_basis = fly(obj, M, burst[0], tuple(c * 1.04 for c in burst[1]), turn, 7000 + k)
    for obj, make in LIVE:
        cloth = obj.name.startswith('Coat')
        obj.hide_render = bool(burst) and cloth
        for v, at in zip(obj.data.vertices, make(pose, G)):
            v.co = at
        obj.data.update()
    for obj, ends, width in STICKS:
        at = ends(pose, G)
        obj.hide_render = at is None
        if at is not None:
            obj.matrix_basis = at if width is None else along(at[0], at[1], width)
    for v in GLOWING:
        v.outputs[0].default_value = pose.lava
    tilt = MATERIALS['flask'].node_tree.nodes['Tilt'].outputs[0]
    tilt.default_value = getattr(pose, 'tilt', 0.0)
    RIG.root.scale = (SCALE, SCALE, SCALE * HEIGHT)
    bpy.context.view_layer.update()


BUILD = {'mite': (build_bead, bead_poses), 'runner': (build_clerk, clerk_poses), 'grunt': (build_construct, construct_poses),
         'tank': (build_vat, vat_poses), 'captain': (build_mirror_crowned, crowned_poses)}
BUILD[CREATURE][0]()
POSE_SET = BUILD[CREATURE][1]()


# ---------------------------------------------------------------------------------------------------------------------
# Frames: the replaced set's names, canvases and pivots
# ---------------------------------------------------------------------------------------------------------------------
def contract():
    """name -> (pose, facing, sprite name) for every drawing of the set."""
    out = {}
    sep = SPEC['sep']
    living = ['idle', 'step-a', 'step-b', 'strike'] + (['pass-a', 'pass-b'] if SPEC['passing'] else []) + ['windup']
    for facing in ('front', 'rear'):
        for p in living:
            out['%s-%s' % (facing, p)] = (p, facing, '%s_%s%s%s' % (SPEC['stem'], facing, sep, p))
        for k in range(SPEC['dying']):
            out['dying-%s-%d' % (facing, k)] = ('dying-%d' % k, facing, '%s_dying%s%s%s%d' % (SPEC['stem'], sep, facing, sep, k))
    for name in SPEC['remains']:
        out[name.replace('_', '-')] = (name, 'front', '%s_%s' % (SPEC['stem'], name))
    return out


def canvas_of(sprite):
    """The replaced sprite's size and pivot (texels from the lower left), from the foundry picture and its import."""
    path = ROOT / 'Assets/_Project/Art/Characters' / SPEC['folder'] / (sprite + '.tga')
    w, h = struct.unpack('<HH', path.read_bytes()[12:16])
    m = re.search(r'spritePivot: \{x: ([-\d.e]+), y: ([-\d.e]+)\}', (path.parent / (path.name + '.meta')).read_text())
    return (w, h), (float(m.group(1)) * w, float(m.group(2)) * h)


camera_data = bpy.data.cameras.new('Game view: orthographic, 30 degrees down, looking north')
camera_data.type = 'ORTHO'
camera_data.clip_start = 0.1
camera_data.clip_end = 100
camera = bpy.data.objects.new('Camera', camera_data)
collection.objects.link(camera)
scene.camera = camera
camera.rotation_euler = (math.pi / 2 - ELEVATION, 0, 0)
aov = scene.view_layers[0].aovs.add()
aov.name = 'lava'
aov.type = 'VALUE'
scene.use_nodes = True
tree = scene.node_tree
for node in list(tree.nodes):
    tree.nodes.remove(node)
layers = tree.nodes.new('CompositorNodeRLayers')
composite = tree.nodes.new('CompositorNodeComposite')
tree.links.new(layers.outputs['Image'], composite.inputs['Image'])
mask_out = tree.nodes.new('CompositorNodeOutputFile')
mask_out.format.file_format = 'PNG'
mask_out.format.color_mode = 'BW'
mask_out.format.color_depth = '16'
tree.links.new(layers.outputs['lava'], mask_out.inputs[0])


def fit(size, pivot, name):
    """Shrinks the posed figure about its feet until its canvas holds it with its outline and a clear texel. The walks are
    built to need next to none; a fall may take some, and slides a few texels first. The amount is reported."""
    lo = [1e9, 1e9]
    hi = [-1e9, -1e9]
    for obj in bpy.data.objects:
        if obj.type != 'MESH' or obj.hide_render:
            continue
        for v in obj.data.vertices:
            at = obj.matrix_world @ v.co
            if at.z < -1:
                continue
            for i, axis in enumerate((RIGHT, UP)):
                c = at.dot(axis) * PPU
                lo[i], hi[i] = min(lo[i], c), max(hi[i], c)
    room = [(-(pivot[0] - 3), size[0] - pivot[0] - 3), (-(pivot[1] - 3), size[1] - pivot[1] - 3)]
    base = (0.0, raised('rear' if 'rear' in name else 'front'))
    may = (9, 14) if name.startswith(('dying', 'death')) else (0, 0)     # a fall may also slide a little, a walk never
    k = 1.0
    while True:
        slide = [0.0, 0.0]
        fits = True
        for i in (0, 1):
            low, high = base[i] + (lo[i] - base[i]) * k, base[i] + (hi[i] - base[i]) * k
            if low < room[i][0]:
                slide[i] = room[i][0] - low
            elif high > room[i][1]:
                slide[i] = room[i][1] - high
            fits &= abs(slide[i]) <= may[i] + 0.01 and high + slide[i] <= room[i][1] + 0.01 and low + slide[i] >= room[i][0] - 0.01
        if fits or k < 0.6:
            break
        k -= 0.005
    RIG.root.scale = (SCALE * k, SCALE * k, SCALE * HEIGHT * k)
    RIG.root.location = RIG.root.location + (RIGHT * slide[0] + UP * slide[1]) / PPU
    bpy.context.view_layer.update()
    return k


def render_all():
    (OUT / 'mask').mkdir(parents=True, exist_ok=True)
    meta_path = OUT / 'frames.json'
    records = json.loads(meta_path.read_text())['frames'] if meta_path.exists() else {}
    started = time.time()
    for name, (pose_name, facing, sprite) in contract().items():
        if WANTED and name not in WANTED.split(','):
            continue
        size, pivot = canvas_of(sprite)
        w, h = size[0] + 2 * MARGIN, size[1] + 2 * MARGIN
        scene.render.resolution_x, scene.render.resolution_y = w * SS, h * SS
        camera_data.ortho_scale = max(w, h) / PPU
        centre = (w / 2 - pivot[0] - MARGIN) / PPU * RIGHT + (h / 2 - pivot[1] - MARGIN) / PPU * UP
        camera.location = centre - FORWARD * 20
        pose = POSE_SET[pose_name]
        if isinstance(pose, dict):
            pose = pose[facing]
        show(pose, SPEC['facings'][facing], facing)
        shrink = fit(size, pivot, name)
        scene.render.filepath = str(OUT / (name + '.png'))
        mask_out.base_path = str(OUT / 'mask')
        mask_out.file_slots[0].path = name + '_'
        bpy.ops.render.render(write_still=True)
        written = OUT / 'mask' / ('%s_%04d.png' % (name, scene.frame_current))
        target = OUT / 'mask' / (name + '.png')
        if target.exists():
            target.unlink()
        written.rename(target)
        records[name] = dict(sprite=sprite, size=size, pivot=pivot, lava=pose.lava, shrink=round(shrink, 3))
        print('ICE_FRAME', CREATURE, name, 'x%.2f' % shrink if shrink < 1 else '', '%.1fs' % (time.time() - started), flush=True)
    meta_path.write_text(json.dumps(dict(creature=CREATURE, folder=SPEC['folder'], supersample=SS, margin=MARGIN, frames=records),
                                    indent=1))


render_all()
print('ICE_COMPLETE', CREATURE, 'parts', len(PARTS), flush=True)
