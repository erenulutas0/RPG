"""The three shared weapons' and the three kits' effects, painted (docs/69, docs/70): what SharedWeaponsView and
HeroKitView draw, in the hand of the painted skills (build_skill_vfx.py): smooth edges, a hot core, a darker rim outside so
a line reads on lava and on sand alike.

  - Gravity Anvil: the anvil (a small signed-distance model, shaded in planes from the arena's camera, 30 degrees down), its
    steel-blue burst ring, and the three stars that circle a pinned enemy's head.
  - Searing Lance: the streak, a white-hot core between straw edges with a soft end.
  - Ember Mines: the iron dome while it arms (its vent dull) and once armed (four levels of glow), and the molten burst ring,
    which is Groundbreak's too.
  - The Bastion: the saw-toothed halo ring, Molten Guard's ring of plates, the ember burst ring (the flare, the Barrage's
    shells), the Halo Cast's wake with the halo at its head.
  - The Voltwright: Overclock's ring, the cyan ring (the Coil Anchor, the Barrage), a long and a short lightning bolt.
  - The Beaconkeeper: the beacon's mark, the ochre burst ring of arrows, the Piercing Volley's arrow, the kindled flame.

Every ring is a unit-radius floor ring (half as deep as it is wide) whose bright edge ends at the unit, painted at 128 texels a
world unit of the radius the game shows it at. The five burst rings are right halves: their cell starts on the ring's middle
line and the view draws each twice, once mirrored, so all of it stands on ONE sheet of 1024 x 1024 and shares a batch. The
texels past a half's middle line carry the ring on, so bilinear filtering finds its own paint there.

Writes VFX_Skill_Kits.png, its import settings (the skill sheets') and the strips into SkillEffectArtSet.asset after
_bleedDrop, every other line kept.

Usage:
    python Tools/ArtReview/build_shared_weapon_vfx.py
"""
import math
import os
from types import SimpleNamespace

import numpy as np
from PIL import Image

import build_skill_vfx as skill
from build_skill_vfx import Frame, blur, grow, hex_rgb, mix, smoothstep

NAME = "VFX_Skill_Kits"
SIDE = 1024
GUTTER = 2
SEAM = 3  # texels a half ring is painted past its middle line
TPU = 128.0
FINE = 160.0  # the anvil, the mine, the stars and the flame: small things looked at closely

WHITE = hex_rgb("#FFFFFF")


def tones(rim, deep, mid, light, hot):
    return SimpleNamespace(**{k: hex_rgb(v) for k, v in dict(rim=rim, deep=deep, mid=mid, light=light, hot=hot).items()})


STEEL = tones("#10141F", "#33588F", "#6E9BD6", "#A9C9F0", "#FFFFFF")
MOLTEN = tones("#2A1608", "#A8620E", "#FFA92E", "#FFCF66", "#FFF8DC")
EMBER = tones("#2B120C", "#A84A0C", "#FF861E", "#FFB347", "#FFF3CE")
CYAN = tones("#0B1E2C", "#0F6E8C", "#2FC4E0", "#7FF0F7", "#F4FFFF")
OCHRE = tones("#2A1D0A", "#8C6212", "#E9B23C", "#FFD56A", "#FFF8DC")
STRAW = tones("#2E2210", "#B98A1E", "#FFD95A", "#FFE9A0", "#FFFFFF")


def edge(value, px):
    """Anti-aliased coverage of value > 0, value in world units."""
    return np.clip(value / px + 0.5, 0.0, 1.0)


def segment(X, Y, x0, y0, x1, y1):
    dx, dy = x1 - x0, y1 - y0
    t = np.clip(((X - x0) * dx + (Y - y0) * dy) / (dx * dx + dy * dy + 1e-12), 0.0, 1.0)
    return np.hypot(X - x0 - t * dx, Y - y0 - t * dy), t


# ----------------------------------------------------------------------------------------------------------------------
# Rings.

RIM = 0.031  # the dark rim outside the bright edge


def ring_frame(radius, margin, half):
    """A frame round a unit ring shown at the given radius: whole, or its right half with the seam past the middle."""
    tpu = TPU * radius
    out = math.ceil(margin * tpu) / tpu
    deep = math.ceil(margin * 0.5 * tpu) / tpu
    f = Frame(-SEAM / tpu if half else -out, -deep, out, deep, tpu)
    f.d = np.sqrt(f.X ** 2 + (f.Y * 2.0) ** 2)
    f.a = np.arctan2(f.Y * 2.0, f.X)
    f.depth = 1.0 - f.d  # inward from the edge, in radii
    return f


def paint_edge(f, t, lead=0.02, band=0.08, strength=1.0, rim=RIM, fill=1.0):
    """The body every ring shares: the dark rim outside, a coloured band falling off inward, the hot line at the unit."""
    d = f.depth
    f.paint(t.rim, smoothstep(-rim, -rim * 0.45, d) * (d < 0.004) * 0.85 * strength)
    inside = edge(d, f.px * 2)
    f.paint(t.deep, inside * smoothstep(band * 1.9, band * 0.5, d) * 0.6 * strength * fill)
    f.paint(t.mid, inside * smoothstep(band * 1.1, band * 0.45, d) * 0.96 * strength * fill)
    f.paint(t.light, inside * smoothstep(lead * 1.8, lead * 1.1, d) * strength)
    f.paint(t.hot, inside * smoothstep(lead * 1.0, lead * 0.6, d) * strength)


def sliver(f, y0, x0, x1, width):
    """A thin lens of light along +x between two points: the finer sparks beside a streak."""
    run = np.clip((f.X - x0) / (x1 - x0), 0.0, 1.0)
    swell = np.clip(np.sin(run * math.pi), 0.0, 1.0)
    return edge(width * swell - np.abs(f.Y - y0), f.px * 3) * np.sqrt(swell)


def spread(count, seed, low=-0.5, high=0.5):
    """Angles round a right half, evenly spaced with a jitter, none on the seam."""
    rng = np.random.default_rng(seed)
    return [(math.pi * (low + (high - low) * (k + 0.5 + rng.uniform(-0.28, 0.28)) / count), rng) for k in range(count)]


def rays(f, angle, inner, outer, width, taper=1.0):
    """A radial wedge between two radii, `width` radii wide at its outer end, narrowing inward by the taper."""
    gap = np.abs((f.a - angle + math.pi) % (2 * math.pi) - math.pi) * f.d
    t = np.clip((f.d - inner) / (outer - inner), 0.0, 1.0)
    return edge(width * 0.5 * (1.0 - taper + taper * t) - gap, f.px) * edge(f.d - inner, f.px) * edge(outer - f.d, f.px) * t


def steel_ring():
    """The anvil's blow: a white front on a broad steel band, the shock's streaks dragged behind it and an echo ring."""
    f = ring_frame(2.75, 1.036, True)
    f.paint(STEEL.mid, smoothstep(0.42, 0.0, f.depth) * (f.depth > 0) * 0.16)
    for k, (a, rng) in enumerate(spread(23, 4)):
        reach = rng.uniform(0.13, 0.3)
        f.paint(STEEL.light if k % 3 else STEEL.hot, rays(f, a, 1.0 - reach, 0.99, rng.uniform(0.012, 0.034)) * 0.75)
    f.paint(STEEL.rim, smoothstep(0.016, 0.006, np.abs(f.depth - 0.166)) * 0.3)
    f.paint(STEEL.light, smoothstep(0.009, 0.003, np.abs(f.depth - 0.15)) * 0.8)
    paint_edge(f, STEEL, lead=0.021, band=0.085)
    return f


def molten_ring():
    """A mine's burst and Groundbreak's: a white-gold front, the fire behind it in uneven tongues dragged inward, embers."""
    f = ring_frame(2.5, 1.036, True)
    f.paint(MOLTEN.mid, smoothstep(0.4, 0.0, f.depth) * (f.depth > 0) * 0.2)
    lick = np.zeros_like(f.X)
    core = np.zeros_like(f.X)
    for a, rng in spread(19, 11):
        reach, width, lean = rng.uniform(0.12, 0.27), rng.uniform(0.09, 0.15), rng.uniform(-0.10, 0.10)
        t = np.clip(f.depth / reach, 0.0, 1.0)
        gap = np.abs((f.a - a - lean * t ** 1.5 + math.pi) % (2 * math.pi) - math.pi)
        body = width * 0.62 * (1.0 - t) ** 0.8
        lick = np.maximum(lick, edge((body - gap) * f.d, f.px * 2) * (f.depth < reach) * (f.depth > -0.004))
        core = np.maximum(core, edge((body * 0.45 - gap) * f.d, f.px * 2) * (f.depth < reach * 0.62) * (f.depth > 0))
    thin = smoothstep(0.27, 0.07, f.depth)
    f.paint(MOLTEN.rim, blur(grow(lick, 1.0), 0.6) * (f.depth > 0) * 0.45 * thin)
    f.paint(mix(MOLTEN.mid, MOLTEN.deep, smoothstep(0.08, 0.26, f.depth)), lick * thin)
    f.paint(MOLTEN.light, core * smoothstep(0.17, 0.04, f.depth))
    for a, rng in spread(17, 23):
        # Embers flung after the front, each a drop with its tail toward the middle.
        r, size, tail = rng.uniform(0.66, 0.88), rng.uniform(0.005, 0.0095), rng.uniform(0.04, 0.075)
        x, y = math.cos(a) * r, math.sin(a) * r * 0.5
        dist, t = segment(f.X, f.Y, x * (1 - tail / r), y * (1 - tail / r), x, y)
        f.paint(MOLTEN.rim, edge(size * (0.4 + t) + 0.004 - dist, f.px * 5) * 0.4 * t)
        f.paint(MOLTEN.light, edge(size * (0.15 + 0.85 * t) - dist, f.px * 2) * (0.25 + 0.75 * t))
    paint_edge(f, MOLTEN, lead=0.021, band=0.075)
    return f


def ember_ring():
    """The halo's flare: the Saw's teeth driven out to its circle, ember between a white-gold front and a dark root."""
    f = ring_frame(2.5, 1.036, True)
    f.paint(EMBER.mid, smoothstep(0.38, 0.0, f.depth) * (f.depth > 0) * 0.18)
    # Whole teeth from the seam, so the mirrored half meets it on a tooth's middle.
    step = math.pi / 15
    turn = (f.a + math.pi / 2) / step + f.depth * 2.2
    saw = np.abs((turn + 0.5) % 1.0 - 0.5) * 2.0
    tooth = 0.19 * (1.0 - saw) ** 0.85 + 0.045
    body = edge(tooth - f.depth, f.px * 3) * (f.depth > 0)
    thin = smoothstep(0.25, 0.06, f.depth)
    f.paint(EMBER.rim, blur(grow(body, 1.3), 0.6) * (f.depth > 0) * 0.5 * thin)
    f.paint(mix(EMBER.mid, EMBER.deep, smoothstep(0.08, 0.24, f.depth)), body * thin)
    f.paint(EMBER.light, edge(tooth * 0.6 - f.depth, f.px * 3) * (f.depth > 0) * 0.9 * smoothstep(0.15, 0.04, f.depth))
    paint_edge(f, EMBER, lead=0.020, band=0.06)
    return f


def jagged(f, base, swing, count, seed, start=-0.5, end=0.5):
    """A jagged line running round the ring near the base depth: the distance to it, in radii of the floor."""
    rng = np.random.default_rng(seed)
    angles = np.linspace(math.pi * start, math.pi * end, count + 1)
    angles[1:-1] += rng.uniform(-0.3, 0.3, count - 1) * (angles[1] - angles[0])
    depths = base + swing * np.where(np.arange(count + 1) % 2, 1.0, -1.0) * rng.uniform(0.45, 1.0, count + 1)
    # The seam's own points stand level with their mirror, so the bolt runs straight across it.
    FX, FY = f.X, f.Y * 2.0
    dist = np.full_like(f.X, 9.0)
    points = [(math.cos(a) * (1 - d), math.sin(a) * (1 - d)) for a, d in zip(angles, depths)]
    mirrored = [(-points[1][0], points[1][1])] + points + [(-points[-2][0], points[-2][1])]
    for (x0, y0), (x1, y1) in zip(mirrored[:-1], mirrored[1:]):
        dist = np.minimum(dist, segment(FX, FY, x0, y0, x1, y1)[0])
    return dist, points


def cyan_ring():
    """The coil's reach and the Barrage's middle shell: a thin bright line with lightning crawling round inside it."""
    f = ring_frame(2.5, 1.036, True)
    f.paint(CYAN.mid, smoothstep(0.3, 0.0, f.depth) * (f.depth > 0) * 0.17)
    dist, points = jagged(f, 0.092, 0.036, 26, 5)
    forks = np.full_like(f.X, 9.0)
    rng = np.random.default_rng(8)
    for k in range(3, len(points) - 2, 4):
        x, y = points[k]
        r = math.hypot(x, y)
        a = math.atan2(y, x)
        a1, r1 = a + rng.uniform(-0.05, 0.05), r - 0.06
        a2, r2 = a1 + rng.uniform(-0.06, 0.06), r1 - rng.uniform(0.04, 0.09)
        for p, q in (((x, y), (math.cos(a1) * r1, math.sin(a1) * r1)),
                     ((math.cos(a1) * r1, math.sin(a1) * r1), (math.cos(a2) * r2, math.sin(a2) * r2))):
            forks = np.minimum(forks, segment(f.X, f.Y * 2.0, *p, *q)[0])
    both = np.minimum(dist, forks + 0.003)
    f.paint(CYAN.rim, smoothstep(0.030, 0.016, both) * 0.72)
    f.paint(CYAN.mid, smoothstep(0.018, 0.012, both))
    f.paint(CYAN.hot, smoothstep(0.0078, 0.004, both))
    paint_edge(f, CYAN, lead=0.018, band=0.055)
    return f


def ochre_ring():
    """Scatter Shot's ring and the flare's burst: arrows of light flying outward, their heads at the ring."""
    f = ring_frame(3.0, 1.036, True)
    f.paint(OCHRE.mid, smoothstep(0.42, 0.0, f.depth) * (f.depth > 0) * 0.15)
    count = 13
    shaft = np.zeros_like(f.X)
    head = np.zeros_like(f.X)
    for k in range(count):
        a = math.pi * (-0.5 + (k + 0.5) / count)
        gap = np.abs(f.a - a) * f.d
        tail = 0.27 if k % 2 else 0.36
        t = np.clip((tail - f.depth) / (tail - 0.1), 0.0, 1.0)
        shaft = np.maximum(shaft, edge(0.0085 * (0.35 + 0.65 * t) - gap, f.px * 1.5) * (f.depth > 0.09) * (f.depth < tail) * t)
        grown = np.clip((f.depth - 0.018) / 0.1, 0.0, 1.0)
        # A barbed head: its back edge swept toward the tail.
        back = 0.118 + gap * 0.55
        head = np.maximum(head, edge(0.05 * grown - gap, f.px * 1.5) * edge(back - f.depth, f.px * 2) * (f.depth > 0.014))
    both = np.maximum(shaft, head)
    f.paint(OCHRE.rim, blur(grow(both, 1.8), 0.5) * 0.8)
    f.paint(OCHRE.mid, both)
    f.paint(OCHRE.light, shaft)
    f.paint(OCHRE.hot, skill.shrink(head, 1.6) * smoothstep(0.13, 0.05, f.depth))
    paint_edge(f, OCHRE, lead=0.017, band=0.055)
    return f


def halo_ring():
    """The halo's bank on the floor round the Bastion: a molten ring that carries the halo's own hooked iron teeth."""
    f = ring_frame(0.75, 1.17, False)
    turn = f.a / (2 * math.pi) * 16 + (f.d - 1.0) * 2.6
    saw = turn % 1.0
    reach = 0.03 + 0.115 * np.where(saw < 0.72, saw / 0.72, (1.0 - saw) / 0.28)
    out = f.d - 1.0
    tooth = edge(reach - out, f.px * 2) * (out > -0.03)
    f.paint(EMBER.mid, smoothstep(0.17, 0.0, np.abs(f.depth - 0.02)) * 0.35)
    f.paint(EMBER.rim, tooth)
    f.paint(EMBER.deep, edge(reach - 0.04 - out, f.px * 2) * (out > 0))
    f.paint(EMBER.rim, edge(0.115 - f.depth, f.px * 2) * (f.depth > 0) * 0.85)
    f.paint(EMBER.mid, edge(0.09 - f.depth, f.px * 2) * edge(f.depth, f.px * 2))
    f.paint(EMBER.light, edge(0.064 - f.depth, f.px * 3) * edge(f.depth - 0.002, f.px * 2))
    f.paint(EMBER.hot, edge(0.042 - f.depth, f.px * 3) * edge(f.depth - 0.004, f.px * 2))
    return f


def guard_ring():
    """Molten Guard's shield on the floor: eight white-hot plates end to end, rivets of dark iron at their joints."""
    f = ring_frame(1.05, 1.06, False)
    step = 2 * math.pi / 10
    gap = np.abs((f.a + step / 2) % step - step / 2) * f.d  # from the nearest joint
    f.paint(MOLTEN.mid, smoothstep(0.32, 0.0, f.depth) * (f.depth > 0) * 0.3)
    f.paint(MOLTEN.rim, edge(f.depth + 0.034, f.px * 4) * edge(0.165 - f.depth, f.px * 4) * 0.8)
    plate = np.minimum(np.minimum(f.depth - 0.0, 0.135 - f.depth), gap - 0.026)
    f.paint(MOLTEN.deep, edge(plate, f.px * 2))
    f.paint(MOLTEN.mid, edge(plate - 0.012, f.px * 2))
    f.paint(MOLTEN.light, edge(np.minimum(np.minimum(f.depth - 0.002, 0.085 - f.depth), gap - 0.036), f.px * 3))
    f.paint(MOLTEN.hot, edge(np.minimum(np.minimum(f.depth - 0.003, 0.042 - f.depth), gap - 0.032), f.px * 3))
    return f


def overclock_ring():
    """Overclock round the Voltwright: the gauge's ticks inside a cyan line, sparks leaping from it."""
    f = ring_frame(0.87, 1.13, False)
    f.paint(CYAN.mid, smoothstep(0.22, 0.0, np.abs(f.depth)) * 0.3)
    step = 2 * math.pi / 24
    gap = np.abs((f.a + step / 2) % step - step / 2) * f.d
    long = (np.round(f.a / step) % 3 == 0)
    tick = edge(0.013 - gap, f.px * 2) * edge(np.where(long, 0.21, 0.14) - f.depth, f.px * 2) * (f.depth > 0.05)
    f.paint(CYAN.rim, blur(grow(tick, 1.0), 0.4) * 0.6)
    f.paint(CYAN.light, tick)
    rng = np.random.default_rng(3)
    sparks = np.full_like(f.X, 9.0)
    for k in range(7):
        a = 2 * math.pi * (k + rng.uniform(-0.25, 0.25)) / 7
        r, at = 1.0, a
        for hop in range(3):
            r1, a1 = (1.045, 1.015, 1.10)[hop], at + rng.uniform(0.05, 0.085)
            sparks = np.minimum(sparks, segment(f.X, f.Y * 2, math.cos(at) * r, math.sin(at) * r,
                                                math.cos(a1) * r1, math.sin(a1) * r1)[0] + 0.003 * hop)
            r, at = r1, a1
    f.paint(CYAN.rim, smoothstep(0.036, 0.02, sparks) * 0.6)
    f.paint(CYAN.light, smoothstep(0.022, 0.012, sparks))
    f.paint(CYAN.rim, edge(f.depth + 0.034, f.px * 4) * (f.depth < 0.004) * 0.7)
    f.paint(CYAN.rim, edge(0.085 - f.depth, f.px * 4) * (f.depth > 0) * 0.45)
    f.paint(CYAN.mid, edge(0.066 - f.depth, f.px * 3) * edge(f.depth, f.px * 2))
    f.paint(CYAN.hot, edge(0.038 - f.depth, f.px * 3) * edge(f.depth - 0.002, f.px * 2))
    return f


def mark_ring():
    """The beacon's mark under an enemy: an ochre ring with four pointers aimed in at it."""
    f = ring_frame(0.76, 1.06, False)
    f.paint(OCHRE.mid, smoothstep(0.24, 0.0, f.depth) * (f.depth > 0) * 0.35)
    step = math.pi / 2
    gap = np.abs(f.a % step - step / 2) * f.d
    point = edge(0.15 * np.clip((0.36 - f.depth) / 0.3, 0, 1) - gap, f.px * 2) * (f.depth > 0.03) * (f.depth < 0.35)
    f.paint(OCHRE.rim, blur(grow(point, 1.4), 0.5) * 0.75)
    f.paint(OCHRE.light, point)
    f.paint(OCHRE.hot, skill.shrink(point, 1.6) * smoothstep(0.26, 0.1, f.depth))
    f.paint(OCHRE.rim, edge(f.depth + 0.036, f.px * 4) * edge(0.115 - f.depth, f.px * 4) * 0.75)
    f.paint(OCHRE.mid, edge(0.09 - f.depth, f.px * 3) * edge(f.depth, f.px * 2))
    f.paint(OCHRE.light, edge(0.064 - f.depth, f.px * 3) * edge(f.depth - 0.002, f.px * 2))
    f.paint(OCHRE.hot, edge(0.04 - f.depth, f.px * 3) * edge(f.depth - 0.004, f.px * 2))
    return f


# ----------------------------------------------------------------------------------------------------------------------
# Lines, one length long along +x from the pivot at their left end, painted at the length the game usually draws them.

def lance_streak():
    """The Searing Lance: white-hot, straw at its edges, gathering out of the hero's hand and thinning to a soft end."""
    length = 4.0
    f = Frame(0.0, -0.14, length, 0.14, TPU)
    x, y = f.X, np.abs(f.Y)
    body = smoothstep(0.0, 0.5, x) ** 0.6 * np.clip((length - 0.03 - x) / 1.6, 0.0, 1.0) ** 0.6
    fade = smoothstep(0.02, 0.35, x) * smoothstep(length - 0.03, length - 0.7, x)
    f.paint(STRAW.mid, smoothstep(0.135, 0.02, y) * 0.42 * fade)
    f.paint(STRAW.rim, smoothstep(0.028, 0.006, y - 0.076 * body) * 0.8 * fade)
    f.paint(STRAW.mid, edge(0.076 * body - y, f.px * 4) * fade)
    f.paint(STRAW.light, edge(0.054 * body - y, f.px * 4) * fade)
    f.paint(WHITE, edge(0.036 * body - y, f.px * 5) * fade)
    # Two finer sparks of the thrust beside it.
    for y0, x0, x1 in ((0.118, 1.1, 2.9), (-0.116, 1.7, 3.4)):
        f.paint(STRAW.light, sliver(f, y0, x0, x1, 0.009) * 0.9)
    return f


def bolt(length, seed, vertices, forks):
    """A lightning bolt from one end to the other: a white heart in cyan, a dark rim, short forks leaving it."""
    f = Frame(0.0, -0.18, length, 0.18, TPU)
    rng = np.random.default_rng(seed)
    xs = np.linspace(0.02, length - 0.02, vertices + 1)
    xs[1:-1] += rng.uniform(-0.32, 0.32, vertices - 1) * (xs[1] - xs[0])
    ys = np.where(np.arange(vertices + 1) % 2, 1.0, -1.0) * rng.uniform(0.025, 0.095, vertices + 1)
    ys[0] = ys[-1] = 0.0
    main = np.full_like(f.X, 9.0)
    for k in range(vertices):
        main = np.minimum(main, segment(f.X, f.Y, xs[k], ys[k], xs[k + 1], ys[k + 1])[0])
    side = np.full_like(f.X, 9.0)
    for k in rng.choice(np.arange(1, vertices - 1), forks, replace=False):
        s = math.copysign(1.0, ys[k])
        x1, y1 = xs[k] + rng.uniform(0.08, 0.13), s * rng.uniform(0.10, 0.12)
        x2, y2 = x1 + rng.uniform(0.05, 0.1), s * rng.uniform(0.135, 0.15)
        d1, _ = segment(f.X, f.Y, xs[k], ys[k], x1, y1)
        d2, t = segment(f.X, f.Y, x1, y1, x2, y2)
        side = np.minimum(side, np.minimum(d1 + 0.006, d2 + 0.006 + 0.008 * t))
    both = np.minimum(main, side)
    clear = smoothstep(0.18, 0.15, np.abs(f.Y))
    f.paint(CYAN.mid, smoothstep(0.1, 0.0, both) ** 1.5 * 0.5 * clear)
    f.paint(CYAN.rim, smoothstep(0.05, 0.036, both) * 0.75)
    f.paint(CYAN.mid, edge(0.035 - both, f.px * 4))
    f.paint(CYAN.light, edge(0.023 - both, f.px * 3))
    f.paint(CYAN.hot, edge(0.0135 - both, f.px * 3))
    return f


def halo_wake():
    """The Halo Cast: two scored lines of fire closing on the thrown halo, which spins at the end of the throw."""
    length = 5.0
    f = Frame(0.0, -0.225, length, 0.225, TPU)
    x, y = f.X, f.Y
    cx, rx, ry = length - 0.40, 0.33, 0.165
    along = np.clip(x / cx, 0.0, 1.0)
    trail = ((x < cx) & (np.hypot((x - cx) / rx, y / ry) > 0.8)).astype(np.float32)
    spread_y = 0.03 + 0.115 * smoothstep(0.0, 1.0, along)
    fade = smoothstep(0.05, 0.75, along)
    f.paint(EMBER.mid, edge(spread_y - np.abs(y), 0.05) * 0.42 * fade * trail)
    for sign in (1.0, -1.0):
        off = np.abs(y - sign * spread_y)
        w = 0.006 + 0.02 * along
        f.paint(EMBER.rim, edge(w + 0.016 - off, f.px * 4) * 0.6 * fade * trail)
        f.paint(EMBER.mid, edge(w - off, f.px * 3) * fade * trail)
        f.paint(EMBER.hot, edge(w * 0.42 - off, f.px * 3) * fade * trail)
    for y0, x0, x1 in ((0.03, 2.0, 4.3), (-0.045, 2.7, 4.2), (0.075, 3.1, 4.4)):
        f.paint(EMBER.light, sliver(f, y0, x0, x1, 0.012))
    # The halo: hooked iron teeth round a molten ring, lying on the floor's plane.
    d = np.hypot((x - cx) / rx, y / ry)
    a = np.arctan2(y / ry, (x - cx) / rx)
    saw = (a / (2 * math.pi) * 11 + (d - 1.0) * 1.2) % 1.0
    reach = 0.93 + 0.23 * np.where(saw < 0.7, saw / 0.7, (1.0 - saw) / 0.3)
    f.paint(EMBER.mid, smoothstep(1.28, 0.9, d) * 0.4)
    f.paint(EMBER.rim, edge((reach - d) * ry, f.px * 2) * (d > 0.5))
    f.paint(EMBER.deep, edge((reach - 0.1 - d) * ry, f.px * 2) * (d > 0.58))
    f.paint(EMBER.mid, edge((0.93 - d) * ry, f.px * 2) * edge((d - 0.6) * ry, f.px * 2))
    f.paint(EMBER.light, edge((0.88 - d) * ry, f.px * 2) * edge((d - 0.66) * ry, f.px * 2))
    f.paint(EMBER.hot, edge((0.83 - d) * ry, f.px * 2) * edge((d - 0.71) * ry, f.px * 2))
    return f


def volley_arrow():
    """The Piercing Volley: a shaft of light the length of the shot, an arrowhead of ochre at its end."""
    length = 7.0
    f = Frame(0.0, -0.17, length, 0.17, TPU)
    x, y = f.X, np.abs(f.Y)
    tip = length - 0.03
    along = np.clip(x / tip, 0.0, 1.0)
    fade = smoothstep(0.02, 0.55, along)
    f.paint(OCHRE.mid, smoothstep(0.13, 0.0, y) * 0.42 * fade * (x < tip - 0.2) )
    w = 0.012 + 0.030 * along
    shaft = (x < tip - 0.3)
    f.paint(OCHRE.rim, edge(w + 0.022 - y, f.px * 5) * 0.75 * fade * shaft)
    f.paint(OCHRE.mid, edge(w - y, f.px * 3) * fade * shaft)
    f.paint(OCHRE.hot, edge(w * 0.5 - y, f.px * 3) * fade * shaft)
    for y0, x0, x1 in ((0.1, 2.6, 5.9), (-0.1, 3.4, 6.3)):
        f.paint(OCHRE.light, sliver(f, y0, x0, x1, 0.012) * 0.95)
    # The head: long, barbed, its back swept in to the shaft.
    back = tip - x
    shape = np.minimum((back * 0.36 - y) * 0.94, (0.36 + y * 0.95 - back) * 0.7)
    f.paint(OCHRE.rim, edge(shape + 0.018, f.px * 3) * 0.9)
    f.paint(OCHRE.mid, edge(shape, f.px * 2))
    f.paint(OCHRE.light, edge(shape - 0.012, f.px * 2))
    f.paint(OCHRE.hot, edge(shape - 0.028, f.px * 3))
    return f


# ----------------------------------------------------------------------------------------------------------------------
# Small marks.

def star(f, cx, cy, size, t, alpha):
    dx, dy = np.abs(f.X - cx) / size, np.abs(f.Y - cy) / size
    # A four-pointed star: the astroid's hollow sides.
    r = (dx ** 0.62 + dy ** 0.62) ** (1 / 0.62)
    px = f.px / size
    f.paint(t.rim, smoothstep(1.75, 1.35, r) * 0.85 * alpha)
    f.paint(t.light, edge(1.12 - r, px * 3) * alpha)
    f.paint(t.hot, edge(0.62 - r, px * 3) * alpha)


def daze_stars(index, count):
    """Three steel stars circling over a pinned head, a third of a turn over the loop."""
    f = Frame(-0.32, -0.2, 0.32, 0.19, FINE)
    turn = 2 * math.pi / 3 * index / count
    d = np.hypot(f.X / 0.185, f.Y / 0.06)
    off = np.abs(d - 1.0) * d / np.hypot(f.X / 0.185 ** 2, f.Y / 0.06 ** 2)  # near enough the distance to the orbit
    ring = smoothstep(0.009, 0.004, off)
    f.paint(STEEL.rim, smoothstep(0.018, 0.008, off) * 0.35)
    f.paint(STEEL.light, ring * 0.55)
    placed = []
    for k in range(3):
        a = turn + 2 * math.pi * k / 3 + 0.35
        placed.append((math.sin(a), math.cos(a) * 0.185, math.sin(a) * 0.06))
    for depth, x, y in sorted(placed, reverse=True):
        near = 0.5 - 0.5 * depth
        star(f, x, y, 0.062 + 0.024 * near, STEEL, 0.75 + 0.25 * near)
    return f


def kindle_flame(index, count):
    """One stack of the beacon's kindling: a small flame of ochre, its tip swaying."""
    f = Frame(-0.105, -0.13, 0.105, 0.15, FINE)
    phase = 2 * math.pi * index / count
    v = np.clip((f.Y + 0.088) / 0.2, 0.0, 1.0)
    sway = 0.02 * np.sin(phase + v * 2.4) * v ** 1.5

    def tongue(scale, lift):
        u = np.clip((f.Y + 0.088 - lift) / (0.2 * scale * (1.0 + 0.06 * math.cos(phase))), 0.0, 1.0)
        w = 0.064 * scale * np.sqrt(np.clip(u / 0.3, 0, 1)) * np.where(u < 0.3, 1.0, np.clip((1.0 - u) / 0.7, 0, 1) ** 0.85)
        return np.where((u > 0) & (u < 1), w - np.abs(f.X - sway), -1.0)

    whole = edge(tongue(1.0, 0.0), f.px * 2)
    f.paint(OCHRE.mid, smoothstep(0.1, 0.0, np.hypot(f.X, f.Y + 0.01)) * 0.35)
    f.paint(OCHRE.rim, blur(grow(whole, 2.2), 0.4))
    f.paint(OCHRE.mid, whole)
    f.paint(OCHRE.light, edge(tongue(0.74, 0.012), f.px * 2))
    f.paint(OCHRE.hot, edge(tongue(0.46, 0.02), f.px * 2))
    return f


# ----------------------------------------------------------------------------------------------------------------------
# The anvil and the mine: small signed-distance models seen by the arena's camera (orthographic, 30 degrees down), shaded in
# planes by one light from the upper left and a rim light, outlined near-black, as the painted roster is.

ELEVATION = math.radians(30)


def length(*v):
    return np.sqrt(sum(c * c for c in v))


def box(p, centre, half, round_):
    q = [np.abs(p[i] - centre[i]) - (half[i] - round_) for i in range(3)]
    return length(*[np.maximum(c, 0) for c in q]) + np.minimum(np.maximum(np.maximum(q[0], q[1]), q[2]), 0) - round_


def smooth_min(a, b, k):
    h = np.clip(0.5 + 0.5 * (b - a) / k, 0, 1)
    return b * (1 - h) + a * h - k * h * (1 - h)


def anvil_field(p):
    """(distance, material): 0 iron, 1 brass, 2 the worked steel face."""
    turn = math.radians(-20)
    x, y, z = p[0] * math.cos(turn) + p[1] * math.sin(turn), -p[0] * math.sin(turn) + p[1] * math.cos(turn), p[2]
    q = (x, y, z)
    foot = box(q, (0.02, 0, 0.045), (0.27, 0.165, 0.045), 0.02)
    waist = box(q, (0.02, 0, 0.2), (0.13, 0.09, 0.16), 0.03)
    iron = smooth_min(foot, waist, 0.09)
    block = box(q, (0.08, 0, 0.41), (0.29, 0.135, 0.095), 0.018)
    iron = smooth_min(iron, block, 0.07)
    t = np.clip((-x - 0.17) / 0.44, 0, 1)
    radius = 0.105 * (1 - t) ** 0.7 + 0.008
    horn = (length(np.maximum(-x - 0.61, 0) + np.maximum(x + 0.17, 0), y, (z - (0.405 + 0.075 * t)) * 1.1) - radius) * 0.75
    iron = smooth_min(iron, horn, 0.03)
    trim = box(q, (0.08, 0, 0.492), (0.305, 0.15, 0.022), 0.01)
    face = box(q, (0.08, 0, 0.512), (0.265, 0.112, 0.012), 0.004)
    hoop = np.maximum(waist - 0.018, np.abs(z - 0.225) - 0.022)
    brass = np.minimum(trim, hoop)
    d = np.minimum(np.minimum(iron, brass), face)
    return d, np.where(face <= d + 1e-5, 2, np.where(brass <= d + 1e-5, 1, 0))


def mine_field(p):
    """0 iron, 1 brass (the flange's lugs), 3 the vent."""
    x, y, z = p
    r = length(x, y)
    flange = np.maximum(r - 0.185, np.abs(z - 0.022) - 0.022) - 0.006
    dome = np.maximum((length(x / 0.168, y / 0.168, z / 0.125) - 1.0) * 0.125, -z)
    collar = np.maximum(np.abs(r - 0.108) - 0.012, np.abs(z - 0.108) - 0.022) - 0.004
    vent = np.maximum(r - 0.1, np.abs(z - 0.112) - 0.012)
    # Two iron bars across it.
    bars = np.maximum(np.maximum(np.minimum(np.abs(x - 0.6 * y), np.abs(y + 0.6 * x)) - 0.011, r - 0.105), np.abs(z - 0.118) - 0.014)
    a = np.arctan2(y, x)
    slots = np.maximum(np.abs((a + math.pi / 2 + math.pi / 6) % (math.pi / 3) - math.pi / 6) * r - 0.03, np.abs(z - 0.064) - 0.017)
    slots = np.maximum(slots, dome - 0.004)
    lug_a = (a + math.pi / 6 + math.pi / 2 + math.pi / 6) % (math.pi / 3) - math.pi / 6
    lugs = length(r * np.cos(lug_a) - 0.165, r * np.sin(lug_a), z - 0.046) - 0.017
    iron = np.minimum(np.minimum(flange, dome), np.minimum(collar, bars))
    d = np.minimum(np.minimum(iron, lugs), np.minimum(vent, slots))
    return d, np.where((vent <= d + 1e-5) | (slots <= d + 1e-5), 3, np.where(lugs <= d + 1e-5, 1, 0))


def trace(f, field, reach=2.0):
    """The field seen by the camera: hit, normal, material and height at each supersample. The screen's up is the world's up
    drawn at full height (a unit tall stands a unit on screen), the floor's depth at half."""
    c, s = math.cos(ELEVATION), math.sin(ELEVATION)
    X, Y = f.X, f.Y * c  # an upright unit projects to cos 30; the painted roster is drawn at 1
    o = np.stack([X, -reach * c + Y * s, reach * s + Y * c])
    ray = np.array([0.0, c, -s])
    t = np.zeros_like(X)
    hit = np.zeros_like(X, bool)
    for _ in range(90):
        p = o + ray[:, None, None] * t
        d, _m = field(p)
        hit = d < 0.0012
        t = np.where(hit | (t > 2 * reach), t, t + d * 0.85)
    p = o + ray[:, None, None] * t
    _, material = field(p)
    e = 0.004
    n = np.stack([field(p + np.array(v)[:, None, None])[0] - field(p - np.array(v)[:, None, None])[0]
                  for v in ((e, 0, 0), (0, e, 0), (0, 0, e))])
    n /= np.sqrt((n * n).sum(0)) + 1e-9
    return hit, n, material, p, t


KEY = np.array([-0.55, -0.45, 0.75]) / np.linalg.norm([-0.55, -0.45, 0.75])
IRON = [hex_rgb(v) for v in ("#171B27", "#2C3347", "#4B566F", "#8593AE")]
DARK_IRON = [hex_rgb(v) for v in ("#10131D", "#222839", "#394259", "#76849F")]
BRASS = [hex_rgb(v) for v in ("#4A3316", "#8A6426", "#CFA047", "#FFE39A")]
FACE = [hex_rgb(v) for v in ("#4B566F", "#7C8AA6", "#AFBDD6", "#E4EDFA")]


def planes(tone, light):
    """A palette of four laid on in soft-edged planes."""
    out = mix(tone[0], tone[1], smoothstep(0.02, 0.14, light))
    out = mix(out, tone[2], smoothstep(0.42, 0.54, light))
    return mix(out, tone[3], smoothstep(0.86, 0.94, light))


def outline(f, cover, colour, texels):
    f.paint(colour, blur(grow(cover, texels), 0.35))


def creases(n, t, hit):
    """The drawn lines inside the silhouette: where the surface turns or steps back sharply."""
    turn = sum(np.abs(np.gradient(c)[0]) + np.abs(np.gradient(c)[1]) for c in n)
    step = np.abs(np.gradient(t)[0]) + np.abs(np.gradient(t)[1])
    return blur(np.clip(smoothstep(0.02, 0.06, step), 0, 1) * hit, 0.5), turn


def anvil():
    f = Frame(-0.63, -0.16, 0.5, 0.72, FINE)
    hit, n, material, p, t = trace(f, anvil_field)
    cover = hit.astype(np.float32)
    outline(f, cover, hex_rgb("#0B0D14"), 2.6)
    light = np.clip((n * KEY[:, None, None]).sum(0), 0, 1)
    light = light * (0.72 + 0.28 * smoothstep(0.0, 0.35, p[2]))  # darker toward the foot
    colour = planes(DARK_IRON, light)
    colour = np.where((material == 1)[..., None], planes(BRASS, light * 1.1), colour)
    colour = np.where((material == 2)[..., None], planes(FACE, light * 0.95 + 0.12 * smoothstep(0.3, -0.4, p[0])), colour)
    f.paint(colour, cover)
    step, _ = creases(n, t, hit)
    f.paint(IRON[0] * 0.6, step * 0.75)
    # The rim light: steel blue down the right-hand edges, inside the outline.
    inner = cover - np.minimum(cover, np.roll(cover, (0, -int(2.6 * skill.SS)), (0, 1)))
    f.paint(hex_rgb("#7FA7D9"), blur(inner, 0.5) * (material == 0) * 0.95)
    inner = cover - np.minimum(cover, np.roll(cover, (0, -int(1.3 * skill.SS)), (0, 1)))
    f.paint(hex_rgb("#CFE0F5"), blur(inner, 0.4) * (material == 0) * 0.9)
    return f


def mine(glow):
    """glow: none while it arms, else the vent's heat, 0 to 1."""
    f = Frame(-0.29, -0.175, 0.29, 0.265, FINE)
    hit, n, material, p, t = trace(f, mine_field)
    cover = hit.astype(np.float32)
    if glow is not None:
        # Its light on the floor round it: straw-amber, never a disc of its own.
        f.paint(MOLTEN.mid, smoothstep(0.29, 0.15, np.hypot(f.X, f.Y * 1.75)) * (0.3 + 0.4 * glow))
    outline(f, cover, hex_rgb("#120E0C"), 2.0)
    light = np.clip((n * KEY[:, None, None]).sum(0), 0, 1)
    colour = planes(IRON, light)
    colour = np.where((material == 1)[..., None], planes(BRASS, light), colour)
    f.paint(colour, cover)
    step, _ = creases(n, t, hit)
    f.paint(IRON[0] * 0.6, step * 0.6)
    inner = cover - np.minimum(cover, np.roll(cover, (0, -int(1.4 * skill.SS)), (0, 1)))
    f.paint(hex_rgb("#7C8AA6"), blur(inner, 0.4) * 0.8)
    vent = (hit & (material == 3)).astype(np.float32)
    if glow is None:
        f.paint(hex_rgb("#2A1D12"), vent)
        f.paint(hex_rgb("#735027"), skill.shrink(vent, 0.8))
    else:
        f.paint(MOLTEN.mid, np.clip(blur(vent, 4.0) * (0.8 + 0.8 * glow), 0, 0.85) * (1 - vent) * cover)
        f.paint(mix(MOLTEN.mid, MOLTEN.light, glow), vent)
        f.paint(mix(MOLTEN.light, MOLTEN.hot, glow), blur(skill.shrink(vent, 0.9), 0.4) * (0.35 + 0.65 * glow))
    return f


# ----------------------------------------------------------------------------------------------------------------------
# The sheet.

def pack(items, side):
    """(key, width, height) items, gutter included, onto one square sheet by maximal rectangles, each in the lowest free place;
    the order that fits is looked for from the tallest first, always in the same way."""
    items = sorted(items, key=lambda i: (-i[2], -i[1]))
    rng = np.random.default_rng(1)
    for attempt in range(4000):
        placed = place(items, side)
        if placed is not None:
            return placed
        keys = [-(i[2] * rng.uniform(0.6, 1.0)) if attempt % 2 else -(i[1] * i[2] * rng.uniform(0.6, 1.0)) for i in items]
        items = [i for _, i in sorted(zip(keys, items), key=lambda pair: pair[0])]
    raise SystemExit("the strips do not fit on one sheet")


def place(items, side):
    free = [(0, 0, side + GUTTER, side + GUTTER)]
    placed = {}
    for key, w, h in items:
        spots = [(fy + h, fx, fy) for fx, fy, fw, fh in free if w <= fw and h <= fh]
        if not spots:
            return None
        _, x, y = min(spots)
        placed[key] = (x, y)
        split = []
        for fx, fy, fw, fh in free:
            if x >= fx + fw or x + w <= fx or y >= fy + fh or y + h <= fy:
                split.append((fx, fy, fw, fh))
                continue
            if x > fx:
                split.append((fx, fy, x - fx, fh))
            if x + w < fx + fw:
                split.append((x + w, fy, fx + fw - x - w, fh))
            if y > fy:
                split.append((fx, fy, fw, y - fy))
            if y + h < fy + fh:
                split.append((fx, y + h, fw, fy + fh - y - h))
        split = sorted(set(split))
        free = [r for i, r in enumerate(split) if not any(
            i != j and r[0] >= o[0] and r[1] >= o[1] and r[0] + r[2] <= o[0] + o[2] and r[1] + r[3] <= o[1] + o[3]
            for j, o in enumerate(split))]
    return placed


def finish(f, half=False, open_ends=False):
    """The frame's texels with a clear border (a half ring's seam side and a bolt's two ends stay open)."""
    out = f.resolve()
    out[[0, -1], :] = 0
    if not open_ends:
        out[:, -1] = 0
        if not half:
            out[:, 0] = 0
    return skill.to_image(out)


def strip(name, frames, half=False, pivot=None):
    f = frames[0]
    seam = SEAM if half else 0
    h, w = f.h, f.w - seam
    if pivot is None:
        pivot = ((0.0 - f.x0) * f.tpu / f.w, (0.0 - f.y0) * f.tpu / f.h) if not half else (0.0, (0.0 - f.y0) * f.tpu / f.h)
    return SimpleNamespace(name=name, images=[finish(x, half) for x in frames], tpu=f.tpu, pivot=pivot, seam=seam, w=w, h=h)


def build():
    stars, flames = 4, 4
    return [
        strip("steelRing", [steel_ring()], half=True),
        strip("moltenRing", [molten_ring()], half=True),
        strip("emberRing", [ember_ring()], half=True),
        strip("cyanRing", [cyan_ring()], half=True),
        strip("ochreRing", [ochre_ring()], half=True),
        strip("haloRing", [halo_ring()]),
        strip("guardRing", [guard_ring()]),
        strip("overclockRing", [overclock_ring()]),
        strip("markRing", [mark_ring()]),
        strip("anvil", [anvil()]),
        strip("mine", [mine(None)] + [mine(g) for g in (0.0, 0.33, 0.67, 1.0)]),
        strip("daze", [daze_stars(i, stars) for i in range(stars)]),
        strip("kindle", [kindle_flame(i, flames) for i in range(flames)]),
        strip("lance", [lance_streak()]),
        strip("boltLong", [bolt(3.0, 12, 19, 5)]),
        strip("boltShort", [bolt(1.25, 7, 8, 2)]),
        strip("haloWake", [halo_wake()]),
        strip("volley", [volley_arrow()]),
    ]


def main():
    strips = build()
    items = [((s.name, i), img.shape[1] + GUTTER, img.shape[0] + GUTTER) for s in strips for i, img in enumerate(s.images)]
    placed = pack(items, SIDE)
    sheet = np.zeros((SIDE, SIDE, 4), np.uint8)
    for s in strips:
        s.cells = []
        for i, img in enumerate(s.images):
            x, y = placed[(s.name, i)]
            h, w = img.shape[:2]
            sheet[y:y + h, x:x + w] = img
            s.cells.append((x + s.seam, SIDE - y - h, w - s.seam, h))
    sheet = skill.bleed(sheet)
    png = os.path.join(skill.OUT_DIR, NAME + ".png")
    Image.fromarray(sheet, "RGBA").save(png, optimize=True)
    meta = png + ".meta"
    guid = skill.existing_guid(meta)
    skill.write(meta, skill.TEXTURE_META.format(guid=guid, sprite_id=skill.existing_sprite_id(meta), tpu=skill.number(TPU)))
    skill.write_fields(skill.ASSET_PATH, [(f"_{s.name}", f"  _{s.name}:\n" + skill.strip_yaml(s, guid, sheet, 4))
                                          for s in strips], after="_bleedDrop")
    used = sum(w * h for _, w, h in items) / SIDE ** 2
    print(f"{NAME}.png {SIDE}x{SIDE}, {used:.0%} used, ASTC 4x4 {skill.astc_bytes(SIDE, SIDE) / 1024:.0f} KiB")
    for s in strips:
        print(f"  {s.name:14} {len(s.cells)} x {s.cells[0][2]}x{s.cells[0][3]} at {s.tpu:g}")


if __name__ == "__main__":
    main()
