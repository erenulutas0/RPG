"""Packs a delivered boss set (finished sprites and a frames.json from its own Blender script) into the game's sprites and
its EnemyArtSet, on the contract of the Forge Warden, the Glass Regent and Rootmother Myrr (PackRootmotherSprites.py).

    python Tools/ArtReview/PackBossSprites.py --boss nine [--out DIR]

--out: another folder than the project's, for a dry run. Unlike Myrr's packer it draws nothing: the delivered frames carry
their light and outline already. It trims each standing pose's first phase, second phase and white flash to one shared rect,
symmetric about the pivot, in whole 4x4 ASTC blocks; trims the fall tight, lays its contact shadow from the footprint, and
writes the .metas (the Glass Regent's importer; the flashes ASTC 6x6) and the set. Existing GUIDs are kept.
"""
import argparse
import json
import math
import re
import sys
import uuid
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
CHARACTERS = ROOT / 'Assets/_Project/Art/Characters'
SOURCE = ROOT / 'ArtDirection/2026-12-12'
BOSSES = {
    'nine': dict(source=SOURCE / 'choirmaster-nine-blender-01', folder='ChoirmasterNine', prefix='CHR_Nine_',
                 set='ChoirmasterNineArtSet', shadow=1.15),
    'astronomer': dict(source=SOURCE / 'starved-astronomer-blender-01', folder='StarvedAstronomer', prefix='CHR_Astronomer_',
                       set='StarvedAstronomerArtSet', shadow=1.0),
}
SET_SCRIPT_GUID = 'ec76f54135d844f881ee6222cf455ad2'    # Scripts/Art/Unity/EnemyArtSet.cs.meta
FACINGS = ['front', 'rear']
FRAME_ORDER = ['idle', 'step-a', 'step-b', 'strike', 'pass-a', 'pass-b']
WINDUPS = ['windup', 'windup-step-a', 'windup-pass-a', 'windup-pass-b']
WALK_QUARTERS = ['windup-step-a', 'windup-pass-a', 'windup', 'windup-pass-b']
FALLS = ['fall-struck', 'fall-knee', 'fall-topple', 'fall-down']
SHARED = {'fall-topple', 'fall-down'}
BODY_FORMAT, FLASH_FORMAT, ANDROID_MAX, MARGIN, SEEN = 48, 50, 512, 2, 12
VISUAL_TOP_HALF_WIDTH, VISUAL_TOP_HEADROOM = .3, .08
SHADOW_TEXELS, SHADOW_RGB = 32, (9, 10, 20)
SHADOW_STEPS = ((.18, 132), (.42, 96), (.72, 58), (1., 24))
ROOT_SHADOW = {'fall-struck': 1., 'fall-knee': 1., 'fall-topple': 0., 'fall-down': 0.}
CONTACT_GAP, CONTACT_SPREAD = .3, .08

parser = argparse.ArgumentParser()
parser.add_argument('--boss', choices=BOSSES, required=True)
parser.add_argument('--out')
args = parser.parse_args()
boss = BOSSES[args.boss]
SRC, PREFIX = boss['source'], boss['prefix']
OUT = Path(args.out) if args.out else CHARACTERS / boss['folder']
meta = json.loads((SRC / 'frames.json').read_text(encoding='utf-8'))
PPU, SS = meta['ppu'], meta['supersample']
assert PPU == 128
records = {(r['facing'], r['pose'], r['variant']): r for r in meta['frames']}
TEMPLATE = (CHARACTERS / 'GlassRegent/CHR_GlassRegent_front_idle.png.meta').read_text(encoding='utf-8')
ANDROID = re.compile(r'(    buildTarget: Android\n(?:    [^\n]*\n)*?    textureFormat: )(\d+)')
assert ANDROID.search(TEMPLATE).group(2) == str(BODY_FORMAT)
written = []


def sprite_of(record):
    return np.array(Image.open(SRC / record['sprite']).convert('RGBA'))


def flash_of(record):
    """White over the body without its outline: the raw beauty's coverage at the game's resolution."""
    a = np.asarray(Image.open(SRC / record['file']).convert('RGBA'))[..., 3].astype(np.float64)
    h, w = a.shape[0] // SS, a.shape[1] // SS
    out = np.full((h, w, 4), 255, np.uint8)
    out[..., 3] = (a.reshape(h, SS, w, SS).mean(axis=(1, 3)) + .5).astype(np.uint8)
    out[out[..., 3] < 2] = 0
    return out


def guid_of(path):
    if path.exists():
        m = re.search(r'^guid: ([0-9a-f]{32})', path.read_text(encoding='utf-8'), re.M)
        if m:
            return m.group(1)
    return uuid.uuid4().hex


def write_sprite(name, pixels, rect, px, row, fmt):
    x0, y0, x1, y1 = rect
    cut = np.zeros((y1 - y0, x1 - x0, 4), np.uint8)
    inner = pixels[y0 + MARGIN:y1 - MARGIN, x0 + MARGIN:x1 - MARGIN]
    cut[MARGIN:MARGIN + inner.shape[0], MARGIN:MARGIN + inner.shape[1]] = inner
    h, w = cut.shape[:2]
    if max(w, h) > ANDROID_MAX or w % 4 or h % 4:
        sys.exit('%s is %dx%d' % (name, w, h))
    path = OUT / (name + '.png')
    meta_path = Path(str(path) + '.meta')
    guid = guid_of(meta_path)
    Image.fromarray(cut, 'RGBA').save(path, optimize=True)
    text = re.sub(r'^guid: [0-9a-f]{32}', 'guid: ' + guid, TEMPLATE, count=1, flags=re.M)
    pivot = '{x: %s, y: %.8f}' % ('0.5' if px - x0 == x1 - px else '%.8f' % ((px - x0) / w), (y1 - row) / h)
    text = re.sub(r'^  spritePivot: \{[^}]*\}', '  spritePivot: ' + pivot, text, count=1, flags=re.M)
    text = ANDROID.sub(lambda m: m.group(1) + str(fmt), text, count=1)
    meta_path.write_text(text, encoding='utf-8', newline='\n')
    sprite = dict(file=path.name, guid=guid, size=[w, h], block=6 if fmt == FLASH_FORMAT else 4)
    written.append(sprite)
    return sprite


def bounds(images):
    boxes = [np.nonzero(i[..., 3] >= SEEN) for i in images]
    return (min(x.min() for _, x in boxes), min(y.min() for y, _ in boxes),
            max(x.max() for _, x in boxes) + 1, max(y.max() for y, _ in boxes) + 1)


def shared_rect(images, px, row):
    x0, y0, x1, y1 = bounds(images)
    half = max(px - x0, x1 - px) + MARGIN
    half += half % 2
    y0, y1 = min(y0, row) - MARGIN, max(y1, row) + MARGIN
    y0 -= (-(y1 - y0)) % 4
    h, w = images[0].shape[:2]
    assert px - half >= 0 and px + half <= w and y0 >= 0 and y1 <= h, 'off the canvas'
    return px - half, y0, px + half, y1


def tight_rect(image, px, row):
    x0, y0, x1, y1 = bounds([image])
    x0, x1 = min(x0, px) - MARGIN, max(x1, px) + MARGIN
    y0, y1 = min(y0, row) - MARGIN, max(y1, row) + MARGIN
    x0 -= (-(x1 - x0)) % 4
    y0 -= (-(y1 - y0)) % 4
    assert min(x0, y0) >= 0 and x1 <= image.shape[1] and y1 <= image.shape[0], 'off the canvas'
    return x0, y0, x1, y1


def with_shadow(image, record, px, row):
    texel = boss['shadow'] / SHADOW_TEXELS
    h, w = image.shape[:2]
    x, y = np.meshgrid((np.floor((np.arange(w) + .5 - px) / PPU / texel) + .5) * texel,
                       (np.floor((row - np.arange(h) - .5) / PPU / texel) + .5) * texel)
    reach = np.ones(x.shape)
    if ROOT_SHADOW[record['pose']]:
        reach = np.minimum(reach, (x / (15 * texel)) ** 2 + (y / (7 * texel)) ** 2)
    for sx, sy, height, r in record['footprint']:
        weight = 1 - max(0., height - r) / CONTACT_GAP
        if weight > 0:
            ax = r + CONTACT_SPREAD
            e = ((x - sx) / ax) ** 2 + ((y - sy) / (ax * .5)) ** 2
            reach = np.minimum(reach, 1 - weight * (1 - np.minimum(e, 1)))
    shade = np.zeros(x.shape)
    for limit, value in reversed(SHADOW_STEPS):
        shade = np.where(reach < limit, value / 255., shade)
    a = image[..., 3:] / 255.
    s = shade[..., None] * (1 - a)
    rgb = (image[..., :3] / 255. * a + np.array(SHADOW_RGB) / 255. * s) / np.maximum(a + s, 1e-6)
    out = (np.clip(np.concatenate([rgb, a + s], -1), 0, 1) * 255 + .5).astype(np.uint8)
    out[out[..., 3] < 2] = 0
    return out


def ref(sprite):
    return '{fileID: 21300000, guid: %s, type: 3}' % sprite['guid']


OUT.mkdir(parents=True, exist_ok=True)
folder = Path(str(OUT) + '.meta')
if not folder.exists():
    folder.write_text('fileFormatVersion: 2\nguid: %s\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n'
                      '  assetBundleName: \n  assetBundleVariant: \n' % uuid.uuid4().hex, encoding='utf-8', newline='\n')

px, row = meta['pivot'][0], meta['canvas'][1] - meta['pivot'][1]
sprites, top = {}, None
for facing in FACINGS:
    for pose in FRAME_ORDER + WINDUPS:
        cool, hot = (records[(facing, pose, v)] for v in ('cool', 'hot'))
        images = dict(cool=sprite_of(cool), hot=sprite_of(hot), flash=flash_of(cool))
        rect = shared_rect(list(images.values()), px, row)
        for kind, suffix, fmt in (('cool', '', BODY_FORMAT), ('hot', '_hot', BODY_FORMAT), ('flash', '_Flash', FLASH_FORMAT)):
            sprites[(facing, pose, kind)] = write_sprite(PREFIX + facing + '_' + pose + suffix, images[kind], rect, px, row, fmt)
        if (facing, pose) == ('front', 'idle'):
            reach = int(VISUAL_TOP_HALF_WIDTH * PPU)
            rows = np.nonzero((images['flash'][:, px - reach:px + reach, 3] > 127).any(axis=1))[0]
            top = round((row - rows.min()) / PPU + VISUAL_TOP_HEADROOM, 3)
falls = {}
for facing in FACINGS:
    for pose in FALLS:
        if pose in SHARED and facing == 'rear':
            falls[(facing, pose)] = falls[('front', pose)]
            continue
        record = records[(facing, pose, 'hot')]
        fx, frow = record['pivot'][0], record['canvas'][1] - record['pivot'][1]
        image = with_shadow(sprite_of(record), record, fx, frow)
        name = {('front', 'fall-knee'): 'death_0', ('front', 'fall-down'): 'death_1'}.get(
            (facing, pose), pose if pose in SHARED else facing + '_' + pose)
        falls[(facing, pose)] = write_sprite(PREFIX + name, image, tight_rect(image, fx, frow), fx, frow, BODY_FORMAT)
keep = {s['file'] for s in written}
for stale in OUT.glob(PREFIX + '*.png'):
    if stale.name not in keep:
        stale.unlink()
        Path(str(stale) + '.meta').unlink(missing_ok=True)


def rows(field, keys, kind):
    out = ['  %s:' % field]
    for facing, pose in keys:
        out += ['  - Body: ' + ref(sprites[(facing, pose, kind)]), '    Flash: ' + ref(sprites[(facing, pose, 'flash')])]
    return out


lines = rows('_front', [('front', p) for p in FRAME_ORDER], 'cool') + rows('_rear', [('rear', p) for p in FRAME_ORDER], 'cool')
lines += ['  _death:'] + ['  - ' + ref(falls[('front', p)]) for p in ('fall-knee', 'fall-down')]
lines += ['  _visualTop: %s' % top, '  _shadowWidth: %s' % boss['shadow'], '  _walkCycleDistance: %s' % meta['walk_cycle_distance']]
lines += rows('_windup', [(f, 'windup') for f in FACINGS], 'cool')
lines += rows('_enragedFront', [('front', p) for p in FRAME_ORDER], 'hot') + rows('_enragedRear', [('rear', p) for p in FRAME_ORDER], 'hot')
lines += rows('_enragedWindup', [(f, 'windup') for f in FACINGS], 'hot')
lines += rows('_windupWalk', [(f, q) for f in FACINGS for q in WALK_QUARTERS], 'cool')
lines += rows('_enragedWindupWalk', [(f, q) for f in FACINGS for q in WALK_QUARTERS], 'hot')
for facing, field in (('front', '_fallFront'), ('rear', '_fallRear')):
    lines += ['  %s:' % field] + ['  - ' + ref(falls[(facing, p)]) for p in FALLS]
lines += ['  _fallSeconds:'] + ['  - %s' % meta['fall_seconds'][p] for p in FALLS] + ['  _frost: {fileID: 0}', '  _gloam: {fileID: 0}']
path = OUT / (boss['set'] + '.asset')
set_meta = Path(str(path) + '.meta')
set_guid = guid_of(set_meta)
head = ['%YAML 1.1', '%TAG !u! tag:unity3d.com,2011:', '--- !u!114 &11400000', 'MonoBehaviour:', '  m_ObjectHideFlags: 0',
        '  m_CorrespondingSourceObject: {fileID: 0}', '  m_PrefabInstance: {fileID: 0}', '  m_PrefabAsset: {fileID: 0}',
        '  m_GameObject: {fileID: 0}', '  m_Enabled: 1', '  m_EditorHideFlags: 0',
        '  m_Script: {fileID: 11500000, guid: %s, type: 3}' % SET_SCRIPT_GUID, '  m_Name: ' + boss['set'],
        '  m_EditorClassIdentifier: ']
path.write_text('\n'.join(head + lines) + '\n', encoding='utf-8', newline='\n')
set_meta.write_text('fileFormatVersion: 2\nguid: %s\nNativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 11400000\n'
                    '  userData: \n  assetBundleName: \n  assetBundleVariant: \n' % set_guid, encoding='utf-8', newline='\n')
size = sum(math.ceil(s['size'][0] / s['block']) * math.ceil(s['size'][1] / s['block']) * 16 for s in written)
print('%s: %d sprites, Android %.2f MiB, top %s, walk %s, largest %d, set %s'
      % (boss['set'], len(written), size / 2 ** 20, top, meta['walk_cycle_distance'], max(max(s['size']) for s in written), set_guid))
