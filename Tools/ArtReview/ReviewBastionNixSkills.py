"""Review pictures of the skill poses of 2026-12-22 for Orr Bramm (the Bastion) and Nix Vane (the Riftblade), cut from the
packed atlases by their .meta and set out as the art set lists them: exactly what the game draws.

    python Tools/ArtReview/ReviewBastionNixSkills.py --hero bastion|riftblade --out DIR [--art-direction DIR]

Writes to DIR:
    sheet-<clip>.png                    cast, skill2, skill3 (the motions, whatever their sprites are called): every frame in
                                        all eight facings, 2x of the texels, the floor pivot in blue
    gif-<clip>-south.gif, -south-east   the clip once at its own speed between two rests in the idle, at 2x the phone's scale
                                        on the Foundry's stone
    compare.png                         the peak frames of idle, strike, cast, skill2 and skill3 at the phone's size and at 3x
"""
import re
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parents[2]
ARGS = sys.argv[1:]


def arg(name, default=None):
    return ARGS[ARGS.index(name) + 1] if name in ARGS else default


HERO = arg('--hero', 'bastion')
OUT = Path(arg('--out', str(ROOT / ('TestResults/%s-skills' % HERO))))
STONE = Path(arg('--art-direction', str(ROOT / 'ArtDirection'))) / '2026-10-24/foundry-pit-eruption-01/pit-spill.png'
FOLDER, SET, TITLE = {'bastion': ('Bastion', 'BastionArtSet', 'Orr Bramm'),
                      'riftblade': ('Riftblade', 'RiftbladeArtSet', 'Nix Vane')}[HERO]
FOLDER = ROOT / 'Assets/_Project/Art/Characters' / FOLDER
FACINGS = ['south', 'south-east', 'east', 'north-east', 'north', 'north-west', 'west', 'south-west']
MOTION = {'idle': 0, 'strike': 3, 'cast': 4, 'skill2': 8, 'skill3': 9}
SKILLS = {'bastion': {'cast': 'Molten Guard', 'skill2': 'Groundbreak', 'skill3': 'Halo Cast'},
          'riftblade': {'cast': 'Phase Dash', 'skill2': 'Quicksilver Flurry', 'skill3': 'Mirror Riposte'}}[HERO]
TURKISH = {'bastion': [('idle', 0, 'Duruş'), ('strike', 1, 'Vuruş'), ('cast', 1, '1: Erimiş Kalkan'),
                       ('skill2', 1, '2: Yer Kıran'), ('skill3', 1, '3: Hale Atışı')],
           'riftblade': [('idle', 0, 'Duruş'), ('strike', 0, 'Vuruş'), ('cast', 2, '1: Faz Atılımı'),
                         ('skill2', 1, '2: Cıva Fırtınası'), ('skill3', 1, '3: Ayna Karşılığı')]}[HERO]
PHONE = 120     # the S23's pixels a world unit
GREY, INK = (74, 72, 80, 255), (20, 18, 24, 255)


def font(size):
    try:
        return ImageFont.truetype('segoeui.ttf', size)
    except OSError:
        return ImageFont.load_default(size=size)


def load():
    """{(motion, facing index): [(image, pivot)]}, the timings {motion: fps} and the texels a unit."""
    sprites, ppu = {}, None
    for path in sorted(FOLDER.glob('CHR_*.png')):
        page, meta = Image.open(path).convert('RGBA'), Path(str(path) + '.meta').read_text(encoding='utf-8')
        guid = re.search(r'^guid: (\w+)', meta, re.M).group(1)
        ppu = float(re.search(r'spritePixelsToUnits: ([0-9.]+)', meta).group(1))
        for block in meta[meta.index('  spriteSheet:'):].split('    - serializedVersion: 2\n')[1:]:
            x, y, w, h = (int(re.search(r'        %s: (\d+)' % k, block).group(1)) for k in ('x', 'y', 'width', 'height'))
            px, py = (float(v) for v in re.search(r'pivot: \{x: ([0-9.]+), y: ([0-9.]+)\}', block).groups())
            top = page.height - y - h
            sprites[(guid, re.search(r'internalID: (-?\d+)', block).group(1))] = (
                page.crop((x, top, x + w, top + h)), (px * w, (1 - py) * h))
    text = (FOLDER / (SET + '.asset')).read_text(encoding='utf-8')
    fps = {int(m): float(f) for m, f in re.findall(r'- Motion: (\d+)\n    FramesPerSecond: ([0-9.]+)', text)}
    clips = {}
    for m, f, frames in re.findall(r'- Motion: (\d+)\n    Facing: (\d+)\n    Frames:\n((?:    - \{.*\n)+)', text):
        clips[(int(m), int(f))] = [sprites[(g, i)] for i, g in re.findall(r'fileID: (-?\d+), guid: (\w+)', frames)]
    return clips, fps, ppu


CLIPS, FPS, PPU = load()


def paste(canvas, frame, at, scale=1.0, sample=Image.BILINEAR):
    image, pivot = frame
    if scale != 1:
        image = image.resize((max(1, round(image.width * scale)), max(1, round(image.height * scale))), sample)
    canvas.alpha_composite(image, (round(at[0] - pivot[0] * scale), round(at[1] - pivot[1] * scale)))


def stone(size, zoom=1):
    if not STONE.exists():
        return Image.new('RGBA', size, (52, 44, 66, 255))
    tile = Image.open(STONE).convert('RGBA').crop((0, 1330, 430, 1700))
    tile = tile.resize((tile.width * zoom, tile.height * zoom), Image.BILINEAR)
    out = Image.new('RGBA', size)
    for y in range(0, size[1], tile.height):
        for x in range(0, size[0], tile.width):
            out.paste(tile, (x, y))
    return out


def shadow(canvas, at, ppu):
    wide = 1.35 if HERO == 'bastion' else 0.7
    layer = Image.new('RGBA', canvas.size, (0, 0, 0, 0))
    rx, ry = wide * ppu / 2, wide * ppu / 4
    ImageDraw.Draw(layer).ellipse((at[0] - rx, at[1] - ry, at[0] + rx, at[1] + ry), fill=(8, 6, 12, 110))
    canvas.alpha_composite(layer.filter(ImageFilter.GaussianBlur(ppu * 0.04)))


def sheet(clip):
    frames = [CLIPS[(MOTION[clip], f)] for f in range(8)]
    boxes = [(p[0], i.width - p[0], p[1], i.height - p[1]) for row in frames for i, p in row]
    left, right, up, down = (int(max(b[k] for b in boxes)) + 5 for k in range(4))
    side, up, n = 40, up + 8, len(frames[0])
    out = Image.new('RGBA', (side + (left + right) * n, (up + down) * 8), GREY)
    d = ImageDraw.Draw(out)
    for f, row in enumerate(frames):
        for k, frame in enumerate(row):
            at = (side + k * (left + right) + left, f * (up + down) + up)
            paste(out, frame, at)
            d.line((at[0] - 4, at[1], at[0] + 4, at[1]), fill=(90, 200, 255, 255))
    out = out.resize((out.width * 2, out.height * 2), Image.NEAREST)
    framed = Image.new('RGBA', (out.width, out.height + 26), INK)
    framed.paste(out, (0, 26))
    d = ImageDraw.Draw(framed)
    d.text((6, 2), '%s - %s (%s): %d frames, %g a second, 2x of the texels' % (TITLE, SKILLS[clip], clip, n,
                                                                            FPS[MOTION[clip]]), fill=(255, 190, 120), font=font(16))
    for f, facing in enumerate(FACINGS):
        d.text((6, 30 + f * (up + down) * 2), facing, fill=(230, 220, 210), font=font(14))
    framed.convert('RGB').save(OUT / ('sheet-%s.png' % clip))


def gif(clip, facing):
    f, scale = FACINGS.index(facing), 2 * PHONE / PPU
    rest, frames = CLIPS[(0, f)], CLIPS[(MOTION[clip], f)]
    size = (640, 640) if HERO == 'bastion' else (480, 480)
    at = (size[0] // 2, size[1] - (110 if HERO == 'bastion' else 90))
    ground = stone(size, 2)
    shadow(ground, at, 2 * PHONE)
    shown = [(rest[k], 200) for k in range(5)] + [(x, 1000 / FPS[MOTION[clip]]) for x in frames]
    # One palette for the whole loop: most of it for the figure (its small cyan, red and ember lights would be lost in a
    # cut of the whole picture), the rest for the stone.
    strip = Image.new('RGBA', (sum(i.width for (i, _), _ in shown), max(i.height for (i, _), _ in shown)))
    x = 0
    for (image, _), _ in shown:
        strip.paste(image, (x, 0))
        x += image.width
    solid = [c for c in strip.getdata() if c[3] > 200]
    figure = Image.new('RGB', (len(solid), 1))
    figure.putdata([c[:3] for c in solid])
    colours = figure.quantize(170, Image.Quantize.MAXCOVERAGE).getpalette()[:170 * 3]
    colours += ground.convert('RGB').quantize(80, Image.Quantize.MEDIANCUT).getpalette()[:80 * 3]
    palette = Image.new('P', (1, 1))
    palette.putpalette(colours + colours[-3:] * (256 - len(colours) // 3))
    images, times = [], []
    for frame, ms in shown:
        canvas = ground.copy()
        paste(canvas, frame, at, scale)
        images.append(canvas.convert('RGB').quantize(palette=palette, dither=Image.Dither.NONE))
        times.append(int(round(ms / 10)) * 10)
    images[0].save(OUT / ('gif-%s-%s.gif' % (clip, facing)), save_all=True, append_images=images[1:], duration=times, loop=0)


def compare():
    """South and south-east, each pose at its peak: the phone's size on top, three times it under."""
    cell = 260 if HERO == 'bastion' else 190
    high = 310 if HERO == 'bastion' else 222
    foot = 45 if HERO == 'bastion' else 36
    rows = []
    for facing in (0, 1, 4):
        for zoom in ((1, 3) if facing != 4 else (1,)):
            row = stone((cell * 3 * len(TURKISH), high * zoom), zoom)
            for i, (clip, k, _) in enumerate(TURKISH):
                at = (int((i + 0.5) * cell * 3), (high - foot) * zoom)
                shadow(row, at, PHONE * zoom)
                paste(row, CLIPS[(MOTION[clip], facing)][k], at, zoom * PHONE / PPU, Image.BICUBIC)
            rows.append(row)
    head = 56
    out = Image.new('RGBA', (rows[0].width, head + sum(r.height for r in rows)), INK)
    d = ImageDraw.Draw(out)
    for i, (_, _, label) in enumerate(TURKISH):
        d.text(((i + 0.5) * cell * 3, head / 2), label, fill=(255, 214, 160), font=font(34), anchor='mm')
    y = head
    for r in rows:
        out.paste(r, (0, y))
        y += r.height
    out.convert('RGB').save(OUT / 'compare.png')


OUT.mkdir(parents=True, exist_ok=True)
for name in ('cast', 'skill2', 'skill3'):
    sheet(name)
    for direction in ('south', 'south-east'):
        gif(name, direction)
compare()
print('REVIEWED', HERO, OUT)
