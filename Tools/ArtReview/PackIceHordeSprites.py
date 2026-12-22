"""Packs floor 2's own horde bodies (BuildBlenderIceHorde.py) into the sets they replace: EnemyArtSet.Frosted of the Cinder
Mite, the Runner, the Grunt, the Tank and the Grunt Captain (Assets/_Project/Art/Characters/<Set>/Ice).

    python Tools/ArtReview/PackIceHordeSprites.py [--render DIR] [--only mite,runner,grunt,tank,captain] [--preview DIR]

Per frame: the 4x render is box-filtered down in linear light with premultiplied alpha, its glow mask blooms a soft violet
over the body (inside the figure only), and a one-texel dark outline closes the silhouette, as build_foundry_enemies.py
does for the golems. The frame is then cut to the replaced sprite's own canvas - same name, size and pivot, so the import
settings and the GUID of every existing file are kept untouched - and refused if anything visible would be cut off.

The silhouettes are no longer the foundry's, so the sets no longer share its hit flashes: each body gets its own
<name>_Flash.png, its import copied from the foundry flash of the same pose under a fresh GUID, and the set's asset points
at it. --preview writes the finished frames to DIR and touches nothing else.
"""
import json
import re
import sys
import uuid
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
ARGS = sys.argv[1:]


def arg(name, default=None):
    return ARGS[ARGS.index(name) + 1] if name in ARGS else default


RENDER = Path(arg('--render', str(ROOT / 'TestResults/ice-horde-render')))
ONLY = arg('--only', 'mite,runner,grunt,tank,captain').split(',')
PREVIEW = arg('--preview')
CHARACTERS = ROOT / 'Assets/_Project/Art/Characters'
SETS = {'mite': 'CinderMite', 'runner': 'Runner', 'grunt': 'SlagBrute', 'tank': 'Tank', 'captain': 'GruntCaptain'}
OUTLINE = (0x12, 0x0F, 0x1A)
VIOLET = (0x8B, 0x6C, 0xE8)
BLOOM = ((1.3, 0.55), (4.0, 0.75))      # (sigma, gain) pairs
BLOOM_CAP = 0.6


def to_linear(c):
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def to_srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(c, 1 / 2.4) - 0.055)


def blur(field, sigma):
    radius = max(1, int(3 * sigma))
    x = np.arange(-radius, radius + 1)
    k = np.exp(-x * x / (2 * sigma * sigma))
    k /= k.sum()
    pad = np.pad(field, ((radius, radius), (0, 0)))
    field = sum(k[i] * pad[i:i + field.shape[0]] for i in range(len(k)))
    pad = np.pad(field, ((0, 0), (radius, radius)))
    return sum(k[i] * pad[:, i:i + field.shape[1]] for i in range(len(k)))


def outline(lin, alpha):
    """One texel of dark outline round the silhouette, soft at the corners, under the figure (premultiplied)."""
    pad = np.pad(alpha[..., 0], 1)
    grown = np.maximum.reduce([pad[1:-1, 1:-1], pad[:-2, 1:-1], pad[2:, 1:-1], pad[1:-1, :-2], pad[1:-1, 2:],
                               0.7 * pad[:-2, :-2], 0.7 * pad[2:, 2:], 0.7 * pad[:-2, 2:], 0.7 * pad[2:, :-2]])[..., None]
    return lin + to_linear(np.array(OUTLINE) / 255.0) * grown * (1 - alpha), alpha + grown * (1 - alpha)


def finish(lin, alpha):
    straight = np.where(alpha > 1e-6, lin / np.maximum(alpha, 1e-6), 0)
    out = (np.concatenate([to_srgb(straight), np.clip(alpha, 0, 1)], axis=-1) * 255 + 0.5).astype(np.uint8)
    out[out[..., 3] < 2] = 0
    return out


def downsample(px, ss):
    h, w = px.shape[0] // ss, px.shape[1] // ss
    return px.reshape(h, ss, w, ss, -1).mean(axis=(1, 3))


def process(folder, name, record, ss, margin):
    """One frame on its contract canvas, straight-alpha sRGB uint8, and how many texels its canvas cut off."""
    a = np.asarray(Image.open(folder / (name + '.png')).convert('RGBA')).astype(np.float64) / 255.0
    alpha = a[..., 3:4]
    lin = downsample(to_linear(a[..., :3]) * alpha, ss)
    alpha = downsample(alpha, ss)
    m = np.asarray(Image.open(folder / 'mask' / (name + '.png'))).astype(np.float64)
    m = to_linear(m / (65535.0 if m.max() > 255 else 255.0))
    m = downsample(m if m.ndim == 2 else m[..., 0], ss)[..., 0]
    light = sum(blur(m, sigma) * gain for sigma, gain in BLOOM)[..., None]
    lin = lin + to_linear(np.array(VIOLET) / 255.0) * np.clip(light, 0, BLOOM_CAP) * alpha
    lin, alpha = outline(lin, alpha)
    px = finish(lin, alpha)
    w, h = record['size']
    out = px[margin:margin + h, margin:margin + w].copy()
    lost = int((px[..., 3] > 40).sum() - (out[..., 3] > 40).sum())
    return out, lost


def flash_of(px):
    out = np.full_like(px, 255)
    out[..., 3] = px[..., 3]
    return out


def guid_of(meta):
    return re.search(r'^guid: (\w+)', meta.read_text(), re.M).group(1)


def write_flash(ice, base, sprite, px):
    """The body's white silhouette, imported as the foundry's flash of the same pose is. Returns its GUID."""
    path = ice / (sprite + '_Flash.png')
    meta = ice / (sprite + '_Flash.png.meta')
    guid = guid_of(meta) if meta.exists() else uuid.uuid4().hex
    with open(base / (sprite + '_Flash.tga.meta'), newline='') as f:
        text = f.read()
    Image.fromarray(flash_of(px), 'RGBA').save(path, optimize=True)
    with open(meta, 'w', newline='') as f:
        f.write(re.sub(r'^guid: \w+', 'guid: ' + guid, text, count=1, flags=re.M))
    return guid


def main():
    failed = False
    for creature in ONLY:
        folder = RENDER / creature
        meta = json.loads((folder / 'frames.json').read_text())
        base = CHARACTERS / SETS[creature]
        ice = base / 'Ice'
        out = Path(PREVIEW) / creature if PREVIEW else ice
        out.mkdir(parents=True, exist_ok=True)
        swaps, cut = {}, []
        for name, record in meta['frames'].items():
            px, lost = process(folder, name, record, meta['supersample'], meta['margin'])
            if lost > 0:
                cut.append('%s %d' % (name, lost))
            sprite = record['sprite']
            if not PREVIEW:
                assert (ice / (sprite + '.png.meta')).exists(), sprite
                assert Image.open(ice / (sprite + '.png')).size == (px.shape[1], px.shape[0]), sprite
            Image.fromarray(px, 'RGBA').save(out / (sprite + '.png'), optimize=not PREVIEW)
            if not PREVIEW and (base / (sprite + '_Flash.tga')).exists():
                swaps[guid_of(base / (sprite + '_Flash.tga.meta'))] = write_flash(ice, base, sprite, px)
        if swaps:
            asset = next(ice.glob('*IceArtSet.asset'))
            with open(asset, newline='') as f:
                text = f.read()
            for old, new in swaps.items():
                text = text.replace('guid: ' + old, 'guid: ' + new)
            with open(asset, 'w', newline='') as f:
                f.write(text)
        print(creature, len(meta['frames']), 'frames', len(swaps), 'flashes', 'CUT OFF: ' + ', '.join(cut) if cut else '')
        failed |= bool(cut)
    if failed and not PREVIEW:
        sys.exit('A figure left its canvas: change its pose or its reach in BuildBlenderIceHorde.py')


if __name__ == '__main__':
    main()
