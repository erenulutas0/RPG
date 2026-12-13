"""Packs the enemies of floors 4 and 5 (docs/72) and the crowd that walks round them (docs/72 10-11), the owner's Blender
deliveries of finished sprites, into the game's sprites and their EnemyArtSets, on the horde's and the elites' contract (the
Pollen Wraith's, the Cinder Bloom's).

    python Tools/ArtReview/PackNewFloorEnemies.py [--out DIR]

--out: another folder than the project's, for a dry run. It draws nothing: the delivered frames carry their light and outline.
Every standing pose is trimmed to a rect symmetric about the pivot, in whole 4x4 ASTC blocks, its white flash beside it (the
body less its outline: the silhouette one texel in, ASTC 6x6); the dying and the remains are trimmed tight. The poses the set
has no place for - the hush, the ring, the focus and the leap - lie beside it as act-<n>, for the prefab's EnemyActView. The
importer is the Glass Regent's. Existing GUIDs are kept. Writes sprites.json beside this run's print for the prefabs.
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
FOUR = ROOT / 'ArtDirection/2026-12-12/new-floor-enemies-01'
CHOIR = ROOT / 'ArtDirection/2026-12-13/new-floor-crowd-01/choir'
CHOIR_FIX = CHOIR.parent / 'choir-fix-01'       # the Drudge again, its back board repaired
OBSERVATORY = CHOIR.parent / 'observatory'
SET_SCRIPT_GUID = 'ec76f54135d844f881ee6222cf455ad2'    # Scripts/Art/Unity/EnemyArtSet.cs.meta
FACINGS = ['front', 'rear']
WALK = ['idle', 'step-a', 'step-b', 'strike', 'pass-a', 'pass-b']       # the set's order (EnemyArtSet)
CREATURES = {
    'husher': dict(name='Husher', walk=WALK, acts=['hush-0', 'hush-1'], dying=5, shadow=.6, beat=.2),
    'bell-thrall': dict(name='BellThrall', walk=WALK, acts=['ring-0', 'ring-1'], dying=5, shadow=1.15, beat=.22),
    # The moth has no passing frames and never lands: its wings beat by the clock (VoidMothView), the distance only a fallback.
    'void-moth': dict(name='VoidMoth', walk=WALK[:4], acts=[], dying=4, shadow=.42, beat=.18, cycle=.5),
    'lens-stalker': dict(name='LensStalker', walk=WALK, acts=['focus-0', 'focus-1', 'leap-0', 'leap-1'], dying=5, shadow=.9,
                         beat=.22),
    # The Choir's crowd (docs/72 10): each takes the walk and the strike's beat of the creature it stands in for.
    'tin-chorister': dict(name='TinChorister', walk=WALK, acts=[], dying=5, shadow=.42, beat=.18, src=CHOIR),
    'bellows-drudge': dict(name='BellowsDrudge', walk=WALK, acts=[], dying=5, shadow=.8, beat=.2, src=CHOIR_FIX),
    'ticker': dict(name='Ticker', walk=WALK, acts=[], dying=5, shadow=.44, beat=.15, src=CHOIR),
    'cog-penitent': dict(name='CogPenitent', walk=WALK, acts=[], dying=5, shadow=1.05, beat=.25, src=CHOIR),
    # The Observatory's (docs/72 11), the Void Moth its tiny one already.
    'ash-scribe': dict(name='AshScribe', walk=WALK, acts=[], dying=5, shadow=.8, beat=.2, src=OBSERVATORY),
    'arc-hound': dict(name='ArcHound', walk=WALK, acts=[], dying=5, shadow=.66, beat=.15, src=OBSERVATORY),
    'fallen-star': dict(name='FallenStar', walk=WALK, acts=[], dying=5, shadow=1.05, beat=.25, src=OBSERVATORY),
}
PPU, MARGIN, SEEN, ANDROID_MAX, BODY_FORMAT, FLASH_FORMAT = 128, 2, 12, 512, 48, 50
DEATH_STEP, DEATH_STEPS = .06, 10
VISUAL_TOP_HALF_WIDTH, VISUAL_TOP_HEADROOM = .3, .08

parser = argparse.ArgumentParser()
parser.add_argument('--out')
args = parser.parse_args()
BASE = Path(args.out) if args.out else CHARACTERS
METAS = {src: json.loads((src / 'frames.json').read_text(encoding='utf-8')) for src in (FOUR, CHOIR, CHOIR_FIX, OBSERVATORY)}
assert all(meta['ppu'] == PPU for meta in METAS.values())
TEMPLATE = (CHARACTERS / 'GlassRegent/CHR_GlassRegent_front_idle.png.meta').read_text(encoding='utf-8')
ANDROID = re.compile(r'(    buildTarget: Android\n(?:    [^\n]*\n)*?    textureFormat: )(\d+)')
assert ANDROID.search(TEMPLATE).group(2) == str(BODY_FORMAT)


def guid_of(path):
    if path.exists():
        m = re.search(r'^guid: ([0-9a-f]{32})', path.read_text(encoding='utf-8'), re.M)
        if m:
            return m.group(1)
    return uuid.uuid4().hex


def write(path, text):
    path.write_text(text, encoding='utf-8', newline='\n')


def flash_of(image):
    """White over the body without its outline: the silhouette one texel in from every side."""
    a = np.pad(image[..., 3], 1)
    inner = np.minimum.reduce([a[1:-1, 1:-1], a[:-2, 1:-1], a[2:, 1:-1], a[1:-1, :-2], a[1:-1, 2:]])
    out = np.full(image.shape, 255, np.uint8)
    out[..., 3] = inner
    out[inner < 2] = 0
    return out


def rect_of(image, px, row, symmetric):
    ys, xs = np.nonzero(image[..., 3] >= SEEN)
    x0, x1, y0, y1 = xs.min(), xs.max() + 1, min(ys.min(), row) - MARGIN, max(ys.max() + 1, row) + MARGIN
    if symmetric:
        half = max(px - x0, x1 - px) + MARGIN
        half += half % 2
        x0, x1 = px - half, px + half
    else:
        x0, x1 = min(x0, px) - MARGIN, max(x1, px) + MARGIN
        x0 -= (-(x1 - x0)) % 4
    y0 -= (-(y1 - y0)) % 4
    return int(x0), int(y0), int(x1), int(y1)


def cut(image, rect):
    x0, y0, x1, y1 = rect
    out = np.zeros((y1 - y0, x1 - x0, 4), np.uint8)
    h, w = image.shape[:2]
    sx0, sy0, sx1, sy1 = max(x0, 0), max(y0, 0), min(x1, w), min(y1, h)
    out[sy0 - y0:sy1 - y0, sx0 - x0:sx1 - x0] = image[sy0:sy1, sx0:sx1]
    return out


report = {}
for key, creature in CREATURES.items():
    src = creature.get('src', FOUR)
    info = METAS[src]['creatures'][key]
    (cw, ch), (px, py) = info['canvas'], info['pivot']
    row = ch - py
    out = BASE / creature['name']
    prefix = 'CHR_%s_' % creature['name']
    out.mkdir(parents=True, exist_ok=True)
    folder = Path(str(out) + '.meta')
    if not folder.exists():
        write(folder, 'fileFormatVersion: 2\nguid: %s\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n'
                      '  assetBundleName: \n  assetBundleVariant: \n' % uuid.uuid4().hex)
    written = []

    def load(name):
        image = np.array(Image.open(src / 'sprites-final' / key / (name + '.png')).convert('RGBA'))
        assert image.shape[:2] == (ch, cw), name
        return image

    def sprite(name, image, rect, fmt):
        pixels = cut(image, rect)
        h, w = pixels.shape[:2]
        if max(w, h) > ANDROID_MAX or w % 4 or h % 4:
            sys.exit('%s is %dx%d' % (name, w, h))
        path = out / (prefix + name + '.png')
        meta_path = Path(str(path) + '.meta')
        guid = guid_of(meta_path)
        Image.fromarray(pixels, 'RGBA').save(path, optimize=True)
        text = re.sub(r'^guid: [0-9a-f]{32}', 'guid: ' + guid, TEMPLATE, count=1, flags=re.M)
        x = '0.5' if px - rect[0] == rect[2] - px else '%.8f' % ((px - rect[0]) / w)
        pivot = '{x: %s, y: %.8f}' % (x, (rect[3] - row) / h)
        text = re.sub(r'^  spritePivot: \{[^}]*\}', '  spritePivot: ' + pivot, text, count=1, flags=re.M)
        write(meta_path, ANDROID.sub(lambda m: m.group(1) + str(fmt), text, count=1))
        block = 6 if fmt == FLASH_FORMAT else 4
        written.append((path.name, math.ceil(w / block) * math.ceil(h / block) * 16, max(w, h)))
        return guid

    poses = {}
    for facing in FACINGS:
        for pose in creature['walk'] + ['windup'] + creature['acts']:
            image = load(facing + '_' + pose)
            rect = rect_of(image, px, row, True)
            name = facing + '-' + pose
            poses[facing, pose] = (sprite(name, image, rect, BODY_FORMAT),
                                   sprite(name + '_Flash', flash_of(image), rect, FLASH_FORMAT))
    idle = load('front_idle')
    reach = int(VISUAL_TOP_HALF_WIDTH * PPU)
    rows = np.nonzero((idle[:, px - reach:px + reach, 3] > 127).any(axis=1))[0]
    top = round((row - rows.min()) / PPU + VISUAL_TOP_HEADROOM, 3)
    single = {}
    for pose in ['death-collapse', 'death-cool'] + ['%s_dying-%d' % (f, i) for f in FACINGS for i in range(creature['dying'])]:
        image = load(pose)
        name = 'dying-%s-%s' % (pose[:pose.index('_')], pose[-1]) if '_' in pose else pose
        single[pose] = sprite(name, image, rect_of(image, px, row, False), BODY_FORMAT)
    keep = {w[0] for w in written}
    for stale in out.glob(prefix + '*.png'):
        if stale.name not in keep:
            stale.unlink()
            Path(str(stale) + '.meta').unlink(missing_ok=True)

    ref = lambda guid: '{fileID: 21300000, guid: %s, type: 3}' % guid
    frame = lambda p: ['  - Body: ' + ref(poses[p][0]), '    Flash: ' + ref(poses[p][1])]
    lines = []
    for facing, field in (('front', '_front'), ('rear', '_rear')):
        lines += ['  %s:' % field] + [l for p in creature['walk'] for l in frame((facing, p))]
    lines += ['  _death:'] + ['  - ' + ref(single[p]) for p in ('death-collapse', 'death-cool')]
    lines += ['  _visualTop: %s' % top, '  _shadowWidth: %s' % creature['shadow'],
              '  _walkCycleDistance: %s' % (info['walk_cycle_distance'] or creature['cycle'])]
    lines += ['  _strikeWindup:'] + [l for f in FACINGS for l in frame((f, 'windup'))]
    lines += ['  _strikeWindupSeconds: %s' % creature['beat']]
    # Its own death: the drawings, the last held; seen from the front the remains go dark at the end (they share its facing).
    last = creature['dying'] - 1
    for facing, field in (('front', '_deathFront'), ('rear', '_deathRear')):
        steps = ['%s_dying-%d' % (facing, min(i, last)) for i in range(DEATH_STEPS)]
        if facing == 'front':
            steps[-3:] = ['death-cool'] * 3
        lines += ['  %s:' % field] + ['  - ' + ref(single[s]) for s in steps]
    lines += ['  _deathStep: %s' % DEATH_STEP, '  _frost: {fileID: 0}', '  _gloam: {fileID: 0}']
    set_name = creature['name'] + 'ArtSet'
    path = out / (set_name + '.asset')
    set_meta = Path(str(path) + '.meta')
    set_guid = guid_of(set_meta)
    head = ['%YAML 1.1', '%TAG !u! tag:unity3d.com,2011:', '--- !u!114 &11400000', 'MonoBehaviour:', '  m_ObjectHideFlags: 0',
            '  m_CorrespondingSourceObject: {fileID: 0}', '  m_PrefabInstance: {fileID: 0}', '  m_PrefabAsset: {fileID: 0}',
            '  m_GameObject: {fileID: 0}', '  m_Enabled: 1', '  m_EditorHideFlags: 0',
            '  m_Script: {fileID: 11500000, guid: %s, type: 3}' % SET_SCRIPT_GUID, '  m_Name: ' + set_name,
            '  m_EditorClassIdentifier: ']
    write(path, '\n'.join(head + lines) + '\n')
    write(set_meta, 'fileFormatVersion: 2\nguid: %s\nNativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 11400000\n'
                    '  userData: \n  assetBundleName: \n  assetBundleVariant: \n' % set_guid)
    report[creature['name']] = dict(set=set_guid, acts={f: [poses[f, p] for p in creature['acts']] for f in FACINGS})
    print('%s: %d sprites, Android %.2f MiB, top %s, largest %d, set %s'
          % (set_name, len(written), sum(w[1] for w in written) / 2 ** 20, top, max(w[2] for w in written), set_guid))
if not args.out:
    (ROOT / 'TestResults').mkdir(exist_ok=True)
    (ROOT / 'TestResults/new-floor-enemies.json').write_text(json.dumps(report, indent=1), encoding='utf-8')
