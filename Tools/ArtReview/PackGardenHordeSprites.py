"""Packs floor 3's own horde bodies (BuildBlenderGardenHorde.py) over the drawings they replace in <set>/Gloam/, with
white flashes of their own.

    python Tools/ArtReview/PackGardenHordeSprites.py [--set grunt,runner,mite,tank,captain] [--render DIR] [--check]

Per frame: the 4x render box-filtered down in linear light with premultiplied alpha, a contact shade out of its depth
(a part lying behind its neighbours darkens toward plum), the sap's glow bloomed softly inside the figure, one texel of
dark outline. Every drawing keeps its file's name, GUID, import settings, canvas and pivot: the frame is cropped to the
canvas about the pivot, and a drawing that would run off it is moved in by whole texels (only a fall may) or refused.
The bodies' silhouettes are their own, so the foundry's flashes no longer fit them: each walking drawing gets
<name>_Flash.png, its import settings copied from the foundry flash it stands in for under a GUID of its own, and
<Set>GloamArtSet.asset is pointed at them; nothing else in the set changes. --check writes nothing and prints how each
drawing's figure measures against the foundry set's (the same pose, so the hit area still reads right).
Regenerated on every run, byte for byte.
"""
import json
import re
import sys
import uuid
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage as ndi

ROOT = Path(__file__).resolve().parents[2]
ARGS = sys.argv[1:]


def arg(name, default):
    return ARGS[ARGS.index(name) + 1] if name in ARGS else default


CHARACTERS = ROOT / 'Assets/_Project/Art/Characters'
RENDER = Path(arg('--render', str(ROOT / 'TestResults/garden-horde-render')))
ONLY = arg('--set', 'grunt,runner,mite,tank,captain').split(',')
CHECK = '--check' in ARGS
PPU = 128
OUTLINE = (0x18, 0x10, 0x16)
SAP = (0xE0, 0x72, 0xD6)
SHADE = (0.40, 0.33, 0.44)            # what a fully closed corner keeps of its colour
SETS = {
    'grunt': ('SlagBrute', 'SlagBruteArtSet', 'CHR_Grunt_', '-'),
    'runner': ('Runner', 'RunnerArtSet', 'CHR_Runner_', '-'),
    'mite': ('CinderMite', 'CinderMiteArtSet', 'CHR_Mite_', '_'),
    'tank': ('Tank', 'TankArtSet', 'CHR_Tank_', '-'),
    'captain': ('GruntCaptain', 'GruntCaptainArtSet', 'CHR_Captain_', '-'),
}


def to_linear(c):
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def to_srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(c, 1 / 2.4) - 0.055)


def lin(rgb):
    return to_linear(np.array(rgb) / 255.0)


def blur(field, sigma):
    return ndi.gaussian_filter(field.astype(np.float32), sigma, mode='nearest', truncate=3.0).astype(np.float64)


def read16(path):
    m = np.asarray(Image.open(path)).astype(np.float64)
    m = m[..., 0] if m.ndim == 3 else m
    return to_linear(m / (65535.0 if m.max() > 255 else 255.0))


def drawing(folder, record, ss):
    """One frame at the game's resolution on the raw canvas: straight-alpha sRGB uint8."""
    name = record['name']
    a = np.asarray(Image.open(folder / (name + '.png')).convert('RGBA')).astype(np.float64) / 255.0
    alpha = a[..., 3]
    if max(alpha[0].max(), alpha[-1].max(), alpha[:, 0].max(), alpha[:, -1].max()) > 0:
        sys.exit(name + ' touches the edge of its render canvas')
    # Only the figure and a margin is worked on, on whole texels.
    full = a.shape[0] // ss, a.shape[1] // ss
    ys, xs = np.nonzero(alpha > 0)
    y0, y1 = max(0, ys.min() // ss - 12), min(full[0], ys.max() // ss + 13)
    x0, x1 = max(0, xs.min() // ss - 12), min(full[1], xs.max() // ss + 13)
    part = np.s_[y0 * ss:y1 * ss, x0 * ss:x1 * ss]
    a, alpha = a[part], alpha[part]
    colour = to_linear(a[..., :3])
    sap = read16(folder / 'mask' / (name + '_sap.png'))[part]
    # World units along the view (the mask holds 18.5..21.5): how far a texel lies behind its surroundings.
    depth = read16(folder / 'mask' / (name + '_depth.png'))[part] * 3.0
    solid = (alpha > 0.5).astype(np.float64)
    behind = np.zeros_like(depth)
    for sigma, gain in ((5.0, 0.55), (13.0, 0.45)):
        mean = blur(depth * solid, sigma) / np.maximum(blur(solid, sigma), 1e-3)
        behind += gain * np.clip((depth - mean - 0.004) / (0.018 + 0.0035 * sigma), 0, 1)
    behind = np.clip(behind, 0, 1)[..., None] * (1 - np.clip(sap * 4, 0, 1))[..., None]
    colour = colour * (1 - behind * (1 - to_linear(np.array(SHADE)) ** 0.5))
    h, w = alpha.shape[0] // ss, alpha.shape[1] // ss
    out = (colour * alpha[..., None]).reshape(h, ss, w, ss, 3).mean(axis=(1, 3))
    alpha = alpha.reshape(h, ss, w, ss).mean(axis=(1, 3))[..., None]
    sap = sap.reshape(h, ss, w, ss).mean(axis=(1, 3))
    light = np.clip(blur(sap, 1.6) * 0.9 + blur(sap, 4.0) * 0.5, 0, 0.55)[..., None]
    out = out + lin(SAP) * light * alpha
    pad = np.pad(alpha[..., 0], 1)
    grown = np.maximum.reduce([pad[1:-1, 1:-1], pad[:-2, 1:-1], pad[2:, 1:-1], pad[1:-1, :-2], pad[1:-1, 2:],
                               0.7 * pad[:-2, :-2], 0.7 * pad[2:, 2:], 0.7 * pad[:-2, 2:], 0.7 * pad[2:, :-2]])[..., None]
    out = out + lin(OUTLINE) * grown * (1 - alpha)
    alpha = alpha + grown * (1 - alpha)
    straight = np.where(alpha > 1e-6, out / np.maximum(alpha, 1e-6), 0)
    px = (np.concatenate([to_srgb(straight), np.clip(alpha, 0, 1)], axis=-1) * 255 + 0.5).astype(np.uint8)
    px[px[..., 3] < 3] = 0
    out = np.zeros(full + (4,), np.uint8)
    out[y0:y1, x0:x1] = px
    return out


def box(px, level=2):
    ys, xs = np.nonzero(px[..., 3] > level)
    return xs.min(), xs.max() + 1, ys.min(), ys.max() + 1


def crop(px, pivot, size, target, may_move):
    """The raw drawing cut to a file's canvas about its pivot (both from the bottom left; the pivots share their part of
    a texel). Returns the drawing and how far it had to be moved in."""
    H = px.shape[0]
    w, h = size
    x0, y1 = pivot[0] - int(target[0]), (H - pivot[1]) + int(target[1])
    y0 = y1 - h
    l, r, t, b = box(px)
    dx = max(0, x0 + 1 - l) - max(0, r - (x0 + w - 1))
    dy = max(0, y0 + 1 - t) - max(0, b - (y1 - 1))
    over = max(0, (r - l) - (w - 2)), max(0, (b - t) - (h - 2))
    if (dx or dy) and not may_move:
        return px[y0:y1, x0:x0 + w].copy(), (dx, dy), over
    x0, y0 = x0 - dx, y0 - dy
    canvas = np.zeros((h, w, 4), np.uint8)
    sx0, sy0, sx1, sy1 = max(0, x0), max(0, y0), min(px.shape[1], x0 + w), min(H, y0 + h)
    canvas[sy0 - y0:sy1 - y0, sx0 - x0:sx1 - x0] = px[sy0:sy1, sx0:sx1]
    return canvas, (dx, dy), over


def names_of(key, name):
    """The name the set's file carries: the foundry's own habits ('dying-front-0', the Mite's underscores)."""
    m = re.match(r'(front|rear)-dying-(\d)$', name)
    if m:
        name = 'dying-%s-%s' % m.groups()
    _, _, stem, sep = SETS[key]
    if sep == '_':
        name = re.sub(r'^(front|rear|death)-', r'\1_', name)
        name = re.sub(r'^dying-(front|rear)-', r'dying_\1_', name)
    return stem + name


def pivot_of(meta, size):
    m = re.search(r'spritePivot: \{x: ([\d.e-]+), y: ([\d.e-]+)\}', meta)
    return float(m.group(1)) * size[0], float(m.group(2)) * size[1]


def frames(key, wanted=None):
    folder = RENDER / key
    meta = json.loads((folder / 'frames.json').read_text())
    for record in meta['frames']:
        if wanted and record['name'] not in wanted:
            continue
        stem = names_of(key, record['name'])
        body = CHARACTERS / SETS[key][0] / 'Gloam' / (stem + '.png')
        size = Image.open(body).size
        target = pivot_of((body.parent / (stem + '.png.meta')).read_text(), size)
        may_move = 'dying' in record['name'] or 'death' in record['name']
        px, moved, over = crop(drawing(folder, record, meta['supersample']), record['pivot'], size, target, may_move)
        yield record['name'], stem, body, px, target, moved, over


def write_png(path, px):
    Image.fromarray(px, 'RGBA').save(path, optimize=True)


def flash_guid(meta_path):
    if meta_path.exists():
        return re.search(r'^guid: (\w+)', meta_path.read_text(), re.M).group(1)
    return uuid.uuid4().hex


def pack(key):
    folder, set_name, _, _ = SETS[key]
    swaps = {}
    trouble = 0
    for name, stem, body, px, target, moved, over in frames(key):
        source = CHARACTERS / folder / (stem + '.tga')
        old = np.asarray(Image.open(source).convert('RGBA'))
        a, b = box(old, 100), box(px, 100)
        walking = 'dying' not in name and 'death' not in name
        note = ''
        if any(over) or (walking and any(moved)):
            note = '  RUNS OFF its canvas by %s' % (over if any(over) else moved,)
            trouble += 1
        elif any(moved):
            note = '  moved in %d, %d' % moved
        if CHECK:
            print('%-8s %-16s width %3d (was %3d)  height %3d (%3d)  left %4d (%4d)  top %4d (%4d)  foot %3d (%3d)%s' % (
                key, name, b[1] - b[0], a[1] - a[0], b[3] - b[2], a[3] - a[2], b[0] - target[0], a[0] - target[0],
                px.shape[0] - target[1] - b[2], px.shape[0] - target[1] - a[2], px.shape[0] - target[1] - b[3],
                px.shape[0] - target[1] - a[3], note))
            continue
        write_png(body, px)
        if not walking:
            continue
        flash = np.full_like(px, 255)
        flash[..., 3] = px[..., 3]
        path = body.with_name(stem + '_Flash.png')
        write_png(path, flash)
        meta_path = path.with_name(path.name + '.meta')
        guid = flash_guid(meta_path)
        with open(CHARACTERS / folder / (stem + '_Flash.tga.meta'), newline='') as f:
            text = f.read()
        swaps[re.search(r'^guid: (\w+)', text, re.M).group(1)] = guid
        with open(meta_path, 'w', newline='') as f:
            f.write(re.sub(r'^guid: \w+', 'guid: ' + guid, text, count=1, flags=re.M))
    if CHECK:
        return trouble
    if trouble:
        sys.exit('%s: %d drawings run off their canvases' % (key, trouble))
    asset = CHARACTERS / folder / 'Gloam' / (set_name.replace('ArtSet', 'GloamArtSet') + '.asset')
    with open(asset, newline='') as f:
        text = f.read()
    for old_guid, guid in swaps.items():
        text = text.replace(old_guid, guid)
    with open(asset, 'w', newline='') as f:
        f.write(text)
    print('%s: %d flashes of its own' % (key, len(swaps)))
    return 0


if __name__ == '__main__':
    if sum(pack(key) for key in ONLY) and CHECK:
        sys.exit('some drawings run off their canvases')
