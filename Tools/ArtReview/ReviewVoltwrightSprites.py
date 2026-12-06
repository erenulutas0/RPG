"""Review material for Tess Coil's packed sprites (PackVoltwrightSprites.py): exactly the atlas pixels Unity imports.

    python Tools/ArtReview/ReviewVoltwrightSprites.py --out DIR [--art-direction DIR] [--render DIR]

ReviewRiftbladeSprites.py's sheets, with Nix in the line-up. Writes to DIR:
    sheet-<clip>.png       every frame of a clip in all eight facings, 2x (nearest neighbour) on grey, the floor pivot
                           marked: idle, walk, walk-strike, strike (the mortar's shot), cast (the Overclock), hit, death
    lineup.png             Tess beside the Vanguard, Ilya and Nix at the same scale (their shipped atlases), five
                           facings, 2x on grey with the floor line
    phone-stone.png        the four at the S23's scale (120 pixels a world unit) and Tess at about 80 pixels tall, on
    phone-lava.png         the Foundry's dark violet stone (cropped from an in-game capture) and on molten orange
    gif-<clip>-<facing>.gif  walk, walk-strike, strike, cast and idle, south and south-east, at 2x the phone's scale on
                           stone
    portrait.png           the south idle frame (the portrait, as Nix's, Ilya's and the Vanguard's are) at 1x, 2x and 4x
                           on the hero-choice card's dark and on stone
    design-vs-render.png   with --render (the raw 4x frames): the design sheet's three views beside the model's

--art-direction names the ArtDirection folder (default <repo>/ArtDirection; a worktree has none): the stone capture
(2026-10-24/foundry-pit-eruption-01/pit-spill.png) and the design sheet (2026-12-06/three-heroes-01/02-tess-coil.png)
are read there. Sprites are cut by the rects and pivots in each atlas's .meta, so what the sheets show is what the game
draws.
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


OUT = Path(arg('--out', str(ROOT / 'TestResults/voltwright-review')))
ART_DIRECTION = Path(arg('--art-direction', str(ROOT / 'ArtDirection')))
RENDER = Path(arg('--render')) if arg('--render') else None
OUT.mkdir(parents=True, exist_ok=True)
CHARACTERS = ROOT / 'Assets/_Project/Art/Characters'
PPU = 100
PHONE = 120          # the S23's pixels per world unit (1080 across a 9-unit view)
FACINGS = ['south', 'south-east', 'east', 'north-east', 'north', 'north-west', 'west', 'south-west']
CLIPS = [('idle', 8, 'idle'), ('walk', 8, 'walk'), ('walk-strike', 8, 'walk strike (the shot on the run)'),
         ('strike', 5, 'strike (the Magma Mortar\'s shot over the shoulder)'), ('cast', 5, 'cast (the Overclock)'),
         ('hit', 3, 'hit'), ('death', 5, 'death')]
FONT = ImageFont.load_default(size=12)
FONT_BIG = ImageFont.load_default(size=15)
GREY = (74, 72, 80, 255)
INK = (20, 18, 24, 255)


class Atlas:
    """Every sprite of a set of atlas pages, cut by its .meta's rects, with its pivot in the frame's pixels."""

    def __init__(self, folder, pattern):
        self.frames = {}
        for png in sorted(Path(folder).glob(pattern)):
            page = Image.open(png).convert('RGBA')
            meta = Path(str(png) + '.meta').read_text(encoding='utf-8')
            sheet = meta[meta.index('  spriteSheet:'):]
            for m in re.finditer(r'      name: (\S+)\n      rect:\n        serializedVersion: 2\n        x: (\d+)\n'
                                 r'        y: (\d+)\n        width: (\d+)\n        height: (\d+)\n      alignment: \d+\n'
                                 r'      pivot: \{x: ([0-9.]+), y: ([0-9.]+)\}', sheet):
                name = m.group(1)
                x, y, w, h = (int(m.group(i)) for i in range(2, 6))
                px, py = float(m.group(6)), float(m.group(7))
                top = page.height - y - h
                self.frames[name] = (page.crop((x, top, x + w, top + h)), (px * w, (1 - py) * h))

    def frame(self, name):
        return self.frames[name]


TESS = Atlas(CHARACTERS / 'Voltwright', 'CHR_Voltwright_*.png')
NIX = Atlas(CHARACTERS / 'Riftblade', 'CHR_Riftblade_*.png')
ILYA = Atlas(CHARACTERS / 'CinderArcanist', 'CHR_CinderArcanist_*.png')
VANGUARD = Atlas(CHARACTERS / 'Vanguard', 'CHR_VanguardBlender_*.png')


def tess(clip, facing, k):
    return TESS.frame('voltwright_%s_%s_%d' % (clip, facing, k))


def paste(canvas, image, pivot, at, scale=1.0, smooth=True):
    if scale != 1.0:
        size = (max(1, round(image.width * scale)), max(1, round(image.height * scale)))
        image = image.resize(size, Image.BILINEAR if smooth else Image.NEAREST)
        pivot = (pivot[0] * scale, pivot[1] * scale)
    canvas.alpha_composite(image, (round(at[0] - pivot[0]), round(at[1] - pivot[1])))


def shadow(canvas, at, ppu, width=0.7):
    layer = Image.new('RGBA', canvas.size, (0, 0, 0, 0))
    rx, ry = width * ppu / 2, width * ppu / 4
    ImageDraw.Draw(layer).ellipse((at[0] - rx, at[1] - ry, at[0] + rx, at[1] + ry), fill=(8, 6, 12, 110))
    canvas.alpha_composite(layer.filter(ImageFilter.GaussianBlur(ppu * 0.04)))


def stone(size):
    capture = ART_DIRECTION / '2026-10-24/foundry-pit-eruption-01/pit-spill.png'
    if not capture.exists():
        return Image.new('RGBA', size, (52, 44, 66, 255))
    tile = Image.open(capture).convert('RGBA').crop((0, 1330, 560, 1700))
    out = Image.new('RGBA', size)
    for y in range(0, size[1], tile.height):
        for x in range(0, size[0], tile.width):
            out.paste(tile, (x, y))
    return out


def lava(size, seed=3):
    rng = np.random.default_rng(seed)
    h, w = size[1], size[0]
    field = np.zeros((h, w))
    for scale, weight in [(48, 0.55), (20, 0.3), (8, 0.15)]:
        coarse = rng.random((h // scale + 2, w // scale + 2))
        field += weight * np.asarray(Image.fromarray((coarse * 255).astype(np.uint8)).resize(
            (w + 2 * scale, h + 2 * scale), Image.BICUBIC))[scale:scale + h, scale:scale + w] / 255.0
    low, mid, high = np.array([170, 30, 2]), np.array([235, 62, 4]), np.array([255, 160, 24])
    t = np.clip((field - 0.25) / 0.5, 0, 1)[..., None]
    rgb = np.where(t < 0.6, low + (mid - low) * (t / 0.6), mid + (high - mid) * ((t - 0.6) / 0.4))
    return Image.fromarray(np.concatenate([rgb, np.full((h, w, 1), 255)], -1).astype(np.uint8), 'RGBA')


def caption(image, text, height=20, colour=(255, 190, 120, 255)):
    out = Image.new('RGBA', (image.width, image.height + height), INK)
    ImageDraw.Draw(out).text((6, 3), text, fill=colour, font=FONT_BIG)
    out.paste(image, (0, height))
    return out


def stack(images, gap=0):
    w = max(i.width for i in images)
    out = Image.new('RGBA', (w, sum(i.height for i in images) + gap * (len(images) - 1)), INK)
    y = 0
    for i in images:
        out.paste(i, (0, y))
        y += i.height + gap
    return out


def sheets():
    """Every clip, all eight facings a row each: 1x on grey with the pivot marked, then 2x nearest neighbour."""
    cell_w, cell_h, ground = 160, 200, 170
    for clip, n, title in CLIPS:
        rows = []
        for facing in FACINGS:
            row = Image.new('RGBA', (cell_w * n + 74, cell_h), GREY)
            d = ImageDraw.Draw(row)
            d.text((4, 4), facing, fill=(230, 220, 210, 255), font=FONT)
            for k in range(n):
                at = (74 + k * cell_w + cell_w / 2, ground)
                image, pivot = tess(clip, facing, k)
                paste(row, image, pivot, at)
                d.line((at[0] - 4, at[1], at[0] + 4, at[1]), fill=(90, 200, 255, 255))
                d.text((74 + k * cell_w + 4, cell_h - 15), str(k), fill=(230, 220, 210, 255), font=FONT)
            rows.append(row)
        sheet = stack(rows)
        sheet = sheet.resize((sheet.width * 2, sheet.height * 2), Image.NEAREST)
        caption(sheet, 'Tess Coil - %s: %d frames, eight facings (rendered, never mirrored), 2x of the atlas texels '
                       '(100 a world unit), the floor pivot in blue' % (title, n), 22).convert('RGB').save(
            OUT / ('sheet-%s.png' % clip))


def lineup():
    """The Vanguard, Ilya, Nix and Tess side by side at the same scale, standing, in five facings, with the floor."""
    facings = ['south', 'south-east', 'east', 'north-east', 'north']
    who = [('Vanguard', lambda f: VANGUARD.frame('vanguard_idle_%s_0' % f)),
           ('Ilya', lambda f: ILYA.frame('idle_%s_0' % f)),
           ('Nix', lambda f: NIX.frame('riftblade_idle_%s_0' % f)),
           ('Tess', lambda f: tess('idle', f, 0))]
    cell, ground, height = 120, 206, 232
    canvas = Image.new('RGBA', (cell * len(who) * len(facings) + 20 * (len(facings) - 1), height), GREY)
    d = ImageDraw.Draw(canvas)
    x = 0
    for facing in facings:
        for name, get in who:
            image, pivot = get(facing)
            paste(canvas, image, pivot, (x + cell / 2, ground))
            d.text((x + 6, height - 16), '%s %s' % (name, facing), fill=(230, 220, 210, 255), font=FONT)
            x += cell
        x += 20
    for y, label in ((ground, 'floor'), (ground - 100, '1 unit'), (ground - 120, '1.2'), (ground - 140, '1.4')):
        d.line((0, y, canvas.width, y), fill=(120, 200, 255, 90) if label == 'floor' else (120, 200, 255, 50))
        d.text((canvas.width - 44, y - 13), label, fill=(150, 210, 255, 255), font=FONT)
    canvas = canvas.resize((canvas.width * 2, canvas.height * 2), Image.NEAREST)
    caption(canvas, 'Line-up at one scale (the atlases\' 100 texels a world unit, 2x nearest): the Vanguard, Ilya, Nix '
                    'and Tess, standing (idle frame 0), the same floor line', 22).convert('RGB').save(OUT / 'lineup.png')


def phone():
    """The four at the S23's 120 pixels a unit, then Tess alone scaled to about 80 pixels tall, on stone and lava."""
    lineup = [('Vanguard SE', VANGUARD.frame('vanguard_idle_south-east_0')), ('Ilya SE', ILYA.frame('idle_south-east_0')),
              ('Nix SE', NIX.frame('riftblade_idle_south-east_0')), ('Tess SE', tess('idle', 'south-east', 0)),
              ('Tess S', tess('idle', 'south', 0)), ('Tess walk', tess('walk', 'south-west', 2)),
              ('Tess shot', tess('strike', 'south-east', 0)), ('Tess overclock', tess('cast', 'south-east', 1)),
              ('Tess NE', tess('idle', 'north-east', 0))]
    small = [('idle S', tess('idle', 'south', 0)), ('idle SE', tess('idle', 'south-east', 0)),
             ('walk SW', tess('walk', 'south-west', 2)), ('shot SE', tess('strike', 'south-east', 0)),
             ('shot S', tess('strike', 'south', 0)), ('overclock S', tess('cast', 'south', 1)),
             ('idle NE', tess('idle', 'north-east', 0)), ('idle W', tess('idle', 'west', 0)),
             ('death S', tess('death', 'south', 4))]
    # Tess's standing height in texels (idle south, to the top of the hair's puff and Pip): the scale that makes it
    # about 80 pixels tall.
    standing = tess('idle', 'south', 0)
    tall = standing[1][1]
    eighty = 80.0 / tall
    for name, background in (('stone', stone), ('lava', lava)):
        rows = []
        width, height, ground = 125 * len(lineup) + 20, 240, 214
        canvas = background((width, height)).copy()
        for i, (label, (image, pivot)) in enumerate(lineup):
            at = (70 + i * 125, ground)
            shadow(canvas, at, PHONE)
            paste(canvas, image, pivot, at, PHONE / PPU)
        labels = Image.new('RGBA', (width, 18), INK)
        d = ImageDraw.Draw(labels)
        for i, (label, _) in enumerate(lineup):
            tw = d.textlength(label, font=FONT)
            d.text((70 + i * 125 - tw / 2, 3), label, fill=(230, 220, 210, 255), font=FONT)
        game = stack([canvas, labels])
        rows.append(caption(game, 'Game size on the S23: 120 pixels a world unit (Tess about %d pixels tall), on %s'
                            % (round(tall * PHONE / PPU), name)))
        rows.append(caption(game.resize((game.width * 2, game.height * 2), Image.NEAREST),
                            'The same at 2x (nearest neighbour)'))
        width, height, ground = 70 * len(small) + 20, 120, 104
        canvas = background((width, height)).copy()
        for i, (label, (image, pivot)) in enumerate(small):
            at = (45 + i * 70, ground)
            shadow(canvas, at, PPU * eighty)
            paste(canvas, image, pivot, at, eighty)
        labels = Image.new('RGBA', (width, 18), INK)
        d = ImageDraw.Draw(labels)
        for i, (label, _) in enumerate(small):
            tw = d.textlength(label, font=FONT)
            d.text((45 + i * 70 - tw / 2, 3), label, fill=(230, 220, 210, 255), font=FONT)
        eighty_row = stack([canvas, labels])
        rows.append(caption(eighty_row, 'About 80 pixels tall (the family\'s readability check), on %s' % name))
        rows.append(caption(eighty_row.resize((eighty_row.width * 3, eighty_row.height * 3), Image.NEAREST),
                            'The same at 3x (nearest neighbour)'))
        stack(rows, 6).convert('RGB').save(OUT / ('phone-%s.png' % name))


def gifs():
    timing = {'idle': 200, 'walk': 50, 'walk-strike': 50, 'strike': 50, 'cast': 71, 'hit': 50, 'death': 111}
    floor = stone((240, 240))
    for facing in ('south-east', 'south'):
        for clip, n, _ in CLIPS:
            if clip not in ('idle', 'walk', 'walk-strike', 'strike', 'cast'):
                continue

            def frame(c, k):
                canvas = floor.copy()
                at = (120, 210)
                shadow(canvas, at, PHONE)
                image, pivot = tess(c, facing, k)
                paste(canvas, image, pivot, at, PHONE / PPU)
                return canvas.resize((canvas.width * 2, canvas.height * 2), Image.NEAREST).convert('RGB')
            images = [frame(clip, k) for k in range(n)]
            delays = [timing[clip]] * n
            if clip in ('strike', 'cast'):
                # The shot plays over 0.25 s of the Mortar's 1.8 s: the stance holds between the shots.
                images.append(frame('idle', 0))
                delays.append(1550 if clip == 'strike' else 500)
            loops = 3 if clip in ('walk', 'walk-strike') else 1
            images, delays = images * loops, delays * loops
            images[0].save(OUT / ('gif-%s-%s.gif' % (clip, facing)), save_all=True, append_images=images[1:],
                           duration=delays, loop=0, disposal=1)


def portrait():
    """The portrait is the south idle frame itself (as Nix's, Ilya's and the Vanguard's): at 1x, 2x and 4x, on the
    choice card's near-black and on stone."""
    image, pivot = tess('idle', 'south', 0)
    cells = []
    for scale in (1, 2, 4):
        w, h = image.width * scale + 40, image.height * scale + 40
        for name, bg in (('card', Image.new('RGBA', (w, h), (24, 20, 28, 255))), ('stone', stone((w, h)))):
            canvas = bg.copy()
            big = image.resize((image.width * scale, image.height * scale), Image.NEAREST)
            canvas.alpha_composite(big, (20, 20))
            cells.append(caption(canvas, '%dx, %s' % (scale, name), 18))
    out = Image.new('RGBA', (sum(c.width for c in cells) + 10 * (len(cells) - 1), max(c.height for c in cells)), INK)
    x = 0
    for c in cells:
        out.alpha_composite(c, (x, 0))
        x += c.width + 10
    caption(out, 'The portrait: voltwright_idle_south_0 (%d x %d texels), the south idle frame, as the family\'s '
                 'portraits are' % (image.width, image.height), 22).convert('RGB').save(OUT / 'portrait.png')


def design_vs_render():
    """The design sheet's front three-quarter, rear three-quarter and side views beside the model's raw renders (the 4x
    frames, before the reduction) in the facings that match them: south-west, north-east, east."""
    sheet = ART_DIRECTION / '2026-12-06/three-heroes-01/02-tess-coil.png'
    if RENDER is None or not sheet.exists():
        return
    design = Image.open(sheet).convert('RGBA')
    views = [design.crop((40, 0, 520, 887)), design.crop((500, 0, 1040, 887)), design.crop((1030, 0, 1420, 887))]
    renders = []
    for facing in ('south-west', 'north-east', 'east'):
        raw = Image.open(RENDER / facing / 'idle_0.png').convert('RGBA')
        box = raw.getbbox()
        crop = raw.crop((box[0] - 20, box[1] - 20, box[2] + 20, box[3] + 20))
        scale = 887 / crop.height
        crop = crop.resize((round(crop.width * scale), 887), Image.LANCZOS)
        cell = Image.new('RGBA', crop.size, (236, 236, 240, 255))
        cell.alpha_composite(crop)
        renders.append(cell)
    cells = views + renders
    out = Image.new('RGBA', (sum(c.width for c in cells) + 20 * (len(cells) - 1), 887), (236, 236, 240, 255))
    x = 0
    for c in cells:
        out.alpha_composite(c, (x, 0))
        x += c.width + 20
    caption(out, 'Design sheet (P1: front three-quarter, rear three-quarter, side) | the model: idle frame 0 south-west, '
                 'north-east, east (raw 4x renders; the halos are the packer\'s, not here)', 22).convert('RGB').save(
        OUT / 'design-vs-render.png')


sheets()
lineup()
phone()
gifs()
portrait()
design_vs_render()
print('VOLTWRIGHT_REVIEW', OUT)
