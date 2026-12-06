"""The balance rule's read (docs/56): a paired, seed-level bootstrap of four-floor completion changes.

usage: python Tools/BalanceRule/paired_bootstrap.py <folder> [first-seed last-seed]
<folder> holds GloamEnemiesResearch, HeroSkillsDescentResearch, DifficultyTiersResearch, WeaponRosterResearch,
MyrrRoundResearch, ProgressionResearch (progression.csv, docs/67's lever against today's game) or SkillsCampaignResearch
outputs (gloam-enemies.csv, hero-skills-rule.csv for docs/57's skills,
difficulty-tiers.csv, weapon-roster.csv for docs/63's weapon roster (and the floor fixes of 2026-12-04 and the fairness
bundle of 2026-12-05, each read against the game before it), myrr-round.csv for docs/64's Rootmother Myrr,
skills-campaign.csv for docs/57 section 15's campaigns, each run read against its shadow), one run each in a subfolder
(FOUNDRY_OUT=<folder>/<name>),
every one with `shipped` or paired against a `shipped` run of the same seeds elsewhere in <folder> (since docs/63
section 15 weapon-roster.csv's `shipped` is the roster and `legacy` the open catalogue before it; since section 18.6 the
roster with C4 and C5a, and `roster-pre-c4` the roster before them). Typical hands only. A
difficulty tier (docs/54 section 21) is its matched geared cohort on the tier against the same cohort ungeared on Forged;
every tier option found (a candidate "tempered@1.10/1.08" included) gets its row. For each
comparison below and each cohort it prints, over the seeds asked (1-800 by default): the change in completions (two
heroes a seed), in completion-rate points, the bootstrap 90 % CI (10,000 resamples of seeds, both heroes of a seed
together, a fixed generator seed so the table repeats), the SD of the paired change per 400 seeds, and the change on
each half of the seeds. A comparison with flip reports shipped minus the option: the shipped creature against what it
replaced. A comparison with a base other than `shipped` reads the option against that base's runs of the same seeds
(the Glass Regent's round of 2026-11-17 reads its candidates against `f2-warden`, the Forge Warden back at floor 2's
gate; docs/63 section 18 reads a weapon-roster option built on `c4`, "c4~f2=11:blow:weapon", against `c4`, and one built
on `roster-pre-c4` against `roster-pre-c4`). A comparison whose option or base was not run on every seed asked is skipped.
"""
import csv
import glob
import os
import random
import sys
from collections import defaultdict

root = sys.argv[1] if len(sys.argv) > 1 else os.path.dirname(os.path.abspath(__file__))
runs = {}
tier_options = set()
myrr_options = set()
# docs/63 phase 2 (2026-11-23): every option weapon-roster.csv holds gets its row, the candidates' explored numbers
# ("p2-c2~saw=5/0.2/2.5") included.
roster_options = set()
# docs/67 (2026-12-06, ProgressionResearch): every option progression.csv holds but `shipped` - `lever` and its variants
# ("lever~hstep=1.06") - gets its row against `shipped`; its new pilots (farmer, no-pickup, slow) sit in the cohort column
# and are read by no row (COHORTS).
progression_options = set()
for name in ('gloam-enemies.csv', 'hero-skills-rule.csv', 'difficulty-tiers.csv', 'weapon-roster.csv', 'myrr-round.csv',
             'progression.csv'):
    for path in glob.glob(os.path.join(root, '*', name)):
        with open(path, newline='') as f:
            for r in csv.DictReader(f):
                if r['realism'] != 'typical human':
                    continue
                runs[(r['option'], r['cohort'], r['hero'], int(r['seed']))] = r['finale_outcome'] == 'WalkedOut'
                if name == 'difficulty-tiers.csv' and r['option'] != 'shipped':
                    tier_options.add(r['option'])
                if name == 'myrr-round.csv' and r['option'] not in ('shipped', 'aa-f3', 'warden-f3'):
                    myrr_options.add(r['option'])
                if name == 'weapon-roster.csv' and r['option'] not in ('shipped', 'legacy', 'aa-f1-pre-c4'):
                    roster_options.add(r['option'])
                if name == 'progression.csv' and r['option'] != 'shipped':
                    progression_options.add(r['option'])
# docs/57 section 15 (SkillsCampaignResearch): each campaign run as the option, and beside it its shadow - the same seed,
# gear and tier with skill 1 alone (a run that carries skill 1 alone is its own) - as `<option>-shadow`.
for path in glob.glob(os.path.join(root, '*', 'skills-campaign.csv')):
    with open(path, newline='') as f:
        for r in csv.DictReader(f):
            if r['realism'] != 'typical human':
                continue
            key = (r['cohort'], r['hero'], int(r['seed']))
            done = r['completed'] == '1'
            runs[(r['option'],) + key] = done
            runs[(r['option'] + '-shadow',) + key] = (r['shadow_completed'] == '1') if r['shadow_completed'] else done

COMPARISONS = [
    # (label, option, flip[, base]): the base is `shipped` unless named
    ('A/A: one unread draw from floor 2 (aa-f2)', 'aa-f2', False),
    ('A/A: one unread draw from floor 3 (aa-f3)', 'aa-f3', False),
    ('A/A: two unread draws from floor 3 (aa-f3b)', 'aa-f3b', False),
    ('A/A: three unread draws from floor 3 (aa-f3c)', 'aa-f3c', False),
    ('A/A: two unread draws from floor 2 (aa-f2b)', 'aa-f2b', False),
    ('A/A: three unread draws from floor 2 (aa-f2c)', 'aa-f2c', False),
    ('Mirror Sentry vs the Grunt Captain (floor 2 elite, shipped)', 'f2-captain', True),
    ('Glass Regent vs the Forge Warden (floor 2 gate, shipped)', 'f2-warden', True),
    ('Cinder Bloom vs the Grunt Captain (floor 3 elite, shipped)', 'captain', True),
    ('Rootmother Myrr vs the Forge Warden (floor 3 gate, shipped since 2026-11-25)', 'warden-f3', True),
    ('Thornling `thorn` (0.8 s)', 'thorn', False),
    ('Thornling `thorn-t1.2`', 'thorn-t1.2', False),
    ('Thornling `thorn-dv3-6`', 'thorn-dv3-6', False),
    ('Thornling `thorn-t1.0`', 'thorn-t1.0', False),
    ('Thornling, no damage, nobody dodges (`thorn-s0-unseen`)', 'thorn-s0-unseen', False),
    # The Glass Regent's round of 2026-11-17 (docs/50 "The Regent's bite for the standing hero"): its candidate against the
    # Forge Warden (the read the lead's decision asks for) and against the Regent before the round (`shipped` then).
    ('Regent round: the rod at its feet (`regent-feet`) vs the Forge Warden', 'regent-feet', False, 'f2-warden'),
    ('Regent round: the rod at its feet (`regent-feet`) vs the Regent before it', 'regent-feet', False),
    # docs/57's skills (HeroSkillsDescentResearch): the A/A from floor 1, each skill beside skill 1, all three, the candidates.
    ('A/A: one unread draw from floor 1 (aa-f1)', 'aa-f1', False),
    ('docs/57: skill 2 beside skill 1 (s2)', 's2', False),
    ('docs/57: skill 3 beside skill 1 (s3)', 's3', False),
    ('docs/57: all three skills (s23)', 's23', False),
    ('docs/57: candidate 1 (c1)', 'c1', False),
    ('docs/57: candidate 2 (c2)', 'c2', False),
    ('Tempered with the +5 set vs Forged ungeared', 'tempered', False),
    ('Inferno with the +9 set vs Forged ungeared', 'inferno', False),
    ('Abyssal with the +9 set and good efsun vs Forged ungeared', 'abyssal', False),
    # docs/63 section 15's switch: the roster as it ships (`shipped` since the switch, `p3-saw8` run for run) against the
    # open catalogue every hero drew from before (`legacy`), flipped: shipped minus legacy.
    ('docs/63 15: the roster as shipped vs the open catalogue before the switch (`legacy`)', 'legacy', True),
    # docs/57 section 15: the skills as built over a profile's campaign, against the same runs with skill 1 alone.
    ('docs/57 15: the skills live over a campaign (`live`) vs the same runs with skill 1 alone', 'live', False, 'live-shadow'),
    # The floor fixes of 2026-12-04 (docs/21; WeaponRosterResearch's FloorFixesBefore): the game before them put back on the
    # same seeds by research levers, read flipped - shipped minus before, the fixes' own change.
    ('2026-12-04: the pit\'s warning restart and the square lane vs before (`pit-lane-before`)', 'pit-lane-before', True),
    ('2026-12-04: the pit\'s warning restart alone (`pit-before`)', 'pit-before', True),
    ('2026-12-04: the Regent\'s square lane alone (`lane-before`)', 'lane-before', True),
    # The fairness bundle of 2026-12-05 (docs/21; WeaponRosterResearch's FairnessBefore): the game before it put back on
    # the same seeds by research levers, read flipped - shipped minus before, the bundle's own change.
    ('2026-12-05: skill 1 held through the reveal and the forge\'s frozen horde held vs before (`fair-before`)', 'fair-before', True),
    ('2026-12-05: skill 1 held through the reveal alone (`skill1-before`)', 'skill1-before', True),
    ('2026-12-05: the forge\'s frozen horde held alone (`forge-before`)', 'forge-before', True),
]
# docs/63's weapon roster (WeaponRosterResearch, exploration seeds 1-2000): the roster as built, its decomposition, the area
# candidates and phase 2's (section 13). The A/A from floor 1 is docs/57's `aa-f1` row above, read from weapon-roster.csv's
# own runs. Each is read against `legacy` - the open catalogue, `shipped` before the switch (docs/63 section 15) - and
# against `shipped`: in a read made before the switch `shipped` was that catalogue and `legacy` was not run (its rows are
# skipped); in one made since, `shipped` is the roster as it ships - since docs/63 section 18.6 with C4 and C5a, the
# roster before them `roster-pre-c4`.
SHIPPED = '`shipped` (the open catalogue before the switch, the roster since, with C4 and C5a since docs/63 18.6)'
ROSTER_LISTED = [
    ('docs/63: the weapon roster as built (roster)', 'roster'),
    ('docs/63: each hero its own weapon, no new weapon (exclusive)', 'exclusive'),
    ('docs/63: the two new weapons for both, no exclusivity (open)', 'open'),
    ('docs/63: the roster without the Forge Bow (roster-no-bow)', 'roster-no-bow'),
    ('docs/63: the roster without the Magma Mortar (roster-no-mortar)', 'roster-no-mortar'),
    ('docs/63: candidate, the Mortar\'s blast at 3.0 (c-blast3)', 'c-blast3'),
    ('docs/63: candidate, the Mortar at 3.0 every 1.5 s (c-mortar15)', 'c-mortar15'),
    ('docs/63: the roster, the pilot taking the area weapon first (pref-area)', 'pref-area'),
    ('docs/63: candidate, the Vanguard Sword sweeping (c-sweep)', 'c-sweep'),
    ('docs/63: candidate, the sweep and the Mortar at 3.0 every 1.5 s (c-sweep-m15)', 'c-sweep-m15'),
    # docs/63 section 13, phase 2: the lead's two candidates on c-mortar15's Mortar and both together.
    ('docs/63 phase 2: C2, a second shared crowd weapon, the Cinder Saw (p2-c2)', 'p2-c2'),
    ('docs/63 phase 2: C1, the crowd-weapon guarantee (p2-c1)', 'p2-c1'),
    ('docs/63 phase 2: C1 and C2 together (p2-c1c2)', 'p2-c1c2'),
]
COMPARISONS += [(f'{label} vs `legacy`', o, False, 'legacy') for label, o in ROSTER_LISTED]
COMPARISONS += [(f'{label} vs {SHIPPED}', o, False) for label, o in ROSTER_LISTED]
COMPARISONS += [(f'Tier candidate `{o}` vs Forged ungeared', o, False)
                for o in sorted(tier_options) if o not in {c[1] for c in COMPARISONS}]
# docs/64's Rootmother Myrr (MyrrRoundResearch): every option read against the Forge Warden at floor 3's gate - `warden-f3`
# since she ships (2026-11-25), `shipped` in a round run before (a comparison whose base was not run is skipped) - and,
# in a round run since, against her as she ships (`shipped`).
MYRR_NEW = [o for o in sorted(myrr_options) if o not in {c[1] for c in COMPARISONS}]
COMPARISONS += [(f'Rootmother Myrr `{o}` vs the Forge Warden (`warden-f3`, floor 3 gate)', o, False, 'warden-f3')
                for o in MYRR_NEW]
COMPARISONS += [(f'Rootmother Myrr `{o}` vs `shipped` (the Forge Warden before 2026-11-25, Myrr since)', o, False)
                for o in MYRR_NEW]
ROSTER_NEW = [o for o in sorted(roster_options) if o not in {c[1] for c in COMPARISONS}]
COMPARISONS += [(f'docs/63: `{o}` vs `legacy`', o, False, 'legacy') for o in ROSTER_NEW]
COMPARISONS += [(f'docs/63: `{o}` vs {SHIPPED}', o, False) for o in ROSTER_NEW]
# docs/63 section 18: an option built on a named base of WeaponRosterResearch - `c4`, section 17.8's confirmed Warden
# (`roster-pre-c4~f1=10:blow:weapon`, `shipped~f1=10:blow:weapon` as sections 17-18 read it) - is read against that base
# as well: "c4~f2=11:blow:weapon" against `c4`, the game it would ship on. Since section 18.6 `roster-pre-c4` too, the
# roster before C4 and C5a (`shipped` of sections 15-18): "roster-pre-c4~f1=10:blow" against it, as section 17 read
# "shipped~f1=10:blow" against `shipped`. Appended last, so every row before it reads as it did.
NAMED_BASES = ['c4', 'roster-pre-c4']
COMPARISONS += [(f'docs/63 18: `{o}` vs `{b}` (the base it is built on)', o, False, b)
                for b in NAMED_BASES for o in ROSTER_NEW if o.startswith(b + '~')]
# docs/63 section 18.6: the companions' own changes against the roster before them - C4 alone, and C4 with C5a
# (`shipped`) - and the A/A on the roster before them (`aa-f1` of sections 15-18). Each reads against `roster-pre-c4`,
# which no read made before section 18.6 holds, so such a read prints none of them. (C5a against C4 is the row of the
# option that names it, "c4~f2=11:blow:weapon" against `c4`, above: `shipped` against `c4` would read C4 backwards in a
# read made before.)
COMPARISONS += [
    ('docs/63 18.6: C4 (`c4`) vs the roster before it (`roster-pre-c4`)', 'c4', False, 'roster-pre-c4'),
    ('docs/63 18.6: the roster as shipped, C4 and C5a (`shipped`), vs the roster before them (`roster-pre-c4`)', 'shipped',
     False, 'roster-pre-c4'),
    ('A/A: one unread draw from floor 1 on the roster before C4 and C5a (aa-f1-pre-c4)', 'aa-f1-pre-c4', False,
     'roster-pre-c4'),
]
# docs/67: the progression lever and its variants against today's game (`shipped`), appended last so every row before it
# reads as it did.
COMPARISONS += [(f'docs/67: `{o}` vs `shipped` (the overrun as shipped)', o, False)
                for o in sorted(progression_options) if o not in {c[1] for c in COMPARISONS}]
# first-card is read from now on (docs/56, the lead's decisions of 2026-11-17, point 2).
COHORTS = ['clumsy', 'careful', 'first-card', 'standing']
HEROES = ['Vanguard', 'Ilya']
SEEDS = range(int(sys.argv[2]), int(sys.argv[3]) + 1) if len(sys.argv) > 3 else range(1, 801)
B = 10000


def seed_changes(option, cohort, flip, base='shipped'):
    out = []
    for s in SEEDS:
        d = 0
        for h in HEROES:
            a = runs.get((option, cohort, h, s))
            b = runs.get((base, cohort, h, s))
            if a is None or b is None:
                return None
            d += (b - a) if flip else (a - b)
        out.append(d)
    return out


def summary(d):
    n = len(d)
    total = sum(d)
    mean = total / n
    var = sum((x - mean) ** 2 for x in d) / (n - 1)
    sd400 = (var * 400) ** .5
    rng = random.Random(56)  # one fixed generator a comparison: a table repeats, and adding a row moves no other
    boots = []
    for _ in range(B):
        boots.append(sum(d[rng.randrange(n)] for _ in range(n)))
    boots.sort()
    lo, hi = boots[int(.05 * B)], boots[int(.95 * B) - 1]
    runs_n = 2 * n
    pts = lambda x: 100.0 * x / runs_n
    return total, pts(total), pts(lo), pts(hi), sd400, sum(d[:len(d) // 2]), sum(d[len(d) // 2:])


print(f'Seeds {SEEDS.start}-{SEEDS.stop - 1}, both heroes ({2 * len(SEEDS)} runs a cohort).')
print('| Comparison | Cohort | Change | Points | 90 % CI (points) | SD per 400 seeds (completions) | First half / second half |')
print('|---|---|---|---|---|---|---|')
for label, option, flip, *base in COMPARISONS:
    for cohort in COHORTS:
        d = seed_changes(option, cohort, flip, *base)
        if d is None:
            continue
        total, p, lo, hi, sd400, a, b = summary(d)
        print(f'| {label} | {cohort} | {total:+d} | {p:+.2f} | {lo:+.2f} to {hi:+.2f} | {sd400:.1f} | {a:+d} / {b:+d} |')
