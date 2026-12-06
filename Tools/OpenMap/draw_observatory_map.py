"""(docs/66 O1's copy of draw_open_map.py, kept apart at the merge with C1, whose own extension of that tool reads `target`
lines; this one reads `png` lines and draws the Ashen Observatory.) Draws the open map's layouts as the pure map has them (docs/65 step B2), for the owner to lay beside the level design's
plans (docs/research/images/2026-12-05_outworks_plan-*.png).

usage: python Tools/OpenMap/draw_observatory_map.py <dumps> [<out>]

<dumps> holds A.txt, B.txt and C.txt as Tools/CombatChecks' OpenMapDrawing.TheLayoutsDrawn writes them (TestResults/openmap
by default): each layout's cell bytes as Scripts/Art/OpenMap.cs packs them (bits 0-2 the level, 3-5 the kind - 0 void,
1 solid, 2 lava, 3 floor, 4 ramp - bit 6 a lip, bit 7 an edge mouth), the ground's level at each cell's centre, the sites
with the points a walker stands at, the pad, and the validator's walks at the walkers' 0.6 margin: E to S (turquoise), the
followers' walk from the ledge's top to the chest's pocket (orange), the Keeper's loop (purple), the shortest jump off the
lip (green). Writes 2026-12-05_openmap_<key>.png into <out> (docs/research/images by default). Needs Pillow.

Since docs/65 4.4's V10 widening (the lead's call, 2026-12-05) the game's layouts differ from the owner's original grids by
five cells each (ramp R4 one column wider to the west); <dumps> then also holds <key>-original.txt, the owner's original,
and the drawing outlines every cell that differs from it.

Everything drawn comes from the dump - that is, from the C# map the game and the simulation will read - never from the
design doc's ASCII, so a difference from the owner's plan is a difference of the import.

Any other dump in <dumps> that names its own image (a `png` line; docs/66's new floors, e.g. observatory.txt from
AshenObservatoryDrawing) is drawn too, with its optional lines: `title` and `validator` (the headings), a ninth token on
a `site` line (its name, _ for a space), `circle x y r` (a site's ring), `ash y0 y1 kind` (a band of ash across the map),
`label x y text`, `legend line|box r g b text` (the panel's key) and `note text` (the panel's measures).
"""
import os
import sys

from PIL import Image, ImageDraw, ImageFont

SCALE = 14
LEFT, TOP, RIGHT, BOTTOM = 44, 96, 330, 36

BACKGROUND = (18, 25, 33)
TEXT = (222, 228, 232)
MUTED = (150, 162, 170)
FLOOR = {0: (107, 124, 132), 1: (158, 173, 176), 2: (200, 191, 165), 3: (214, 207, 186), 4: (226, 221, 204), 5: (236, 233, 222)}
RAMP_LOW, RAMP_HIGH = (176, 150, 104), (222, 190, 130)
LAVA = (148, 71, 47)
SOLID = (38, 50, 63)
VOID = BACKGROUND
SITE_COLOURS = {
    "Entry": (46, 125, 90), "Stair": (44, 74, 132), "Anvil": (120, 92, 20), "Chest": (112, 62, 28), "Crate": (70, 78, 84),
    "HallWave": (130, 40, 40), "Secret": (46, 82, 50), "Pad": (24, 110, 120), "PadLanding": (24, 110, 120),
    "Mouth": (92, 70, 110), "KeeperStop": (100, 40, 110), "Landmark": (30, 38, 48),
    # docs/66 M0's floor sites (OpenMapSites): the halls' districts, the Forge, the gate, the altars.
    "HallDistrict": (150, 60, 50), "Forge": (170, 100, 30), "Gate": (60, 60, 150), "Altar": (110, 60, 140),
}
LETTER = {"Entry": "E", "Stair": "S", "Anvil": "A", "Chest": "C", "Crate": "X", "HallWave": "W", "Secret": "?", "Pad": "P",
          "PadLanding": "P'", "Mouth": "H", "KeeperStop": "K", "HallDistrict": "D", "Forge": "F", "Gate": "G", "Altar": "Y"}
LANDMARK = {1: "T", 2: "V", 3: "B"}
PATHS = {"entry-stair": ((120, 230, 235), 3), "chest-walk": ((240, 170, 80), 3), "keeper": ((200, 120, 220), 2),
         "escape-tide": ((250, 150, 90), 3), "escape-band": ((240, 90, 200), 3)}
ASH = {"tide": (205, 198, 222, 175), "band": (205, 198, 222, 85)}


def font(size, bold=False):
    names = ["arialbd.ttf", "DejaVuSans-Bold.ttf"] if bold else ["arial.ttf", "DejaVuSans.ttf"]
    for name in names:
        try:
            return ImageFont.truetype(name, size)
        except OSError:
            continue
    return ImageFont.load_default()


def load(path):
    dump = {"cells": [], "heights": [], "sites": [], "paths": {}, "measures": {}, "rules": [], "pads": [],
            "circles": [], "ash": [], "labels": [], "legend": [], "notes": []}
    with open(path, encoding="utf-8") as lines:
        for line in lines:
            parts = line.rstrip("\n").split(" ")
            tag = parts[0]
            if tag == "layout":
                dump["key"], dump["name"] = parts[1], " ".join(parts[2:])
            elif tag == "size":
                dump["columns"], dump["rows"] = int(parts[1]), int(parts[2])
                dump["origin"] = (float(parts[3]), float(parts[4]))
            elif tag == "cells":
                row = parts[1]
                dump["cells"].append([int(row[i:i + 2], 16) for i in range(0, len(row), 2)])
            elif tag == "heights":
                dump["heights"].append([float(h) for h in parts[1:]])
            elif tag == "site":
                dump["sites"].append({"kind": parts[1], "ordinal": int(parts[2]), "column": int(parts[3]), "row": int(parts[4]),
                                      "level": int(parts[5]), "x": float(parts[6]), "y": float(parts[7])})
                if len(parts) > 8:
                    dump["sites"][-1]["text"] = parts[8].replace("_", " ")
            elif tag in ("png", "title", "validator"):
                dump[tag] = " ".join(parts[1:])
            elif tag == "circle":
                dump["circles"].append([float(p) for p in parts[1:4]])
            elif tag == "ash":
                dump["ash"].append((float(parts[1]), float(parts[2]), parts[3]))
            elif tag == "label":
                dump["labels"].append((float(parts[1]), float(parts[2]), " ".join(parts[3:])))
            elif tag == "legend":
                dump["legend"].append((parts[1], tuple(int(p) for p in parts[2:5]), " ".join(parts[5:])))
            elif tag == "note":
                dump["notes"].append(" ".join(parts[1:]))
            elif tag == "pad":
                dump["pads"].append([float(p) for p in parts[1:5]])
            elif tag == "path":
                values = [float(p) for p in parts[2:]]
                dump["paths"][parts[1]] = list(zip(values[0::2], values[1::2]))
            elif tag == "jump":
                dump["jump"] = [float(p) for p in parts[1:5]]
            elif tag == "ring":
                dump["ring"] = float(parts[1])
            elif tag == "measure":
                dump["measures"][parts[1]] = (float(parts[2]), float(parts[4]))
            elif tag == "rule":
                dump["rules"].append((parts[1], parts[2]))
    return dump


def blend(a, b, t):
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(3))


def draw(dump, out_path, owner=None):
    """Draws one dump; owner, the owner's original layout's dump, marks the cells the game's layout changed."""
    columns, rows = dump["columns"], dump["rows"]
    ox, oy = dump["origin"]
    width, height = LEFT + columns * SCALE + RIGHT, TOP + rows * SCALE + BOTTOM
    image = Image.new("RGB", (width, height), BACKGROUND)
    pen = ImageDraw.Draw(image)
    small, label, title, heading = font(11), font(12, True), font(26, True), font(14, True)

    def pixel(x, y):
        return LEFT + (x - ox) * SCALE, TOP + (rows - (y - oy)) * SCALE

    # The ground, row by row from the north, as the bytes say.
    for top, row in enumerate(dump["cells"]):
        for column, cell in enumerate(row):
            kind, level = (cell >> 3) & 7, cell & 7
            x0, y0 = LEFT + column * SCALE, TOP + top * SCALE
            box = [x0, y0, x0 + SCALE - 1, y0 + SCALE - 1]
            if kind == 3:
                pen.rectangle(box, fill=FLOOR.get(level, FLOOR[5]))
            elif kind == 4:
                rise = dump["heights"][top][column] - (level - 1)
                pen.rectangle(box, fill=blend(RAMP_LOW, RAMP_HIGH, max(0.0, min(1.0, rise))))
                for step in range(2, SCALE, 4):
                    pen.line([x0, y0 + step, x0 + SCALE - 1, y0 + step], fill=blend(RAMP_LOW, (90, 70, 40), 0.5))
            elif kind == 2:
                pen.rectangle(box, fill=LAVA)
            elif kind == 1:
                pen.rectangle(box, fill=SOLID)
            else:
                pen.rectangle(box, fill=VOID)
            if cell & 0x40:
                # A lip: teeth along its south edge, the one-way drop.
                for tooth in range(0, SCALE, 5):
                    base = y0 + SCALE - 1
                    pen.polygon([(x0 + tooth, base - 3), (x0 + tooth + 4, base - 3), (x0 + tooth + 2, base + 1)], fill=(30, 30, 30))

    # The V10 widening: every cell that differs from the owner's original grid, outlined.
    if owner is not None:
        for top, row in enumerate(dump["cells"]):
            for column, cell in enumerate(row):
                if owner["cells"][top][column] != cell:
                    x0, y0 = LEFT + column * SCALE, TOP + top * SCALE
                    pen.rectangle([x0, y0, x0 + SCALE - 1, y0 + SCALE - 1], outline=(255, 70, 200), width=2)

    # Bands of ash across the map (docs/66's tide), each with its line dashed along its north edge.
    if dump["ash"]:
        overlay = Image.new("RGBA", image.size, (0, 0, 0, 0))
        shade = ImageDraw.Draw(overlay)
        for y0, y1, kind in dump["ash"]:
            (left, bottom), (right, top) = pixel(ox, y0), pixel(ox + columns, y1)
            shade.rectangle([left, top, right - 1, bottom - 1], fill=ASH.get(kind, ASH["tide"]))
        image = Image.alpha_composite(image.convert("RGBA"), overlay).convert("RGB")
        pen = ImageDraw.Draw(image)
        for y0, y1, kind in dump["ash"]:
            (left, line), right = pixel(ox, y1), pixel(ox + columns, y1)[0]
            for dash in range(int(left), int(right), 12):
                pen.line([dash, line, min(dash + 7, right), line], fill=(240, 240, 248), width=2)

    # The owner's axes: x 1..36 west to east, y 1..84 north to south.
    for x in [1] + list(range(6, columns + 1, 6)):
        pen.text((LEFT + (x - 0.5) * SCALE, TOP - 14), str(x), fill=MUTED, font=small, anchor="mm")
    for y in [1] + list(range(6, rows + 1, 6)):
        pen.text((LEFT - 8, TOP + (y - 0.5) * SCALE), str(y), fill=MUTED, font=small, anchor="rm")

    # The anvils' rings, at their cells' centres.
    for site in dump["sites"]:
        if site["kind"] == "Anvil" and dump.get("ring", 2.2) > 0:
            cx, cy = pixel(site["column"] + 0.5 + ox, site["row"] + 0.5 + oy)
            r = dump.get("ring", 2.2) * SCALE
            pen.ellipse([cx - r, cy - r, cx + r, cy + r], outline=(240, 205, 90), width=2)
    for x, y, radius in dump["circles"]:
        cx, cy = pixel(x, y)
        pen.ellipse([cx - radius * SCALE, cy - radius * SCALE, cx + radius * SCALE, cy + radius * SCALE], outline=(240, 205, 90), width=2)
    for x, y, words in dump["labels"]:
        # Dark on walkable ground, light on solid.
        column, top = int(x - ox), rows - 1 - int(y - oy)
        walkable = 0 <= top < rows and 0 <= column < columns and ((dump["cells"][top][column] >> 3) & 7) in (3, 4)
        pen.text(pixel(x, y), words, fill=(40, 48, 58) if walkable else (206, 214, 222), font=small, anchor="mm")

    def polyline(points, colour, width, dashed=False):
        pixels = [pixel(x, y) for x, y in points]
        for a, b in zip(pixels, pixels[1:]):
            if not dashed:
                pen.line([a, b], fill=colour, width=width)
                continue
            length = ((b[0] - a[0]) ** 2 + (b[1] - a[1]) ** 2) ** 0.5
            dashes = max(1, int(length // 8))
            for d in range(0, dashes, 2):
                t0, t1 = d / dashes, min(1.0, (d + 1) / dashes)
                pen.line([(a[0] + (b[0] - a[0]) * t0, a[1] + (b[1] - a[1]) * t0),
                          (a[0] + (b[0] - a[0]) * t1, a[1] + (b[1] - a[1]) * t1)], fill=colour, width=width)

    for launch_x, launch_y, land_x, land_y in dump["pads"]:
        polyline([(launch_x, launch_y), (land_x, land_y)], (120, 220, 230), 2, dashed=True)
    for name in ("keeper", "chest-walk", "escape-band", "escape-tide", "entry-stair"):
        if name in dump["paths"] and dump["paths"][name]:
            colour, width = PATHS[name]
            polyline(dump["paths"][name], colour, width, dashed=name == "keeper")
    if "jump" in dump:
        fx, fy, tx, ty = dump["jump"]
        polyline([(fx, fy), (tx, ty)], (130, 240, 90), 4)

    # The sites, at the points a walker stands at.
    for site in dump["sites"]:
        kind = site["kind"]
        text = LANDMARK.get(site["ordinal"], "?") if kind == "Landmark" else LETTER[kind]
        if kind in ("Anvil", "Chest", "Crate", "Mouth", "KeeperStop", "HallDistrict", "Altar"):
            text += str(site["ordinal"])
        text = site.get("text", text)
        x, y = (site["column"] + 0.5 + ox, site["row"] + 0.5 + oy) if kind == "Landmark" else (site["x"], site["y"])
        cx, cy = pixel(x, y)
        w = max(16, 7 * len(text) + 6)
        pen.rounded_rectangle([cx - w / 2, cy - 8, cx + w / 2, cy + 8], radius=4, fill=SITE_COLOURS[kind], outline=(230, 230, 230))
        pen.text((cx, cy), text, fill=(250, 250, 250), font=label, anchor="mm")

    # The title and the panel.
    pen.text((LEFT, 18), dump.get("title", "OPEN MAP - THE PURE MAP (docs/65 B2)"), fill=MUTED, font=heading)
    pen.text((LEFT, 40), dump["key"] + "  " + dump["name"], fill=TEXT, font=title)
    if owner is not None:
        changed = sum(1 for top, row in enumerate(dump["cells"]) for column, cell in enumerate(row)
                      if owner["cells"][top][column] != cell)
        pen.text((LEFT + columns * SCALE + 24, 46), "R4 WIDENED - THE LEAD'S CALL (V10)", fill=(255, 70, 200), font=heading)
        pen.text((LEFT + columns * SCALE + 24, 66), f"{changed} cells outlined: lava in the owner's grid (docs/65 4.4)",
                 fill=(255, 70, 200), font=small)
    px, py = LEFT + columns * SCALE + 24, TOP
    pen.text((px, py), "N up  ·  1 cell = 1 x 1 unit", fill=TEXT, font=heading)
    py += 30
    swatches = [(FLOOR[0], "Floor, level 0"), (FLOOR[1], "Floor, level 1"), (FLOOR[2], "Floor, level 2"),
                (RAMP_HIGH, "Ramp (rises north)"), (LAVA, "Lava"), (SOLID, "Solid")]
    for colour, words in swatches:
        pen.rectangle([px, py, px + 18, py + 14], fill=colour)
        pen.text((px + 28, py + 7), words, fill=TEXT, font=small, anchor="lm")
        py += 22
    py += 6
    lines = [((120, 230, 235), "E to S, walked at the 0.6 margin"), ((240, 170, 80), "Followers: ledge top to the pocket"),
             ((200, 120, 220), "The Keeper's loop"), ((130, 240, 90), "Shortest jump off the lip"),
             ((120, 220, 230), "The pad's carry"), ((240, 205, 90), "Anvil ring, r = 2.2")]
    keys = dump["legend"] or [("line", colour, words) for colour, words in lines]
    for shape, colour, words in keys:
        if shape == "box":
            pen.rectangle([px, py, px + 18, py + 14], fill=colour)
        else:
            pen.line([px, py + 7, px + 18, py + 7], fill=colour, width=3)
        pen.text((px + 28, py + 7), words, fill=TEXT, font=small, anchor="lm")
        py += 22
    py += 14
    if dump["notes"]:
        pen.text((px, py), "Measures", fill=TEXT, font=heading)
        py += 24
        for words in dump["notes"]:
            pen.text((px, py), words, fill=TEXT, font=small)
            py += 18
    else:
        pen.text((px, py), "Walks (game 0.6 / owner 0.25)", fill=TEXT, font=heading)
        py += 24
        names = {"entry-stair": "E to S", "chest-walk": "Chest walk", "keeper-loop": "Keeper loop"}
        for name, words in names.items():
            if name in dump["measures"]:
                game, owner = dump["measures"][name]
                pen.text((px, py), f"{words}: {game:.2f} / {owner:.2f}", fill=TEXT, font=small)
                py += 18
    py += 14
    pen.text((px, py), dump.get("validator", "Validator (docs/65 4.3, adapted)"), fill=TEXT, font=heading)
    py += 24
    for rule, result in dump["rules"]:
        colour = (130, 220, 130) if result == "pass" else (240, 110, 90)
        pen.text((px, py), f"{rule}: {result}", fill=colour, font=small)
        py += 17
    image.save(out_path)


def main():
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    source = sys.argv[1]
    out = sys.argv[2] if len(sys.argv) > 2 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "docs", "research", "images")
    # The game's layouts, each with the cells it changed from the owner's original outlined (<key>-original, docs/65 4.4's
    # V10 widening) when the dumps hold the original.
    for key in ("A", "B", "C"):
        path = os.path.join(source, key + ".txt")
        if not os.path.exists(path):
            continue
        target = os.path.join(out, "2026-12-05_openmap_" + key + ".png")
        original = os.path.join(source, key + "-original.txt")
        owner = load(original) if os.path.exists(original) else None
        draw(load(path), target, owner)
        print(target)
    # Any other dump that names its own image (docs/66's new floors).
    for name in sorted(os.listdir(source)):
        if not name.endswith(".txt") or name[:-4] in ("A", "B", "C") or name.endswith("-original.txt"):
            continue
        dump = load(os.path.join(source, name))
        if "png" in dump:
            target = os.path.join(out, dump["png"])
            draw(dump, target)
            print(target)


if __name__ == "__main__":
    main()
