"""Templates of the two new maps beside today's court, at one scale (docs/research/2026-12-06_yeni_haritalar_arastirma_TR.md
section 7). Floor units, north up, as the camera sees the floor; the court is drawn from FoundryMap's own constants
(design u/v rotated 45 degrees onto the floor). A phone's view (9 x 28 floor units) is drawn on each map.

    python Tools/OpenMap/draw_new_map_templates.py docs/research/images/2026-12-06_yeni_haritalar_sablon.png
"""
import math
import sys

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.patches import Circle, Polygon, Rectangle, FancyBboxPatch
from matplotlib.lines import Line2D

AX = 0.70710678
FLOOR = "#4a4655"
FLOOR2 = "#5b5767"
WALL = "#17151d"
VOID = "#0d0c12"
EDGE = "#b08a4a"
LAVA = "#e0662b"
INK = "#f2eee6"
SAFE = "#3b3f9e"
ASH = "#d9d3c9"
BRASS = "#b98545"
PHONE = "#58c7ff"
HALL = "#8fd18a"
ENEMY = "#ff6b6b"


def to_floor(u, v):
    return ((u - v) * AX, (u + v) * AX)


def rect_uv(u0, v0, u1, v1):
    return [to_floor(u0, v0), to_floor(u1, v0), to_floor(u1, v1), to_floor(u0, v1)]


def label(ax, x, y, text, size=8, color=INK, weight="bold", ha="center"):
    ax.text(x, y, text, color=color, fontsize=size, ha=ha, va="center", weight=weight,
            bbox=dict(boxstyle="round,pad=0.2", fc="#000000aa", ec="none"))


def phone(ax, cx, cy, text="telefon ekranı"):
    ax.add_patch(Rectangle((cx - 4.5, cy - 14), 9, 28, fill=False, ec=PHONE, lw=1.6, ls="--", zorder=20))
    ax.text(cx, cy + 14.8, text, color=PHONE, fontsize=7, ha="center", va="bottom", weight="bold", zorder=21)


def hero(ax, x, y):
    ax.add_patch(Circle((x, y), 0.8, fc="#4f8cff", ec="white", lw=1, zorder=15))


def enemy_gap(ax, x, y, angle):
    dx, dy = math.cos(angle) * 1.6, math.sin(angle) * 1.6
    ax.annotate("", xy=(x - dx * 0.2, y - dy * 0.2), xytext=(x + dx, y + dy),
                arrowprops=dict(arrowstyle="-|>", color=ENEMY, lw=1.6), zorder=12)


def court(ax):
    west, south, north, east = -32, -18, 18, 14
    pit = (-16, 2, -4, 14)
    landing_start, landing_end = 24, 28
    # Main floor (corners cut as FoundryMap clips them, approximated), the causeway and the gate's landing.
    c, cn = 6, 4
    main = [(west + c, south), (east - c, south), (east, south + c), (east, north - cn), (east - cn, north),
            (west + cn, north), (west, north - cn), (west, south + c)]
    ax.add_patch(Polygon([to_floor(u, v) for u, v in main], closed=True, fc=FLOOR, ec=EDGE, lw=1.4))
    ax.add_patch(Polygon(rect_uv(east, 0, landing_start, 10), closed=True, fc=FLOOR, ec=EDGE, lw=1.2))
    ax.add_patch(Polygon(rect_uv(landing_start, -2, landing_end, 12), closed=True, fc=FLOOR2, ec=EDGE, lw=1.2))
    # The bridge: |u - v| <= 5, u + v from -66 to -22 (its floor end inside the court).
    b = 5
    bridge = [((s + d) / 2, (s - d) / 2) for s, d in ((-66, -b), (-66, b), (-36, b), (-36, -b))]
    ax.add_patch(Polygon([to_floor(u, v) for u, v in bridge], closed=True, fc=FLOOR2, ec=EDGE, lw=1.2))
    ax.add_patch(Polygon(rect_uv(*pit), closed=True, fc=LAVA, ec="#ffb36b", lw=1.4))
    px, py = to_floor((pit[0] + pit[2]) / 2, (pit[1] + pit[3]) / 2)
    label(ax, px, py, "LAV\nÇUKURU", 8)
    # Work islands (equipment) and braziers.
    shift = (west + 30) * 0.5
    for u0, v0, u1, v1 in ((-26 + shift, -4, -22 + shift, -1.8), (-21.8 + shift, 11.8, -18.6 + shift, 14.0)):
        ax.add_patch(Polygon(rect_uv(u0, v0, u1, v1), closed=True, fc=WALL, ec=EDGE, lw=1))
    # Hall sites, altars, the gate.
    for i, (u, v) in enumerate(((-25, 7), (-10, -1.5), (8, -8), (4, 12))):
        x, y = to_floor(u, v)
        ax.add_patch(Circle((x, y), 2.6, fc="none", ec=HALL, lw=1.6, ls="--"))
        label(ax, x, y, f"salon {i + 1}", 7, HALL)
    for u, v in ((-7.5, -15.2), (1.5, 15.4)):
        x, y = to_floor(u, v)
        ax.add_patch(Circle((x, y), 1.0, fc="#ffd166", ec="white", lw=0.8))
    gx, gy = to_floor(landing_end, 5)
    label(ax, gx, gy + 3, "KAPI\n(boss)", 8)
    bx, by = to_floor(-27, -27)
    label(ax, bx, by, "giriş\nköprüsü", 7)
    hero(ax, 4, -12)
    phone(ax, 3, -13)
    ax.set_title("BUGÜN: Dökümhane avlusu\n(üç kat da bu planı kullanıyor)", color=INK, fontsize=11, weight="bold")


def octagon(cx, cy, r):
    return [(cx + r * math.cos(math.radians(22.5 + 45 * i)), cy + r * math.sin(math.radians(22.5 + 45 * i)))
            for i in range(8)]


def choir(ax):
    R = 23.0
    # Chapels first, so the hall's wall draws over their mouths.
    for ang, name in ((180, "şapel\n(salon)"), (0, "şapel\n(salon)"), (135, "şapel\n(salon)"), (45, "şapel\n(salon)")):
        a = math.radians(ang)
        cx, cy = math.cos(a) * (R + 3.2), math.sin(a) * (R + 3.2)
        w, h = 9, 7
        t = Rectangle((cx - w / 2, cy - h / 2), w, h, angle=0, fc=FLOOR2, ec=EDGE, lw=1.2)
        ax.add_patch(t)
        t.set_transform(matplotlib.transforms.Affine2D().rotate_deg_around(cx, cy, ang - 90) + ax.transData)
        label(ax, cx, cy, name, 7, HALL)
    ax.add_patch(Polygon(octagon(0, 0, R), closed=True, fc=FLOOR, ec=EDGE, lw=1.6))
    # The bell's wave as rings, the pit and the bell.
    for r in (9, 14, 19):
        ax.add_patch(Circle((0, 0), r, fill=False, ec="#c9a6ff", lw=1.0, ls=(0, (4, 3)), alpha=0.8))
    ax.add_patch(Circle((0, 0), 5.5, fc="#09080c", ec=EDGE, lw=1.4))
    ax.add_patch(Circle((0, 0), 3.6, fc=BRASS, ec="#e6c27a", lw=1.4))
    label(ax, 0, 0, "ÇAN", 9)
    label(ax, -1.5, -8.4, "dalga 12 sn'de bir\nmerkezden yayılır", 7, "#d9c2ff", "normal")
    # Eight pillars at radius 12.5, a safe shadow band behind each (away from the bell).
    for i in range(8):
        a = math.radians(22.5 + 45 * i)
        px, py = math.cos(a) * 12.5, math.sin(a) * 12.5
        sx, sy = math.cos(a) * 16.2, math.sin(a) * 16.2
        shadow = Rectangle((sx - 1.3, sy - 2.2), 2.6, 4.4, fc=SAFE, ec="#8f95ff", lw=0.8, alpha=0.9)
        ax.add_patch(shadow)
        shadow.set_transform(matplotlib.transforms.Affine2D().rotate_deg_around(sx, sy, math.degrees(a) - 90)
                             + ax.transData)
        pillar = Rectangle((px - 1.3, py - 1.3), 2.6, 2.6, fc="#e8e0cf", ec="#5a5446", lw=1.0)
        ax.add_patch(pillar)
        pillar.set_transform(matplotlib.transforms.Affine2D().rotate_deg_around(px, py, math.degrees(a))
                             + ax.transData)
    # Entrance bridge and forge (south), the gate (north).
    ax.add_patch(Rectangle((-3, -R - 10), 6, 10.5, fc=FLOOR2, ec=EDGE, lw=1.2))
    label(ax, 0, -R - 6, "giriş\nköprüsü", 7)
    ax.add_patch(Rectangle((-16, -16), 5, 4, fc="#6b4a2e", ec=EDGE, lw=1))
    label(ax, -13.5, -14, "Forge", 7)
    ax.add_patch(Rectangle((-5, R - 1.5), 10, 4.5, fc=FLOOR2, ec=EDGE, lw=1.2))
    label(ax, 0, R + 1, "KAPI (boss)", 8)
    for ang in (-60, -120, 100, 80):
        a = math.radians(ang)
        enemy_gap(ax, math.cos(a) * (R - 0.5), math.sin(a) * (R - 0.5), a)
    hero(ax, 9, -14)
    phone(ax, 10, -4)
    ax.set_title("YENİ 1: Çarklar Korosu\nsekizgen salon, ortada çan, 8 sütun", color=INK, fontsize=11, weight="bold")


def observatory(ax):
    W = 44
    s0, s1, s2, s3 = -20, -9, 8, 20  # terrace edges, south to north
    ax.add_patch(Rectangle((-W / 2, s0), W, s1 - s0, fc="#3a3846", ec=EDGE, lw=1.4))
    ax.add_patch(Rectangle((-W / 2, s1), W, s2 - s1, fc=FLOOR, ec=EDGE, lw=1.4))
    ax.add_patch(Rectangle((-W / 2, s2), W, s3 - s2, fc=FLOOR2, ec=EDGE, lw=1.4))
    # The ash in the lowest terrace, its next line dashed on the middle one.
    ax.add_patch(Rectangle((-W / 2, s0), W, (s1 - s0) * 0.62, fc=ASH, ec="none", alpha=0.9))
    label(ax, 10, s0 + 3.4, "KÜL (alt teras)", 8, "#222222", "bold")
    ax.add_line(Line2D([-W / 2 + 1, W / 2 - 1], [s1 + 3, s1 + 3], color=ASH, lw=1.6, ls=(0, (5, 3))))
    label(ax, 12, s1 + 4.6, "külün bir sonraki seviyesi", 7, ASH, "normal")
    # Three wide stairways across each step.
    for edge in (s1, s2):
        for x in (-15, 0, 15):
            ax.add_patch(Rectangle((x - 2.8, edge - 1.6), 5.6, 3.2, fc="#7a7585", ec=EDGE, lw=0.8))
            for k in range(4):
                ax.add_line(Line2D([x - 2.8, x + 2.8], [edge - 1.6 + 0.8 * k] * 2, color="#3a3846", lw=0.7))
    # Brass instruments as obstacles, the dome on the north terrace.
    for x, y, r in ((-14, -2, 1.7), (12, 2, 1.7), (-17, 13, 1.5), (16, 15, 1.5)):
        ax.add_patch(Circle((x, y), r, fc=BRASS, ec="#e6c27a", lw=1))
    ax.add_patch(Circle((0, 15.5), 5.2, fc="#1d1f3d", ec="#e6c27a", lw=1.6))
    ax.add_patch(Circle((0, 15.5), 1.8, fc="#ffe8a3", ec="white", lw=1))
    label(ax, 0, 9.7, "KUBBE (boss)", 8)
    # Entrance bridge and forge.
    ax.add_patch(Rectangle((-3, s0 - 9), 6, 9.5, fc=FLOOR2, ec=EDGE, lw=1.2))
    label(ax, 0, s0 - 5, "giriş\nköprüsü", 7)
    ax.add_patch(Rectangle((-21, -6.5), 5, 4, fc="#6b4a2e", ec=EDGE, lw=1))
    label(ax, -18.5, -4.5, "Forge", 7)
    for x, y in ((-16, 4), (8, -3), (-6, 13.5)):
        ax.add_patch(Circle((x, y), 2.6, fc="none", ec=HALL, lw=1.6, ls="--"))
        label(ax, x, y, "salon", 7, HALL)
    for x, y, a in ((-W / 2 + 0.3, 0, 0), (W / 2 - 0.3, -4, math.pi), (-W / 2 + 0.3, 14, 0), (W / 2 - 0.3, 12, math.pi)):
        enemy_gap(ax, x, y, a + math.pi)
    hero(ax, -5, -7)
    phone(ax, -6, -3)
    ax.set_title("YENİ 2: Kül Gözlemevi\ntam genişlikte üç teras, kül alttan basar", color=INK, fontsize=11,
                 weight="bold")


def main(path):
    fig, axes = plt.subplots(1, 3, figsize=(21, 9.2), facecolor=VOID)
    for ax, draw in zip(axes, (court, choir, observatory)):
        ax.set_facecolor(VOID)
        draw(ax)
        ax.set_aspect("equal")
        ax.set_xlim(-38, 38)
        ax.set_ylim(-40, 32)
        ax.set_xticks(range(-35, 36, 5))
        ax.set_yticks(range(-35, 31, 5))
        ax.tick_params(colors="#55525e", labelsize=6)
        ax.grid(color="#24222b", lw=0.5)
        for spine in ax.spines.values():
            spine.set_color("#2b2933")
    fig.suptitle("Yeni haritalar: avlu ile aynı ölçek (1 kare = 5 birim). Mavi kesik kutu = telefonda bir ekran.",
                 color=INK, fontsize=13, weight="bold", y=0.99)
    legend = [
        ("salon bölgesi", HALL), ("güvenli gölge (sütun arkası)", SAFE), ("düşman girişi", ENEMY),
        ("kahraman", "#4f8cff"), ("sunak", "#ffd166"), ("tehlike: lav / çan dalgası / kül", "#c9a6ff"),
    ]
    handles = [Line2D([0], [0], marker="o", color="none", markerfacecolor=c, markersize=10, label=t) for t, c in legend]
    leg = fig.legend(handles=handles, loc="lower center", ncol=6, frameon=False, fontsize=10)
    for t in leg.get_texts():
        t.set_color(INK)
    fig.tight_layout(rect=(0, 0.05, 1, 0.95))
    fig.savefig(path, dpi=110, facecolor=VOID)


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else "new_map_templates.png")
