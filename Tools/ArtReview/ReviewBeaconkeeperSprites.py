"""Review material for Sable Quill's packed sprites (PackBeaconkeeperSprites.py): exactly the atlas pixels Unity imports.

    python Tools/ArtReview/ReviewBeaconkeeperSprites.py --out DIR [--art-direction DIR] [--render DIR]
        [--literal DIR --lighter DIR]

Writes to DIR:
    sheet-<clip>.png       every frame of a clip in all eight facings, 2x (nearest neighbour) on grey, the floor pivot
                           marked: idle, walk, walk-strike, strike, cast, hit, death
    lineup.png             Sable beside the Vanguard, Ilya and Nix at the same scale (their shipped atlases), five
                           facings, 2x on grey with the floor line
    phone-stone.png        the four at the S23's scale (120 pixels a world unit), then Sable alone at the scale of
    phone-lava.png         Nix's 80-pixel check, on the Foundry's dark violet stone (cropped from an in-game capture)
                           and on molten orange
    readability-stone.png  with --render, --literal and --lighter: the readability measures, proved - the same frames
                           in the sheet's flat accents, with a lighter black, and as shipped, on one stone at the
                           phone's scale and at Nix's 80-pixel check's, with the share of the figure's texels that
                           melt into the stone (CIELAB delta E under 10 against the stone behind) and that stand out
                           (over 30), averaged over many placements
    gif-<clip>-<facing>.gif  each clip, front three-quarter and front, at 2x the phone's scale on stone
    design-vs-render.png   with --render (the raw 4x frames): the design sheet's three views beside the model's
    portrait.png           the south idle as the hero's portrait (as Nix's, Ilya's and the Vanguard's are), fitted as
                           HeroChoiceView fits it (preserveAspect) beside Nix's

--art-direction names the ArtDirection folder (default <repo>/ArtDirection; a worktree has only the tracked part): the
stone capture (2026-10-24/foundry-pit-eruption-01/pit-spill.png) and the design sheet
(2026-12-06/three-heroes-01/03-sable-quill.png) are read there. --literal and --lighter name renders of
BuildBlenderBeaconkeeper.py --literal and --lighter-black (idle 0 in south, south-east and north-east, walk 2
south-west, strike 0 south-east; docs/68 gives the commands). Sprites are cut by the rects and pivots in each atlas's
.meta, so what the sheets show is what the game draws.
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


OUT = Path(arg('--out', str(ROOT / 'TestResults/beaconkeeper-review')))
ART_DIRECTION = Path(arg('--art-direction', str(ROOT / 'ArtDirection')))
RENDER = Path(arg('--render')) if arg('--render') else None
LITERAL = Path(arg('--literal')) if arg('--literal') else None
LIGHTER = Path(arg('--lighter')) if arg('--lighter') else None
OUT.mkdir(parents=True, exist_ok=True)
CHARACTERS = ROOT / 'Assets/_Project/Art/Characters'
PPU = 100
PHONE = 120          # the S23's pixels per world unit (1080 across a 9-unit view)
FACINGS = ['south', 'south-east', 'east', 'north-east', 'north', 'north-west', 'west', 'south-west']
CLIPS = [('idle', 8, 'idle'), ('walk', 8, 'walk'), ('walk-strike', 8, 'walk strike (the loose on the move)'),
         ('strike', 5, 'strike (the Forge Bow: full draw, loose, follow-through, lowering, settle)'),
         ('cast', 5, 'cast (the bow raised skyward, its string blazing: the beacon lit)'), ('hit', 3, 'hit'),
         ('death', 5, 'death')]
FONT = ImageFont.load_default(size=12)
FONT_BIG = ImageFont.load_default(size=15)
GREY = (74, 72, 80, 255)
INK = (20, 18, 24, 255)
OUTLINE = (0x14, 0x0F, 0x1E)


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


SABLE = Atlas(CHARACTERS / 'Beaconkeeper', 'CHR_Beaconkeeper_*.png')
NIX = Atlas(CHARACTERS / 'Riftblade', 'CHR_Riftblade_*.png')
ILYA = Atlas(CHARACTERS / 'CinderArcanist', 'CHR_CinderArcanist_*.png')
VANGUARD = Atlas(CHARACTERS / 'Vanguard', 'CHR_VanguardBlender_*.png')


def sable(clip, facing, k):
    return SABLE.frame('beaconkeeper_%s_%s_%d' % (clip, facing, k))


def to_linear(c):
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def to_srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(c, 1 / 2.4) - 0.055)


def processed(path, ss=4, pivot=(110, 45)):
    """A raw 4x frame reduced exactly as PackBeaconkeeperSprites.process does (box filter in linear light, the
    one-texel outline), cropped to its pixels; with its pivot in the crop's pixels."""
    a = np.asarray(Image.open(path).convert('RGBA')).astype(np.float64) / 255.0
    alpha = a[..., 3:4]
    lin = to_linear(a[..., :3]) * alpha
    h, w = alpha.shape[0] // ss, alpha.shape[1] // ss
    lin = lin.reshape(h, ss, w, ss, 3).mean(axis=(1, 3))
    alpha = alpha.reshape(h, ss, w, ss, 1).mean(axis=(1, 3))
    pad = np.pad(alpha[..., 0], 1)
    grown = np.maximum.reduce([pad[1:-1, 1:-1], pad[:-2, 1:-1], pad[2:, 1:-1], pad[1:-1, :-2], pad[1:-1, 2:],
                               0.7 * pad[:-2, :-2], 0.7 * pad[2:, 2:], 0.7 * pad[:-2, 2:], 0.7 * pad[2:, :-2]])[..., None]
    ink = to_linear(np.array(OUTLINE) / 255.0)
    lin = lin + ink * grown * (1 - alpha)
    alpha = alpha + grown * (1 - alpha)
    straight = np.where(alpha > 1e-6, lin / np.maximum(alpha, 1e-6), 0)
    out = (np.concatenate([to_srgb(straight), alpha], axis=-1) * 255 + 0.5).astype(np.uint8)
    out[out[..., 3] < 2] = 0
    image = Image.fromarray(out, 'RGBA')
    box = image.getbbox()
    return image.crop(box), (pivot[0] - box[0], (h - pivot[1]) - box[1])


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


def stone_tile():
    capture = ART_DIRECTION / '2026-10-24/foundry-pit-eruption-01/pit-spill.png'
    if not capture.exists():
        return None
    return Image.open(capture).convert('RGBA').crop((0, 1330, 560, 1700))


def stone(size):
    tile = stone_tile()
    if tile is None:
        return Image.new('RGBA', size, (52, 44, 66, 255))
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


def labels_row(width, entries, step, first, height=18):
    row = Image.new('RGBA', (width, height), INK)
    d = ImageDraw.Draw(row)
    for i, label in enumerate(entries):
        tw = d.textlength(label, font=FONT)
        d.text((first + i * step - tw / 2, 3), label, fill=(230, 220, 210, 255), font=FONT)
    return row


def sheets():
    """Every clip, all eight facings a row each: 1x on grey with the pivot marked, then 2x nearest neighbour."""
    for clip, n, title in CLIPS:
        tallest = max(sable(clip, f, k)[1][1] for f in FACINGS for k in range(n))
        lowest = max(sable(clip, f, k)[0].height - sable(clip, f, k)[1][1] for f in FACINGS for k in range(n))
        widest = max(sable(clip, f, k)[0].width for f in FACINGS for k in range(n))
        cell_w = max(130, int(widest) + 16)
        ground = int(tallest) + 10
        cell_h = ground + int(lowest) + 22
        rows = []
        for facing in FACINGS:
            row = Image.new('RGBA', (cell_w * n + 74, cell_h), GREY)
            d = ImageDraw.Draw(row)
            d.text((4, 4), facing, fill=(230, 220, 210, 255), font=FONT)
            for k in range(n):
                at = (74 + k * cell_w + cell_w / 2, ground)
                image, pivot = sable(clip, facing, k)
                paste(row, image, pivot, at)
                d.line((at[0] - 4, at[1], at[0] + 4, at[1]), fill=(90, 200, 255, 255))
                d.text((74 + k * cell_w + 4, cell_h - 15), str(k), fill=(230, 220, 210, 255), font=FONT)
            rows.append(row)
        sheet = stack(rows)
        sheet = sheet.resize((sheet.width * 2, sheet.height * 2), Image.NEAREST)
        caption(sheet, 'Sable Quill - %s: %d frames, eight facings (rendered, never mirrored), 2x of the atlas texels '
                       '(100 a world unit), the floor pivot in blue' % (title, n), 22).convert('RGB').save(
            OUT / ('sheet-%s.png' % clip))


def lineup():
    """The Vanguard, Ilya, Nix and Sable side by side at the same scale, standing, in five facings, the floor line."""
    facings = ['south', 'south-east', 'east', 'north-east', 'north']
    who = [('Vanguard', lambda f: VANGUARD.frame('vanguard_idle_%s_0' % f)),
           ('Ilya', lambda f: ILYA.frame('idle_%s_0' % f)),
           ('Nix', lambda f: NIX.frame('riftblade_idle_%s_0' % f)),
           ('Sable', lambda f: sable('idle', f, 0))]
    cell, ground, height = 104, 196, 222
    canvas = Image.new('RGBA', (cell * len(who) * len(facings) + 20 * (len(facings) - 1), height), GREY)
    d = ImageDraw.Draw(canvas)
    x = 0
    for facing in facings:
        for name, get in who:
            image, pivot = get(facing)
            paste(canvas, image, pivot, (x + cell / 2, ground))
            d.text((x + 4, height - 16), '%s %s' % (name, facing.replace('south', 'S').replace('north', 'N')
                                                    .replace('-east', 'E').replace('east', 'E')),
                   fill=(230, 220, 210, 255), font=FONT)
            x += cell
        x += 20
    for y, label in ((ground, 'floor'), (ground - 100, '1 unit'), (ground - 122, 'Nix 1.22'), (ground - 143, 'ring 1.43')):
        d.line((0, y, canvas.width, y), fill=(120, 200, 255, 90) if label == 'floor' else (120, 200, 255, 50))
        d.text((canvas.width - 62, y - 13), label, fill=(150, 210, 255, 255), font=FONT)
    canvas = canvas.resize((canvas.width * 2, canvas.height * 2), Image.NEAREST)
    caption(canvas, 'Line-up at one scale (the atlases\' 100 texels a world unit, 2x nearest): the Vanguard, Ilya, Nix '
                    'and Sable, standing (idle frame 0), the same floor line', 22).convert('RGB').save(OUT / 'lineup.png')


def nix_check_scale():
    """The scale of Nix's 80-pixel check (docs/46): Nix's standing height (its south idle above the pivot) to 80."""
    return 80.0 / NIX.frame('riftblade_idle_south_0')[1][1]


def phone():
    """The four at the S23's 120 pixels a unit, then Sable alone at the scale of Nix's 80-pixel check."""
    lineup = [('Vanguard SE', VANGUARD.frame('vanguard_idle_south-east_0')), ('Ilya SE', ILYA.frame('idle_south-east_0')),
              ('Nix SE', NIX.frame('riftblade_idle_south-east_0')), ('Sable SE', sable('idle', 'south-east', 0)),
              ('Sable S', sable('idle', 'south', 0)), ('Sable walk', sable('walk', 'south-west', 2)),
              ('Sable strike', sable('strike', 'south-east', 0)), ('Sable loose', sable('strike', 'east', 1)),
              ('Sable cast', sable('cast', 'south-east', 2)), ('Sable NE', sable('idle', 'north-east', 0))]
    small = [('idle S', sable('idle', 'south', 0)), ('idle SE', sable('idle', 'south-east', 0)),
             ('walk SW', sable('walk', 'south-west', 2)), ('strike SE', sable('strike', 'south-east', 0)),
             ('loose E', sable('strike', 'east', 1)), ('cast SE', sable('cast', 'south-east', 2)),
             ('idle NE', sable('idle', 'north-east', 0)), ('idle W', sable('idle', 'west', 0)),
             ('death S', sable('death', 'south', 4))]
    scale = nix_check_scale()
    standing = sable('idle', 'south', 0)[1][1]
    for name, background in (('stone', stone), ('lava', lava)):
        rows = []
        width, height, ground = 112 * len(lineup) + 20, 290, 262
        canvas = background((width, height)).copy()
        for i, (label, (image, pivot)) in enumerate(lineup):
            at = (66 + i * 112, ground)
            shadow(canvas, at, PHONE)
            paste(canvas, image, pivot, at, PHONE / PPU)
        game = stack([canvas, labels_row(width, [l for l, _ in lineup], 112, 66)])
        rows.append(caption(game, 'Game size on the S23: 120 pixels a world unit (Sable about %d pixels to the bow\'s '
                                  'tip, %d to the lantern\'s ring), on %s'
                            % (round(standing * PHONE / PPU), round(1.43 * PHONE), name)))
        rows.append(caption(game.resize((game.width * 2, game.height * 2), Image.NEAREST),
                            'The same at 2x (nearest neighbour)'))
        width, height, ground = 70 * len(small) + 20, 150, 132
        canvas = background((width, height)).copy()
        for i, (label, (image, pivot)) in enumerate(small):
            at = (45 + i * 70, ground)
            shadow(canvas, at, PPU * scale)
            paste(canvas, image, pivot, at, scale)
        small_row = stack([canvas, labels_row(width, [l for l, _ in small], 70, 45)])
        rows.append(caption(small_row, 'At the scale of Nix\'s 80-pixel check (Nix 80 pixels tall; Sable about %d to '
                                       'the lantern\'s ring), on %s' % (round(143 * scale), name)))
        rows.append(caption(small_row.resize((small_row.width * 3, small_row.height * 3), Image.NEAREST),
                            'The same at 3x (nearest neighbour)'))
        stack(rows, 6).convert('RGB').save(OUT / ('phone-%s.png' % name))


def lab(rgb):
    """sRGB (0-255) to CIELAB (D65)."""
    c = to_linear(np.asarray(rgb, dtype=np.float64)[..., :3] / 255.0)
    m = np.array([[0.4124, 0.3576, 0.1805], [0.2126, 0.7152, 0.0722], [0.0193, 0.1192, 0.9505]])
    xyz = c @ m.T / np.array([0.95047, 1.0, 1.08883])
    f = np.where(xyz > 0.008856, np.cbrt(xyz), 7.787 * xyz + 16 / 116)
    return np.stack([116 * f[..., 1] - 16, 500 * (f[..., 0] - f[..., 1]), 200 * (f[..., 1] - f[..., 2])], -1)


READ_SHOTS = [('south', 'idle', 0, 'idle S'), ('south-east', 'idle', 0, 'idle SE'), ('north-east', 'idle', 0, 'idle NE'),
              ('south-west', 'walk', 2, 'walk SW'), ('south-east', 'strike', 0, 'strike SE')]


def melt(folder, scale):
    """(melting, standing out): the shares of the figure's opaque texels whose CIELAB delta E against the stone right
    behind is under 10 and over 30, averaged over the five frames placed every few texels across the stone."""
    tile = stone_tile()
    if tile is None:
        return float('nan'), float('nan')
    tile = tile.crop((0, 0, 500, tile.height))          # the stone alone, without the capture's brazier
    behind = lab(np.asarray(tile.convert('RGB')))
    melting, standing = [], []
    for facing, clip, k, _ in READ_SHOTS:
        image, _ = processed(folder / facing / ('%s_%d.png' % (clip, k)))
        image = image.resize((max(1, round(image.width * scale)), max(1, round(image.height * scale))), Image.BILINEAR)
        pixels = np.asarray(image).astype(np.float64)
        opaque = pixels[..., 3] > 200
        colour = lab(pixels)
        for ox in range(0, tile.width - image.width, 37):
            for oy in range(0, tile.height - image.height, 41):
                de = np.linalg.norm(colour - behind[oy:oy + image.height, ox:ox + image.width], axis=-1)
                melting.append(((de < 10) & opaque).sum() / max(1, opaque.sum()))
                standing.append(((de > 30) & opaque).sum() / max(1, opaque.sum()))
    return float(np.mean(melting)), float(np.mean(standing))


def readability():
    """The readability measures, proved: the sheet's flat accents and the family's rim (a --literal render), the same
    as shipped but with a lighter black (--lighter-black), and as shipped - each on the same stone, at the phone's
    scale and at Nix's 80-pixel check's - with the shares of texels that melt into the stone and that stand out."""
    if RENDER is None or LITERAL is None or LIGHTER is None:
        return
    variants = [('sheet values, family rim', LITERAL), ('lighter black (rejected)', LIGHTER),
                ('as shipped', RENDER)]
    rows, report = [], []
    for scale, label, step in ((PHONE / PPU, 'the S23\'s 120 pixels a unit', 112),
                               (nix_check_scale(), 'Nix\'s 80-pixel check', 70)):
        width = step * len(READ_SHOTS) + 20
        height = round(1.75 * PPU * scale) + 24
        ground = height - round(0.16 * PPU * scale)
        panels = []
        for name, folder in variants:
            canvas = stone((width, height)).copy()
            for i, (facing, clip, k, _) in enumerate(READ_SHOTS):
                image, pivot = processed(folder / facing / ('%s_%d.png' % (clip, k)))
                at = (step // 2 + 10 + i * step, ground)
                shadow(canvas, at, PPU * scale)
                paste(canvas, image, pivot, at, scale)
            melting, standing = melt(folder, scale)
            report.append((label, name, melting, standing))
            panel = stack([canvas, labels_row(width, [n for *_, n in READ_SHOTS], step, step // 2 + 10)])
            panels.append(caption(panel, '%s: %.0f%% melt, %.0f%% stand out' % (name, 100 * melting, 100 * standing),
                                  20, (230, 220, 210, 255)))
        row = Image.new('RGBA', (sum(p.width for p in panels) + 8 * (len(panels) - 1), panels[0].height), INK)
        x = 0
        for panel in panels:
            row.paste(panel, (x, 0))
            x += panel.width + 8
        rows.append(caption(row, 'At %s on the Foundry\'s stone: melt = texels within delta E 10 of the stone behind, '
                                 'stand out = over 30 (averaged over many placements)' % label))
        rows.append(caption(row.resize((row.width * 2, row.height * 2), Image.NEAREST), 'The same at 2x (nearest)'))
    stack(rows, 6).convert('RGB').save(OUT / 'readability-stone.png')
    for label, name, melting, standing in report:
        print('READABILITY %s | %s: melt %.1f%%, stand out %.1f%%' % (label, name, 100 * melting, 100 * standing))


def gifs():
    timing = {'idle': 200, 'walk': 50, 'walk-strike': 50, 'strike': 50, 'cast': 71, 'hit': 50, 'death': 111}
    floor = stone((220, 300))
    for facing in ('south-east', 'south'):
        for clip, n, _ in CLIPS:
            def frame(c, k):
                canvas = floor.copy()
                at = (110, 268)
                shadow(canvas, at, PHONE)
                image, pivot = sable(c, facing, k)
                paste(canvas, image, pivot, at, PHONE / PPU)
                return canvas.resize((canvas.width * 2, canvas.height * 2), Image.NEAREST).convert('RGB')
            images = [frame(clip, k) for k in range(n)]
            delays = [timing[clip]] * n
            if clip in ('strike', 'cast', 'hit'):
                images.append(frame('idle', 0))
                delays.append(950 if clip == 'strike' else 500)   # the strike: the rest of the Forge Bow's 1.2 s
            if clip == 'death':
                delays[-1] = 1500
            loops = 3 if clip in ('walk', 'walk-strike') else 1
            images, delays = images * loops, delays * loops
            images[0].save(OUT / ('gif-%s-%s.gif' % (clip, facing)), save_all=True, append_images=images[1:],
                           duration=delays, loop=0, disposal=1)


def design_vs_render():
    """The design sheet's three views beside the model's raw renders (the 4x frames, before the reduction): the
    front three-quarter (facing down-left: south-west), the rear three-quarter (up-right: north-east), the side
    (facing right: east)."""
    sheet = ART_DIRECTION / '2026-12-06/three-heroes-01/03-sable-quill.png'
    if RENDER is None or not sheet.exists():
        return
    design = Image.open(sheet).convert('RGBA')
    views = [design.crop((60, 0, 470, 887)), design.crop((590, 0, 1000, 887)), design.crop((1080, 0, 1470, 887))]
    renders = []
    for facing in ('south-west', 'north-east', 'east'):
        raw = Image.open(RENDER / facing / 'idle_0.png').convert('RGBA')
        box = raw.getbbox()
        crop = raw.crop((box[0] - 20, box[1] - 20, box[2] + 20, box[3] + 20))
        s = 887 / crop.height
        crop = crop.resize((round(crop.width * s), 887), Image.LANCZOS)
        cell = Image.new('RGBA', crop.size, (236, 236, 240, 255))
        cell.alpha_composite(crop)
        renders.append(cell)
    cells = [c for pair in zip(views, renders) for c in pair]
    out = Image.new('RGBA', (sum(c.width for c in cells) + 20 * (len(cells) - 1), 887), (236, 236, 240, 255))
    x = 0
    for c in cells:
        out.alpha_composite(c, (x, 0))
        x += c.width + 20
    caption(out, 'Design sheet | the model, in pairs: front three-quarter (south-west), rear three-quarter (north-east), '
                 'side (east); idle frame 0, raw 4x renders', 22).convert('RGB').save(OUT / 'design-vs-render.png')


def portrait():
    """The south idle as the portrait, fitted as HeroChoiceView fits one (preserveAspect in its box, standing on the
    box's lower edge), beside Nix's: the bow makes Sable's frame taller, so its figure is drawn smaller."""
    box_w, box_h = 150, 230
    cells = []
    for name, (image, pivot) in (('Nix (shipped)', NIX.frame('riftblade_idle_south_0')),
                                 ('Sable', sable('idle', 'south', 0))):
        s = min(box_w / image.width, box_h / image.height)
        fitted = image.resize((round(image.width * s), round(image.height * s)), Image.BILINEAR)
        cell = Image.new('RGBA', (box_w + 20, box_h + 40), (46, 40, 52, 255))
        d = ImageDraw.Draw(cell)
        d.rectangle((10, 10, 10 + box_w, 10 + box_h), outline=(120, 200, 255, 120))
        cell.alpha_composite(fitted, (10 + (box_w - fitted.width) // 2, 10 + (box_h - fitted.height) // 2))
        d.text((10, box_h + 18), name, fill=(230, 220, 210, 255), font=FONT)
        cells.append(cell)
    out = Image.new('RGBA', (sum(c.width for c in cells), cells[0].height), INK)
    x = 0
    for c in cells:
        out.alpha_composite(c, (x, 0))
        x += c.width
    out = out.resize((out.width * 2, out.height * 2), Image.NEAREST)
    caption(out, 'Portraits: the south idle frame, fitted with preserveAspect in one box (2x)', 22).convert('RGB').save(
        OUT / 'portrait.png')


sheets()
lineup()
phone()
readability()
gifs()
design_vs_render()
portrait()
print('BEACONKEEPER_REVIEW', OUT)
