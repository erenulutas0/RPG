"""Review pictures of the skill 2 and skill 3 casts of Tess Coil and Sable Quill (docs/68, 2026-12-22), cut from the shipped
atlases by their .meta: exactly the texels the game draws.

    python Tools/ArtReview/ReviewRangedSkillPoses.py voltwright|beaconkeeper --out DIR [--art-direction DIR]

Writes to DIR:
    sheet-<clip>.png                every frame in all eight facings, 2x (nearest neighbour) on grey, the floor pivot marked
    gif-<clip>-south.gif, -south-east.gif   idle, the clip on its own clock, idle again; 2x the phone's scale, on the
                                    Foundry's stone
    compare.png                     idle, strike, cast, skill 2 and skill 3 at their peak, at the phone's size and at 3x, in
                                    two facings, the same figures as black silhouettes below, labelled in Turkish
"""
import re
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parents[2]
ARGS = sys.argv[1:]


def arg(name, default=None):
    return ARGS[ARGS.index(name) + 1] if name in ARGS else default


HEROES = {
    'voltwright': dict(folder='Voltwright', name='Tess Coil', clips=dict(skill2='Barrage', skill3='Coil Anchor'),
                       peaks=[('Bekleme', 'idle', 0), ('Vuruş', 'strike', 0), ('1. yetenek', 'cast', 1),
                              ('2. yetenek: Yaylım Ateşi', 'skill2', 2), ('3. yetenek: Bobin Çapası', 'skill3', 1)]),
    'beaconkeeper': dict(folder='Beaconkeeper', name='Sable Quill', clips=dict(skill2='Piercing Volley', skill3='Scatter Shot'),
                         peaks=[('Bekleme', 'idle', 0), ('Vuruş', 'strike', 1), ('1. yetenek', 'cast', 2),
                                ('2. yetenek: Delen Ok', 'skill2', 1), ('3. yetenek: Dağınık Atış', 'skill3', 1)]),
}
KEY = ARGS[0]
HERO = HEROES[KEY]
OUT = Path(arg('--out'))
OUT.mkdir(parents=True, exist_ok=True)
STONE = Path(arg('--art-direction', str(ROOT / 'ArtDirection'))) / '2026-10-24/foundry-pit-eruption-01/pit-spill.png'
PHONE = 1.2         # the S23's 120 pixels a world unit over the atlas's 100 texels
FACINGS = ['south', 'south-east', 'east', 'north-east', 'north', 'north-west', 'west', 'south-west']
GREY, INK, TEXT = (74, 72, 80, 255), (20, 18, 24, 255), (240, 230, 220, 255)


def font(size):
    try:
        return ImageFont.truetype('segoeui.ttf', size)
    except OSError:
        return ImageFont.load_default(size=size)


def load():
    frames = {}
    folder = ROOT / 'Assets/_Project/Art/Characters' / HERO['folder']
    for png in sorted(folder.glob('CHR_%s_*.png' % HERO['folder'])):
        page = Image.open(png).convert('RGBA')
        meta = Path(str(png) + '.meta').read_text(encoding='utf-8')
        for m in re.finditer(r'      name: (\S+)\n      rect:\n        serializedVersion: 2\n        x: (\d+)\n        y: (\d+)\n'
                             r'        width: (\d+)\n        height: (\d+)\n      alignment: \d+\n'
                             r'      pivot: \{x: ([0-9.]+), y: ([0-9.]+)\}', meta):
            x, y, w, h = (int(m.group(i)) for i in range(2, 6))
            top = page.height - y - h
            frames[m.group(1)] = (page.crop((x, top, x + w, top + h)),
                                  (float(m.group(6)) * w, (1 - float(m.group(7))) * h))
    return frames


FRAMES = load()


def get(clip, facing, k):
    return FRAMES['%s_%s_%s_%d' % (KEY, clip, facing, k)]


def timing(clip):
    """(frames, frames a second) from the art set."""
    motion = {'idle': 0, 'skill2': 8, 'skill3': 9}[clip]
    text = (ROOT / 'Assets/_Project/Art/Characters' / HERO['folder'] / (HERO['folder'] + 'ArtSet.asset')).read_text()
    fps = float(re.search(r'  - Motion: %d\n    FramesPerSecond: ([\d.]+)' % motion, text).group(1))
    return sum(1 for n in FRAMES if n.startswith('%s_%s_south_' % (KEY, clip)) and n.count('_') == 3), fps


def paste(canvas, image, pivot, at, scale=1.0, how=Image.BILINEAR, solid=False):
    if solid:
        flat = Image.new('RGBA', image.size, (12, 10, 16, 255))
        flat.putalpha(image.getchannel('A'))
        image = flat
    if scale != 1.0:
        image = image.resize((max(1, round(image.width * scale)), max(1, round(image.height * scale))), how)
        pivot = (pivot[0] * scale, pivot[1] * scale)
    canvas.alpha_composite(image, (round(at[0] - pivot[0]), round(at[1] - pivot[1])))


def stone(size):
    if not STONE.exists():
        return Image.new('RGBA', size, (52, 44, 66, 255))
    # A plain patch of the paving, mirrored both ways so its tiles meet without a seam.
    patch = Image.open(STONE).convert('RGBA').crop((290, 1430, 480, 1600))
    tile = Image.new('RGBA', (patch.width * 2, patch.height * 2))
    for x, y, image in ((0, 0, patch), (1, 0, patch.transpose(Image.FLIP_LEFT_RIGHT)), (0, 1, patch.transpose(Image.FLIP_TOP_BOTTOM)),
                        (1, 1, patch.transpose(Image.ROTATE_180))):
        tile.paste(image, (x * patch.width, y * patch.height))
    out = Image.new('RGBA', size)
    for y in range(0, size[1], tile.height):
        for x in range(0, size[0], tile.width):
            out.paste(tile, (x, y))
    return out


def shadow(canvas, at, scale):
    layer = Image.new('RGBA', canvas.size, (0, 0, 0, 0))
    rx, ry = 35 * scale, 17.5 * scale
    ImageDraw.Draw(layer).ellipse((at[0] - rx, at[1] - ry, at[0] + rx, at[1] + ry), fill=(8, 6, 12, 110))
    canvas.alpha_composite(layer.filter(ImageFilter.GaussianBlur(4 * scale)))


def extent(shots):
    """How far the shots reach from the pivot: left, up, right, down, in texels."""
    return [int(max(v)) + 4 for v in zip(*[(p[0], p[1], i.width - p[0], i.height - p[1]) for i, p in shots])]


def sheet(clip):
    n, fps = timing(clip)
    left, up, right, down = extent([get(clip, f, k) for f in FACINGS for k in range(n)])
    w, h = left + right, up + down
    out = Image.new('RGBA', (74 + w * n, h * len(FACINGS)), GREY)
    d = ImageDraw.Draw(out)
    for y, facing in enumerate(FACINGS):
        d.text((4, y * h + 4), facing, fill=TEXT, font=font(11))
        for k in range(n):
            at = (74 + k * w + left, y * h + up)
            paste(out, *get(clip, facing, k), at)
            d.line((at[0] - 4, at[1], at[0] + 4, at[1]), fill=(90, 200, 255, 255))
    out = out.resize((out.width * 2, out.height * 2), Image.NEAREST)
    top = Image.new('RGBA', (out.width, 26), INK)
    ImageDraw.Draw(top).text((6, 3), '%s - %s (%s): %d frames at %g a second, %.2f s; 2x of the atlas texels, the pivot in blue'
                             % (HERO['name'], clip, HERO['clips'][clip], n, fps, n / fps), fill=(255, 190, 120, 255), font=font(15))
    page = Image.new('RGBA', (out.width, out.height + 26), INK)
    page.paste(top, (0, 0))
    page.paste(out, (0, 26))
    page.convert('RGB').save(OUT / ('sheet-%s.png' % clip))


def gif(clip, facing):
    n, fps = timing(clip)
    idle_n, idle_fps = timing('idle')
    scale = PHONE * 2
    left, up, right, down = extent([get(clip, facing, k) for k in range(n)] + [get('idle', facing, k) for k in range(idle_n)])
    side = max(left, right)
    size = (int(side * 2 * scale) + 20, int((up + down) * scale) + 20)
    at = (size[0] / 2, up * scale + 10)
    back = stone(size)
    shadow(back, at, scale)
    shots = [('idle', k, 1000 / idle_fps) for k in range(4)] + [(clip, k, 1000 / fps) for k in range(n)] + \
            [('idle', k, 1000 / idle_fps) for k in range(4, idle_n)]
    frames = []
    for c, k, _ in shots:
        canvas = back.copy()
        paste(canvas, *get(c, facing, k), at, scale)
        frames.append(canvas.convert('RGB'))
    # One palette for every frame, so the stone does not shimmer: 86 colours for it, 170 for the figure's own, each shade
    # counted once so the small glows, the skin and the cloth keep theirs.
    shades = np.unique(np.concatenate([a[a[:, 3] > 200][:, :3] // 4 for a in
                                       (np.asarray(get(c, facing, k)[0]).reshape(-1, 4) for c, k, _ in shots)]), axis=0) * 4 + 2
    figure = Image.fromarray(shades.astype(np.uint8)[None]).quantize(170, Image.MEDIANCUT).getpalette()[:510]
    floor = back.convert('RGB').quantize(86, Image.MEDIANCUT).getpalette()[:258]
    palette = Image.new('P', (1, 1))
    palette.putpalette((figure + floor + [0] * 768)[:768])
    frames = [f.quantize(palette=palette, dither=Image.NONE) for f in frames]
    frames[0].save(OUT / ('gif-%s-%s.gif' % (clip, facing)), save_all=True, append_images=frames[1:], loop=0,
                   duration=[round(ms / 10) * 10 for _, _, ms in shots])


def compare():
    rows = []
    half = max(max(e[0], e[2]) for e in (extent([get(c, f, k) for _, c, k in HERO['peaks']]) for f in ('south', 'south-east')))
    for facing, label in (('south', 'güney (kameraya)'), ('south-east', 'güneydoğu')):
        shots = [get(clip, facing, k) for _, clip, k in HERO['peaks']]
        _, up, _, down = extent(shots)
        for scale, solid, text in ((PHONE, False, 'telefondaki boy (1x)'), (PHONE * 3, False, '3x'), (PHONE, True, 'siluet (1x)')):
            wide = int(2 * half * PHONE * 3) + 8
            canvas = stone((wide * len(shots), int((up + down) * scale) + 34)) if not solid else \
                Image.new('RGBA', (wide * len(shots), int((up + down) * scale) + 34), (150, 146, 158, 255))
            d = ImageDraw.Draw(canvas)
            for i, shot in enumerate(shots):
                at = ((i + 0.5) * wide, up * scale + 28)
                if not solid:
                    shadow(canvas, at, scale)
                paste(canvas, *shot, at, scale, solid=solid)
                name = HERO['peaks'][i][0]
                d.text(((i + 0.5) * wide - d.textlength(name, font=font(20)) / 2, 3), name, fill=INK if solid else TEXT, font=font(20))
                if i:
                    d.line((i * wide, 0, i * wide, canvas.height), fill=INK, width=4)
            tag = '%s, %s' % (label, text)
            d.text((canvas.width - d.textlength(tag, font=font(15)) - 8, canvas.height - 22), tag,
                   fill=INK if solid else (255, 200, 140, 255), font=font(15))
            rows.append(canvas)
    out = Image.new('RGBA', (max(r.width for r in rows), sum(r.height + 4 for r in rows)), INK)
    y = 0
    for r in rows:
        out.paste(r, (0, y))
        y += r.height + 4
    out.convert('RGB').save(OUT / 'compare.png')


for name in HERO['clips']:
    sheet(name)
    for way in ('south', 'south-east'):
        gif(name, way)
compare()
print('SKILL_POSES_REVIEWED', KEY, len(FRAMES), 'frames', OUT)
