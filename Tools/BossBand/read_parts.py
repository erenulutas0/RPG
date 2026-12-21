"""docs/82: one read of the whole climb (WholeClimbResearch) in parts, several processes side by side.

usage: python Tools/BossBand/read_parts.py <CombatChecks.dll> <out folder> <lever words> [--heroes id,id] [--cohorts a,b]
           [--first N] [--last N] [--part N] [--processes N] [--normal N] [--confirm]

Why parts: one process at any FOUNDRY_PARALLEL gives the same rows (docs/82 section 4) but writes them at its very end; parts can
be stopped and taken up again. A part is one hero, one cohort and --part seeds on one thread, in its own folder under
<out>/parts; a part whose CSV is there is not run again, so the same command goes on where a stopped read left off. The
processes run at idle priority, but for --normal of them: on a machine others keep busy an idle process gets next to nothing.
When every part is in, the parts are joined into <out>/whole-climb.csv, which band.py and size.py read.

Build the dll into a folder of its own first, so that a later build does not change the code under a read:
    dotnet build Tools/CombatChecks -c Release -p:NuGetAudit=false -o <folder>
The lever words are WHOLE_LEVER's ("none" is today's game; "g3h+own=sable:0.57"). --confirm names each part's seeds in
WHOLE_CONFIRM, which seeds past 2000 need (docs/56 rule 1: a fresh block is read once).
"""
import argparse
import os
import queue
import subprocess
import sys
import time
from concurrent.futures import ThreadPoolExecutor

HEROES = 'hero_vanguard,hero_cinder_arcanist,hero_riftblade,hero_bastion,hero_voltwright,hero_beaconkeeper'
COHORTS = 'careful,standing,first-card,clumsy'
IDLE = getattr(subprocess, 'IDLE_PRIORITY_CLASS', 0)  # Windows only; the test host inherits it


def read_part(args, priorities, hero, cohort, first, last):
    folder = os.path.abspath(os.path.join(args.out, 'parts', f'{hero}-{cohort}-{first}-{last}'))
    path = os.path.join(folder, 'whole-climb.csv')
    if os.path.exists(path):
        return path
    os.makedirs(folder, exist_ok=True)
    env = dict(os.environ, WHOLE_FIRST=str(first), WHOLE_SEEDS=str(last - first + 1), WHOLE_HEROES=hero, WHOLE_COHORTS=cohort,
               WHOLE_LEVER=args.lever, WHOLE_TAG='', FOUNDRY_PARALLEL='1', FOUNDRY_REALISM='typical', FOUNDRY_OUT=folder)
    env.pop('WHOLE_CONFIRM', None)
    if args.confirm:
        env['WHOLE_CONFIRM'] = f'{first}-{last}'
    started = time.time()
    priority = priorities.get()
    with open(os.path.join(folder, 'log.txt'), 'w', encoding='utf-8') as log:
        code = subprocess.run(['dotnet', 'test', os.path.abspath(args.dll), '--filter', 'FullyQualifiedName~WholeClimbResearch.TheWholeClimb'],
                              stdout=log, stderr=subprocess.STDOUT, env=env, creationflags=priority).returncode
    priorities.put(priority)
    print(f'{time.strftime("%H:%M:%S")} {hero} {cohort} {first}-{last}: exit {code}, {time.time() - started:.0f} s', flush=True)
    return path if code == 0 and os.path.exists(path) else None


def join(paths, out):
    head, rows, thrown = None, [], []
    for path in paths:
        with open(path, encoding='utf-8') as f:
            lines = f.read().splitlines()
        head = head or lines[0]
        if lines[0] != head:
            sys.exit(f'{path}: other columns than the first part')
        rows += lines[1:]
        # The report names the climbs that threw; dotnet test prints none of the read's own lines.
        with open(os.path.join(os.path.dirname(path), 'whole-climb.md'), encoding='utf-8') as f:
            _, _, listed = f.read().partition('#### Climbs that threw')
        thrown += [line for line in listed.splitlines() if line.startswith('- ')]
    with open(os.path.join(out, 'whole-climb.csv'), 'w', encoding='utf-8', newline='\n') as f:
        f.write('\n'.join([head] + rows) + '\n')
    print(f'{len(paths)} parts, {len(rows)} climbs, {len(thrown)} threw')
    for line in thrown:
        print(line)


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument('dll')
    p.add_argument('out')
    p.add_argument('lever')
    p.add_argument('--heroes', default=HEROES)
    p.add_argument('--cohorts', default=COHORTS)
    p.add_argument('--first', type=int, default=1)
    p.add_argument('--last', type=int, default=2000)
    p.add_argument('--part', type=int, default=500)
    p.add_argument('--processes', type=int, default=6)
    p.add_argument('--normal', type=int, default=0)
    p.add_argument('--confirm', action='store_true')
    args = p.parse_args()
    os.makedirs(args.out, exist_ok=True)
    # A folder holds one lever's parts: another lever's would be joined with them unseen.
    stamp = os.path.join(args.out, 'lever.txt')
    if os.path.exists(stamp):
        with open(stamp, encoding='utf-8') as f:
            held = f.read()
        if held != args.lever:
            sys.exit(f'{args.out} holds the read of `{held}`; give `{args.lever}` a folder of its own')
    else:
        with open(stamp, 'w', encoding='utf-8') as f:
            f.write(args.lever)
    # Seeds first: a read stopped early still holds whole blocks of seeds, joined by the same command with a smaller --last.
    jobs = [(hero, cohort, first, min(first + args.part - 1, args.last))
            for first in range(args.first, args.last + 1, args.part)
            for hero in args.heroes.split(',') for cohort in args.cohorts.split(',')]
    priorities = queue.PriorityQueue()  # the lowest first: a free normal place (0) before an idle one
    for i in range(args.processes):
        priorities.put(0 if i < args.normal else IDLE)
    with ThreadPoolExecutor(args.processes) as pool:
        paths = list(pool.map(lambda job: read_part(args, priorities, *job), jobs))
    failed = [job for job, path in zip(jobs, paths) if path is None]
    if failed:
        sys.exit(f'{len(failed)} parts failed (their log.txt says why); nothing joined: {failed}')
    join(paths, args.out)


if __name__ == '__main__':
    main()
