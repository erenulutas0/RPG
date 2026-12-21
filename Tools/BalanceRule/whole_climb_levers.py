"""docs/77 section 4: the whole climb's levers against today on the same seeds, and the weapons by what was offered.

usage: python Tools/BalanceRule/whole_climb_levers.py <today> <lever> [more levers] [--last N]
       python Tools/BalanceRule/whole_climb_levers.py --offers <today> [--last N]
Each argument is a folder searched for whole-climb.csv files (WholeClimbResearch's, in any parts). A pair is read on the climbs both
hold (hero, cohort, seed), so a read that stopped early is compared on what it reached and says how many seeds that is. The change in
completion is in points with docs/56's 90 % CI: 10,000 resamples of the seeds, every hero of a seed together, a fixed generator seed.
"""
import argparse
import csv
import glob
import os
import random
from collections import defaultdict

COHORTS = ['careful', 'standing', 'first-card', 'clumsy']
NAMES = {'hero_vanguard': 'Vanguard', 'hero_cinder_arcanist': 'Ilya', 'hero_riftblade': 'Nix', 'hero_bastion': 'Orr',
         'hero_voltwright': 'Tess', 'hero_beaconkeeper': 'Sable'}
WEAPONS = ['gravity_anvil', 'searing_lance', 'ember_mines']


def load(root, last):
    climbs = {}
    for path in sorted(glob.glob(os.path.join(root, '**', 'whole-climb.csv'), recursive=True)):
        with open(path, newline='', encoding='utf-8') as f:
            for r in csv.DictReader(f):
                if int(r['seed']) <= last:
                    climbs[r['hero'], r['cohort'], int(r['seed'])] = r
    return climbs


def interval(sums, draws=10000):
    """sums: (numerator, denominator) a seed; the 90 % CI of the ratio over resampled seeds."""
    rng, n, means = random.Random(56), len(sums), []
    for _ in range(draws):
        top = bottom = 0
        for a, b in rng.choices(sums, k=n):
            top += a
            bottom += b
        means.append(top / bottom if bottom else 0)
    means.sort()
    return means[int(draws * .05)], means[int(draws * .95) - 1]


def change(today, lever, keys):
    seeds = defaultdict(lambda: [0, 0])
    for k in keys:
        seeds[k[2]][0] += int(lever[k]['done']) - int(today[k]['done'])
        seeds[k[2]][1] += 1
    sums = [tuple(v) for v in seeds.values()]
    low, high = interval(sums)
    return 100 * sum(a for a, _ in sums) / sum(b for _, b in sums), 100 * low, 100 * high


def rate(climbs, keys, of):
    return 100 * sum(1 for k in keys if of(climbs[k])) / len(keys)


def pair(today, name, lever):
    keys = [k for k in lever if k in today]
    print(f'\n#### {name}\n')
    print('| Cohort | Hero | Seeds | Completion today -> lever | Change (90 % CI), points | Floor-1 deaths | of them to the pit |')
    print('|---|---|---|---|---|---|---|')
    for cohort in COHORTS:
        mine = [k for k in keys if k[1] == cohort]
        heroes = [h for h in NAMES if any(k[0] == h for k in mine)]
        for hero in heroes + (['all'] if len(heroes) > 1 else []):
            some = [k for k in mine if hero in ('all', k[0])]
            point, low, high = change(today, lever, some)
            died = lambda r: r['died_on'] == '1'
            pit = lambda r: died(r) and r['killer'] == 'pit'
            cells = [f"{rate(today, some, of):.1f} -> {rate(lever, some, of):.1f} %" for of in (lambda r: r['done'] == '1', died, pit)]
            print(f"| {cohort} | {NAMES.get(hero, '**all**')} | {len({k[2] for k in some})} | {cells[0]} | {point:+.2f} ({low:+.2f} to {high:+.2f}) | {cells[1]} | {cells[2]} |")
    fall = [k for k in keys]
    count = lambda climbs, floor: sum(climbs[k]['killer'] == 'pit' and climbs[k]['died_on'] == floor for k in fall)
    print(f"\nPit deaths by floor, {len(fall):,} climbs each: " + '; '.join(f'floor {f} {count(today, f)} -> {count(lever, f)}' for f in '123'))
    if all('pit1_hits' in climbs[k] for climbs in (today, lever) for k in fall[:1] + fall[-1:]):
        print('Floor 1, a climb: ' + '; '.join(
            f"{label} {sum(float(today[k][c]) for k in fall if c in today[k]) / len(fall):.2f} -> {sum(float(lever[k][c]) for k in fall) / len(fall):.2f}"
            for label, c in (('spills', 'pit1_spills'), ('spills on the hero', 'pit1_hits'), ('health taken', 'pit1_taken'))))


def met(text, weapon):
    """Before floor 2's gate hall: "weapon_x 1", "1g" (floor 1's gate hall and after it) or "2"."""
    return any(e.strip() in (f'weapon_{weapon} 1', f'weapon_{weapon} 1g', f'weapon_{weapon} 2') for e in text.split(','))


def offers(today):
    print('\n| Weapon | Cohort | Offered and taken | Completion | Offered, passed over | Completion | Gap (90 % CI) | Same, of those that reached floor 3 | Not offered |')
    print('|---|---|---|---|---|---|---|---|---|')
    for weapon in WEAPONS:
        for cohort in COHORTS:
            mine = {k: r for k, r in today.items() if k[1] == cohort}
            if not mine:
                continue
            groups = {'taken': [], 'passed': [], 'not': []}
            for k, r in mine.items():
                groups['taken' if met(r['weapons_taken'], weapon) else 'passed' if met(r['weapons_offered'], weapon) else 'not'].append(k)
            print(f"| {weapon} | {cohort} | {len(groups['taken'])} | {share(mine, groups['taken'])} | {len(groups['passed'])} | {share(mine, groups['passed'])} | "
                  f"{gap(mine, groups['taken'], groups['passed'])} | {gap(mine, *[[k for k in groups[g] if int(mine[k]['reached']) >= 3] for g in ('taken', 'passed')])} | "
                  f"{len(groups['not'])}, {share(mine, groups['not'])} |")


def share(climbs, keys):
    return f"{rate(climbs, keys, lambda r: r['done'] == '1'):.1f} %" if keys else '-'


def gap(climbs, a, b, draws=4000):
    if len(a) < 20 or len(b) < 20:
        return 'too few'
    seeds = defaultdict(lambda: [0, 0, 0, 0])
    for keys, at in ((a, 0), (b, 2)):
        for k in keys:
            seeds[k[2]][at] += int(climbs[k]['done'])
            seeds[k[2]][at + 1] += 1
    rows, rng, gaps = list(seeds.values()), random.Random(56), []
    diff = lambda s: 100 * (s[0] / s[1] - s[2] / s[3])
    for _ in range(draws):
        s = [sum(c) for c in zip(*rng.choices(rows, k=len(rows)))]
        if s[1] and s[3]:
            gaps.append(diff(s))
    gaps.sort()
    return f"{diff([sum(c) for c in zip(*rows)]):+.1f} ({gaps[int(len(gaps) * .05)]:+.1f} to {gaps[int(len(gaps) * .95) - 1]:+.1f})"


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument('today')
    p.add_argument('levers', nargs='*')
    p.add_argument('--offers', action='store_true')
    p.add_argument('--last', type=int, default=2000)
    args = p.parse_args()
    today = load(args.today, args.last)
    if args.offers:
        offers(today)
    for lever in args.levers:
        pair(today, os.path.basename(os.path.normpath(lever)), load(lever, args.last))


main()
