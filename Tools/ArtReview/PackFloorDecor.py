"""Packs a floor's decor (its pieces, layout.json and far plate) into one page and one FloorDecorSet for FloorDecorView.

    python -B Tools/ArtReview/PackFloorDecor.py <floor> <folder with layout.json> [...]

floor: foundry, ice, gloam, choir, observatory. Writes Art/Environment/Decor/<floor>/ (the page and the plate) and
Resources/Decor/<floor>.asset. layout.json: "pieces" {name: {file, pivot [px, py from the lower left], ppu}}, "placements" [{piece, layer,
x, y, level, lift, scale, flip, alpha, tint, flicker, spin}] in drawing order, "far" {file, ppu, x, y, follow}, "ink", "replaces".
Existing GUIDs are kept. A piece nobody places is left out.
"""
import json
import re
import sys
import uuid
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / 'Assets/_Project/Art/Environment/Decor'
OUT = ROOT / 'Assets/_Project/Resources/Decor'
SCRIPT = ROOT / 'Assets/_Project/Scripts/Art/Unity/FloorDecorSet.cs.meta'
TEXTURE = ROOT / 'Assets/_Project/Art/Environment/Halls/ChoirCopingV1.png.meta'
ASSET = ROOT / 'Assets/_Project/Art/Environment/Halls/Props/ChoirProps.asset.meta'
FOLDER = ROOT / 'Assets/_Project/Art/Environment/Halls.meta'
FLOORS = ('foundry', 'ice', 'gloam', 'choir', 'observatory')
LAYERS = ('far', 'ground', 'glow', 'wall', 'standing', 'rim', 'over')
LEVEL_LIFT = .8
PAD = 4
LARGEST = 2048
ASTC_6X6 = 50


def meta(path, template, edit=lambda t: t):
    target = Path(str(path) + '.meta')
    guid = re.search(r'guid: (\w+)', target.read_text(encoding='utf-8')).group(1) if target.exists() else uuid.uuid4().hex
    target.write_text(edit(re.sub(r'guid: \w+', 'guid: ' + guid, template.read_text(encoding='utf-8'), count=1)), encoding='utf-8', newline='\n')
    return guid


def texture(path, alpha):
    def edit(text):
        text = text.replace('wrapU: 0', 'wrapU: 1').replace('wrapV: 0', 'wrapV: 1').replace('wrapW: 0', 'wrapW: 1')
        text = re.sub(r'enableMipMap: \d', 'enableMipMap: 0', text)
        text = re.sub(r'nPOTScale: \d', 'nPOTScale: 0', text)
        text = re.sub(r'alphaUsage: \d', f'alphaUsage: {int(alpha)}', text)
        text = re.sub(r'alphaIsTransparency: \d', f'alphaIsTransparency: {int(alpha)}', text)
        text = re.sub(r'maxTextureSize: \d+', f'maxTextureSize: {LARGEST}', text)
        text, found = re.subn(r'(    buildTarget: Android\n(?:    [^\n]*\n)*?    textureFormat: )\d+', rf'\g<1>{ASTC_6X6}', text)
        assert found == 1
        return text
    return meta(path, TEXTURE, edit)


def folder(path):
    path.mkdir(parents=True, exist_ok=True)
    meta(path, FOLDER)


class Skyline:
    """The lowest, leftmost place a box fits on a page of one width."""

    def __init__(self, width):
        self.width, self.steps = width, [(0, 0, width)]

    def place(self, w, h):
        best = None
        for i, (x, _, _) in enumerate(self.steps):
            if x + w > self.width:
                break
            y, left, j = 0, w, i
            while left > 0:
                y = max(y, self.steps[j][1])
                left -= self.steps[j][2]
                j += 1
            if best is None or (y + h, x) < (best[1] + h, best[0]):
                best = (x, y)
        if best is None:
            return None
        x, y = best
        steps = [(x, y + h, w)]
        for sx, sy, sw in self.steps:
            if sx < x:
                steps.append((sx, sy, min(sw, x - sx)))
            if sx + sw > x + w:
                start = max(sx, x + w)
                steps.append((start, sy, sx + sw - start))
        self.steps = sorted(steps)
        return x, y


def pack(pictures):
    """Every trimmed picture's place, on the smallest page of whole powers of two that holds them."""
    boxes = {}
    for name, picture in pictures.items():
        box = picture.getchannel('A').point(lambda a: 255 if a > 2 else 0).getbbox()
        assert box, f'{name} is empty'
        boxes[name] = (max(0, box[0] - 1), max(0, box[1] - 1), min(picture.width, box[2] + 1), min(picture.height, box[3] + 1))
    order = sorted(boxes, key=lambda n: (-(boxes[n][3] - boxes[n][1]), -(boxes[n][2] - boxes[n][0]), n))
    sizes = sorted(((w, h) for w in (512, 1024, 2048) for h in (512, 1024, 2048)), key=lambda s: (s[0] * s[1], abs(s[0] - s[1])))
    for width, height in sizes:
        page, places = Skyline(width), {}
        for name in order:
            x0, y0, x1, y1 = boxes[name]
            at = page.place(x1 - x0 + PAD, y1 - y0 + PAD)
            if at is None or at[1] + y1 - y0 + PAD > height:
                break
            places[name] = at
        else:
            return (width, height), boxes, places
    raise SystemExit(f'the pieces do not fit one {LARGEST} page')


def number(value):
    return f'{value:.6g}' if abs(value) >= 1e-7 else '0'


def build(floor, source):
    assert floor in FLOORS, floor
    layout = json.loads((source / 'layout.json').read_text(encoding='utf-8'))
    used = {q['piece'] for q in layout['placements']}
    pieces = {n: layout['pieces'][n] for n in sorted(used)}
    pictures = {n: Image.open(source / p['file']).convert('RGBA') for n, p in pieces.items()}
    size, boxes, places = pack(pictures)
    page = Image.new('RGBA', size)
    for name, (x, y) in places.items():
        page.paste(pictures[name].crop(boxes[name]), (x + PAD // 2, y + PAD // 2))
    folder(ART)
    folder(ART / floor)
    page_path = ART / floor / f'{floor.capitalize()}Decor.png'
    page.save(page_path, optimize=True)
    page_guid = texture(page_path, True)

    far, far_guid = layout.get('far'), None
    box = [0, 0, 0, 0]
    if far:
        plate = Image.open(source / far['file']).convert('RGB')
        assert max(plate.size) <= LARGEST
        far_path = ART / floor / f'{floor.capitalize()}Far.png'
        plate.save(far_path, optimize=True)
        far_guid = texture(far_path, False)
        box = [far.get('x', 0), far.get('y', 0), plate.width / far['ppu'], plate.height / far['ppu']]
    ink = [int(layout.get('ink', '#0F0E16')[i:i + 2], 16) for i in (1, 3, 5)]

    lines = []
    for q in layout['placements']:
        name = q['piece']
        spec, picture, (bx0, by0, bx1, by1), (px, py) = pieces[name], pictures[name], boxes[name], places[name]
        k = q.get('scale', 1) / spec.get('ppu', 128)
        pivot_x, pivot_y = spec['pivot']
        left, right = bx0 - pivot_x, bx1 - pivot_x
        bottom = picture.height - by1 - pivot_y
        u0, u1 = (px + PAD // 2) / size[0], (px + PAD // 2 + bx1 - bx0) / size[0]
        v1, v0 = 1 - (py + PAD // 2) / size[1], 1 - (py + PAD // 2 + by1 - by0) / size[1]
        if q.get('flip'):
            left, right, u0, u1 = -right, -left, u1, u0
        tint = q.get('tint') or '#FFFFFF'
        r, g, b = (int(tint[i:i + 2], 16) for i in (1, 3, 5))
        values = [('Layer', LAYERS.index(q['layer'])), ('X', q['x']), ('Y', q['y']), ('Lift', q.get('level', 0) * LEVEL_LIFT + q.get('lift', 0)),
                  ('Left', left * k), ('Bottom', bottom * k), ('Width', (right - left) * k), ('Height', (by1 - by0) * k),
                  ('U0', u0), ('V0', v0), ('U1', u1), ('V1', v1), ('R', r), ('G', g), ('B', b), ('A', round(255 * q.get('alpha', 1))),
                  ('Flicker', q.get('flicker', 0)), ('Spin', q.get('spin', 0))]
        lines += [('  - ' if i == 0 else '    ') + f'{n}: {number(v)}' for i, (n, v) in enumerate(values)]
    replaces = layout.get('replaces') or []
    script = re.search(r'guid: (\w+)', SCRIPT.read_text(encoding='utf-8')).group(1)
    far_line = f'{{fileID: 2800000, guid: {far_guid}, type: 3}}' if far_guid else '{fileID: 0}'
    text = '\n'.join([
        '%YAML 1.1', '%TAG !u! tag:unity3d.com,2011:', '--- !u!114 &11400000', 'MonoBehaviour:', '  m_ObjectHideFlags: 0',
        '  m_CorrespondingSourceObject: {fileID: 0}', '  m_PrefabInstance: {fileID: 0}', '  m_PrefabAsset: {fileID: 0}', '  m_GameObject: {fileID: 0}',
        '  m_Enabled: 1', '  m_EditorHideFlags: 0', f'  m_Script: {{fileID: 11500000, guid: {script}, type: 3}}', f'  m_Name: {floor}',
        '  m_EditorClassIdentifier: ', f'  _page: {{fileID: 2800000, guid: {page_guid}, type: 3}}', f'  _far: {far_line}',
        '  _farBox: {x: %s, y: %s, z: %s, w: %s}' % tuple(number(v) for v in box), f'  _farFollow: {number(far.get("follow", .5) if far else 0)}',
        '  _ink:', '    serializedVersion: 2', f'    rgba: {ink[0] | ink[1] << 8 | ink[2] << 16 | 255 << 24}',
        '  _replaces:' + ('' if replaces else ' []')] + [f'  - {name}' for name in replaces] + ['  _pieces:'] + lines) + '\n'
    folder(OUT)
    path = OUT / f'{floor}.asset'
    path.write_text(text, encoding='utf-8', newline='\n')
    meta(path, ASSET)
    megabytes = (size[0] * size[1] + (plate.width * plate.height if far else 0)) * 16 / 36 / 2 ** 20
    print(f'{floor}: {len(pieces)} pieces on {size[0]}x{size[1]}, {len(layout["placements"])} placed, far plate {"yes" if far else "no"}, '
          f'about {megabytes:.2f} MiB as ASTC 6x6')


if __name__ == '__main__':
    arguments = sys.argv[1:]
    assert arguments and len(arguments) % 2 == 0, __doc__
    for name, where in zip(arguments[::2], arguments[1::2]):
        build(name, Path(where))
