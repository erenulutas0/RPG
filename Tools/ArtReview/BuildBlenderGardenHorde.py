"""Floor 3's own bodies for the five common enemies (docs/44, docs/51, docs/52): things the garden grew, in place of the
re-coloured basalt golems, pose for pose with the foundry sets they stand in for (EnemyArtSet.ForTheme(Gloam)).

    blender --background --factory-startup --python Tools/ArtReview/BuildBlenderGardenHorde.py -- --set NAME [options]

Options after the "--":
    --set NAME       grunt, runner, mite, tank or captain
    --out DIR        raw frames, sap and depth masks, frames.json (default TestResults/garden-horde-render/<set>)
    --frames LIST    a comma-separated subset of the frame names (front-idle, rear-dying-3, death-cool, ...)
    --samples N      Cycles samples per render pixel (default 12)
    --blend PATH     also save the scene

THE FIVE
- grunt: the Stump. A felled tree that got up: a sawn-off trunk of bark plates, its pale rings showing on top, a face
  split into the bark, burl shoulders, root fists, bracket fungus on one shoulder.
- runner: the Bramble Hart. A stilt-legged deer woven of canes with a mane of plum leaves and a briar rack, orchid sap
  burning between its ribs. Four legs: nothing of the two-legged Thornling.
- mite: the Seed-Pod Beetle. A split pod on six root legs, its halves held open over an orchid ember.
- tank: the Mossy Bole. A bole wider than it is tall under a thick cap of moss, a grey boulder caught in the roots over
  its belly, stones gripped in its fists.
- captain: the Gardener-King. An old tree of a gardener: a long bark face under a pale antler crown hung with
  bell-flowers, a lichen beard, a mantle of plum leaves.

Nothing here is generated imagery: every part is lofted or hulled by the code below, the shading is one authored toon
group, every frame a computed pose. The scene, the toon group, the skeleton, the golem's gait and the Tank's fall are
BuildBlenderFoundryEnemies.py's own (its definitions are read from the file, up to its table of enemies), so a step
lands where the foundry's step lands. Orchid (the sap in the cracks, the eyes, the ember) is the floor's enemy colour
and stays in small places: the one large orchid mass belongs to the open Cinder Bloom (docs/52). No red-orange and no
gloamlight is on any of them. PackGardenHordeSprites.py packs the frames.
"""
import sys
from pathlib import Path

HERE = Path(__file__).resolve()
_source = HERE.with_name('BuildBlenderFoundryEnemies.py').read_text(encoding='utf-8')
_end = _source.index('\nSPECS = {\n')
exec(compile(_source[:_end], 'BuildBlenderFoundryEnemies.py (its definitions)', 'exec'))

SET = option('--set', 'grunt')
assert SET in ('grunt', 'runner', 'mite', 'tank', 'captain'), SET
OUT = Path(option('--out', str(ROOT / 'TestResults/garden-horde-render' / SET)))

# ---------------------------------------------------------------------------------------------------------------------
# Materials: highlight, light, mid, shadow, deep
# ---------------------------------------------------------------------------------------------------------------------
PALETTES.update({
    'bark': ('#CDAE8C', '#A07C5E', '#735644', '#4E3A33', '#2C2021'),
    'bark-old': ('#B39A8C', '#836A60', '#5C4745', '#3F3034', '#241B20'),
    'bark-tank': ('#B7A48C', '#87735F', '#5F4F45', '#423634', '#272022'),
    'root': ('#AE8E74', '#7F614E', '#594239', '#3C2D2B', '#231A1C'),
    'groove': ('#4A3531', '#3C2A29', '#302123', '#25191D', '#1B1217'),
    'wood': ('#F6E6C4', '#E2C899', '#BF9E72', '#8F7152', '#5D4738'),
    'wood-ring': ('#D9BC8E', '#BC9A6E', '#977653', '#6F553F', '#4A382E'),
    'fungus': ('#FBF1E2', '#EAD7C6', '#C6AAA4', '#937880', '#5B4757'),
    'fungus-band': ('#D8B4B8', '#B98D98', '#916A7B', '#694B5D', '#443040'),
    'moss': ('#BBBC96', '#929374', '#6D705B', '#4D5148', '#303534'),
    'stone': ('#DAD8D6', '#ABA9AB', '#7F7D83', '#58565F', '#36343D'),
    'cane': ('#D3C2A2', '#A48F70', '#786653', '#52443D', '#2F2628'),
    'cane-dark': ('#A08D76', '#77644F', '#55463D', '#3A2F2D', '#221B1E'),
    'leaf': ('#D3A5BD', '#A2708F', '#744E6E', '#4F364F', '#312133'),
    'leaf-dark': ('#A97C98', '#7D5673', '#583C57', '#3E2A40', '#28192B'),
    'antler': ('#FFF6E0', '#E9DCC0', '#C2B296', '#8F8070', '#584C48'),
    'lichen': ('#F6F2E2', '#DAD5C2', '#B0AA9C', '#807B78', '#514D50'),
    'petal': ('#FBEFFB', '#E6CDEB', '#C29FCD', '#8D6B9D', '#594168'),
    'pod': ('#D9B4A2', '#A67A70', '#765054', '#50363F', '#2E1F2A'),
    'pod-lining': ('#FBEBD2', '#E8CDAE', '#C2A08A', '#90706A', '#5B444A'),
})
SAP = dict(core='#FBD9F5', hot='#DB70D2', edge='#8A3496')
for _node in TOON.nodes:
    if _node.bl_idname == 'ShaderNodeRGB' and abs(_node.outputs[0].default_value[2] - lin('#D9D4F0')[2]) < 1e-4:
        _node.outputs[0].default_value = lin('#E6E4D0')       # the rim: the garden's pale dusk, not the forge's violet
for _name in ('bark', 'bark-old', 'bark-tank', 'root', 'cane', 'cane-dark'):
    MATERIALS[_name] = plain(_name, _name, rim=0.5, soft=0.35, facet=0.07, brush=0.2, band_shift=0.075)
for _name in ('groove', 'wood-ring', 'fungus-band', 'leaf-dark'):
    MATERIALS[_name] = plain(_name, _name, rim=0.2, soft=0.5, facet=0.03)
MATERIALS['wood'] = plain('wood', 'wood', rim=0.2, soft=0.5, facet=0.02, band_shift=-0.05)
MATERIALS['fungus'] = plain('fungus', 'fungus', rim=0.3, soft=0.9, facet=0.02)
MATERIALS['moss'] = plain('moss', 'moss', rim=0.35, soft=0.8, facet=0.08, brush=0.35)
MATERIALS['stone'] = plain('stone', 'stone', rim=0.5, soft=0.2, facet=0.05)
MATERIALS['leaf'] = plain('leaf', 'leaf', rim=0.35, soft=0.4, facet=0.06, band_shift=0.06)
MATERIALS['antler'] = plain('antler', 'antler', rim=0.3, soft=0.6, facet=0.04)
MATERIALS['lichen'] = plain('lichen', 'lichen', rim=0.2, soft=0.6, facet=0.08)
MATERIALS['petal'] = plain('petal', 'petal', rim=0.3, soft=0.9, facet=0.0)
MATERIALS['pod'] = plain('pod', 'pod', rim=0.6, soft=0.6, facet=0.05, spec=0.5, spec_color='#F0D8D0')
MATERIALS['pod-lining'] = plain('pod-lining', 'pod-lining', rim=0.2, soft=0.8, facet=0.0, band_shift=0.06)
MATERIALS['lava'] = lava_material('Sap', **SAP)
MATERIALS['eye'] = lava_material('Sap eye', core='#FFF2FC', hot='#F29BE8', edge='#B24CB8', bloom=0.6)
MATERIALS['core'] = lava_material('Ember', core='#FFF0FB', hot='#EE93E4', edge='#A544AE', bloom=0.8)
for _key in ('lava', 'eye', 'core'):
    for _node in MATERIALS[_key].node_tree.nodes:
        if _node.bl_idname == 'ShaderNodeMixRGB':
            _node.inputs['Color1'].default_value = lin('#3A1C42')      # spent sap: a dull plum

INFO = {}                       # object name -> dict(chunk, show)


def part(name, segment, verts, faces, mats=('bark',), midx=None, contour=True, seed=None, smooth_faces=True, chunk=None,
         show=None):
    """A mesh part in rest design space, its faces wearing `mats` by `midx`, with the shared contour."""
    seed = name_seed(name) if seed is None else seed
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(v) for v in verts], [], faces)
    mesh.validate()
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    for m in mats:
        mesh.materials.append(MATERIALS[m])
    rng = random.Random(seed * 7919 + 13)
    attr = mesh.attributes.new('facet', 'FLOAT', 'FACE')
    for i, poly in enumerate(mesh.polygons):
        poly.use_smooth = smooth_faces
        poly.material_index = midx[i] if midx else 0
        attr.data[i].value = rng.uniform(-1, 1)
    obj = bpy.data.objects.new(name, mesh)
    collection.objects.link(obj)
    if contour:
        mesh.materials.append(MATERIALS['outline'])
        hull = obj.modifiers.new('Contour', 'SOLIDIFY')
        hull.thickness = CONTOUR
        hull.offset = 1.0
        hull.use_flip_normals = True
        hull.use_rim = False
        hull.use_even_offset = False
        hull.use_quality_normals = False
        hull.material_offset = len(mats)
    place(obj, segment, (0, 0, 0), (0, 0, 0))
    INFO[obj.name] = dict(chunk=chunk or segment, show=show)
    return obj


def tag(obj, chunk=None, show=None):
    """Names the piece a hulled part of the foundry's helpers falls with."""
    segment = next(s for o, s, _ in PARTS if o is obj)
    INFO[obj.name] = dict(chunk=chunk or segment, show=show)
    return obj


def V(*c):
    return Vector(c)


def along(path, steps):
    """A Catmull-Rom resample of a few control points, so a root bends rather than kinks."""
    pts = [Vector(p) for p in path]
    if len(pts) == 2:
        return [pts[0].lerp(pts[1], k / steps) for k in range(steps + 1)]
    ext = [pts[0] * 2 - pts[1]] + pts + [pts[-1] * 2 - pts[-2]]
    out = []
    spans = len(pts) - 1
    for k in range(steps + 1):
        u = k / steps * spans
        i = min(int(u), spans - 1)
        t = u - i
        a, b, c, d = ext[i:i + 4]
        out.append(((b * 2) + (c - a) * t + (a * 2 - b * 5 + c * 4 - d) * t * t + (b * 3 - a - c * 3 + d) * t ** 3) * 0.5)
    return out


def limb(name, segment, path, radii, mat='root', count=6, steps=6, wobble=0.1, flat=1.0, **kw):
    """A root, cane or branch: a faceted tube through control points, its radii read along it, a little uneven."""
    rng = random.Random(name_seed(name))
    pts = along(path, steps)
    verts, faces = [], []
    normal = None
    phase = rng.uniform(0, math.pi)
    for k, p in enumerate(pts):
        t = (pts[min(k + 1, steps)] - pts[max(k - 1, 0)]).normalized()
        if normal is None:
            normal = t.orthogonal()
        normal = (normal - t * normal.dot(t)).normalized()
        side = t.cross(normal)
        u = k / steps * (len(radii) - 1)
        i = min(int(u), len(radii) - 2)
        r = lerp(radii[i], radii[i + 1], u - i)
        for j in range(count):
            a = phase + 2 * math.pi * j / count
            q = r * rng.uniform(1 - wobble, 1 + wobble)
            verts.append(p + normal * (math.cos(a) * q) + side * (math.sin(a) * q * flat))
    for k in range(steps):
        for j in range(count):
            j1 = (j + 1) % count
            faces.append((k * count + j, k * count + j1, (k + 1) * count + j1, (k + 1) * count + j))
    faces.append(tuple(reversed(range(count))))
    faces.append(tuple(range(steps * count, (steps + 1) * count)))
    return part(name, segment, verts, faces, (mat,), **kw)


def trunk(name, segment, rings, staves=11, mat='bark', depth=0.13, gap=0.2, rough=0.05, seed=None, cap=True, stagger=0.0,
          **kw):
    """A bole of bark plates: rings of (z, cx, cy, rx, ry), each plate a broad plane bent once down its middle, dark
    furrows between them. `stagger` lets the plates' ends stand unevenly at the highest rings: a torn upper edge."""
    seed = name_seed(name) if seed is None else seed
    rng = random.Random(seed)
    widths = [rng.uniform(0.7, 1.35) for _ in range(staves)]
    total = sum(widths)
    edges, a = [], rng.uniform(0, 2 * math.pi)
    for w in widths:
        edges.append((a, a + 2 * math.pi * w / total))
        a += 2 * math.pi * w / total
    lift = [rng.uniform(1 - rough, 1 + rough) for _ in range(staves)]
    ends = [rng.uniform(-1, 1) for _ in range(staves)]
    crest = max(ring[0] for ring in rings) - 0.008
    verts, faces, midx = [], [], []
    for k, (z, cx, cy, rx, ry) in enumerate(rings):
        for s, (a0, a1) in enumerate(edges):
            g = (a1 - a0) * gap / 2
            r = lift[s] * rng.uniform(1 - rough * 0.6, 1 + rough * 0.6)
            up = stagger * ends[s] if z >= crest else 0
            for angle, q in ((a0 + g, r), ((a0 + a1) / 2, r * 1.035), (a1 - g, r), (a1, 1 - depth)):
                verts.append(V(cx + rx * q * math.cos(angle), cy + ry * q * math.sin(angle), z + up))
    n = staves * 4
    for k in range(len(rings) - 1):
        for j in range(n):
            j1 = (j + 1) % n
            faces.append((k * n + j, k * n + j1, (k + 1) * n + j1, (k + 1) * n + j))
            midx.append(0 if j % 4 < 2 else 1)
    if cap:
        faces.append(tuple(reversed(range(n))))
        faces.append(tuple(range((len(rings) - 1) * n, len(rings) * n)))
        midx += [1, 1]
    return part(name, segment, verts, faces, (mat, 'groove'), midx, seed=seed, **kw)


def rings_disc(name, segment, centre, rx, ry, turn=(0, 0, 0), bands=5, count=18, thick=0.012, **kw):
    """A sawn face: pale wood in rings round an off-centre heart."""
    R = euler(turn).to_3x3()
    c = Vector(centre)
    rng = random.Random(name_seed(name))
    wob = [rng.uniform(0.95, 1.05) for _ in range(count)]
    verts, faces, midx = [], [], []
    # Alternating broad pale wood and narrow dark ring.
    cuts = [0.0]
    for b in range(bands):
        cuts += [(b + 0.72) / bands, (b + 1) / bands]
    for f in cuts[1:]:
        for i in range(count):
            a = 2 * math.pi * i / count
            off = V(0.16 * rx * (1 - f), -0.1 * ry * (1 - f), 0)
            verts.append(c + R @ (V(rx * f * wob[i] * math.cos(a), ry * f * wob[i] * math.sin(a), 0) + off))
    verts.append(c + R @ V(0.16 * rx, -0.1 * ry, 0))
    heart = len(verts) - 1
    for i in range(count):
        faces.append((heart, i, (i + 1) % count))
        midx.append(1)
    for k in range(len(cuts) - 2):
        for i in range(count):
            i1 = (i + 1) % count
            faces.append((k * count + i, (k + 1) * count + i, (k + 1) * count + i1, k * count + i1))
            midx.append(1 if k % 2 == 0 else 0)
    low = len(verts)
    last = (len(cuts) - 2) * count
    for i in range(count):
        verts.append(verts[last + i] - R @ V(0, 0, thick))
    for i in range(count):
        i1 = (i + 1) % count
        faces.append((last + i, low + i, low + i1, last + i1))
        midx.append(0)
    faces.append(tuple(range(low, low + count)))
    midx.append(0)
    return part(name, segment, verts, faces, ('wood', 'wood-ring'), midx, contour=False, **kw)


def shelf(name, segment, at, out, size, tilt=0.0, count=9, **kw):
    """A bracket fungus: a half round cap standing out of the bark at `at` toward `out`, pale with a mauve band."""
    out = Vector(out).normalized()
    up = V(0, 0, 1)
    side = up.cross(out).normalized()
    up = (out.cross(side)).normalized()
    if up.z < 0:
        up = -up
    q = Matrix.Rotation(math.radians(tilt), 3, out)
    side, up = q @ side, q @ up
    c = Vector(at)
    rng = random.Random(name_seed(name))
    wob = [rng.uniform(0.9, 1.08) for _ in range(count)]
    prof = [(0.0, 0.34), (0.42, 0.3), (0.66, 0.24), (0.86, 0.14), (1.0, 0.02), (0.8, -0.14), (0.0, -0.3)]
    verts, faces, midx = [], [], []
    for f, h in prof:
        for i in range(count):
            a = math.pi * (i / (count - 1)) - math.pi / 2
            verts.append(c + (out * math.cos(a) * 0.92 + side * math.sin(a)) * (size * f * wob[i]) + up * (h * size)
                         - out * (0.25 * size * (1 - f)))
    for k in range(len(prof) - 1):
        for i in range(count - 1):
            faces.append((k * count + i, k * count + i + 1, (k + 1) * count + i + 1, (k + 1) * count + i))
            midx.append({0: 1, 1: 0, 2: 1, 3: 0, 4: 0, 5: 1}[k])
    n = len(prof)
    faces.append(tuple(k * count for k in range(n)))
    faces.append(tuple(k * count + count - 1 for k in reversed(range(n))))
    midx += [0, 0]
    return part(name, segment, verts, faces, ('fungus', 'fungus-band'), midx, **kw)


def leaf(name, segment, base, direction, face, length, width, curl=0.3, mat='leaf', rows=5, **kw):
    """A broad pointed leaf: two planes folded along the midrib, curling toward -face at its tip."""
    d = Vector(direction).normalized()
    f = Vector(face)
    f = (f - d * f.dot(d)).normalized()
    s = d.cross(f)
    p = Vector(base)
    verts, faces, midx = [p.copy()], [], []
    outline_w = (0.62, 1.0, 0.86, 0.46)
    for k in range(1, rows):
        t = k / rows
        dd = (d * math.cos(curl * t * 1.6) - f * math.sin(curl * t * 1.6))
        ff = (f * math.cos(curl * t * 1.6) + d * math.sin(curl * t * 1.6))
        p = p + dd * (length / rows)
        w = width / 2 * outline_w[min(k - 1, 3)]
        verts += [p - s * w - ff * w * 0.25, p + ff * 0.008, p + s * w - ff * w * 0.25, p - ff * (0.012 + w * 0.12)]
    p = p + (d * math.cos(curl * 1.6) - f * math.sin(curl * 1.6)) * (length / rows)
    verts.append(p)
    tip = len(verts) - 1
    for j in range(4):
        j1 = (j + 1) % 4
        m = 0 if j < 2 else 1
        faces.append((0, 1 + j, 1 + j1))
        midx.append(m)
        for k in range(rows - 2):
            a = 1 + k * 4
            faces.append((a + j, a + 4 + j, a + 4 + j1, a + j1))
            midx.append(m)
        a = 1 + (rows - 2) * 4
        faces.append((a + j, tip, a + j1))
        midx.append(m)
    return part(name, segment, verts, faces, (mat, 'leaf-dark'), midx, **kw)


def bell(name, segment, at, direction, size, count=10, **kw):
    """A bell-flower hanging from `at` along `direction`, five soft petals flaring at its lip, a point of sap inside."""
    d = Vector(direction).normalized()
    n = d.orthogonal().normalized()
    s = d.cross(n)
    c = Vector(at)
    verts, faces = [], []
    prof = [(0.12, 0.0), (0.34, 0.12), (0.42, 0.42), (0.46, 0.68), (0.72, 0.95), (0.5, 0.8), (0.3, 0.4)]
    for k, (r, z) in enumerate(prof):
        for i in range(count):
            a = 2 * math.pi * i / count
            petal = (0.16 if k == 4 else 0.05) * math.cos(5 * a)
            verts.append(c + (n * math.cos(a) + s * math.sin(a)) * (size * r * (1 + petal)) + d * (size * (z + petal * 0.5)))
    for k in range(len(prof) - 1):
        for i in range(count):
            i1 = (i + 1) % count
            faces.append((k * count + i, k * count + i1, (k + 1) * count + i1, (k + 1) * count + i))
    faces.append(tuple(range(count)))
    faces.append(tuple(range((len(prof) - 1) * count, len(prof) * count)))
    part(name, segment, verts, faces, ('petal',), **kw)
    o = blob(name + ' sap', segment, tuple(c + d * size * 0.92), (size * 0.2,) * 3, material='core', subdivisions=1)
    tag(o, kw.get('chunk'), kw.get('show'))


def crack(name, segment, pts, width, inward, chunk=None, show=None, glow='lava'):
    """A split in the bark: a dark lip and the sap burning inside it, proud of the plates by a hair."""
    inward = Vector(inward)
    pts = [Vector(p) for p in pts]
    radii = [0.002] + [width * k for k in ((1.0, 0.8, 1.05, 0.7, 0.9)[:max(1, len(pts) - 2)])] + [0.002]
    limb(name + ' lip', segment, [p + inward * width * 0.9 for p in pts], [r * 2.0 + 0.002 for r in radii], 'groove', count=5,
         steps=len(pts) * 2 - 2, wobble=0.2, contour=False, chunk=chunk, show=show)
    limb(name, segment, pts, radii, glow, count=5, steps=len(pts) * 2 - 2, wobble=0.12, contour=False, chunk=chunk,
         show=show)


def hull(name, segment, centre, size, turn=(0, 0, 0), material='bark', chunk=None, show=None, **shape):
    return tag(rock(name, segment, centre, size, turn, name_seed(name), material, **shape), chunk, show)


def glow(name, segment, centre, size, turn=(0, 0, 0), material='lava', subdivisions=2, chunk=None, show=None):
    return tag(blob(name, segment, centre, size, turn, material, subdivisions), chunk, show)


def sprig(name, segment, root, tips, radius, mat, **kw):
    """A few canes from one root."""
    for i, tip in enumerate(tips):
        limb('%s %d' % (name, i), segment, [root] + list(tip), [radius, radius * 0.7, radius * 0.2], mat, count=5, steps=5, **kw)


def root_foot(name, segment, x, y, side, size, mat='root', toes=((-38, 1.0), (0, 1.15), (40, 0.95), (165, 0.7))):
    """Toes of root splayed on the floor under an ankle."""
    for i, (turn, long) in enumerate(toes):
        a = math.radians(-90 + turn * side)
        d = V(math.cos(a), math.sin(a), 0)
        base = V(x, y, size * 0.62)
        limb('%s toe %d' % (name, i), segment, [base, base + d * size * 0.62 * long + V(0, 0, -size * 0.12),
             V(x, y, 0.006) + d * size * 1.25 * long + V(0, 0, size * 0.08)],
             [size * 0.46, size * 0.36, size * 0.1], mat, count=5, steps=4)


def root_fist(name, segment, c, side, size, mat='root', stone=False):
    """A fist of knotted root, or a stone gripped in one."""
    c = Vector(c)
    if stone:
        hull(name + ' stone', segment, c, (size * 0.92, size * 0.88, size * 0.84), (10, 20, 30 * side), 'stone', boxy=2.8,
             count=13, merge=16, bevel=0.1)
    else:
        hull(name + ' knot', segment, c, (size * 0.82, size * 0.8, size * 0.78), (0, 0, 15 * side), mat, boxy=2.8, count=13,
             merge=16, bevel=0.1)
    top = c + V(0, 0.01, size * 0.95)
    for i, a in enumerate((-150, -100, -50, 10, 95)):
        r = math.radians(a if side > 0 else 180 - a)
        d = V(math.cos(r), math.sin(r), 0)
        tip = c + d * size * 0.62 + V(0, -size * 0.25, -size * 0.8)
        limb('%s finger %d' % (name, i), segment, [top + d * size * 0.2, c + d * size * 1.02 + V(0, 0, size * 0.3),
             c + d * size * 1.0 + V(0, 0, -size * 0.35), tip], [size * 0.3, size * 0.3, size * 0.25, size * 0.1], mat, count=5,
             steps=6)


# ---------------------------------------------------------------------------------------------------------------------
# The Stump (the Grunt)
# ---------------------------------------------------------------------------------------------------------------------
def build_stump():
    humanoid(GRUNT_JOINTS)
    trunk('Trunk', 'spine', [(0.31, 0, 0.02, 0.215, 0.17), (0.36, 0, 0.02, 0.225, 0.18), (0.47, 0, 0.01, 0.21, 0.17),
                             (0.6, 0, 0.0, 0.228, 0.18), (0.71, 0, 0.01, 0.262, 0.21), (0.785, 0, 0.02, 0.285, 0.228),
                             (0.79, 0, 0.02, 0.243, 0.192), (0.745, 0, 0.02, 0.232, 0.184)], staves=12, seed=11, rough=0.055, stagger=0.022)
    rings_disc('Sawn top', 'spine', (0, 0.02, 0.76), 0.24, 0.19)
    # The hinge the saw never reached: a torn snag on the far side, a shoot growing from it.
    limb('Snag A', 'spine', [(0.1, 0.16, 0.74), (0.11, 0.185, 0.83), (0.135, 0.185, 0.91)], [0.055, 0.04, 0.006], 'bark', 5, 3)
    limb('Snag B', 'spine', [(0.02, 0.18, 0.74), (0.02, 0.2, 0.82), (0.0, 0.2, 0.86)], [0.05, 0.036, 0.006], 'bark', 5, 3)
    # Shelves of fungus up the flank.
    shelf('Shelf 1', 'spine', (-0.19, -0.105, 0.655), (-0.8, -0.65, 0), 0.085, tilt=-8)
    shelf('Shelf 2', 'spine', (-0.21, -0.05, 0.545), (-0.95, -0.4, 0), 0.066, tilt=6)
    shelf('Shelf 3', 'spine', (0.125, 0.17, 0.6), (0.5, 0.9, 0), 0.085, tilt=8)
    shelf('Shelf 4', 'spine', (0.03, 0.192, 0.49), (0.05, 1, 0), 0.062, tilt=-6)
    # The face, split into the bark: two hollows under a heavy brow and a crooked mouth, all burning.
    hull('Face', 'head', (0, -0.165, 0.62), (0.165, 0.06, 0.135), (6, 0, 0), 'bark', boxy=3.4, bevel=0.14)
    limb('Brow L', 'head', [(0.004, -0.23, 0.692), (0.08, -0.236, 0.722), (0.195, -0.18, 0.775)], [0.03, 0.036, 0.012], 'root', 5, 4)
    limb('Brow R', 'head', [(-0.004, -0.23, 0.692), (-0.08, -0.236, 0.718), (-0.19, -0.18, 0.76)], [0.03, 0.036, 0.012], 'root', 5, 4)
    for side, s in ((1, 'L'), (-1, 'R')):
        tag(blob('Socket ' + s, 'head', (0.077 * side, -0.216, 0.65), (0.066, 0.022, 0.044), (0, 0, -14 * side), 'groove', 2))
        glow('Eye ' + s, 'head', (0.073 * side, -0.24, 0.643), (0.042, 0.014, 0.025), (0, 16 * side, -14 * side), 'eye', 1)
    crack('Mouth', 'head', [(-0.13, -0.196, 0.56), (-0.08, -0.225, 0.535), (-0.03, -0.229, 0.56), (0.02, -0.23, 0.53),
                            (0.07, -0.226, 0.555), (0.13, -0.194, 0.535)], 0.02, (0, 1, 0))
    crack('Chest split', 'spine', [(0.03, -0.178, 0.48), (0.062, -0.173, 0.44), (0.02, -0.177, 0.4), (0.05, -0.184, 0.35)], 0.016,
          (0, 1, 0))
    crack('Back split', 'spine', [(-0.06, 0.212, 0.7), (-0.03, 0.193, 0.62), (-0.08, 0.18, 0.54), (-0.05, 0.18, 0.45)], 0.017,
          (0, -1, 0))
    glow('Collar L', 'spine', (0.225, 0.0, 0.66), (0.045, 0.07, 0.05))
    glow('Collar R', 'spine', (-0.225, 0.0, 0.66), (0.045, 0.07, 0.05))
    # A skirt of torn roots.
    for i, a in enumerate((-100, -62, -20, 25, 70, 112, 160, 205)):
        r = math.radians(a)
        d = V(math.cos(r) * 0.19, math.sin(r) * 0.155 + 0.02, 0)
        limb('Skirt %d' % i, 'pelvis', [d * 0.9 + V(0, 0, 0.36), d * 1.1 + V(0, 0, 0.28), d * 1.12 + V(0, 0, 0.2 + 0.02 * (i % 3))],
             [0.045, 0.034, 0.006], 'root', 5, 4)
    for side, s in ((1, 'L'), (-1, 'R')):
        hull('Burl ' + s, 'upper_arm.' + s, (0.335 * side, 0.015, 0.69), (0.14, 0.135, 0.125), (0, -12 * side, 14 * side), 'bark',
             boxy=2.7, count=15, merge=13, bevel=0.1)
        trunk('Arm ' + s, 'upper_arm.' + s, [(0.47, 0.385 * side, 0, 0.066, 0.066), (0.56, 0.37 * side, 0.005, 0.07, 0.07),
                                             (0.66, 0.335 * side, 0.01, 0.08, 0.08)], staves=6, seed=21 + side)
        trunk('Forearm ' + s, 'forearm.' + s, [(0.3, 0.42 * side, -0.03, 0.095, 0.092), (0.38, 0.41 * side, -0.02, 0.094, 0.092),
                                               (0.47, 0.392 * side, -0.005, 0.072, 0.072), (0.51, 0.385 * side, 0, 0.058, 0.058)],
              staves=7, seed=31 + side)
        root_fist('Fist ' + s, 'fist.' + s, (0.42 * side, -0.055, 0.215), side, 0.118)
        glow('Elbow sap ' + s, 'upper_arm.' + s, (0.387 * side, -0.004, 0.495), (0.07, 0.07, 0.022))
        glow('Wrist sap ' + s, 'forearm.' + s, (0.42 * side, -0.035, 0.305), (0.082, 0.08, 0.018))
        trunk('Leg ' + s, 'thigh.' + s, [(0.15, 0.13 * side, 0.0, 0.075, 0.075), (0.24, 0.125 * side, 0.01, 0.08, 0.08),
                                         (0.33, 0.115 * side, 0.02, 0.085, 0.08)], staves=6, seed=41 + side, mat='root')
        trunk('Shin ' + s, 'shin.' + s, [(0.05, 0.135 * side, -0.005, 0.09, 0.09), (0.11, 0.133 * side, 0, 0.074, 0.074),
                                         (0.18, 0.13 * side, 0, 0.07, 0.07)], staves=6, seed=51 + side, mat='root')
        root_foot('Foot ' + s, 'foot.' + s, 0.135 * side, -0.01, side, 0.1)
    shelf('Shoulder shelf 1', 'upper_arm.R', (-0.385, -0.03, 0.765), (-0.75, -0.5, 0.1), 0.095, tilt=-10)
    shelf('Shoulder shelf 2', 'upper_arm.R', (-0.43, -0.03, 0.69), (-0.85, -0.45, 0), 0.07, tilt=4)
    hull('Moss L', 'upper_arm.L', (0.335, 0.03, 0.785), (0.115, 0.11, 0.045), (-6, 14, 10), 'moss', boxy=2.4, count=16, merge=8,
         bevel=0.12)


def arm_strike(g, facing):
    """The foundry Grunt's blow, the arm thrown wide of the body so the swing reads from either side."""
    p = grunt_strike(g)
    p.rot['upper_arm.L'] = swing(46) @ spread(1, 52) if facing == 'front' else swing(84) @ spread(1, 16 if SET == 'grunt' else 2)
    p.rot['forearm.L'] = swing(6 if facing == 'front' else 34 if SET == 'grunt' else 60)
    return p


def arm_windup(g):
    """The near (left) fist drawn back and up over the shoulder, the weight on the back foot."""
    p = stance(g, 0.015)
    p.feet['L'] = (Vector((g.foot_x, -g.stride * 0.6, g.ankle_z)), rot(z=g.toe_out))
    p.feet['R'] = (Vector((-g.foot_x, g.stride * 0.7, g.ankle_z)), rot(z=-g.toe_out))
    p.offset += Vector((0, 0.03, 0))
    p.add('spine', rot(x=-7, z=16))
    p.add('head', rot(x=4, z=-12))
    p.add('upper_arm.L', swing(104) @ spread(1, 12))
    p.add('forearm.L', swing(66))
    p.add('upper_arm.R', swing(-14) @ spread(-1, 6))
    p.add('forearm.R', swing(18))
    return p


# ---------------------------------------------------------------------------------------------------------------------
# The Mossy Bole (the Tank)
# ---------------------------------------------------------------------------------------------------------------------
def build_bole():
    humanoid(TANK_JOINTS)
    trunk('Bole', 'spine', [(0.27, 0, 0.03, 0.24, 0.17), (0.34, 0, 0.03, 0.29, 0.2), (0.48, 0, 0.03, 0.325, 0.225),
                            (0.62, 0, 0.03, 0.33, 0.235), (0.75, 0, 0.04, 0.3, 0.215), (0.84, 0, 0.05, 0.22, 0.165)], staves=13,
          seed=7, mat='bark-tank', depth=0.1)
    # The moss: one thick cap, heavy lobes over the brow and down the back.
    for i, (c, s, r) in enumerate((((0, 0.05, 0.83), (0.27, 0.19, 0.085), (0, 0, 0)), ((0.15, -0.05, 0.8), (0.14, 0.12, 0.075), (10, 14, 0)),
                                   ((-0.15, -0.05, 0.805), (0.14, 0.12, 0.075), (10, -14, 0)), ((0.02, -0.1, 0.845), (0.13, 0.1, 0.06), (12, 0, 0)),
                                   ((0.13, 0.2, 0.74), (0.13, 0.09, 0.12), (-14, 6, 0)), ((-0.12, 0.2, 0.71), (0.14, 0.09, 0.14), (-14, -6, 0)),
                                   ((0.0, 0.24, 0.62), (0.09, 0.06, 0.11), (-10, 0, 0)))):
        hull('Moss %d' % i, 'spine', c, s, r, 'moss', boxy=2.3, count=20, merge=7, bevel=0.1, chunk='moss')
    # A few pale caps growing out of it.
    for i, (x, y, z, s) in enumerate(((0.06, 0.1, 0.9, 0.06), (-0.035, 0.13, 0.895, 0.045), (0.13, 0.03, 0.88, 0.036))):
        limb('Stem %d' % i, 'spine', [(x, y, z - 0.03), (x, y, z + s * 0.7)], [s * 0.26, s * 0.2], 'fungus', 6, 2, chunk='moss')
        obj = tag(blob('Cap %d' % i, 'spine', (x, y, z + s * 0.75), (s, s, s * 0.52), (8, 0, 0), 'fungus', 2, contour=True), 'moss')
        del obj
    # Heather in the moss: a few plum sprigs.
    for i, (x, y, z, a) in enumerate(((-0.16, -0.1, 0.86, 200), (-0.1, 0.02, 0.905, 120), (0.19, -0.06, 0.86, -30), (0.12, 0.17, 0.85, 60),
                                      (-0.14, 0.2, 0.83, 130), (0.05, -0.17, 0.875, -70))):
        for k in (-28, 28):
            t = math.radians(a + k)
            leaf('Heather %d %d' % (i, k), 'spine', (x, y, z), (math.cos(t) * 0.7, math.sin(t) * 0.7, 0.75), (0, 0, 1), 0.085, 0.042, 0.5,
                 chunk='moss')
    # The boulder it grew round, sap welling behind it, and the roots that hold it.
    glow('Behind the stone', 'spine', (0, -0.145, 0.49), (0.2, 0.085, 0.175))
    hull('Boulder', 'spine', (0.0, -0.205, 0.49), (0.165, 0.095, 0.15), (4, 8, 4), 'stone', boxy=2.7, count=15, merge=15, bevel=0.09)
    for i, (path, r) in enumerate(((((0.29, -0.07, 0.6), (0.19, -0.24, 0.58), (0.07, -0.305, 0.535), (-0.03, -0.31, 0.545)), 0.042),
                                   (((-0.29, -0.07, 0.56), (-0.19, -0.25, 0.51), (-0.08, -0.305, 0.44), (0.02, -0.305, 0.45)), 0.044),
                                   (((0.26, -0.08, 0.38), (0.15, -0.25, 0.4), (0.08, -0.3, 0.44), (0.045, -0.31, 0.49)), 0.036),
                                   (((-0.12, -0.14, 0.31), (-0.1, -0.26, 0.36), (-0.06, -0.3, 0.41)), 0.03),
                                   (((-0.17, -0.15, 0.7), (-0.13, -0.27, 0.63), (-0.09, -0.3, 0.57), (-0.095, -0.3, 0.52)), 0.032))):
        limb('Grip %d' % i, 'spine', path, [r, r * 0.95, r * 0.7, r * 0.3], 'root', 6, 8)
    # The face: sunk under the moss, small and patient.
    hull('Head', 'head', (0, -0.165, 0.725), (0.125, 0.085, 0.07), (6, 0, 0), 'bark-tank', boxy=3.2, bevel=0.12)
    limb('Brow', 'head', [(-0.14, -0.2, 0.77), (-0.05, -0.242, 0.752), (0.05, -0.242, 0.757), (0.14, -0.2, 0.78)],
         [0.018, 0.034, 0.034, 0.016], 'root', 5, 6)
    for side, s in ((1, 'L'), (-1, 'R')):
        tag(blob('Socket ' + s, 'head', (0.056 * side, -0.244, 0.708), (0.046, 0.018, 0.03), (0, 0, -10 * side), 'groove', 2))
        glow('Eye ' + s, 'head', (0.054 * side, -0.263, 0.703), (0.031, 0.012, 0.019), (0, 0, -10 * side), 'eye', 1)
    crack('Back split', 'spine', [(0.05, 0.268, 0.55), (0.02, 0.272, 0.48), (0.06, 0.262, 0.41), (0.03, 0.24, 0.35)], 0.014, (0, -1, 0))
    crack('Back split 2', 'spine', [(-0.14, 0.235, 0.54), (-0.165, 0.225, 0.46), (-0.13, 0.225, 0.4)], 0.011, (0, -1, 0))
    for i, a in enumerate((-125, -55, 0, 50, 90, 130, 180)):
        r = math.radians(a)
        d = V(math.cos(r) * 0.25, math.sin(r) * 0.18 + 0.03, 0)
        limb('Skirt %d' % i, 'pelvis', [d * 0.9 + V(0, 0, 0.33), d * 1.12 + V(0, 0, 0.24), d * 1.1 + V(0, 0, 0.15 + 0.02 * (i % 3))],
             [0.055, 0.04, 0.007], 'root', 5, 4)
    for side, s in ((1, 'L'), (-1, 'R')):
        glow('Shoulder sap ' + s, 'spine', (0.27 * side, 0.0, 0.69), (0.06, 0.08, 0.06))
        hull('Burl ' + s, 'upper_arm.' + s, (0.345 * side, 0.02, 0.735), (0.15, 0.145, 0.135), (0, -10 * side, 12 * side), 'bark-tank',
             boxy=2.7, count=16, merge=13, bevel=0.1)
        hull('Burl moss ' + s, 'upper_arm.' + s, (0.345 * side, 0.03, 0.82), (0.135, 0.13, 0.055), (0, 16 * side, 0), 'moss', boxy=2.3,
             count=18, merge=8, bevel=0.1)
        # A sawn-off bough on each shoulder.
        c = V(0.44 * side, 0.03, 0.8)
        d = V(0.8 * side, 0.0, 0.6).normalized()
        limb('Bough ' + s, 'upper_arm.' + s, [c - d * 0.08, c + d * 0.055], [0.062, 0.05], 'bark-tank', 7, 2)
        rings_disc('Bough cut ' + s, 'upper_arm.' + s, tuple(c + d * 0.062), 0.046, 0.046, (0, 53 * side, 0), bands=2, count=10)
        trunk('Arm ' + s, 'upper_arm.' + s, [(0.5, 0.425 * side, -0.01, 0.09, 0.09), (0.6, 0.405 * side, 0.0, 0.098, 0.098),
                                             (0.7, 0.37 * side, 0.01, 0.1, 0.1)], staves=7, seed=21 + side, mat='bark-tank')
        trunk('Forearm ' + s, 'forearm.' + s, [(0.31, 0.47 * side, -0.075, 0.125, 0.118), (0.4, 0.46 * side, -0.05, 0.128, 0.12),
                                               (0.5, 0.435 * side, -0.015, 0.1, 0.098), (0.55, 0.425 * side, -0.005, 0.08, 0.08)],
              staves=8, seed=31 + side, mat='bark-tank')
        root_fist('Fist ' + s, 'fist.' + s, (0.475 * side, -0.11, 0.205), side, 0.142, stone=True)
        glow('Elbow sap ' + s, 'upper_arm.' + s, (0.43 * side, -0.02, 0.525), (0.096, 0.094, 0.022))
        glow('Wrist sap ' + s, 'forearm.' + s, (0.472 * side, -0.082, 0.312), (0.11, 0.104, 0.02))
        trunk('Leg ' + s, 'thigh.' + s, [(0.16, 0.205 * side, -0.01, 0.105, 0.1), (0.25, 0.195 * side, 0.02, 0.115, 0.108),
                                         (0.34, 0.18 * side, 0.03, 0.115, 0.108)], staves=7, seed=41 + side, mat='root')
        trunk('Shin ' + s, 'shin.' + s, [(0.05, 0.22 * side, -0.01, 0.125, 0.12), (0.12, 0.215 * side, -0.01, 0.105, 0.1),
                                         (0.2, 0.21 * side, -0.01, 0.1, 0.095)], staves=7, seed=51 + side, mat='root')
        root_foot('Foot ' + s, 'foot.' + s, 0.22 * side, -0.02, side, 0.128)


# ---------------------------------------------------------------------------------------------------------------------
# The Gardener-King (the Grunt Captain)
# ---------------------------------------------------------------------------------------------------------------------
CAPTAIN_SIZE = 1.13


def build_king():
    S = CAPTAIN_SIZE
    humanoid({k: tuple(c * S for c in v) for k, v in GRUNT_JOINTS.items()})
    # An upright old bole, waisted, its bark running down into a gown of roots.
    trunk('Trunk', 'spine', [(0.3, 0, 0.03, 0.225, 0.185), (0.38, 0, 0.03, 0.205, 0.17), (0.5, 0, 0.02, 0.17, 0.145),
                             (0.64, 0, 0.01, 0.185, 0.155), (0.76, 0, 0.01, 0.185, 0.15), (0.84, 0, 0.01, 0.12, 0.1)], staves=12,
          seed=19, mat='bark-old')
    for i, a in enumerate((-118, -90, -60, -25, 10, 45, 80, 112, 150, 190, 215)):
        r = math.radians(a)
        d = V(math.cos(r) * 0.2, math.sin(r) * 0.165 + 0.03, 0)
        limb('Gown %d' % i, 'pelvis', [d * 0.85 + V(0, 0, 0.44), d * 1.12 + V(0, 0, 0.32), d * 1.35 + V(0, 0, 0.17 + 0.025 * (i % 3))],
             [0.05, 0.05, 0.008], 'bark-old', 5, 5)
    # What the leaf mantle lies on: without it the fallen mantle would be a hoop.
    hull('Mantle bed', 'spine', (0, 0.01, 0.78), (0.165, 0.135, 0.07), (0, 0, 0), 'leaf-dark', boxy=2.4, count=16, bevel=0.1, chunk='mantle')
    # The heart: one deep split down the breast, kept narrow.
    crack('Heart split', 'spine', [(0.09, -0.15, 0.7), (0.105, -0.135, 0.63), (0.075, -0.13, 0.56), (0.1, -0.135, 0.49), (0.07, -0.155, 0.41)],
          0.015, (0, 1, 0))
    crack('Heart branch', 'spine', [(-0.1, -0.147, 0.66), (-0.115, -0.13, 0.59), (-0.09, -0.125, 0.52)], 0.011, (0, 1, 0))
    crack('Back split', 'spine', [(0.03, 0.172, 0.6), (-0.02, 0.166, 0.53), (0.02, 0.175, 0.46), (-0.015, 0.195, 0.39)], 0.014, (0, -1, 0))
    # The face: a long mask of paler bark, deep eyes, a beard of lichen to the waist.
    hull('Mask', 'head', (0, -0.15, 0.855), (0.105, 0.07, 0.115), (6, 0, 0), 'bark', boxy=3.0, count=16, merge=13, bevel=0.12)
    hull('Skull', 'head', (0, -0.06, 0.88), (0.11, 0.1, 0.1), (0, 0, 0), 'bark-old', boxy=2.8, bevel=0.1)
    limb('Brow L', 'head', [(0.004, -0.216, 0.893), (0.055, -0.216, 0.914), (0.13, -0.16, 0.95)], [0.02, 0.026, 0.01], 'bark-old', 5, 4)
    limb('Brow R', 'head', [(-0.004, -0.216, 0.893), (-0.055, -0.216, 0.914), (-0.13, -0.16, 0.95)], [0.02, 0.026, 0.01], 'bark-old', 5, 4)
    limb('Nose', 'head', [(0, -0.21, 0.895), (0, -0.248, 0.835), (0, -0.225, 0.8)], [0.014, 0.024, 0.012], 'bark', 5, 4)
    for side, s in ((1, 'L'), (-1, 'R')):
        tag(blob('Socket ' + s, 'head', (0.052 * side, -0.212, 0.853), (0.045, 0.02, 0.031), (0, 0, -16 * side), 'groove', 2))
        glow('Eye ' + s, 'head', (0.05 * side, -0.233, 0.848), (0.031, 0.012, 0.0175), (0, 12 * side, -16 * side), 'eye', 1)
        limb('Moustache ' + s, 'head', [(0.008 * side, -0.232, 0.8), (0.06 * side, -0.215, 0.785), (0.1 * side, -0.185, 0.72)],
             [0.022, 0.024, 0.005], 'lichen', 5, 5)
    for i, (x, long) in enumerate(((-0.07, 0.17), (-0.036, 0.26), (0.0, 0.31), (0.036, 0.25), (0.07, 0.16))):
        limb('Beard %d' % i, 'head', [(x, -0.2, 0.79), (x * 1.25, -0.232, 0.79 - long * 0.5), (x * 0.7, -0.215, 0.79 - long)],
             [0.03, 0.032, 0.005], 'lichen', 5, 5)
    # The crown: pale antlers, swept wide, and bell-flowers hung from their tines.
    for side, s in ((1, 'L'), (-1, 'R')):
        beam = [(0.055 * side, -0.05, 0.95), (0.15 * side, -0.02, 1.02), (0.25 * side, -0.03, 1.06), (0.3 * side, -0.05, 1.16)]
        limb('Beam ' + s, 'head', beam, [0.03, 0.026, 0.02, 0.005], 'antler', 6, 8, chunk='crown.' + s)
        for k, (root, mid, tip, r) in enumerate((((0.085, -0.045, 0.975), (0.09, -0.09, 1.04), (0.075, -0.1, 1.1), 0.017),
                                                 ((0.16, -0.02, 1.025), (0.165, -0.03, 1.1), (0.145, -0.04, 1.165), 0.017),
                                                 ((0.235, -0.028, 1.052), (0.33, -0.05, 1.05), (0.375, -0.07, 1.1), 0.015))):
            limb('Tine %s %d' % (s, k), 'head', [V(p[0] * side, p[1], p[2]) for p in (root, mid, tip)], [r, r * 0.8, 0.003], 'antler', 5, 5,
                 chunk='crown.' + s)
        for k, (x, y, z, size) in enumerate(((0.345, -0.06, 1.045, 0.075), (0.2, -0.045, 1.03, 0.062))):
            c = V(x * side, y, z)
            limb('Stalk %s %d' % (s, k), 'head', [c + V(0, 0, 0.012), c + V(0.006 * side, -0.01, -0.03)], [0.006, 0.005], 'root', 4, 2,
                 chunk='crown.' + s)
            bell('Bell %s %d' % (s, k), 'head', c + V(0.006 * side, -0.01, -0.028), (0.12 * side, -0.12, -1), size, chunk='crown.' + s)
    # The mantle: two courses of plum leaves over the shoulders and down the back.
    for row, (count, z, rx, ry, long, wide, drop) in enumerate(((13, 0.75, 0.205, 0.165, 0.21, 0.135, 0.95), (11, 0.85, 0.12, 0.1, 0.2, 0.13, 0.5))):
        for i in range(count):
            a = math.radians(-58 + (296 * i / (count - 1)))
            d = V(math.cos(a), math.sin(a), 0)
            base = V(d.x * rx, d.y * ry + 0.015, z)
            leaf('Mantle %d %d' % (row, i), 'spine', base, d * (1.0 if row else 0.9) + V(0, 0, -drop), d + V(0, 0, 1.0), long, wide, 0.32,
                 'leaf' if (i + row) % 3 else 'leaf', chunk='mantle')
    for side, s in ((1, 'L'), (-1, 'R')):
        hull('Burl ' + s, 'upper_arm.' + s, (0.34 * side, 0.015, 0.775), (0.115, 0.115, 0.115), (0, -10 * side, 14 * side), 'bark-old',
             boxy=2.7, count=15, merge=13, bevel=0.1)
        for k, (a, up) in enumerate(((-100, 0.0), (-50, 0.02), (0, 0.03), (50, 0.02), (105, 0.0))):
            r = math.radians(a if side > 0 else 180 - a)
            d = V(math.cos(r), math.sin(r), 0)
            leaf('Pauldron %s %d' % (s, k), 'upper_arm.' + s, V(0.33 * side, 0.015, 0.905) + d * 0.02, d + V(0, 0, -0.22), d + V(0, 0, 1.1), 0.215, 0.14,
                 0.62)
        glow('Shoulder sap ' + s, 'spine', (0.225 * side, 0.0, 0.7), (0.04, 0.055, 0.045))
        trunk('Arm ' + s, 'upper_arm.' + s, [(0.53, 0.435 * side, 0, 0.066, 0.066), (0.63, 0.418 * side, 0.005, 0.072, 0.072),
                                             (0.74, 0.375 * side, 0.01, 0.078, 0.078)], staves=6, seed=21 + side, mat='bark-old')
        trunk('Forearm ' + s, 'forearm.' + s, [(0.335, 0.475 * side, -0.035, 0.108, 0.104), (0.43, 0.463 * side, -0.022, 0.1, 0.098),
                                               (0.53, 0.443 * side, -0.006, 0.074, 0.074), (0.575, 0.435 * side, 0, 0.062, 0.062)],
              staves=7, seed=31 + side, mat='bark-old')
        root_fist('Fist ' + s, 'fist.' + s, (0.475 * side, -0.06, 0.245), side, 0.13, mat='bark-old')
        glow('Elbow sap ' + s, 'upper_arm.' + s, (0.437 * side, -0.004, 0.56), (0.072, 0.072, 0.022))
        glow('Wrist sap ' + s, 'forearm.' + s, (0.475 * side, -0.04, 0.342), (0.094, 0.09, 0.02))
        trunk('Leg ' + s, 'thigh.' + s, [(0.17, 0.147 * side, 0.0, 0.082, 0.082), (0.27, 0.14 * side, 0.01, 0.088, 0.086),
                                         (0.37, 0.13 * side, 0.02, 0.09, 0.086)], staves=6, seed=41 + side, mat='root')
        trunk('Shin ' + s, 'shin.' + s, [(0.055, 0.153 * side, -0.005, 0.098, 0.098), (0.12, 0.15 * side, 0, 0.082, 0.082),
                                         (0.2, 0.147 * side, 0, 0.078, 0.078)], staves=6, seed=51 + side, mat='root')
        root_foot('Foot ' + s, 'foot.' + s, 0.153 * side, -0.01, side, 0.11)


# ---------------------------------------------------------------------------------------------------------------------
# The Bramble Hart (the Runner): its own four-legged skeleton
# ---------------------------------------------------------------------------------------------------------------------
HART_LEGS = {                     # hip or shoulder, knee or hock, ankle, the bend's side
    'FL': (V(0.07, -0.155, 0.52), V(0.075, -0.165, 0.27), V(0.075, -0.155, 0.055), -1),
    'FR': (V(-0.07, -0.155, 0.52), V(-0.075, -0.165, 0.27), V(-0.075, -0.155, 0.055), -1),
    'HL': (V(0.075, 0.165, 0.53), V(0.08, 0.235, 0.27), V(0.08, 0.185, 0.055), 1),
    'HR': (V(-0.075, 0.165, 0.53), V(-0.08, 0.235, 0.27), V(-0.08, 0.185, 0.055), 1),
}


def build_hart():
    RIG.add('body', (0, 0.02, 0.55))
    RIG.add('chest', (0, -0.04, 0.56), 'body')
    RIG.add('neck', (0, -0.17, 0.62), 'chest')
    RIG.add('head', (0, -0.245, 0.79), 'neck')
    for k, (hip, knee, ankle, _) in HART_LEGS.items():
        RIG.add('thigh.' + k, hip, 'chest' if k[0] == 'F' else 'body')
        RIG.add('shin.' + k, knee, 'thigh.' + k)
        RIG.add('foot.' + k, ankle, 'shin.' + k)
    # The rump and the shoulders, dark hollow wood; a cage of canes between and round them, the sap burning inside.
    hull('Rump', 'body', (0, 0.14, 0.555), (0.095, 0.105, 0.095), (-8, 0, 0), 'cane-dark', boxy=2.5, count=14, merge=14, bevel=0.1)
    hull('Withers', 'chest', (0, -0.13, 0.56), (0.092, 0.1, 0.11), (6, 0, 0), 'cane-dark', boxy=2.5, count=14, merge=14, bevel=0.1)
    glow('Sap heart', 'body', (0, 0.0, 0.55), (0.06, 0.105, 0.066), material='core')
    for i, a in enumerate((90, 40, 140, -5, 185, -50, 230, -90)):
        r = math.radians(a)
        o = V(math.cos(r), 0, math.sin(r))
        limb('Rib cane %d' % i, 'body', [V(0, 0.235, 0.555) + o * 0.045, V(0, 0.13, 0.565) + o * 0.108, V(0, 0.0, 0.55) + o * 0.088,
             V(0, -0.12, 0.56) + o * 0.112, V(0, -0.215, 0.6) + o * 0.05], [0.012, 0.022, 0.018, 0.022, 0.012],
             'cane' if i % 3 else 'cane-dark', 5, 9)
    for i, (y, lean) in enumerate(((-0.03, 14), (0.05, -10))):
        ring = []
        for j in range(9):
            r = 2 * math.pi * j / 8
            ring.append(V(math.cos(r) * 0.098, y + math.sin(r) * 0.03 * (1 if lean > 0 else -1), 0.55 + math.sin(r) * 0.096))
        limb('Hoop %d' % i, 'body', ring, [0.013, 0.013], 'cane', 5, 16)
    # Neck: three canes twisted together, a mane of plum leaves down its nape.
    for i in range(3):
        path = []
        for k in range(5):
            t = k / 4
            c = V(0, -0.16, 0.6).lerp(V(0, -0.255, 0.81), t) + V(0, 0.02 * math.sin(math.pi * t), 0)
            r = math.radians(120 * i + 150 * t)
            path.append(c + V(math.cos(r), math.sin(r), 0) * lerp(0.05, 0.026, t))
        limb('Neck cane %d' % i, 'neck', path, [0.036, 0.03, 0.024], 'cane' if i else 'cane-dark', 6, 7)
    for i in range(7):
        t = i / 6
        c = V(0, -0.075, 0.665).lerp(V(0, -0.215, 0.85), t)
        side = (-1, 1, -0.4, 1, -1, 0.5, 0)[i]
        leaf('Mane %d' % i, 'neck', c, V(0.45 * side, 0.9, -0.15 + 0.5 * t), V(0.3 * side, 0.2, 1), 0.13 - 0.02 * t, 0.075, 0.45, chunk='neck')
    for side in (1, -1):
        leaf('Ruff %d' % side, 'neck', (0.045 * side, -0.185, 0.64), (0.55 * side, -0.35, -0.8), (0.6 * side, -0.8, 0.3), 0.13, 0.075, 0.2)
        leaf('Ruff low %d' % side, 'neck', (0.02 * side, -0.21, 0.64), (0.12 * side, -0.4, -0.9), (0.2 * side, -0.9, 0.3), 0.14, 0.07, 0.2)
    # Head: a long narrow deer's skull of wood.
    limb('Skull', 'head', [(0, -0.225, 0.825), (0, -0.28, 0.82), (0, -0.345, 0.785), (0, -0.4, 0.755)], [0.044, 0.05, 0.034, 0.022], 'cane', 7, 5,
         wobble=0.05)
    hull('Muzzle', 'head', (0, -0.4, 0.752), (0.024, 0.024, 0.021), (0, 0, 0), 'cane-dark', boxy=2.4, count=10)
    for side, s in ((1, 'L'), (-1, 'R')):
        glow('Eye ' + s, 'head', (0.04 * side, -0.305, 0.818), (0.011, 0.02, 0.012), (12, 0, 10 * side), 'eye', 1)
        leaf('Ear ' + s, 'head', (0.035 * side, -0.24, 0.85), (0.9 * side, 0.25, 0.25), (0, -0.7, 0.7), 0.1, 0.045, 0.1)
        # The rack: briar canes swept back over the body, thorned.
        beam = [(0.022 * side, -0.245, 0.86), (0.07 * side, -0.19, 0.915), (0.135 * side, -0.13, 0.94), (0.15 * side, -0.095, 1.0)]
        limb('Beam ' + s, 'head', beam, [0.019, 0.016, 0.012, 0.003], 'antler', 5, 8)
        for k, (a, b) in enumerate((((0.05 * side, -0.215, 0.895), (0.045 * side, -0.25, 0.965)),
                                    ((0.095 * side, -0.165, 0.928), (0.09 * side, -0.165, 1.0)),
                                    ((0.13 * side, -0.135, 0.94), (0.2 * side, -0.14, 0.965)))):
            limb('Tine %s %d' % (s, k), 'head', [a, b], [0.0115, 0.002], 'antler', 5, 3)
    # Tail: a tuft of leaf.
    leaf('Tail 0', 'body', (0, 0.235, 0.6), (0.1, 0.75, 0.35), (0, -0.4, 1), 0.12, 0.065, 0.5)
    leaf('Tail 1', 'body', (0, 0.235, 0.59), (-0.25, 0.9, -0.1), (0, 0.1, 1), 0.11, 0.06, 0.5)
    for k, (hip, knee, ankle, bend) in HART_LEGS.items():
        fore = k[0] == 'F'
        side = 1 if k[1] == 'L' else -1
        limb('Haunch ' + k, 'thigh.' + k, [hip + V(-0.012 * side, 0, 0.035), hip.lerp(knee, 0.4) + V(0.006 * side, 0.01 * bend, 0), knee],
             [0.052, 0.045, 0.02] if fore else [0.066, 0.056, 0.02], 'cane', 6, 5)
        limb('Shank ' + k, 'shin.' + k, [knee + V(0, 0, 0.012), knee.lerp(ankle, 0.5), ankle], [0.023, 0.0155, 0.0165], 'cane-dark', 6, 4)
        limb('Hoof ' + k, 'foot.' + k, [ankle + V(0, 0, 0.012), ankle + V(0, -0.012, -0.05)], [0.019, 0.027], 'groove', 6, 2, wobble=0.03)
        limb('Knee thorn ' + k, 'shin.' + k, [knee, knee + V(0.01 * side, 0.055 * bend, 0.03)], [0.013, 0.002], 'antler', 5, 2)
        glow('Joint sap ' + k, 'shin.' + k, tuple(knee + V(0, -0.012 * bend, 0.004)), (0.02, 0.019, 0.017), subdivisions=1)
        if not fore:
            limb('Vine ' + k, 'thigh.' + k, [hip + V(0.05 * side, -0.03, 0.02), hip.lerp(knee, 0.35) + V(0.056 * side, 0.02, 0),
                 hip.lerp(knee, 0.65) + V(0.02 * side, 0.05, 0)], [0.009, 0.011, 0.004], 'cane-dark', 5, 5)


class HartPose(Pose):
    """Hooves by name (`hoof`): each a target for the ankle and the pastern's pitch."""

    def __init__(self):
        super().__init__()
        self.hoof = {}


def solve_hart(pose):
    G, W, pending = {}, {}, {}
    for s in RIG.order:
        parent = RIG.parent[s]
        Gp = G[parent] if parent else Matrix.Identity(4)
        Wp = W[parent] if parent else Matrix.Identity(3)
        k = s.split('.')[-1]
        if s.startswith('thigh') and k in pose.hoof:
            target, pitch_deg = pose.hoof[k]
            hip0, knee0, ankle0, bend = HART_LEGS[k]
            hip = Gp @ hip0
            pole = V(0, bend, 0.1)
            l1, l2 = (knee0 - hip0).length, (ankle0 - knee0).length
            knee, ankle, hinge = two_bone(hip, Vector(target), l1, l2, pole)
            _, _, rest_hinge = two_bone(hip0, ankle0, l1, l2, pole)
            pending['thigh.' + k] = frame_from(knee - hip, hinge) @ frame_from(knee0 - hip0, rest_hinge).transposed()
            pending['shin.' + k] = frame_from(ankle - knee, hinge) @ frame_from(ankle0 - knee0, rest_hinge).transposed()
            pending['foot.' + k] = rot(x=pitch_deg)
        j = RIG.joint[s]
        R = Wp.inverted() @ pending[s] if s in pending else pose.rot.get(s, Matrix.Identity(3))
        D = Matrix.Translation(j) @ R.to_4x4() @ Matrix.Translation(-j)
        if parent is None:
            D = Matrix.Translation(pose.offset) @ D
        G[s] = Gp @ D
        W[s] = Wp @ R
    return G, W


def hart(offset=(0, 0, 0), body=0.0, neck=0.0, head=0.0, hooves=None, roll=0.0, chest=0.0):
    p = HartPose()
    p.offset = Vector(offset)
    p.add('body', rot(x=body, y=roll))
    p.add('chest', rot(x=chest))
    p.add('neck', rot(x=neck))
    p.add('head', rot(x=head))
    for k, v in (hooves or {}).items():
        x = HART_LEGS[k][2].x
        p.hoof[k] = (V(x, v[0], v[1]), v[2] if len(v) > 2 else 0)
    return p


STAND = {'FL': (-0.155, 0.055), 'FR': (-0.125, 0.055), 'HL': (0.2, 0.055), 'HR': (0.165, 0.055)}


def hart_poses():
    poses = {
        'idle': hart((0, 0, -0.012), 0, 0, 2, STAND),
        # A bounding run: flung long, then gathered, then long again on the other lead.
        'step-a': hart((0, 0, -0.06), -2, 20, -10, {'FL': (-0.33, 0.075, -24), 'FR': (-0.25, 0.12, -10), 'HL': (0.32, 0.08, 40), 'HR': (0.26, 0.06, 30)}, chest=2),
        'pass-a': hart((0, 0, -0.01), 4, 8, 0, {'FL': (-0.06, 0.17, 60), 'FR': (-0.1, 0.055, 6), 'HL': (0.02, 0.11, -10), 'HR': (0.1, 0.16, 30)}, chest=-6),
        'step-b': hart((0, 0, -0.05), 1, 17, -8, {'FL': (-0.23, 0.1, -10), 'FR': (-0.33, 0.07, -24), 'HL': (0.25, 0.06, 30), 'HR': (0.32, 0.09, 40)}, chest=0),
        'pass-b': hart((0, 0, -0.015), 2, 10, 0, {'FL': (-0.1, 0.055, 6), 'FR': (-0.05, 0.18, 60), 'HL': (0.11, 0.15, 30), 'HR': (0.03, 0.11, -10)}, chest=-4),
        # The butt: thrown forward off the haunches, the rack levelled at the target.
        'strike': hart((0, 0.13, -0.05), 6, 40, 34, {'FL': (-0.15, 0.06, -10), 'FR': (-0.06, 0.055, -4), 'HL': (0.4, 0.07, 40), 'HR': (0.33, 0.055, 26)}, chest=4),
        # Drawn back on its haunches, chin tucked, one hoof pawing.
        'windup': hart((0, 0.07, -0.1), -12, 24, 26, {'FL': (-0.2, 0.17, 50), 'FR': (-0.17, 0.055, -6), 'HL': (0.22, 0.055, 4), 'HR': (0.16, 0.055, 4)}, chest=-2),
    }
    # Its own death: struck and reared; its forelegs folding; down on its chest; then curled on the floor as a fawn
    # lies, its head coming round to its flank; the sap going out.
    d0 = hart((0, 0.1, -0.03), -22, -10, -8, {'FL': (-0.17, 0.33, 50), 'FR': (-0.13, 0.24, 60), 'HL': (0.23, 0.055, 0), 'HR': (0.17, 0.055, 0)})
    d0.lava = 1.6
    d1 = hart((0, -0.02, -0.19), 14, 44, -10, {'FL': (-0.1, 0.07, 80), 'FR': (-0.06, 0.06, 80), 'HL': (0.17, 0.055, 6), 'HR': (0.11, 0.055, 6)})
    d1.lava = 1.3
    d2 = hart((0, -0.27, -0.31), 10, 56, -30, {'FL': (-0.44, 0.05, 60), 'FR': (-0.38, 0.045, 60), 'HL': (-0.07, 0.055, 30), 'HR': (-0.12, 0.055, 30)}, roll=12)
    d2.lava = 1.15

    def curled(offset, neck, turn, roll, lava):
        q = hart(offset, 0, 0, 0, None, roll=roll)
        q.rot['neck'] = rot(z=turn * 0.5) @ rot(x=neck)
        q.rot['head'] = rot(z=turn * 0.5) @ rot(x=-neck * 0.55)
        for k, (a, b) in {'FL': (-62, 142), 'FR': (-46, 136), 'HL': (-52, 128), 'HR': (-40, 120)}.items():
            b = b if k[0] == 'F' else -b
            q.add('thigh.' + k, rot(x=a if k[0] == 'F' else -a * 0.3))
            q.add('shin.' + k, rot(x=b))
        q.lava, q.lie = lava, True
        return q
    d3 = curled((0, -0.33, -0.4), 62, 34, 16, 1.0)
    d4 = curled((0, -0.34, -0.42), 78, 62, 22, 0.12)
    for k, d in enumerate((d0, d1, d2, d3, d4)):
        poses['dying-%d' % k] = d
    poses['death-collapse'] = curled((0, 0, -0.42), 70, 50, 20, 0.85)
    poses['death-cool'] = curled((0, 0, -0.42), 78, 62, 22, 0.18)
    return poses


# ---------------------------------------------------------------------------------------------------------------------
# The Seed-Pod Beetle (the Cinder Mite)
# ---------------------------------------------------------------------------------------------------------------------
MITE_LEGS = {'L0': (1, -34), 'L1': (1, 4), 'L2': (1, 42), 'R0': (-1, -34), 'R1': (-1, 4), 'R2': (-1, 42)}


def pod_half(name, segment, side):
    """One valve of the pod: a ribbed half shell, dark and glossy outside, pale inside, its end drawn out into a style
    that curls up over the back."""
    rows, cols = 10, 7
    outer, inner = [], []
    for k in range(rows):
        t = k / (rows - 1)
        y = lerp(-0.15, 0.15, t)
        w = math.sin(math.pi * (0.09 + 0.83 * t)) ** 0.62
        for i in range(cols):
            u = i / (cols - 1)
            a = lerp(-92, 84, u)
            rib = 1 + 0.05 * math.cos(u * math.pi * 6)
            r = math.radians(a)
            c = V(side * 0.006, y, 0.185 + 0.025 * t)
            p = c + V(side * math.cos(r) * 0.142 * w * rib, 0, math.sin(r) * 0.118 * w * rib)
            outer.append(p)
            inner.append(c + (p - c) * 0.84)
    verts = outer + inner
    n = len(outer)
    faces, midx = [], []
    for k in range(rows - 1):
        for i in range(cols - 1):
            a, b, c, d = k * cols + i, k * cols + i + 1, (k + 1) * cols + i + 1, (k + 1) * cols + i
            faces += [(a, b, c, d), (n + d, n + c, n + b, n + a)]
            midx += [0, 1]
    for k in range(rows - 1):
        for i in (0, cols - 1):
            a, d = k * cols + i, (k + 1) * cols + i
            faces.append((a, d, n + d, n + a))
            midx.append(1)
    for i in range(cols - 1):
        for k in (0, rows - 1):
            a, b = k * cols + i, k * cols + i + 1
            faces.append((a, b, n + b, n + a))
            midx.append(1)
    part(name, segment, verts, faces, ('pod', 'pod-lining'), midx)
    limb(name + ' style', segment, [(0.045 * side, 0.12, 0.215), (0.06 * side, 0.18, 0.265), (0.085 * side, 0.185, 0.325), (0.075 * side, 0.145, 0.355)],
         [0.034, 0.024, 0.014, 0.004], 'pod', 6, 7)


def build_beetle():
    RIG.add('body', (0, 0.0, 0.13))
    RIG.add('head', (0, -0.13, 0.15), 'body')
    RIG.add('valve.a', (0.0, 0.02, 0.07), 'body')
    RIG.add('valve.b', (0.0, 0.02, 0.07), 'body')
    for k, (side, turn) in MITE_LEGS.items():
        RIG.add('leg ' + k, (0.07 * side, 0.095 * turn / 42, 0.115), 'body')
    hull('Belly', 'body', (0, 0.01, 0.12), (0.09, 0.125, 0.05), (0, 0, 0), 'cane-dark', boxy=2.5, count=14, bevel=0.1)
    pod_half('Valve L', 'valve.a', 1)
    pod_half('Valve R', 'valve.b', -1)
    glow('Ember', 'body', (0, 0.0, 0.205), (0.062, 0.105, 0.082), material='core')
    for i, (x, y, z) in enumerate(((0.022, -0.055, 0.275), (-0.02, 0.0, 0.285), (0.018, 0.05, 0.282))):
        hull('Seed %d' % i, 'body', (x, y, z), (0.022, 0.028, 0.02), (20, 0, 30 * i), 'pod', boxy=2.2, count=9, chunk='seed %d' % i)
    # The down it means to sow: packed away until the pod goes off.
    burst_only = lambda p: getattr(p, 'burst', None) is not None and p.burst < 1.01 and not getattr(p, 'gather', None)
    for i, (x, y, z, s) in enumerate(((0.03, 0.05, 0.3, 0.036), (-0.04, 0.02, 0.3, 0.032), (0.0, 0.1, 0.3, 0.03), (0.01, -0.06, 0.3, 0.034))):
        kw = dict(chunk='tuft %d' % i, show=burst_only)
        limb('Stalk %d' % i, 'body', [(x, y, z - 0.07), (x, y, z)], [0.005, 0.005], 'antler', 4, 2, **kw)
        for k, d in enumerate(((0.75, 0.1, 0.7), (-0.75, 0.1, 0.7), (0.0, 0.1, 1))):
            leaf('Down %d %d' % (i, k), 'body', (x, y, z - 0.012), d, (0, -1, 0.3), s * 1.7, s, -0.2, 'petal', **kw)
    hull('Head', 'head', (0, -0.172, 0.14), (0.068, 0.058, 0.056), (0, 0, 0), 'cane-dark', boxy=2.6, count=14, bevel=0.1)
    for side, s in ((1, 'L'), (-1, 'R')):
        glow('Eye ' + s, 'head', (0.036 * side, -0.222, 0.155), (0.021, 0.013, 0.017), (0, 0, 0), 'eye', 1)
        limb('Horn ' + s, 'head', [(0.035 * side, -0.205, 0.115), (0.075 * side, -0.25, 0.105), (0.04 * side, -0.285, 0.12)], [0.018, 0.015, 0.003],
             'antler', 5, 4)
    for k, (side, turn) in MITE_LEGS.items():
        a = math.radians(turn)
        d = V(math.cos(a) * side, math.sin(a), 0)
        h = RIG.joint['leg ' + k]
        limb('Leg ' + k, 'leg ' + k, [h, h + d * 0.085 + V(0, 0, 0.012), h + d * 0.13 + V(0, 0, -0.05), h + d * 0.14 + V(0, 0, -0.108)],
             [0.028, 0.026, 0.02, 0.008], 'root', 6, 6)


def beetle(open_=13, back=0, lean=0, offset=(0, 0, 0), legs=None, head=0, lava=1.0):
    p = Pose()
    p.offset = Vector(offset)
    p.add('body', rot(x=lean))
    p.add('head', rot(x=head))
    p.add('valve.a', rot(y=open_, x=back))
    p.add('valve.b', rot(y=-open_, x=back))
    for k, (turn, lift) in (legs or {}).items():
        side = MITE_LEGS[k][0]
        p.add('leg ' + k, rot(z=turn * side) @ rot(y=-lift * side))
    p.lava = lava
    return p


A_TRIPOD, B_TRIPOD = ('L0', 'R1', 'L2'), ('R0', 'L1', 'R2')


def tripod(first):
    legs = {}
    for k in MITE_LEGS:
        legs[k] = (-20, 13) if k in first else (17, 0)
    return legs


def beetle_poses():
    poses = {
        'idle': beetle(13),
        'step-a': beetle(16, 0, 2, (0.006, 0, 0.014), tripod(A_TRIPOD)),
        'step-b': beetle(10, 0, -1, (-0.006, 0, 0.004), tripod(B_TRIPOD)),
        # The snap: up on its hind legs, the valves flung wide over the ember.
        'strike': beetle(34, 0, -9, (0, -0.04, 0.02), {'L0': (-26, 30), 'R0': (-26, 30), 'L2': (16, 0), 'R2': (16, 0)}, head=-14, lava=1.2),
        'windup': beetle(3, 0, 7, (0, 0.03, -0.022), {'L0': (-8, 8), 'R0': (-8, 8), 'L2': (6, 6), 'R2': (6, 6)}, head=16, lava=1.25),
        'dying-0': beetle(20, 0, -3, (0, 0, 0.012), None, head=-10, lava=1.8),
        'dying-1': beetle(2, 0, 4, (0, 0, -0.03), {k: (0, 14) for k in MITE_LEGS}, head=20, lava=1.5),
    }
    for k, t in enumerate((0.12, 0.3, 0.52, 0.78, 1.0)):
        p = beetle(24, 0, 0, lava=(1.7, 1.3, 1.0, 0.6, 0.15)[k])
        p.burst = t
        poses['dying-%d' % (k + 2)] = p
    for name, lava in (('death-break', 1.0), ('death-embers', 0.35)):
        p = beetle(40, 0, 0, lava=lava)
        p.burst = 1.0
        p.gather = 0.42 if name == 'death-break' else 0.36
        poses[name] = p
    return poses


# ---------------------------------------------------------------------------------------------------------------------
# Falling apart: every chunk (a segment, or a named piece of one) falls by itself, from where the pose holds it
# ---------------------------------------------------------------------------------------------------------------------
def chunk_parts():
    chunks = {}
    for obj, segment, rest in PARTS:
        chunks.setdefault(INFO[obj.name]['chunk'], []).append((obj, segment, rest))
    return chunks


def corners(items, frames):
    out = []
    for obj, segment, rest in items:
        M = frames[segment] @ rest
        out.extend(M @ Vector(c) for c in obj.bound_box)
    return out


FALL = {
    # chunk -> (delay, x, y, the height its underside rests at, turn x, y, z)
    'grunt': {
        'spine': (0.1, 0.02, -0.02, 0.0, 74, 0, 18), 'pelvis': (0.0, -0.02, 0.1, 0.0, 14, 0, 0), 'head': (0.05, -0.12, -0.24, 0.0, 34, 14, -20),
        'upper_arm.L': (0.0, 0.36, 0.05, 0.0, 10, 62, 0), 'upper_arm.R': (0.05, -0.36, 0.08, 0.0, -14, -66, 0),
        'forearm.L': (0.0, 0.42, -0.14, 0.0, 70, 20, 40), 'forearm.R': (0.0, -0.4, -0.12, 0.0, 64, -20, -50),
        'fist.L': (0.0, 0.28, -0.22, 0.0, 30, 10, 0), 'fist.R': (0.0, -0.3, -0.2, 0.0, 26, -20, 0),
        'thigh.L': (0.0, 0.2, 0.12, 0.0, 74, 0, -30), 'thigh.R': (0.0, -0.22, 0.14, 0.0, 74, 0, 40),
    },
    'tank': {
        'spine': (0.12, 0.0, 0.0, 0.0, 62, 0, 14), 'pelvis': (0.0, 0.0, 0.14, 0.0, 10, 0, 0), 'head': (0.05, 0.05, -0.3, 0.0, 30, 10, 0),
        'moss': (0.12, 0.05, -0.31, 0.16, 58, 0, 14),
        'upper_arm.L': (0.0, 0.42, 0.08, 0.0, 10, 60, 0), 'upper_arm.R': (0.05, -0.42, 0.1, 0.0, -14, -64, 0),
        'forearm.L': (0.0, 0.46, -0.12, 0.0, 70, 20, 40), 'forearm.R': (0.0, -0.46, -0.1, 0.0, 64, -20, -50),
        'fist.L': (0.0, 0.34, -0.26, 0.0, 30, 10, 0), 'fist.R': (0.0, -0.36, -0.24, 0.0, 26, -20, 0),
        'thigh.L': (0.0, 0.24, 0.16, 0.0, 74, 0, -30), 'thigh.R': (0.0, -0.26, 0.18, 0.0, 74, 0, 40),
    },
    'captain': {
        'spine': (0.12, 0.03, 0.0, 0.0, 76, 0, -16), 'pelvis': (0.0, 0.0, 0.12, 0.0, 10, 0, 0), 'head': (0.08, -0.06, -0.3, 0.02, 24, 16, -14),
        'crown.L': (0.2, 0.3, -0.24, 0.0, 30, 40, 30), 'crown.R': (0.16, -0.34, -0.2, 0.0, 30, -46, -30), 'mantle': (0.16, 0.04, 0.06, 0.16, 26, 6, 10),
        'upper_arm.L': (0.0, 0.38, 0.08, 0.0, 10, 60, 0), 'upper_arm.R': (0.05, -0.38, 0.1, 0.0, -14, -64, 0),
        'forearm.L': (0.0, 0.46, -0.1, 0.0, 70, 20, 40), 'forearm.R': (0.0, -0.45, -0.06, 0.0, 64, -20, -50),
        'fist.L': (0.0, 0.42, -0.24, 0.0, 30, 10, 0), 'fist.R': (0.0, -0.44, -0.2, 0.0, 26, -20, 0),
        'thigh.L': (0.0, 0.2, 0.16, 0.0, 74, 0, -30), 'thigh.R': (0.0, -0.22, 0.18, 0.0, 74, 0, 40),
    },
}


def crumble(G, t, spread=1.0):
    """Each chunk's own transform at t (0 standing, 1 lying): a straight fall under gravity after its delay, sliding
    out to its place and turning as it goes, never through the floor."""
    table = FALL[SET]
    out = {}
    for name, items in chunk_parts().items():
        pts = corners(items, G)
        centre = sum(pts, Vector()) / len(pts)
        rng = random.Random(name)
        delay, x, y, base, tx, ty, tz = table.get(name, (0.0, centre.x * 1.05 + rng.uniform(-0.04, 0.04), centre.y * 0.9, 0.0,
                                                         rng.uniform(-30, 30), rng.uniform(-30, 30), rng.uniform(-40, 40)))
        u = max(0.0, min(1.0, (t - delay) / (1.0 - delay)))
        ease = u * u * 0.55 + u * 0.45
        turn = rot(x=tx * ease, y=ty * ease, z=tz * ease).to_4x4()
        spin = turn @ Matrix.Translation(-centre)
        flat = min((spin @ p).z for p in pts)
        goal_z = base + 0.004 - flat
        drop = min(1.0, (u / 0.82) ** 2)
        at = V(lerp(centre.x, x * spread, ease), lerp(centre.y, y * spread, ease), max(goal_z, lerp(centre.z, goal_z, drop)))
        out[name] = Matrix.Translation(at) @ spin
    return out


def burst(G, t, gather=1.0):
    """The pod goes off: the valves thrown to either side, legs and seeds out round them, the down floating up; all of
    it falls and lies still. The ember shrinks where it stood."""
    out = {}
    order = sorted(chunk_parts())
    for i, name in enumerate(order):
        items = chunk_parts()[name]
        pts = corners(items, G)
        centre = sum(pts, Vector()) / len(pts)
        rng = random.Random(name + 'x')
        reach, height, base = rng.uniform(0.3, 0.4), rng.uniform(0.12, 0.26), 0.0
        a = i * 2.399 + rng.uniform(-0.3, 0.3)
        spin_to = (rng.uniform(-160, 160), rng.uniform(-160, 160), rng.uniform(-90, 90))
        if name == 'valve.a':
            a, reach, height, spin_to = math.radians(-8), 0.33, 0.2, (0, 96, 24)
        elif name == 'valve.b':
            a, reach, height, spin_to = math.radians(188), 0.33, 0.16, (0, -100, -30)
        elif name == 'body':
            a, reach, height, spin_to = 0, 0.0, 0.0, (0, 0, 0)
        elif name == 'head':
            a, reach, height, spin_to = math.radians(-100), 0.27, 0.12, (60, 20, 30)
        elif name.startswith('tuft'):
            height, reach, spin_to = 0.3, 0.2, (20, 30 * (-1) ** i, 0)
        else:
            # Of a few ways to land, the flattest.
            def tall(e):
                m = rot(*e)
                zs = [(m @ (p - centre)).z for p in pts]
                return max(zs) - min(zs)
            spin_to = min(((rng.uniform(-160, 160), rng.uniform(-160, 160), rng.uniform(-90, 90)) for _ in range(12)), key=tall)
        d = V(math.cos(a), math.sin(a) * 0.6, 0) * reach * gather
        slide = 1 - (1 - t) ** 2
        turn = rot(x=spin_to[0] * slide, y=spin_to[1] * slide, z=spin_to[2] * slide).to_4x4()
        spin = turn @ Matrix.Translation(-centre)
        flat = min((spin @ p).z for p in pts)
        z = centre.z * (1 - t) + 4 * height * t * (1 - t)
        out[name] = Matrix.Translation(V(centre.x * (1 - slide) + d.x * slide, centre.y * (1 - slide) + d.y * slide, max(z, base + 0.004 - flat))) @ spin
    return out


# ---------------------------------------------------------------------------------------------------------------------
# The poses of each set, by the names its files carry
# ---------------------------------------------------------------------------------------------------------------------
def heap_poses(g, falls):
    """The Stump's and the King's: the golem's walk and strike, the raised fist, and a death that comes apart."""
    poses = golem_poses(g, grunt_strike)
    poses['strike'] = {'front': arm_strike(g, 'front'), 'rear': arm_strike(g, 'rear')}
    poses['windup'] = arm_windup(g)
    for k, t in enumerate(falls):
        p = stance(g, 0.0)
        p.add('spine', rot(x=-10 if k == 0 else 4))
        p.add('head', rot(x=-12))
        for side, s in ((1, 'L'), (-1, 'R')):
            p.add('upper_arm.' + s, spread(side, -7) @ swing(-10))
        p.fall = t if t > 0 else None
        p.lava = 1.7 if t == 0 else lerp(1.5, 0.15, t)
        poses['dying-%d' % k] = p
    for name, lava, t in (('death-collapse', 0.85, 0.94), ('death-cool', 0.15, 1.0)):
        p = stance(g, 0.0)
        p.pile = None
        p.fall = t
        p.squeeze = 0.86
        p.lava = lava
        poses[name] = p
    return poses


def bole_poses():
    g = Gait(0.2, 0.085, 0.06, 0.045, 0.03, 0.045, 12, 6, 7, toe_out=10)
    poses = tank_poses()
    poses['windup'] = {'front': tank_windup(g, 'front'), 'rear': tank_windup(g, 'rear')}
    for k in range(5):
        poses['dying-%d' % k] = tank_dying(k + 1, g)
        poses['dying-%d' % k].pile = None
        poses['dying-%d' % k].lie = k >= 3
    for name, lava, t in (('death-collapse', 0.85, 0.94), ('death-cool', 0.15, 1.0)):
        p = stance(g, 0.0)
        p.fall, p.lava, p.squeeze = t, lava, 0.8
        poses[name] = p
    return poses


SETS = {
    # the raw canvas and its pivot: the pack step crops each frame to its file's own canvas about this point
    'grunt': dict(facings=FACINGS, scale=0.9, up={'front': 4, 'rear': 3}),
    'captain': dict(facings=FACINGS, scale=0.9, up={'front': 5, 'rear': 3}),
    'tank': dict(facings=FACINGS, scale=0.95, up={'front': 1, 'rear': 2}),
    'runner': dict(facings={'front': 230, 'rear': 130}, scale=0.87, up={'front': 2, 'rear': 5}),
    # The Mite's canvas keeps the painted import's pivot, which is not on a texel corner.
    'mite': dict(facings={'front': 236, 'rear': 126}, scale=0.85, up={'front': 14, 'rear': 15, 'death': 7}),
}
CANVAS, PIVOT = (416, 336), (208, 128)
if SET == 'grunt':
    build_stump()
    POSE_SET = heap_poses(Gait(0.135, 0.075, 0.07, 0.06, 0.018, 0.02, 17, 4, 4), (0.0, 0.27, 0.5, 0.72, 0.9, 1.0))
elif SET == 'captain':
    build_king()
    POSE_SET = heap_poses(Gait(0.165, 0.08, 0.075, 0.065, 0.02, 0.022, 14, 3, 4), (0.1, 0.3, 0.48, 0.65, 0.82, 0.94, 1.0))
elif SET == 'tank':
    build_bole()
    POSE_SET = bole_poses()
elif SET == 'runner':
    build_hart()
    solve = solve_hart
    POSE_SET = hart_poses()
else:
    build_beetle()
    POSE_SET = beetle_poses()
CANVAS_SCALE = SETS[SET]['scale']
RIG.root.scale = (CANVAS_SCALE, CANVAS_SCALE, CANVAS_SCALE * HEIGHT)


def lie_down(pose, degrees):
    """Sets the lowest point of a fallen body on the floor."""
    for _ in range(3):
        G, _W = solve(pose)
        lowest = min((G[s] @ rest @ Vector(c)).z for o, s, rest in PARTS for c in o.bound_box)
        if abs(lowest - 0.004) < 1e-3:
            break
        pose.offset += V(0, 0, 0.004 - lowest)


# A drawing (a fall, mostly) that would not go into its file's canvas is drawn this much smaller.
SHRINK = {
    ('grunt', 'front-dying-1'): 0.98, ('grunt', 'front-dying-3'): 0.98,
    ('captain', 'rear-strike'): 0.965,
    ('captain', 'front-dying-0'): 0.92, ('captain', 'front-dying-1'): 0.95, ('captain', 'front-dying-2'): 0.96,
    ('captain', 'front-dying-5'): 0.97, ('captain', 'front-dying-6'): 0.95, ('captain', 'rear-dying-6'): 0.97,
    ('tank', 'front-dying-1'): 0.98, ('tank', 'front-dying-2'): 0.985, ('tank', 'front-dying-3'): 0.98, ('tank', 'front-dying-4'): 0.955,
    ('runner', 'front-dying-1'): 0.905, ('runner', 'rear-dying-1'): 0.93, ('runner', 'front-dying-2'): 0.91, ('runner', 'rear-dying-2'): 0.935,
    ('runner', 'rear-dying-3'): 0.98,
    ('mite', 'front-dying-1'): 0.93, ('mite', 'rear-dying-1'): 0.95, ('mite', 'front-dying-3'): 0.94, ('mite', 'rear-dying-3'): 0.92, ('mite', 'front-windup'): 0.95,
}


def show_pose(pose, degrees, name=''):
    size = CANVAS_SCALE * SHRINK.get((SET, name), 1.0)
    RIG.root.scale = (size, size, size * HEIGHT)
    RIG.root.rotation_euler = (0, 0, math.radians(degrees - 270))
    if getattr(pose, 'lie', False):
        lie_down(pose, degrees)
    G, _ = solve(pose)
    for s, empty in RIG.empty.items():
        empty.matrix_basis = G[s]
    fallen = None
    if getattr(pose, 'fall', None) is not None:
        fallen = crumble(G, pose.fall, getattr(pose, 'squeeze', 1.0))
    elif getattr(pose, 'burst', None) is not None:
        fallen = burst(G, pose.burst, getattr(pose, 'gather', 1.0))
    for obj, segment, rest in PARTS:
        info = INFO[obj.name]
        obj.matrix_basis = rest
        obj.hide_render = bool(info['show']) and not info['show'](pose)
        if fallen is not None:
            # The chunk's transform is given in the posed space; the empties already carry G.
            obj.matrix_basis = G[segment].inverted() @ fallen[info['chunk']] @ G[segment] @ rest
            joint = 'sap' in obj.name.lower() or obj.name.startswith('Collar')
            if joint and getattr(pose, 'fall', None):
                obj.matrix_basis = obj.matrix_basis @ Matrix.Scale(0.7, 4)
            if obj.name == 'Ember' and getattr(pose, 'burst', None) is not None:
                obj.matrix_basis = obj.matrix_basis @ Matrix.Scale(max(0.12, 1.2 - 1.15 * pose.burst), 4)
    for key in ('lava', 'eye', 'core'):
        MATERIALS[key].node_tree.nodes['Lava strength'].outputs[0].default_value = pose.lava
    bpy.context.view_layer.update()


# ---------------------------------------------------------------------------------------------------------------------
# Camera, masks (the sap's strength; the depth, for the pack step's contact shade) and the frame loop
# ---------------------------------------------------------------------------------------------------------------------
if SET == 'mite':
    CANVAS, PIVOT = (240, 200), (120.48, 60.43)
scene.render.resolution_x = CANVAS[0] * SS
scene.render.resolution_y = CANVAS[1] * SS
camera_data = bpy.data.cameras.new('Game view: orthographic, 30 degrees down, looking north')
camera_data.type = 'ORTHO'
camera_data.clip_start = 0.1
camera_data.clip_end = 100
camera_data.ortho_scale = max(CANVAS) / PPU
camera = bpy.data.objects.new('Camera', camera_data)
collection.objects.link(camera)
scene.camera = camera
camera.rotation_euler = (math.pi / 2 - ELEVATION, 0, 0)


def frame_camera(pivot, up=0.0):
    """up: texels the figure is drawn above the point it stands on (the Mite, whose canvas has no room under it)."""
    centre = (CANVAS[0] / 2 - pivot[0]) / PPU * RIGHT + (CANVAS[1] / 2 - pivot[1] - up) / PPU * UP
    camera.location = centre - FORWARD * 20


scene.view_layers[0].use_pass_z = True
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
masks = tree.nodes.new('CompositorNodeOutputFile')
masks.format.file_format = 'PNG'
masks.format.color_mode = 'BW'
masks.format.color_depth = '16'
masks.file_slots.new('depth')
tree.links.new(layers.outputs['lava'], masks.inputs[0])
flat_depth = tree.nodes.new('CompositorNodeMapRange')
flat_depth.inputs['From Min'].default_value = 18.5
flat_depth.inputs['From Max'].default_value = 21.5
flat_depth.use_clamp = True
tree.links.new(layers.outputs['Depth'], flat_depth.inputs[0])
tree.links.new(flat_depth.outputs[0], masks.inputs[1])


def all_names():
    names = []
    for pose in POSE_SET:
        if pose.startswith('death'):
            names.append(pose)
        else:
            names += ['front-' + pose, 'rear-' + pose]
    return names


def render_all():
    (OUT / 'mask').mkdir(parents=True, exist_ok=True)
    records = {}
    meta_path = OUT / 'frames.json'
    if meta_path.exists():
        records = {r['name']: r for r in json.loads(meta_path.read_text())['frames']}
    started = time.time()
    wanted = WANTED.split(',') if WANTED else None
    for name in all_names():
        if wanted and name not in wanted:
            continue
        if name.startswith('death'):
            pose, degrees = POSE_SET[name], SETS[SET]['facings']['front']
        else:
            facing, key = name.split('-', 1)
            pose, degrees = POSE_SET[key], SETS[SET]['facings'][facing]
            pose = pose[facing] if isinstance(pose, dict) else pose
        # The Mite's deaths stand on whole texels, its walking canvas does not.
        pivot = PIVOT if SET != 'mite' or 'dying' not in name else (120, 60)
        frame_camera(pivot, SETS[SET].get('up', {}).get(name.split('-')[0], 0))
        show_pose(pose, degrees, name)
        scene.render.filepath = str(OUT / (name + '.png'))
        masks.base_path = str(OUT / 'mask')
        masks.file_slots[0].path = name + '_sap_'
        masks.file_slots[1].path = name + '_depth_'
        bpy.ops.render.render(write_still=True)
        for kind in ('sap', 'depth'):
            written = OUT / 'mask' / ('%s_%s_%04d.png' % (name, kind, scene.frame_current))
            target = OUT / 'mask' / ('%s_%s.png' % (name, kind))
            target.unlink(missing_ok=True)
            written.rename(target)
        records[name] = dict(name=name, sap=pose.lava, pivot=[int(pivot[0]), int(pivot[1])])
        print('GARDEN_FRAME', SET, name, '%.1fs' % (time.time() - started), flush=True)
    meta_path.write_text(json.dumps(dict(set=SET, ppu=PPU, supersample=SS, canvas=CANVAS, blender=bpy.app.version_string,
                                         frames=list(records.values())), indent=1))


if RENDER:
    render_all()
if option('--blend'):
    bpy.ops.wm.save_as_mainfile(filepath=str(option('--blend')), compress=True)
print('GARDEN_COMPLETE', SET, 'parts', len(PARTS), flush=True)
