"""Packs the yard objects of floors 2 and 3 (docs/87 section 7) into Resources/Ice/YardProps.png and Resources/Gloam/YardProps.png.

    python -B Tools/ArtReview/PackYardProps.py <folder with the renders> [ice] [gloam]

The folder holds <floor>_<cell>.png, rendered at 240 px a unit (twice the page's 120) with the cell's own frame; a pipe carries PIPE_SPARE
page pixels more on either side, which its two ends are faded into each other with. CELLS is the twin of the table in
FoundryRegionYardProps.cs: the pages share it, so both floors' cards have one geometry. Existing GUIDs are kept.
"""
import re
import sys
import uuid
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
RESOURCES = ROOT / 'Assets/_Project/Resources'
TEMPLATE = RESOURCES / 'Gloam/GloamGrowth.png.meta'
PAGE = (2048, 1024)
PIPE_PAD = 8
PIPE_SPARE = 48
FADE = 40
# x, y, width, height and the pixel on the slot's point, y down.
CELLS = {
    'press': (0, 0, 576, 504, 288, 354), 'table': (576, 0, 516, 480, 258, 345), 'vessel': (1092, 0, 360, 516, 180, 402),
    'deep': (1712, 0, 336, 640, 168, 60), 'stand': (1452, 0, 192, 360, 96, 294),
    'lamp0': (0, 520, 144, 232, 72, 202), 'lamp1': (888, 520, 144, 232, 72, 202),
    'light0': (144, 520, 144, 168, 72, 140), 'light1': (1032, 520, 144, 168, 72, 140),
    'lantern': (288, 520, 120, 180, 60, 150), 'joint': (408, 520, 144, 144, 72, 72), 'pipe': (568, 520, 304, 128, 0, 64),
}
# The garden keeps the foundry's vessels in the pit, behind the well of roots of its decor.
LEFT_OUT = {'ice': (), 'gloam': ('vessel', 'deep')}


def blurred(a, sigma):
    return cv2.GaussianBlur(a, (0, 0), sigma)


def moved(a, dx, dy):
    return cv2.warpAffine(a, np.float32([[1, 0, dx], [0, 1, dy]]), (a.shape[1], a.shape[0]))


def ice(picture):
    """Quieter and cooler, a dark contour on the shadowed side and a cold rim on the lit one."""
    colour, alpha = picture[..., :3], picture[..., 3]
    light = (colour @ np.float32((.2126, .7152, .0722)))[..., None]
    colour = (light + (colour - light) * .80) * .90 * np.float32((.93, 1., 1.05))
    colour = colour + ((light[..., 0] - blurred(light[..., 0], 2)) * .35)[..., None]
    colour = np.where(colour > .72, .72 + (colour - .72) * .6, colour)

    def side(dx, dy):
        return np.clip(alpha - moved(alpha, dx, dy), 0, 1)
    colour = colour * (1 - (.62 * np.clip(side(-1.3, -1.3) + .6 * side(-1, 0) + .6 * side(0, -1), 0, 1))[..., None])
    colour = colour + (.18 * side(1, 1))[..., None] * np.float32((.75, .9, 1.))
    return np.dstack([colour, alpha])


def garden(picture, lift):
    """A dark contour round the picture, heavier below on the right, and its detail lifted."""
    alpha = picture[..., 3]
    colour = picture[..., :3] * 255
    grey = colour.mean(-1, keepdims=True)
    colour = (grey + (colour - grey) * .94) * lift
    ring = cv2.dilate(alpha, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (3, 3)))
    ring = blurred(np.maximum(ring, moved(ring, .5, .6)), .5) * .85
    whole = alpha + ring * (1 - alpha)
    out = (colour * alpha[..., None] + np.float32((16, 22, 18)) * (ring * (1 - alpha))[..., None]) / np.maximum(whole, 1e-4)[..., None]
    return np.dstack([np.clip(out + (out - blurred(out, 1.2)) * .35, 0, 255) / 255, whole])


def shrunk(picture, x, y, scale):
    """A garden light is smaller than it was modelled, about its foot, and a little darker towards the crown."""
    height, width = picture.shape[:2]
    a = picture.copy()
    a[..., :3] *= a[..., 3:]
    a = cv2.warpAffine(a, np.float32([[scale, 0, x * (1 - scale)], [0, scale, y * (1 - scale)]]), (width, height), flags=cv2.INTER_AREA)
    a[..., :3] /= np.maximum(a[..., 3:], 1e-4)
    a[..., :3] *= np.linspace(.90, 1., height)[:, None, None] * .95
    return a


def halo(picture, colour, y, radius, strength):
    """A soft glow round a light, gone before the cell's edge."""
    height, width = picture.shape[:2]
    down, across = np.mgrid[0:height, 0:width]
    glow = np.clip(1 - np.hypot(across + .5 - width / 2, (down + .5 - y) / 1.1) / radius, 0, 1) ** 1.7 * strength
    glow *= np.clip(np.minimum(np.minimum(across, width - 1 - across), np.minimum(down, height - 1 - down)) / 8, 0, 1)
    alpha = picture[..., 3]
    whole = alpha + glow * (1 - alpha)
    out = (picture[..., :3] * alpha[..., None] + np.array(colour) * (glow * (1 - alpha))[..., None]) / np.maximum(whole, 1e-4)[..., None]
    return np.dstack([out, whole])


def read(path, width, height):
    a = np.asarray(Image.open(path).convert('RGBA'), np.float32) / 255
    if a.shape[:2] == (height, width):
        return a
    a[..., :3] *= a[..., 3:]
    a = cv2.resize(a, (width, height), interpolation=cv2.INTER_AREA)
    a[..., :3] /= np.maximum(a[..., 3:], 1e-4)
    return a


def endless(picture, width):
    """The stretch past the pipe's end faded into the one before its start, and PIPE_PAD of the neighbour on either side."""
    a = picture.copy()
    a[..., :3] *= a[..., 3:]
    body = a[:, PIPE_SPARE:PIPE_SPARE + width].copy()
    t = np.linspace(0, 1, FADE)[None, :, None]
    body[:, -FADE:] = body[:, -FADE:] * (1 - t) + a[:, PIPE_SPARE - FADE:PIPE_SPARE] * t
    a = np.concatenate([body[:, -PIPE_PAD:], body, body[:, :PIPE_PAD]], 1)
    a[..., :3] /= np.maximum(a[..., 3:], 1e-4)
    return a


def finished(floor, name, folder):
    x, y, width, height, anchor_x, anchor_y = CELLS[name]
    a = read(folder / f'{floor}_{name}.png', width + (2 * PIPE_SPARE if name == 'pipe' else 0), height)
    light = name.startswith('light')
    if floor == 'ice':
        a = a if light else ice(a)
        if name == 'lantern':
            a = halo(a, (.45, .82, .95), 108, 58, .30)
        if name == 'deep':
            # Lit from the pool below, dark under the deck, and gone where the pool's glow takes it.
            a[..., :3] *= np.clip(.55 + np.arange(height) / height * .75, 0, 1)[:, None, None]
            a[-24:, :, 3] *= np.linspace(1, 0, 24)[:, None]
    else:
        a = garden(a, 1. if name == 'lantern' else 1.12)
        if light:
            a = halo(shrunk(a, anchor_x, anchor_y + 4, .80), (.70, .90, .40), 94, 72, .36)
        if name == 'lantern':
            a = halo(a, (.70, .90, .40), 108, 58, .30)
    if name == 'pipe':
        return endless(a, width), x - PIPE_PAD, y
    if name != 'deep':
        edge = max(a[0, :, 3].max(), a[-1, :, 3].max(), a[:, 0, 3].max(), a[:, -1, 3].max())
        if edge > .05:
            raise SystemExit(f'{floor} {name} is cut by its cell ({edge:.2f})')
    return a, x, y


def page(floor, folder):
    out = np.zeros((PAGE[1], PAGE[0], 4), np.float32)
    for name in CELLS:
        if name not in LEFT_OUT[floor]:
            a, x, y = finished(floor, name, folder)
            out[y:y + a.shape[0], x:x + a.shape[1]] = a
    # The colour carried out under the clear pixels, so that no smaller mip shows a dark fringe.
    alpha = out[..., 3]
    paint = out[..., :3] * alpha[..., None]
    spread, weight = paint.copy(), alpha.copy()
    for sigma in (1, 2, 4, 8):
        spread += blurred(paint, sigma) * .02
        weight += blurred(alpha, sigma) * .02
    out[..., :3] = np.where(alpha[..., None] > .004, out[..., :3], spread / np.maximum(weight, 1e-5)[..., None])
    out[weight < 1e-5] = 0
    return Image.fromarray((out.clip(0, 1) * 255 + .5).astype(np.uint8), 'RGBA')


def main():
    if len(sys.argv) < 2:
        raise SystemExit(__doc__)
    folder = Path(sys.argv[1])
    for floor in sys.argv[2:] or ('ice', 'gloam'):
        target = RESOURCES / floor.capitalize() / 'YardProps.png'
        page(floor, folder).save(target, optimize=True)
        meta = Path(str(target) + '.meta')
        guid = re.search(r'guid: (\w+)', meta.read_text(encoding='utf-8')).group(1) if meta.exists() else uuid.uuid4().hex
        text = re.sub(r'guid: \w+', 'guid: ' + guid, TEMPLATE.read_text(encoding='utf-8'), count=1)
        meta.write_text(text.replace('maxTextureSize: 1024', 'maxTextureSize: 2048'), encoding='utf-8', newline='\n')
        print(f'{target.relative_to(ROOT)}: {target.stat().st_size} bytes')


if __name__ == '__main__':
    main()
