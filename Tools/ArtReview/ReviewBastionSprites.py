"""Review material for Orr Bramm's packed sprites (PackBastionSprites.py): exactly the atlas pixels Unity imports.

    python Tools/ArtReview/ReviewBastionSprites.py --out DIR [--art-direction DIR] [--render DIR]

Writes to DIR:
    sheet-<clip>.png        every frame of a clip in all eight facings, 2x (nearest neighbour) of the atlas texels on
                            grey, the floor pivot marked: idle, walk, walk-strike, strike, groundbreak (skill 2's
                            clip), hit, death; the poses of 2026-12-22 are ReviewBastionNixSkills.py's
    lineup.png              the Vanguard, Ilya, Nix and the Bastion at one scale (100 texels a world unit: the Bastion's
                            64-texel frames enlarged to it), five facings, the same floor line, with height marks
    phone-stone.png         the four at the S23's scale (120 pixels a world unit), then at the scale where Nix stands
    phone-lava.png          80 pixels tall, on the Foundry's dark violet stone (cropped from an in-game capture) and on
                            molten orange
    gif-<clip>-<facing>.gif walk, walk strike, strike, groundbreak, hit, death and idle, south and south-east, at 2x the
                            phone's scale on stone; the strike first slowed, then at the Cinder Saw's rhythm in a crowd
                            (its 5 frames over 0.13 s, the idle between, every 0.2 s)
    portrait.png            the south idle frame (the portrait, as Nix's and Ilya's) in the hero chooser's box beside
                            theirs
    design-vs-render.png    with --render (the raw 4x frames): the design sheet's front, rear and side views beside the
                            model's, and the flower close-up beside the render's breastplate

--art-direction names the ArtDirection folder (default <repo>/ArtDirection; a worktree has none): the stone capture
(2026-10-24/foundry-pit-eruption-01/pit-spill.png) and the design sheet (2026-12-06/three-heroes-01/01-orr-bramm.png)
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


OUT = Path(arg('--out', str(ROOT / 'TestResults/bastion-review')))
ART_DIRECTION = Path(arg('--art-direction', str(ROOT / 'ArtDirection')))
RENDER = Path(arg('--render')) if arg('--render') else None
OUT.mkdir(parents=True, exist_ok=True)
CHARACTERS = ROOT / 'Assets/_Project/Art/Characters'
FAMILY_PPU = 100     # the Vanguard's, Ilya's and Nix's texels a world unit
PHONE = 120          # the S23's pixels per world unit (1080 across a 9-unit view)
FACINGS = ['south', 'south-east', 'east', 'north-east', 'north', 'north-west', 'west', 'south-west']
CLIPS = [('idle', 8, 'idle'), ('walk', 8, 'walk'), ('walk-strike', 8, 'walk strike'), ('strike', 5, 'strike'),
         ('cast', 5, 'Groundbreak (skill 2)'), ('hit', 3, 'hit'), ('death', 5, 'death')]
FONT = ImageFont.load_default(size=12)
FONT_BIG = ImageFont.load_default(size=15)
GREY = (74, 72, 80, 255)
INK = (20, 18, 24, 255)


class Atlas:
    """Every sprite of a set of atlas pages, cut by its .meta's rects, with its pivot in the frame's pixels."""

    def __init__(self, folder, pattern):
        self.frames = {}
        self.ppu = None
        for png in sorted(Path(folder).glob(pattern)):
            page = Image.open(png).convert('RGBA')
            meta = Path(str(png) + '.meta').read_text(encoding='utf-8')
            self.ppu = float(re.search(r'spritePixelsToUnits: ([0-9.]+)', meta).group(1))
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


BASTION = Atlas(CHARACTERS / 'Bastion', 'CHR_Bastion_*.png')
NIX = Atlas(CHARACTERS / 'Riftblade', 'CHR_Riftblade_*.png')
ILYA = Atlas(CHARACTERS / 'CinderArcanist', 'CHR_CinderArcanist_*.png')
VANGUARD = Atlas(CHARACTERS / 'Vanguard', 'CHR_VanguardBlender_*.png')
PPU = BASTION.ppu


def bastion(clip, facing, k):
    return BASTION.frame('bastion_%s_%s_%d' % (clip, facing, k))


def at_family_scale(frame):
    """A Bastion frame enlarged from its texels to the family's 100 a unit (for the line-up)."""
    image, pivot = frame
    s = FAMILY_PPU / PPU
    return image.resize((round(image.width * s), round(image.height * s)), Image.BILINEAR), (pivot[0] * s, pivot[1] * s)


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
    canvas.alpha_composite(layer.filter(ImageFilter.GaussianBlur(float(ppu) * 0.04)))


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


def above_pivot(frame):
    """Texels from the pivot up to the frame's highest visible texel (alpha over a quarter)."""
    image, pivot = frame
    rows = np.nonzero(np.asarray(image)[..., 3] > 64)[0]
    return float(pivot[1] - rows.min())


def sheets():
    """Every clip, all eight facings a row each: 1x of the atlas texels on grey with the pivot marked, then 2x."""
    cell_w, cell_h, ground = 140, 200, 168
    for clip, n, title in CLIPS:
        rows = []
        for facing in FACINGS:
            row = Image.new('RGBA', (cell_w * n + 74, cell_h), GREY)
            d = ImageDraw.Draw(row)
            d.text((4, 4), facing, fill=(230, 220, 210, 255), font=FONT)
            for k in range(n):
                at = (74 + k * cell_w + cell_w / 2, ground)
                image, pivot = bastion(clip, facing, k)
                paste(row, image, pivot, at)
                d.line((at[0] - 4, at[1], at[0] + 4, at[1]), fill=(90, 200, 255, 255))
                d.text((74 + k * cell_w + 4, cell_h - 15), str(k), fill=(230, 220, 210, 255), font=FONT)
            rows.append(row)
        sheet = stack(rows)
        sheet = sheet.resize((sheet.width * 2, sheet.height * 2), Image.NEAREST)
        caption(sheet, 'Orr Bramm - %s: %d frames, eight facings (rendered, never mirrored), 2x of the atlas texels '
                       '(%d a world unit), the floor pivot in blue' % (title, n, PPU), 22).convert('RGB').save(
            OUT / ('sheet-%s.png' % ('groundbreak' if clip == 'cast' else clip)))


def lineup():
    """The four heroes side by side at one scale (100 texels a unit), standing, in five facings, the floor line and
    height marks."""
    facings = ['south', 'south-east', 'east', 'north-east', 'north']
    who = [('Vanguard', lambda f: VANGUARD.frame('vanguard_idle_%s_0' % f), 110),
           ('Ilya', lambda f: ILYA.frame('idle_%s_0' % f), 100),
           ('Nix', lambda f: NIX.frame('riftblade_idle_%s_0' % f), 100),
           ('Bastion', lambda f: at_family_scale(bastion('idle', f, 0)), 175)]
    ground, height, left = 250, 296, 70
    width = left + sum(c for _, _, c in who) * len(facings) + 24 * (len(facings) - 1)
    canvas = Image.new('RGBA', (width, height), GREY)
    d = ImageDraw.Draw(canvas)
    vanguard_top = above_pivot(VANGUARD.frame('vanguard_idle_south_0'))
    for y, label in ((ground, 'floor'), (ground - vanguard_top, 'Vanguard'), (ground - 1.3 * vanguard_top, '1.3x'),
                     (ground - 1.5 * vanguard_top, '1.5x')):
        d.line((0, y, canvas.width, y), fill=(120, 200, 255, 90) if label == 'floor' else (120, 200, 255, 55))
        d.text((4, y - 13), label, fill=(150, 210, 255, 255), font=FONT)
    x = left
    for facing in facings:
        d.text((x + 4, height - 16), facing, fill=(255, 200, 140, 255), font=FONT)
        for name, get, cell in who:
            image, pivot = get(facing)
            paste(canvas, image, pivot, (x + cell / 2, ground))
            tw = d.textlength(name, font=FONT)
            d.text((x + cell / 2 - tw / 2, height - 34), name, fill=(230, 220, 210, 255), font=FONT)
            x += cell
        x += 24
    canvas = canvas.resize((canvas.width * 2, canvas.height * 2), Image.NEAREST)
    caption(canvas, 'Line-up at one scale (100 texels a world unit, 2x nearest; the Bastion\'s %d-texel frames '
                    'enlarged to it): the Vanguard, Ilya, Nix and Orr Bramm, standing (idle frame 0), the same floor line'
            % PPU, 22).convert('RGB').save(OUT / 'lineup.png')
    standing = above_pivot(bastion('idle', 'south', 0)) / PPU
    return dict(vanguard=vanguard_top / FAMILY_PPU, bastion=standing)


def phone():
    """The four at the S23's 120 pixels a unit, then at the scale where Nix stands about 80 pixels tall (the
    Bastion beside Nix), on stone and lava."""
    def family(atlas, name):
        return atlas.frame(name), FAMILY_PPU

    def ours(clip, facing, k):
        return bastion(clip, facing, k), PPU
    lineup_row = [('Vanguard SE', family(VANGUARD, 'vanguard_idle_south-east_0')),
                  ('Ilya SE', family(ILYA, 'idle_south-east_0')),
                  ('Nix SE', family(NIX, 'riftblade_idle_south-east_0')),
                  ('Bastion SE', ours('idle', 'south-east', 0)), ('Bastion S', ours('idle', 'south', 0)),
                  ('walk SW', ours('walk', 'south-west', 2)), ('strike SE', ours('strike', 'south-east', 1)),
                  ('groundbreak SE', ours('cast', 'south-east', 1)), ('Bastion NE', ours('idle', 'north-east', 0))]
    small = [('Nix S', family(NIX, 'riftblade_idle_south_0')), ('idle S', ours('idle', 'south', 0)),
             ('idle SE', ours('idle', 'south-east', 0)), ('walk SW', ours('walk', 'south-west', 2)),
             ('strike SE', ours('strike', 'south-east', 1)), ('ground. E', ours('cast', 'east', 1)),
             ('idle NE', ours('idle', 'north-east', 0)), ('idle W', ours('idle', 'west', 0)),
             ('death S', ours('death', 'south', 4))]
    nix_tall = above_pivot(NIX.frame('riftblade_idle_south_0')) / FAMILY_PPU     # world units
    eighty = 80.0 / nix_tall                                                     # pixels a unit at "Nix 80 tall"
    for name, background in (('stone', stone), ('lava', lava)):
        rows = []
        step = 150
        width, height, ground = step * len(lineup_row) + 30, 300, 270
        canvas = background((width, height)).copy()
        for i, (label, ((image, pivot), ppu)) in enumerate(lineup_row):
            at = (85 + i * step, ground)
            shadow(canvas, at, PHONE, 1.0 if label.startswith(('Bastion', 'walk', 'strike', 'ground')) else 0.7)
            paste(canvas, image, pivot, at, PHONE / ppu)
        labels = Image.new('RGBA', (width, 18), INK)
        d = ImageDraw.Draw(labels)
        for i, (label, _) in enumerate(lineup_row):
            tw = d.textlength(label, font=FONT)
            d.text((85 + i * step - tw / 2, 3), label, fill=(230, 220, 210, 255), font=FONT)
        game = stack([canvas, labels])
        tall = above_pivot(bastion('idle', 'south', 0)) / PPU
        rows.append(caption(game, 'Game size on the S23: 120 pixels a world unit (the Bastion about %d pixels to the '
                                  'halo\'s top, Nix %d), on %s' % (round(tall * PHONE), round(nix_tall * PHONE), name)))
        rows.append(caption(game.resize((game.width * 2, game.height * 2), Image.NEAREST),
                            'The same at 2x (nearest neighbour)'))
        step = 90
        width, height, ground = step * len(small) + 30, 160, 140
        canvas = background((width, height)).copy()
        for i, (label, ((image, pivot), ppu)) in enumerate(small):
            at = (55 + i * step, ground)
            shadow(canvas, at, eighty, 0.7 if label.startswith('Nix') else 1.0)
            paste(canvas, image, pivot, at, eighty / ppu)
        labels = Image.new('RGBA', (width, 18), INK)
        d = ImageDraw.Draw(labels)
        for i, (label, _) in enumerate(small):
            tw = d.textlength(label, font=FONT)
            d.text((55 + i * step - tw / 2, 3), label, fill=(230, 220, 210, 255), font=FONT)
        eighty_row = stack([canvas, labels])
        rows.append(caption(eighty_row, 'Where Nix stands about 80 pixels tall (docs/46\'s check): the Bastion about %d, '
                                        'on %s' % (round(tall * eighty), name)))
        rows.append(caption(eighty_row.resize((eighty_row.width * 3, eighty_row.height * 3), Image.NEAREST),
                            'The same at 3x (nearest neighbour)'))
        stack(rows, 6).convert('RGB').save(OUT / ('phone-%s.png' % name))


def gifs():
    """Each clip at 2x the phone's scale on stone; the strike also at its rhythm in a crowd."""
    timing = {'idle': 200, 'walk': 50, 'walk-strike': 50, 'strike': 100, 'cast': 70, 'hit': 50, 'death': 110}
    floor = stone((300, 320))

    def frame(facing, c, k):
        canvas = floor.copy()
        at = (150, 280)
        shadow(canvas, at, PHONE, 1.0)
        image, pivot = bastion(c, facing, k)
        paste(canvas, image, pivot, at, PHONE / PPU)
        return canvas.resize((canvas.width * 2, canvas.height * 2), Image.NEAREST).convert('RGB')

    for facing in ('south-east', 'south'):
        for clip, n, _ in CLIPS:
            images = [frame(facing, clip, k) for k in range(n)]
            delays = [timing[clip]] * n
            if clip in ('strike', 'cast', 'hit'):
                images.append(frame(facing, 'idle', 0))
                delays.append(500)
            if clip == 'strike':
                # The Cinder Saw strikes every 0.2 s while an enemy is in reach: the clip over 0.13 s, the idle between.
                for burst in range(8):
                    images += [frame(facing, 'strike', k) for k in range(5)] + [frame(facing, 'idle', burst % 8)]
                    delays += [30, 30, 20, 30, 20, 70]
                images.append(frame(facing, 'idle', 0))
                delays.append(600)
            if clip == 'death':
                delays[-1] = 1500
            loops = 3 if clip in ('walk', 'walk-strike') else 1
            images, delays = images * loops, delays * loops
            name = 'groundbreak' if clip == 'cast' else clip
            images[0].save(OUT / ('gif-%s-%s.gif' % (name, facing)), save_all=True, append_images=images[1:],
                           duration=delays, loop=0, disposal=1)


def portrait():
    """The portrait is the south idle frame (as Nix's and Ilya's): shown in the hero chooser's box (preserve aspect)
    beside theirs."""
    box = (150, 190)
    entries = [('Ilya', ILYA.frame('idle_south_0')[0]), ('Nix', NIX.frame('riftblade_idle_south_0')[0]),
               ('Orr Bramm', bastion('idle', 'south', 0)[0])]
    canvas = Image.new('RGBA', ((box[0] + 20) * len(entries) + 20, box[1] + 50), (34, 28, 40, 255))
    d = ImageDraw.Draw(canvas)
    for i, (name, image) in enumerate(entries):
        x0, y0 = 20 + i * (box[0] + 20), 20
        d.rectangle((x0, y0, x0 + box[0], y0 + box[1]), fill=(52, 44, 62, 255), outline=(184, 140, 85, 255))
        s = min(box[0] / image.width, box[1] / image.height)
        im = image.resize((round(image.width * s), round(image.height * s)), Image.BILINEAR)
        canvas.alpha_composite(im, (round(x0 + (box[0] - im.width) / 2), round(y0 + (box[1] - im.height) / 2)))
        d.text((x0 + 4, y0 + box[1] + 8), name, fill=(230, 220, 210, 255), font=FONT_BIG)
    canvas = canvas.resize((canvas.width * 2, canvas.height * 2), Image.BILINEAR)
    caption(canvas, 'Portraits: each hero\'s south idle frame (bastion_idle_south_0 for Orr Bramm) fitted into the '
                    'chooser\'s box as HeroChoiceView does (preserve aspect), 2x', 22).convert('RGB').save(
        OUT / 'portrait.png')


def design_vs_render():
    """The design sheet's front three-quarter, rear three-quarter and side views beside the model's raw renders in the
    same facings, and the flower close-up beside the render's breastplate."""
    sheet = ART_DIRECTION / '2026-12-06/three-heroes-01/01-orr-bramm.png'
    if RENDER is None or not sheet.exists():
        return
    design = Image.open(sheet).convert('RGBA')
    views = [('front 3/4', design.crop((0, 0, 520, 887)), 'south-west'),
             ('rear 3/4', design.crop((500, 0, 1010, 887)), 'north-east'),
             ('side', design.crop((1000, 0, 1420, 887)), 'east')]
    cells = []
    for label, view, facing in views:
        raw = Image.open(RENDER / facing / 'idle_0.png').convert('RGBA')
        box = raw.getbbox()
        crop = raw.crop((box[0] - 20, box[1] - 20, box[2] + 20, box[3] + 20))
        scale = 887 / crop.height
        crop = crop.resize((round(crop.width * scale), 887), Image.LANCZOS)
        cell = Image.new('RGBA', crop.size, (236, 236, 240, 255))
        cell.alpha_composite(crop)
        cells += [view, cell]
    # The flower: the sheet's close-up beside the raw render's breastplate, south, enlarged.
    flower = design.crop((1410, 230, 1774, 640))
    raw = Image.open(RENDER / 'south' / 'idle_0.png').convert('RGBA')
    # The flower's petals are the render's densest patch of pale pink (warm rims and glints scatter a few such texels
    # elsewhere): crop round it.
    px = np.asarray(raw).astype(float) / 255
    r, g, b, a = px[..., 0], px[..., 1], px[..., 2], px[..., 3]
    petals = (r > 0.72) & (g > 0.6) & (b > 0.55) & (r - b > 0.04) & (r - b < 0.3) & (r - g > 0.05) & (a > 0.9)
    ys, xs = np.nonzero(petals)
    counts, xe, ye = np.histogram2d(xs, ys, bins=(raw.width // 24, raw.height // 24),
                                    range=((0, raw.width), (0, raw.height)))
    bx, by = np.unravel_index(np.argmax(counts), counts.shape)
    near = (np.abs(xs - (xe[bx] + 12)) < 30) & (np.abs(ys - (ye[by] + 12)) < 30)
    cx, cy = int(np.median(xs[near])), int(np.median(ys[near]))
    half = 34
    zoom = raw.crop((cx - half, cy - half, cx + half, cy + 2 * half))
    zoom = zoom.resize((round(zoom.width * 410 / zoom.height), 410), Image.LANCZOS)
    cell = Image.new('RGBA', zoom.size, (236, 236, 240, 255))
    cell.alpha_composite(zoom)
    tail = stack([flower.resize((round(flower.width * 410 / flower.height), 410)), cell], 20)
    tail = tail.crop((0, 0, tail.width, 887)) if tail.height > 887 else tail
    cells.append(tail)
    out = Image.new('RGBA', (sum(c.width for c in cells) + 20 * (len(cells) - 1), 887), (236, 236, 240, 255))
    x = 0
    for c in cells:
        out.alpha_composite(c, (x, 0))
        x += c.width + 20
    caption(out, 'Design sheet | the model, in pairs: front three-quarter (south-west), rear three-quarter (north-east), '
                 'side (east), idle frame 0, raw 4x renders; then the sheet\'s flower and the render\'s breastplate '
                 '(south)', 22).convert('RGB').save(OUT / 'design-vs-render.png')


sheets()
heights = lineup()
phone()
gifs()
portrait()
design_vs_render()
print('BASTION_REVIEW', OUT, 'standing (units above the pivot): Vanguard %.3f, Bastion %.3f (x%.2f)'
      % (heights['vanguard'], heights['bastion'], heights['bastion'] / heights['vanguard']))
