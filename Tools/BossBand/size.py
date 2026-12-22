"""docs/82: size each docs/69 hero's gate-boss share from today's and g3h's whole-climb reads (careful, felled fights).

usage: python Tools/BossBand/size.py <today.csv> <g3h.csv> [--target 48] [--ratios r1,r2,r3,r4,r5]

The CSVs are read_parts.py's (WholeClimbResearch's columns). --ratios: g3h's health share over today's on floors 1-5; the
default is docs/70's g3h with the first, unfitted frame for floors 4 and 5 (docs/82 section 1).

The model (written before the candidates' reads): a gate fight is an overhead T0 (the walk out, the reveal, the steps
away from the marks - seconds that take no health) plus the health over the rate everything takes it at. g3h raises each
boss's health by a known ratio r, so the six heroes' careful P50s on a floor give T0 = (r * T_today - T_g3h) / (r - 1). A
share s on a part phi of what takes the boss's health (the hero's own: its signature, or its signature and its skills) slows
that rate to 1 - phi (1 - s), so the fight becomes T(s) = T0 + (T_g3h - T0) / (1 - phi (1 - s)). Each hero's s is the one
that brings its shortest careful floor (P50) to the target, the rest of its floors read beside it; 1 where it is there.
"""
import argparse
import csv
from collections import defaultdict

HEROES = ['hero_vanguard', 'hero_cinder_arcanist', 'hero_riftblade', 'hero_bastion', 'hero_voltwright', 'hero_beaconkeeper']
NEW = HEROES[3:]
NAMES = dict(zip(HEROES, ['Vanguard', 'Ilya', 'Nix', 'Orr', 'Tess', 'Sable']))
FLOORS = range(1, 6)
# docs/70 section 7's shares over the shipped ones, then docs/71's frame as docs/82 section 1 took it over.
FIRST_FRAME = f'{15 / 10},{13.5 / 11},{7.2 / 4.7},{5.3 / 3.5},{5.3 / 3.4}'


def load(path):
    rows = defaultdict(list)
    with open(path, newline='', encoding='utf-8') as f:
        for r in csv.DictReader(f):
            if r['cohort'] == 'careful':
                rows[r['hero']].append(r)
    return rows


def felled(rows, floor):
    out = []
    for r in rows:
        reached = int(r['reached'])
        if (reached > floor or (reached == floor and r['done'] == '1')) and float(r[f'boss{floor}_s']) >= 0:
            out.append(r)
    return out


def p50(rows, floor):
    v = sorted(float(r[f'boss{floor}_s']) for r in felled(rows, floor))
    return v[min(len(v) - 1, int(0.5 * len(v)))]


def part(rows, floor, columns):
    """The part of the boss's health the columns took, over every felled fight."""
    fights = felled(rows, floor)
    return sum(float(r[f'boss{floor}_{c}']) for r in fights for c in columns) / sum(float(r[f'boss{floor}_hp']) for r in fights)


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument('today')
    p.add_argument('g3h')
    p.add_argument('--target', type=float, default=48.0)
    p.add_argument('--ratios', default=FIRST_FRAME)
    args = p.parse_args()
    today, g3h = load(args.today), load(args.g3h)
    ratios = [float(r) for r in args.ratios.split(',')]
    t0 = []
    print('| Floor | Health over today\'s | Careful P50 today -> g3h, the mean of the six heroes | T0 s |')
    print('|---|---|---|---|')
    for f in FLOORS:
        r = ratios[f - 1]
        before = sum(p50(today[h], f) for h in HEROES) / len(HEROES)
        after = sum(p50(g3h[h], f) for h in HEROES) / len(HEROES)
        t0.append((r * before - after) / (r - 1))
        print(f'| {f} | x{r:.3f} | {before:.1f} -> {after:.1f} | {t0[-1]:.1f} |')
    print()
    for kind, columns in (('sig', ['sig']), ('own', ['sig', 'skill1', 'skills'])):
        print(f'## {kind}: the share bringing the shortest careful floor to {args.target:g} s\n')
        print('| Hero | phi by floor | g3h P50 by floor | share | predicted P50 by floor |')
        print('|---|---|---|---|---|')
        for h in NEW:
            phi = [part(g3h[h], f, columns) for f in FLOORS]
            fight = [p50(g3h[h], f) for f in FLOORS]

            def predict(s):
                return [t + (g - t) / (1 - x * (1 - s)) for t, g, x in zip(t0, fight, phi)]
            low, high = 0.05, 1.0
            if min(predict(1.0)) >= args.target:
                low = 1.0
            else:
                for _ in range(60):
                    middle = (low + high) / 2
                    if min(predict(middle)) >= args.target:
                        low = middle
                    else:
                        high = middle
            print(f'| {NAMES[h]} | ' + ' / '.join(f'{x * 100:.0f} %' for x in phi) + ' | ' + ' / '.join(f'{t:.1f}' for t in fight) +
                  f' | {low:.3f} | ' + ' / '.join(f'{t:.1f}' for t in predict(low)) + ' |')
        print()


if __name__ == '__main__':
    main()
