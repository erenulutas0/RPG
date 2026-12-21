"""docs/82: the boss band by hero and docs/56's bar, read from WholeClimbResearch's whole-climb CSVs.

usage: python Tools/BossBand/band.py <base>=<csv> <label>=<csv> [<label>=<csv> ...] [fill:<label>=<other label> ...]
           [--heroes=id,id]

The first file is the base; every other is read against it, climbs paired by hero, cohort and seed. A file read on some
heroes only (read_parts.py --heroes) is completed by fill:<label>=<other>: the heroes it lacks are the other label's runs,
which a lever that touches only the read heroes leaves line for line. It prints: completion; docs/56's bar with 90 % CIs
(10,000 resamples of seeds, the heroes of a seed together), the heroes together and each alone; the gate fights by hero,
cohort and floor; where the climbs end; the pit's deaths; what took the gate boss.
"""
import csv
import sys
from collections import defaultdict

import numpy as np

COHORTS = ['careful', 'standing', 'first-card', 'clumsy']
NAMES = {
    'hero_vanguard': 'Vanguard', 'hero_cinder_arcanist': 'Ilya', 'hero_riftblade': 'Nix',
    'hero_bastion': 'Orr', 'hero_voltwright': 'Tess', 'hero_beaconkeeper': 'Sable',
}
GATES = 5
RESAMPLES = 10000


def load(path):
    rows = {}
    with open(path, newline='', encoding='utf-8') as f:
        for r in csv.DictReader(f):
            rows[(r['hero'], r['cohort'], int(r['seed']))] = r
    return rows


def fl(r, key):
    v = r.get(key)
    return float(v) if v not in (None, '') else 0.0


def cleared(r, floor):
    reached = int(r['reached'])
    return reached > floor or (reached == floor and r['done'] == '1')


def fights(rows, hero, cohort, floor):
    out = []
    for (h, c, s), r in rows.items():
        if h == hero and c == cohort and cleared(r, floor):
            t = fl(r, f'boss{floor}_s')
            if t >= 0:
                out.append(t)
    return out


def p50(values):
    if not values:
        return float('nan')
    values = sorted(values)
    return values[min(len(values) - 1, int(0.5 * len(values)))]


def band(values):
    return sum(1 for v in values if 45 <= v <= 65) / len(values) if values else float('nan')


def paired(base, option, cohort, heroes, seeds, rng_seed=20261217):
    """Change in completion-rate points (option - base), 90 % CI: resamples of seeds, the heroes of a seed together."""
    # A seed whose climb is missing in either file for any hero asked (a climb that threw, WholeClimbResearch's report) is
    # dropped from both, the heroes of that seed together.
    diffs = []
    for s in seeds:
        d = 0
        whole = True
        for h in heroes:
            b = base.get((h, cohort, s))
            o = option.get((h, cohort, s))
            if b is None or o is None:
                whole = False
                break
            d += (o['done'] == '1') - (b['done'] == '1')
        if whole:
            diffs.append(d)
    if not diffs:
        return None
    diff = np.array(diffs, dtype=float)
    m = len(diff)
    n = len(heroes)
    point = diff.sum() / (m * n) * 100
    rng = np.random.default_rng(rng_seed)
    idx = rng.integers(0, m, size=(RESAMPLES, m))
    sums = diff[idx].sum(axis=1) / (m * n) * 100
    lo, hi = np.percentile(sums, [5, 95])
    sd400 = diff.std(ddof=1) * np.sqrt(400) if m > 1 else 0.0
    if m < len(seeds):
        print(f'<!-- {cohort}: {len(seeds) - m} seed(s) dropped (a climb missing) -->')
    return point, lo, hi, sd400


def verdict(point, lo):
    if lo > 0:
        return 'easing'
    return 'pass' if point >= -1.0 and lo >= -1.5 else 'FAIL'


def main(argv):
    files = []
    fill = {}
    heroes_word = None
    for a in argv:
        if a.startswith('--heroes='):
            heroes_word = a.split('=', 1)[1]
        elif a.startswith('fill:'):
            label, other = a[5:].split('=', 1)
            fill[label] = other
        else:
            label, path = a.split('=', 1)
            files.append((label, load(path)))
    data = dict(files)
    base_label = files[0][0]
    base = data[base_label]
    for label, other in fill.items():
        rows = data[label]
        heroes_in = {k[0] for k in rows}
        for k, r in data[other].items():
            if k[0] not in heroes_in:
                rows[k] = r
    heroes = sorted({k[0] for k in base}, key=lambda h: list(NAMES).index(h))
    if heroes_word:
        heroes = [h for h in heroes if h in heroes_word.split(',')]
    seeds = sorted({k[2] for k in base})
    print(f'# seeds {seeds[0]}-{seeds[-1]} ({len(seeds)}), heroes {", ".join(NAMES[h] for h in heroes)}; base `{base_label}`\n')

    # Completion by hero and cohort.
    print('## Completion (climbs of %d), by hero and cohort\n' % len(seeds))
    print('| Hero | ' + ' | '.join(f'{c}' for c in COHORTS) + ' |')
    print('|---|' + '|'.join('---' for _ in COHORTS) + '|')
    for h in heroes:
        cells = []
        for c in COHORTS:
            parts = []
            for label, rows in files:
                parts.append(str(sum(1 for s in seeds if rows.get((h, c, s), {}).get('done') == '1')))
            cells.append(' ; '.join(parts))
        print(f'| {NAMES[h]} | ' + ' | '.join(cells) + ' |')
    print('\n(the files in order: ' + ', '.join(l for l, _ in files) + ')\n')

    # docs/56's bar, cohorts pooled over the heroes asked.
    for label, rows in files[1:]:
        print(f'## `{label}` against `{base_label}`: docs/56 bar, the heroes together (points, 90 % CI, SD per 400 seeds)\n')
        print('| Cohort | Change | 90 % CI | SD/400 | Verdict |')
        print('|---|---|---|---|---|')
        for c in COHORTS:
            r = paired(base, rows, c, heroes, seeds)
            if r is None:
                print(f'| {c} | - | - | - | missing |')
                continue
            point, lo, hi, sd = r
            # docs/56 gates careful, first-card and clumsy; the standing cohort is reported.
            v = verdict(point, lo) if c != 'standing' else ('easing' if lo > 0 else 'reported')
            print(f'| {c} | {point:+.2f} | {lo:+.2f} to {hi:+.2f} | {sd:.1f} | {v} |')
        print()
        print('By hero (the hero alone, points, 90 % CI):\n')
        print('| Hero | ' + ' | '.join(COHORTS) + ' |')
        print('|---|' + '|'.join('---' for _ in COHORTS) + '|')
        for h in heroes:
            cells = []
            for c in COHORTS:
                r = paired(base, rows, c, [h], seeds)
                cells.append('-' if r is None else f'{r[0]:+.1f} ({r[1]:+.1f} to {r[2]:+.1f})')
            print(f'| {NAMES[h]} | ' + ' | '.join(cells) + ' |')
        print()

    # Fight lengths, careful first.
    for c in COHORTS:
        print(f'## Gate fights, {c}: P50 s (share in 45-65 s), floors 1-5\n')
        print('| Hero | ' + ' | '.join(f'floor {f}' for f in range(1, GATES + 1)) + ' |')
        print('|---|' + '|'.join('---' for _ in range(GATES)) + '|')
        for h in heroes:
            cells = []
            for f in range(1, GATES + 1):
                parts = []
                for label, rows in files:
                    v = fights(rows, h, c, f)
                    parts.append(f'{p50(v):.1f} ({band(v) * 100:.0f} %)')
                cells.append(' ; '.join(parts))
            print(f'| {NAMES[h]} | ' + ' | '.join(cells) + ' |')
        print()

    # Where the climbs end: the frame of floors 4-5 is read apart from floors 1-3's.
    print('## Deaths by floor (of all climbs; in a gate fight)\n')
    print('| File | Cohort | floors 1-3 | floors 4-5 | floor 6 |')
    print('|---|---|---|---|---|')
    for label, rows in files:
        for c in COHORTS:
            ends = [[0, 0], [0, 0], [0, 0]]
            for h in heroes:
                for s in seeds:
                    r = rows.get((h, c, s))
                    if r is None or int(r['died_on']) == 0:
                        continue
                    f = int(r['died_on'])
                    end = ends[0 if f <= 3 else 1 if f <= 5 else 2]
                    end[0] += 1
                    end[1] += r['phase'] == 'boss'
            print(f'| {label} | {c} | ' + ' | '.join(f'{a} ({b})' for a, b in ends) + ' |')
    print()

    # The pit's deaths, by floor and phase, each file.
    print('## The pit\'s deaths (of all climbs): in the gate fight / elsewhere, by floor, each cohort pooled over the heroes\n')
    print('| File | Cohort | ' + ' | '.join(f'floor {f}' for f in range(1, 4)) + ' | all | of which in a gate fight |')
    print('|---|---|' + '|'.join('---' for _ in range(3)) + '|---|---|')
    for label, rows in files:
        for c in COHORTS:
            per = defaultdict(lambda: [0, 0])
            total = boss = 0
            for h in heroes:
                for s in seeds:
                    r = rows.get((h, c, s))
                    if r is None or r['killer'] != 'pit':
                        continue
                    f = int(r['died_on'])
                    inboss = r['phase'] == 'boss'
                    per[f][0 if inboss else 1] += 1
                    total += 1
                    boss += inboss
            cells = [f'{per[f][0]} / {per[f][1]}' for f in range(1, 4)]
            print(f'| {label} | {c} | ' + ' | '.join(cells) + f' | {total} | {boss} |')
    print()
    print('## Deaths in the gate fights by hero (all cohorts; pit / all killers), floors 1-5 together\n')
    print('| Hero | ' + ' | '.join(l for l, _ in files) + ' |')
    print('|---|' + '|'.join('---' for _ in files) + '|')
    for h in heroes:
        cells = []
        for label, rows in files:
            pit = allk = 0
            for c in COHORTS:
                for s in seeds:
                    r = rows.get((h, c, s))
                    if r is None or r['phase'] != 'boss':
                        continue
                    allk += 1
                    pit += r['killer'] == 'pit'
            cells.append(f'{pit} / {allk}')
        print(f'| {NAMES[h]} | ' + ' | '.join(cells) + ' |')
    print()

    # What takes the gate boss, careful, each file: shares of its health.
    for label, rows in files:
        if 'boss1_hp' not in next(iter(rows.values())):
            continue
        print(f'## `{label}`: what took the gate boss, careful, felled fights (share of its health: signature / every weapon / skill 1 / skills 2-3 / burn / pit)\n')
        print('| Hero | ' + ' | '.join(f'floor {f}' for f in range(1, GATES + 1)) + ' |')
        print('|---|' + '|'.join('---' for _ in range(GATES)) + '|')
        for h in heroes:
            cells = []
            for f in range(1, GATES + 1):
                acc = np.zeros(6)
                hp = 0.0
                for s in seeds:
                    r = rows.get((h, 'careful', s))
                    if r is None or not cleared(r, f) or fl(r, f'boss{f}_hp') <= 0:
                        continue
                    hp += fl(r, f'boss{f}_hp')
                    acc += [fl(r, f'boss{f}_{k}') for k in ('sig', 'weapons', 'skill1', 'skills', 'burn', 'pit')]
                cells.append('-' if hp == 0 else ' / '.join(f'{x / hp * 100:.0f}' for x in acc))
            print(f'| {NAMES[h]} | ' + ' | '.join(cells) + ' |')
        print()


if __name__ == '__main__':
    main(sys.argv[1:])
