"""Places the owner's painted skill icons (2026-12-12) in the project as the new heroes' twelve ability icons.

    python Tools/ArtReview/import_painted_skill_icons.py           # the PNGs, a .meta for any that lacks one, the assets
    python Tools/ArtReview/import_painted_skill_icons.py --sheet F # also a contact sheet as the round wells crop them

The masters (ArtDirection/2026-12-12, untracked) are 1254-texel squares, one glowing glyph on the family's navy field.
AbilityButtonView shows an icon in a round well, so each glyph is centred on its enclosing circle and, where it reaches
past REACH of the square's inscribed circle, scaled down to it; the field is continued round it.
"""
import argparse
import hashlib
import math
import os
import re

from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
MASTERS = os.path.join(ROOT, "ArtDirection", "2026-12-12")
UI = os.path.join(ROOT, "Assets", "_Project", "Art", "UI")
ABILITIES = os.path.join(ROOT, "Assets", "_Project", "Data", "Abilities")
PACK = os.path.join("ability-icons-01", "original")
SIZE, REACH, PROBE, BRIGHT = 1254, .9, 209, 110
ICONS = {
    "PhaseDash": os.path.join(PACK, "nix-01-dash.png"),
    "QuicksilverFlurry": os.path.join(PACK, "nix-02-crossed-daggers.png"),
    "MirrorRiposte": os.path.join(PACK, "nix-03-mirror.png"),
    "MoltenGuard": os.path.join(PACK, "bastion-01-breastplate.png"),
    "Groundbreak": os.path.join(PACK, "bastion-02-ground-smash.png"),
    "HaloCast": os.path.join(PACK, "bastion-03-saw-ring.png"),
    "Overclock": os.path.join(PACK, "voltwright-01-overload.png"),
    "Barrage": os.path.join(PACK, "voltwright-02-volley.png"),
    "CoilAnchor": os.path.join(PACK, "voltwright-03-anchor.png"),
    "SignalFlare": os.path.join(PACK, "beaconkeeper-01-flare.png"),
    "PiercingVolley": os.path.join(PACK, "beaconkeeper-02-piercing-arrow.png"),
    "ScatterShot": os.path.join("scatter-and-turnarounds-01", "beaconkeeper-03-arrow-fan-v2.png"),
}


def circle(image):
    """The glyph's enclosing circle (centre, radius) in the square's texels, by a short walk to the farthest point."""
    small = image.resize((PROBE, PROBE), Image.BOX)
    px = small.load()
    points = [(x + .5, y + .5) for y in range(PROBE) for x in range(PROBE) if max(px[x, y]) > BRIGHT]
    cx = sum(p[0] for p in points) / len(points)
    cy = sum(p[1] for p in points) / len(points)
    step = .5
    for _ in range(400):
        fx, fy = max(points, key=lambda p: (p[0] - cx) ** 2 + (p[1] - cy) ** 2)
        cx += (fx - cx) * step * .1
        cy += (fy - cy) * step * .1
        step *= .985
    radius = max(math.hypot(p[0] - cx, p[1] - cy) for p in points)
    scale = image.width / PROBE
    return cx * scale, cy * scale, radius * scale


def fit(image):
    cx, cy, radius = circle(image)
    scale = min(1., REACH * SIZE * .5 / radius * image.width / SIZE) * SIZE / image.width
    border = sorted(image.getpixel((x, y)) for x in range(0, image.width, 11) for y in (2, image.height - 3))
    field = border[len(border) // 2]
    side = round(image.width * scale)
    glyph = image.resize((side, side), Image.LANCZOS)
    edge = max(8, side // 24)
    mask = Image.new("L", (side, side), 0)
    ImageDraw.Draw(mask).rectangle((edge, edge, side - edge, side - edge), fill=255)
    mask = mask.filter(ImageFilter.GaussianBlur(edge / 3))
    out = Image.new("RGB", (SIZE, SIZE), field)
    out.paste(glyph, (round(SIZE * .5 - cx * scale), round(SIZE * .5 - cy * scale)), mask)
    return out, scale


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--sheet")
    args = parser.parse_args()
    with open(os.path.join(UI, "UI_Icon_ShieldRush_v1.png.meta"), encoding="utf-8", newline="") as f:
        template = f.read()
    sheet = Image.new("RGB", (6 * 170, 2 * 240), (44, 40, 52))
    for i, (name, master) in enumerate(ICONS.items()):
        icon, scale = fit(Image.open(os.path.join(MASTERS, master)).convert("RGB"))
        path = os.path.join(UI, f"UI_Icon_{name}_v1.png")
        icon.save(path, optimize=True)
        if not os.path.exists(path + ".meta"):
            guid = hashlib.md5(f"cryptforge:UI_Icon_{name}_v1".encode()).hexdigest()
            meta = re.sub(r"^guid: \w+", f"guid: {guid}", template, count=1, flags=re.M)
            sprite = hashlib.md5(f"cryptforge:sprite:{name}".encode()).hexdigest()[:16] + "0800000000000000"
            meta = re.sub(r"spriteID: \w{32}", f"spriteID: {sprite}", meta)
            with open(path + ".meta", "w", encoding="utf-8", newline="") as f:
                f.write(meta)
        with open(path + ".meta", encoding="utf-8") as f:
            guid = re.search(r"^guid: (\w+)", f.read(), re.M).group(1)
        asset = os.path.join(ABILITIES, f"Ability_{name}.asset")
        with open(asset, encoding="utf-8", newline="") as f:
            text = f.read()
        text, count = re.subn(r"(_icon: \{fileID: 21300000, guid: )\w+", rf"\g<1>{guid}", text)
        assert count == 1, name
        with open(asset, "w", encoding="utf-8", newline="") as f:
            f.write(text)
        print(f"{name}: scale {scale:.2f}")
        for side, dy in ((150, 5), (56, 170)):
            well = Image.new("L", (side, side), 0)
            ImageDraw.Draw(well).ellipse((0, 0, side - 1, side - 1), fill=255)
            sheet.paste(icon.resize((side, side), Image.LANCZOS), (i % 6 * 170 + 10, i // 6 * 240 + dy), well)
    if args.sheet:
        sheet.save(args.sheet)


if __name__ == "__main__":
    main()
