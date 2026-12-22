"""Review pictures of the first two heroes' skill poses (docs/57's skills 2 and 3), from exactly the atlas pixels Unity
imports: the art set's clips, each frame cut from its page by the page's .meta.

    python Tools/ArtReview/ReviewSkillPoses.py --hero vanguard|ilya --out DIR [--against REV]

Writes to DIR: sheet-<clip>.png (every frame in the eight facings, the floor pivot marked), gif-<clip>-south.gif and
-south-east.gif (2x on the Foundry's stone, at the art set's rate, with a pause in the idle), and compare.png (the idle,
the strike, the cast and the skills at their peaks, at the phone's 120 pixels a unit and at 3x, labelled in Turkish).

--against REV also proves the frames REV had are unchanged: the pixels and pivot of every one of its sprites, its id and
its page's GUID, and that every sprite the set names exists.
"""
import io
import re
import subprocess
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parents[2]
ARGS = sys.argv[1:]


def arg(name, default=None):
    return ARGS[ARGS.index(name) + 1] if name in ARGS else default


ART = 'Assets/_Project/Art/Characters/'
HEROES = {
    'vanguard': dict(set=ART + 'Vanguard/VanguardRenderedArtSet.asset', pages=ART + 'Vanguard/CHR_VanguardBlender_%d.png',
                     clips={'skill2': 8}, shield='Vanguard',
                     compare=[(0, 0, 'Bekleme'), (3, 1, 'Vuruş'), (4, 2, '1: Ocak Patlaması'), (8, 1, '2: Demir İrade'),
                              (7, 2, '3: Kalkan Hücumu')]),
    'ilya': dict(set=ART + 'CinderArcanist/CinderArcanistArtSet.asset', pages=ART + 'CinderArcanist/CHR_CinderArcanist_%d.png',
                 clips={'skill2': 8, 'skill3': 9}, shield='Ilya',
                 compare=[(0, 0, 'Bekleme'), (3, 1, 'Vuruş'), (4, 2, '1: Pota Ağzı'), (8, 2, '2: Alev Mührü'),
                          (9, 2, '3: Kül Siperi')]),
}
HERO = HEROES[arg('--hero')]
OUT = Path(arg('--out'))
OUT.mkdir(parents=True, exist_ok=True)
FACINGS = ['south', 'south-east', 'east', 'north-east', 'north', 'north-west', 'west', 'south-west']
PPU, PHONE = 100, 120
FONT = 'C:/Windows/Fonts/segoeui.ttf'


def disk(path):
    p = ROOT / path
    return p.read_bytes() if p.exists() else None


def revision(rev):
    def read(path):
        r = subprocess.run(['git', '-C', str(ROOT), 'show', '%s:%s' % (rev, path)], capture_output=True)
        return r.stdout if r.returncode == 0 else None
    return read


class Pack:
    """An art set and its atlases as the .asset and the .meta files describe them."""

    def __init__(self, read):
        self.sprites, self.sizes = {}, []        # (page GUID, id) -> (name, pixels, pivot in pixels from the top left)
        index = 0
        while read(HERO['pages'] % index) is not None:
            page = Image.open(io.BytesIO(read(HERO['pages'] % index))).convert('RGBA')
            meta = read(HERO['pages'] % index + '.meta').decode('utf-8').replace('\r\n', '\n')
            guid = re.search(r'^guid: (\w{32})', meta, re.M).group(1)
            self.sizes.append(page.size)
            for m in re.finditer(r'      name: (\S+)\n      rect:\n        serializedVersion: 2\n        x: (\d+)\n        y: (\d+)\n'
                                 r'        width: (\d+)\n        height: (\d+)\n      alignment: 9\n'
                                 r'      pivot: \{x: ([\d.]+), y: ([\d.]+)\}(?:.*\n)*?      internalID: (-?\d+)', meta):
                x, y, w, h = (int(v) for v in m.group(2, 3, 4, 5))
                top = page.height - y - h
                self.sprites[(guid, int(m.group(8)))] = (m.group(1), page.crop((x, top, x + w, top + h)),
                                                         (float(m.group(6)) * w, (1 - float(m.group(7))) * h))
            index += 1
        text = read(HERO['set']).decode('utf-8').replace('\r\n', '\n')
        self.fps = {int(m): float(f) for m, f in re.findall(r'- Motion: (\d+)\n    FramesPerSecond: (\S+)', text)}
        self.clips = {}
        for m, f, refs in re.findall(r'- Motion: (\d+)\n    Facing: (\d)\n    Frames:\n((?:    - \{.*\}\n)+)', text):
            keys = [(g, int(i)) for i, g in re.findall(r'fileID: (-?\d+), guid: (\w{32})', refs)]
            self.clips[(int(m), int(f))] = [self.sprites[k] for k in keys]        # a KeyError: a sprite no page holds


NOW = Pack(disk)
MB = sum(w * h for w, h in NOW.sizes) / 2 ** 20
if arg('--against'):
    old = Pack(revision(arg('--against')))
    changed = [name for key, (name, image, pivot) in old.sprites.items()
               if key not in NOW.sprites or NOW.sprites[key][0] != name or NOW.sprites[key][2] != pivot
               or not np.array_equal(np.asarray(NOW.sprites[key][1]), np.asarray(image))]
    same = all(NOW.clips[k] is not None and [s[0] for s in NOW.clips[k]] == [s[0] for s in v] for k, v in old.clips.items())
    print('%s: %d earlier frames, %d changed; earlier clips the same: %s; ASTC 4x4 %.2f MB -> %.2f MB (%d -> %d frames, %s)' % (
        HERO['shield'], len(old.sprites), len(changed), same, sum(w * h for w, h in old.sizes) / 2 ** 20, MB,
        len(old.sprites), len(NOW.sprites), NOW.sizes[len(old.sizes):]))
    if changed or not same:
        sys.exit('Earlier frames changed: %s' % changed[:5])


def paste(canvas, sprite, at, scale=1.0):
    _, image, (px, py) = sprite
    if scale != 1.0:
        image = image.resize((max(1, round(image.width * scale)), max(1, round(image.height * scale))), Image.BILINEAR)
    canvas.alpha_composite(image, (round(at[0] - px * scale), round(at[1] - py * scale)))


def shadow(canvas, at, ppu, width=0.78):
    layer = Image.new('RGBA', canvas.size, (0, 0, 0, 0))
    rx, ry = width * ppu / 2, width * ppu / 4
    ImageDraw.Draw(layer).ellipse((at[0] - rx, at[1] - ry, at[0] + rx, at[1] + ry), fill=(8, 6, 12, 110))
    canvas.alpha_composite(layer.filter(ImageFilter.GaussianBlur(ppu * 0.04)))


def stone(size):
    path = 'ArtDirection/2026-10-24/foundry-pit-eruption-01/pit-spill.png'       # a sparse worktree has it in git only
    capture = Image.open(io.BytesIO(disk(path) or revision('HEAD')(path))).convert('RGBA')
    out = Image.new('RGBA', size)
    for x in range(0, size[0], 220):        # the same clear patch of the floor behind every figure
        out.paste(capture.crop((215, 1335, 435, 1335 + min(250, size[1]))), (x, 0))
        if size[1] > 270:
            out.paste(capture.crop((215, 1335, 435, 1585)), (x, 250))
    return out


CELL, PIVOT_Y = (220, 240), 185
for clip, motion in HERO['clips'].items():
    count = len(NOW.clips[(motion, 0)])
    sheet = Image.new('RGBA', (CELL[0] * count, CELL[1] * 8), (74, 72, 80, 255))
    draw = ImageDraw.Draw(sheet)
    for f, facing in enumerate(FACINGS):
        for k, sprite in enumerate(NOW.clips[(motion, f)]):
            at = (k * CELL[0] + CELL[0] / 2, f * CELL[1] + PIVOT_Y)
            paste(sheet, sprite, at)
            draw.line((at[0] - 4, at[1], at[0] + 4, at[1]), fill=(90, 200, 255, 255))
        draw.text((4, f * CELL[1] + 4), facing, fill=(230, 220, 210, 255))
    sheet.convert('RGB').save(OUT / ('sheet-%s.png' % clip))
    for f in (0, 1):
        idle = NOW.clips[(0, f)]
        shown = [(s, 1000 / NOW.fps[motion]) for s in NOW.clips[(motion, f)]] + [(idle[k % 8], 200) for k in range(5)]
        images = []
        for sprite, _ in shown:
            canvas = stone(CELL)
            shadow(canvas, (CELL[0] / 2, PIVOT_Y), PPU)
            paste(canvas, sprite, (CELL[0] / 2, PIVOT_Y))
            images.append(canvas.resize((CELL[0] * 2, CELL[1] * 2), Image.NEAREST).convert('RGB'))
        # One palette for the whole GIF, or the floor flickers: the floor once and the figures alone, so the few ember and
        # gold texels keep their colours.
        figures = np.concatenate([np.asarray(s[1])[np.asarray(s[1])[..., 3] > 200][:, :3] for s, _ in shown])
        vivid = figures[figures.max(axis=1).astype(int) - figures.min(axis=1) > 70]
        ground = np.asarray(stone(CELL).convert('RGB')).reshape(-1, 3)
        colours = [Image.fromarray(np.ascontiguousarray(c[None])).quantize(n).getpalette()[:n * 3]
                   for c, n in ((ground, 96), (figures, 80), (vivid, 80))]
        palette = Image.new('P', (1, 1))
        palette.putpalette(sum(colours, []))
        images = [im.quantize(palette=palette, dither=Image.Dither.FLOYDSTEINBERG) for im in images]
        images[0].save(OUT / ('gif-%s-%s.gif' % (clip, FACINGS[f])), save_all=True, append_images=images[1:],
                       duration=[round(ms / 10) * 10 for _, ms in shown], loop=0, disposal=1)

# compare.png: two rows (south, south-east) at 3x, over the same at the phone's size.
columns = HERO['compare']
W, H, BAR = 220, 250, 30
big = stone((W * len(columns), H * 2))
phone = stone((W * len(columns), H))
for i, (motion, k, _) in enumerate(columns):
    for f in (0, 1):
        at = (i * W + W / 2, f * H + 195)
        shadow(big, at, PPU)
        paste(big, NOW.clips[(motion, f)][k], at)
    at = (i * W + W / 2, 205)
    shadow(phone, at, PHONE)
    paste(phone, NOW.clips[(motion, 0)][k], at, PHONE / PPU)
big = big.resize((big.width * 3, big.height * 3), Image.BICUBIC)
out = Image.new('RGB', (big.width, big.height + phone.height + BAR * 4), (20, 18, 24))
draw = ImageDraw.Draw(out)
font, small = ImageFont.truetype(FONT, 38), ImageFont.truetype(FONT, 24)
for i, (_, _, label) in enumerate(columns):
    draw.text((i * W * 3 + W * 1.5, BAR), label, fill=(255, 205, 140), font=font, anchor='mm')
out.paste(big.convert('RGB'), (0, BAR * 2))
draw.text((big.width / 2, big.height + BAR * 3), 'Telefondaki gerçek boyut', fill=(220, 210, 200), font=small, anchor='mm')
out.paste(phone.convert('RGB'), ((big.width - phone.width) // 2, big.height + BAR * 4))
out.save(OUT / 'compare.png')
print('SKILL_POSES', HERO['shield'], '%.2f MB' % MB, OUT)
