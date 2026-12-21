# 82 - The boss band, by hero (2026-12-17)

docs/73 task 47. docs/77's lead note: the Vanguard, Ilya and Nix fight the gate bosses at 44-54 s (careful P50) on floors 2-5, while the three
docs/69 heroes fight every gate boss in 34-43 s. The task: read docs/70's g3h on the whole climb against today, and if g3h alone does
not bring the docs/69 heroes into the band, at most two per-hero gate-boss shares.

> **Status: read on the exploration seeds 1-2000 (2026-12-17).** g3h, and both candidates, sized from g3h by section 3's rule before
> their reads. **The answer:** g3h alone brings Orr and Tess to the band's lower edge, and leaves Sable under it on floors 1-3
> (sections 5-6). Candidate B (`own=`) brings all three in on floors 1-3 and passes docs/56's bar on the six heroes together.
> Candidate A (`sig=`) fails the clumsy cohort. Either share costs Sable most of what it costs. Floors 4-5 under g3h stand on a
> translated frame that was never fitted. It puts the other three's floor-5 fight at 76-79 s, and the docs/69 three's
> at 67-75 s once a share is on (section 7). **Recommendation**
> (section 8): fit that frame first, then confirm today, `aa-f1`, g3h and B once on 32001-35200. Not run: the full `dotnet test`.
> The default batch's byte gate passes (section 4).

## 1. What is built

**In the simulation (`Tests/Support`, research only, nothing shipped changes):**
- Each docs/69 hero's kit has two new shares, 1 as built:
  - `NewHeroKit.SignatureBossShare`: what a gate boss takes of the signature. It is handed to the signature as the loadout hands
    every weapon its own share (the Sword's 1.5, `WardenRule.GateBossShareOf`), after the gear, through `WeaponLoadout.ShareOf`. So
    each landing carries it, and so does what the passive reads from a landing (the kindling, the mark).
  - `NewHeroKit.SkillsBossShare`: what a gate boss takes of the hero's skills 1-3' own strikes, in the run's one damage path.
- At 1 neither is read, so every run is the run before them.

**In `WholeClimbResearch` (`Tools/CombatChecks`, explicit):**
- `WHOLE_LEVER` takes words joined by `+`:
  - `g3h`: floors 1-3 at docs/70 section 7's shares and scales (read through `GloamChain`), Nine and the Astronomer at docs/71's
    g3h frame (below).
  - `sig=orr:S,tess:S,sable:S`: candidate A, the signature's share.
  - `own=...`: candidate B, the signature's and the skills' share together.
  - `clock-ahead`: the rule clock as docs/77 read it (before docs/73 task 49).
  - `aa-f1`: docs/56's A/A from floor 1.
- `WHOLE_HEROES` reads some heroes only. A share candidate touches the docs/69 heroes alone, so the other three are today's runs
  line for line.
- `WHOLE_TAG` sets the files' prefix. `WHOLE_CONFIRM="<first>-<last>"` reads a fresh block past 2000, as `ROSTER_CONFIRM` does.
- The CSV gains, per gate floor, the boss's health and what took it: the signature, every weapon, skill 1, skills 2-3, burns, the pit.
- The report adds the gate fights by hero and cohort (P50, share in 45-65 s).
- A climb that throws is listed in the report and left out, never lost silently (below).

**docs/71's g3h frame for floors 4 and 5**, as taken here:
- docs/71 section 0 gives the frame only for the starting shares: Nine 3.1 -> 4.7, the Astronomer 2.0 -> 3.1 (both about x1.5), blow
  and weapon 1.0 -> 0.45. Section 11.10 left it unread for the bosses as built.
- So: that ratio on the fitted shares. Nine 3.5 x 4.7 / 3.1 = **5.3**; the Astronomer 3.4 x 3.1 / 2.0 = **5.3**.
- Each one's blow x0.45, and each one's own weapon x0.45 of today's: Nine's baton 2.5 -> 1.125, the Astronomer's sextant 1 -> 0.45.
- Not fitted. The lead may prefer a fit before the read.

**Tests** (`Tools/CombatChecks/BossBandTests.cs`, 4, passing):
- `TheSharesAreOneAsBuilt`.
- `TheSignaturesShareTakesTheGateBossAlone`: at half, Orr's Saw deals under three quarters a second of the gate fight, the fights run
  longer, and the floor up to its gate is the same run.
- `TheSkillsShareSparesTheGateBossAlone`: at 0, no skill 2-3 damage on a gate boss; the skills still strike the rest.
- `TheWholeClimbsWordsSetWhatTheySay`: `g3h`, `sig=`, `own=`; the heroes with no kit carry nothing to move.

## 2. What was read

**Today.** docs/77's own runs (`E:/server-tmp/whole29/whole-climb.csv`, seeds 1-2000). This code with `clock-ahead` reproduces them:
seeds 1-50, all 1,200 climbs, every column the same. So the plan was to read g3h and the candidates with `clock-ahead` and pair
them with docs/77's runs. That saves a 4.5-hour read; docs/71 section 18 puts the rule clock's own effect at 0.3-2.2 s on floor 4's
fight.

**The careful gate fights today**, by hero (docs/77's runs, P50 s, share inside 45-65 s), floors 1 / 2 / 3 / 4 / 5:

| Hero | Gate fights |
|---|---|
| Vanguard | 43.4 (40 %) / 46.9 (60 %) / 44.0 (44 %) / 49.3 (58 %) / 53.9 (53 %) |
| Ilya | 40.3 (27 %) / 46.5 (55 %) / 43.1 (40 %) / 48.2 (56 %) / 54.1 (55 %) |
| Nix | 41.1 (31 %) / 45.6 (53 %) / 45.5 (50 %) / 51.1 (56 %) / 52.3 (53 %) |
| **Orr** | 36.9 (9 %) / 40.3 (26 %) / 36.8 (12 %) / 38.4 (24 %) / 41.4 (36 %) |
| **Tess** | 37.3 (13 %) / 40.7 (29 %) / 37.5 (19 %) / 38.1 (26 %) / 43.2 (38 %) |
| **Sable** | 34.2 (3 %) / 38.3 (18 %) / 34.8 (8 %) / 34.9 (12 %) / 40.1 (31 %) |

**What takes the gate boss** (seeds 1-50 only, careful, felled fights, today), as a share of its health:

| Hero | The signature | The signature and skills 1-3 |
|---|---|---|
| Orr | 32-43 % | 36-45 % |
| Tess | 26-32 % | 29-36 % |
| Sable | 34-39 % | 44-51 % |

**The pit**, from docs/77: 2,148 deaths; 1,269 of them inside the floor 1-2 boss fights (docs/77:10). Any longer fight raises them (docs/77's note).

g3h and the candidates were read afterwards (sections 5-8).

**One run threw - a real spot, now fixed.** A first read of today with the rule clock following the horde (docs/73 task 49's
default) threw `OpenMap.PlacePack`'s "too little separated floor in sight for the pack" after 27 minutes. A race was suspected; it
was not one, and it was not the Vanguard's careful cell:
- The failing binary, run again on the careful cell one thread at a time, threw nothing and matched the 6-thread re-read row for
  row (2,000 climbs). The simulation does not change with the thread count.
- The throw was the Vanguard's first-card cell (the third), **seed 1706**. That seed throws alone on one thread, in the failing
  binary and in this code alike.
- Where: floor 5, the Astronomer's gate wave, the pilot waiting at (-18.74, 21.14). That is the Ashen Observatory's pocket beside
  its west stairway: the middle terrace's strip between the hall's west wall and the west stair's post, under the Forge's hearth.
  Every straight line from its south end is walled within 3.5 units, so the pack's ring (3.5-12 units out, in sight) had no spot
  for the wave's third body.
- The scene lays its waves out with the same `PlacePack` (`EntrySides.Place`), so a player standing there as a wave spawned
  would have broken the floor. A sweep of every point a walker reaches on the five open maps (0.1 apart, every turn of the
  ring, waves up to 12) finds such spots on the Observatory only; the court's own `FoundryMap.PlacePack` has none (four turns read).

The fix (`OpenMap.PlacePack`): where the ring holds no spot for a slot, the slot is drawn in toward the hero, as
`EntrySides.Place` draws a wave in on a platform too small for it - nearer rings (2.75, 2, 1.25, 0.5 units) in sight and apart,
then in sight as far apart as the ground allows. A wave the ring holds is laid out exactly as before, so no report changes:
- docs/69 12.4's gate at 4 threads (the default batch on 2 and 4 floors, P0a's Outworks probe) and the placed six-stage climb
  (100 seeds, `kept`), from HEAD `fdbab08d` and the fix: 17 of 19 files byte-identical, `foundry-batch.md` (2 and 4 floors)
  differing only in its date line and `Wall s`.
- The Vanguard's whole climb, all four cohorts on seeds 1-2000: the 7,999 climbs read before are the same row for row; the
  8,000th is seed 1706, now done.

Pinned by `AshenObservatoryTests.AWaveEntersRoundAHeroInThePocketBesideTheWestStairway` and
`OpenMapTests.APackIsDrawnInWhereTheRingHasNoFloorInSight` / `AWaveEntersRoundEveryPointAWalkerReaches`. The research still
lists any climb that throws.

## 3. The candidates (design reasons written before any read)

**Rough expectation.** g3h made the fights 1.1-1.3 times longer for docs/70's 1.23-1.53 times the health. On that scale, Orr and Tess
would reach about 45-50 s, and Sable would stay under the band on floors 1, 3 and 4 (about 43-44 s).

**Candidate A, the signature's share (`sig=`).**
- All six draw one shared pool (the Anvil, Ember Mines, the Lance), so what sets the docs/69 heroes' fights apart is the weapon their
  kit is built on.
- The three signatures are the ones that reach a kited gate boss: the Bow at 5 (with the Beacon's aim and kindling), the Mortar at 4
  (with its 2.5 blast and Overclock's speed), the Saw's circle at the pilot's kite distance. docs/69 5.6 measured them as the largest
  single takers of the bosses' health.
- The game already has a per-weapon gate-boss share for the weapon that reaches the boss least: the Sword's 1.5. The same knob under 1
  on the three signatures, in their own hero's hands, is its mirror and touches nothing else.

**Candidate B, the hero's own share (`own=`).**
- For Sable and Tess, the boss damage that is theirs is not the signature alone: Sable's Flare, Volley and Scatter Shot, Tess's Barrage.
- One share on everything the kit brings leaves the shared weapons alike for all six. It cuts each source less for the same fight, and
  the skills keep their weight in the kit.

**Sizing, for both** (`E:/lead-tmp/t47/size.py`, run on g3h's read; the shares in section 6):
- A fight is an overhead T0 plus the health over the rate the boss loses it.
- T0 per floor comes from today against g3h: T0 = (r T_today - T_g3h) / (r - 1), with r the shares' ratio.
- The share s on a part φ of the boss's damage gives T(s) = T0 + (T_g3h - T0) / (1 - φ (1 - s)).
- Each hero's s brings its shortest careful floor to 48 s under g3h.

## 4. How it was read

**The binary.** `E:/lead-tmp/t47/bin-final`, this task's code as committed (f0a1d9a5), seeds 1-2000, typical hands, all four
cohorts. g3h covers all six heroes. A and B cover the docs/69 three (`WHOLE_HEROES`); the other three are g3h's runs line for line
(`band.py`'s `fill:`).

**The byte gate passes.** `E:/lead-tmp/t47/gate.sh bin-final` against `bin-before` (origin/main 0dc0a7b4) ran the default batch on
2 and 4 floors, and P0a's Outworks probe. Every CSV and report is the same byte for byte, except `foundry-batch.md`. Its two
differences are the run's clock (the header's time, and the ms-per-run column).

**The in-process parallel read did not hang: it was silent** (docs/73 task 56, 2026-12-22; this replaces the note that called it
a race).
- What was seen: the first g3h read, in one process at `FOUNDRY_PARALLEL=6`, had printed nothing after 62 minutes while its six
  threads stayed busy. It was taken to be stuck in its first cell and stopped.
- Why nothing was printed: `dotnet test` shows none of a test's own lines at its usual verbosity, and the tables are written once,
  at the very end. The same short read prints no cell line without `--logger "console;verbosity=detailed"`, and every one with it.
  The first read of today was as silent: section 2's throw, 27 minutes in, was its third cell, not its first.
- The same cell again (the same binary, the same lever, 2,000 seeds, 6 threads in one process) took **13.3 minutes** on a machine
  busy with other work. **All 2,000 rows are the single-threaded parts' rows, byte for byte.** At that pace 62 minutes is four or
  five of the read's 24 cells.
- No climb writes anything its threads share. Every object the static fields, the heroes, the levers and the floors' chain reach
  is the same before and after climbs of docs/77's game, g3h, the default batch, P0a's Outworks and the open map.
- Nor do the threads slow each other: 24 climbs took 18.7 s on one thread and 2.8 s on nine, with 0.2 s of garbage collection,
  and nine threads burn no more processor time than one (13-14 s against 13-17 s). Server GC is no faster.
- Priority can make a read look stuck: beside other jobs at normal priority, one hero's 50 careful climbs took 24 minutes, nearly
  all of it at idle or below-normal priority; the next 150 climbs, at normal, took 3.

Pinned by `ParallelClimbTests`: nine threads against one, bit for bit and within ten times its processor time; nothing shared is
written; a read says how far it is. With one buffer of `FoundryPursuit` made static on purpose, the first two fail.

**So a whole read may run in one process** at any `FOUNDRY_PARALLEL`. It now writes `<tag>progress.txt` in `FOUNDRY_OUT`, a line
each tenth of a cell. The other research reads still print their progress to the console only: run those with
`--logger "console;verbosity=detailed"`. Parts are still useful to resume a read that was stopped.

**Which earlier reads could a race have touched? None was found.** docs/77's seeds 1-50 (9 threads; all
six heroes and four cohorts), read again one run at a time, are the same 1,200 rows, and this page's reads ran one thread a
process. docs/71's old files were not read again; its six-stage climb (`kept,tiered`) and the default batch on 4 floors,
seeds 1-20 of today's code, give the same rows on 1 and on 4 threads.

**Every read here was run single-threaded**, 6 processes at a time (`E:/lead-tmp/t47/chunkrun.sh`), which the note above shows was
not needed:
- each part is one hero, one cohort and 500 seeds, with `FOUNDRY_PARALLEL=1`;
- the parts' CSVs are joined into one;
- g3h took 2 h (96 parts), each candidate 50 minutes (48 parts);
- no climb threw.

    bash chunkrun.sh g3h+clock-ahead g3h-chunks <the six hero ids> 500
    python size.py E:/server-tmp/whole29/whole-climb.csv g3h-chunks/whole-climb.csv 48
    bash chunkrun.sh "g3h+clock-ahead+sig=orr:0.75,tess:0.64,sable:0.44" candA hero_bastion,hero_voltwright,hero_beaconkeeper 500
    bash chunkrun.sh "g3h+clock-ahead+own=orr:0.77,tess:0.68,sable:0.57" candB hero_bastion,hero_voltwright,hero_beaconkeeper 500
    python band.py today=E:/server-tmp/whole29/whole-climb.csv g3h=g3h-chunks/whole-climb.csv A=candA/whole-climb.csv \
      B=candB/whole-climb.csv fill:A=g3h fill:B=g3h          (and --heroes=<the three>, and g3h as the base)

What `band.py` prints:
- completion by hero and cohort;
- docs/56's bar, 90 % CI from 10,000 resamples of seeds;
- the gate fights by hero, cohort and floor;
- the pit's deaths;
- what took the gate boss.

The outputs are in `E:/lead-tmp/t47`: `band-all.md`, `band-new.md` and `band-vs-g3h.md`. `deaths.py` gives the deaths by floor.

## 5. g3h against today

**Completion.** docs/56's bar, the six heroes together (points, 90 % CI):

| Cohort | Change | 90 % CI | SD/400 | Verdict |
|---|---|---|---|---|
| careful | -0.12 | -0.32 to +0.08 | 6.4 | pass |
| standing | +3.52 | +3.16 to +3.89 | 11.9 | easing (reported) |
| first-card | +0.74 | +0.43 to +1.05 | 10.0 | easing |
| clumsy | +0.64 | +0.16 to +1.12 | 15.9 | easing |

- **No hero alone falls below the bar.** The lowest are Nix careful -0.7 (-1.4 to +0.1) and Tess clumsy -0.4 (-1.7 to +0.8).
- **The easing comes from the bosses' lighter blows** on floors 1-3. The standing cohort's deaths on floors 1-3 fall from 741 to 424.

**The careful gate fights**, P50 s (share inside 45-65 s), today -> g3h:

| Hero | floor 1 | floor 2 | floor 3 | floor 4 | floor 5 |
|---|---|---|---|---|---|
| Vanguard | 43.4 (40 %) -> 55.2 (75 %) | 46.9 (60 %) -> 52.7 (78 %) | 44.0 (44 %) -> 56.0 (69 %) | 49.3 (58 %) -> 66.9 (43 %) | 53.9 (53 %) -> 78.2 (22 %) |
| Ilya | 40.3 (27 %) -> 51.4 (68 %) | 46.5 (55 %) -> 52.0 (66 %) | 43.1 (40 %) -> 54.7 (70 %) | 48.2 (56 %) -> 65.7 (44 %) | 54.1 (55 %) -> 79.2 (20 %) |
| Nix | 41.1 (31 %) -> 52.9 (67 %) | 45.6 (53 %) -> 50.9 (68 %) | 45.5 (50 %) -> 57.8 (63 %) | 51.1 (56 %) -> 70.6 (37 %) | 52.3 (53 %) -> 75.7 (27 %) |
| **Orr** | 36.9 (9 %) -> 46.6 (55 %) | 40.3 (26 %) -> 45.6 (52 %) | 36.8 (12 %) -> 47.5 (59 %) | 38.4 (24 %) -> 54.4 (63 %) | 41.4 (36 %) -> 61.7 (49 %) |
| **Tess** | 37.3 (13 %) -> 47.6 (59 %) | 40.7 (29 %) -> 45.5 (52 %) | 37.5 (19 %) -> 48.2 (57 %) | 38.1 (26 %) -> 53.4 (55 %) | 43.2 (38 %) -> 63.8 (43 %) |
| **Sable** | 34.2 (3 %) -> 43.9 (41 %) | 38.3 (18 %) -> 42.8 (39 %) | 34.8 (8 %) -> 43.7 (43 %) | 34.9 (12 %) -> 47.0 (53 %) | 40.1 (31 %) -> 59.2 (48 %) |

**What g3h does:**
- The fights grow 1.1-1.5 times, close to section 3's rough expectation.
- **Orr and Tess reach the band's lower edge** on floors 1-3 (45.5-48.2 s, about half the fights inside).
- **Sable stays under it** on floors 1-3 (42.8-43.9 s).
- The other three move up to 51-58 s on floors 1-3 and **over 65 s on floors 4-5**: 66-71 s on floor 4 and 76-79 s on floor 5.
  The band's share there falls to 20-44 %, from 53-58 % today. That is the floors 4-5 frame (section 7).
- So g3h alone does not bring the docs/69 heroes into the band, and the candidates were read.

## 6. The candidates

**Sized by section 3's rule** (`size.py` on g3h's read; T0 per floor 17.4 / 20.2 / 19.5 / 11.6 / 7.9 s). Each hero's shortest
careful floor (floor 2 for all three) goes to 48 s. The share s is what the gate boss takes; φ is the part of its health that
the share touches under g3h, floors 1-5.

| Hero | A (`sig=`): φ, s | B (`own=`): φ, s |
|---|---|---|
| Orr | 32-42 %, **0.75** | 34-44 %, **0.77** |
| Tess | 23-31 %, **0.64** | 27-35 %, **0.68** |
| Sable | 33-41 %, **0.44** | 43-52 %, **0.57** |

**The careful gate fights**, P50 s (share inside 45-65 s), g3h ; A ; B:

| Hero | floor 1 | floor 2 | floor 3 | floor 4 | floor 5 |
|---|---|---|---|---|---|
| Orr | 46.6 (55 %) ; 49.6 (64 %) ; 49.7 (64 %) | 45.6 (52 %) ; 48.5 (63 %) ; 48.4 (62 %) | 47.5 (59 %) ; 50.3 (66 %) ; 50.3 (66 %) | 54.4 (63 %) ; 58.1 (59 %) ; 58.3 (59 %) | 61.7 (49 %) ; 67.6 (41 %) ; 67.0 (42 %) |
| Tess | 47.6 (59 %) ; 51.1 (67 %) ; 51.1 (67 %) | 45.5 (52 %) ; 48.5 (62 %) ; 48.7 (62 %) | 48.2 (57 %) ; 51.5 (64 %) ; 51.5 (64 %) | 53.4 (55 %) ; 57.4 (55 %) ; 57.4 (54 %) | 63.8 (43 %) ; 71.8 (33 %) ; 71.3 (33 %) |
| Sable | 43.9 (41 %) ; 51.8 (71 %) ; 51.1 (70 %) | 42.8 (39 %) ; 50.3 (68 %) ; 49.2 (67 %) | 43.7 (43 %) ; 52.4 (65 %) ; 51.0 (64 %) | 47.0 (53 %) ; 58.8 (58 %) ; 56.8 (57 %) | 59.2 (48 %) ; 75.4 (29 %) ; 73.3 (33 %) |

**The sizing model held.**
- It predicted Orr's A at 49.1 / 48.0 / 49.9 / 58.3 / 68.0 s, and Orr read 49.6 / 48.5 / 50.3 / 58.1 / 67.6.
- It undershot Sable by 1-3 s: Sable's fights run a little longer than predicted, so its share is a little deeper than needed.
- **On floors 1-3 both candidates put all three in the band** (48-52 s, 62-71 % inside). That is where the Vanguard, Ilya and Nix
  stand under g3h (51-58 s, 63-78 %).
- On floor 5 they go over: 67-75 s, as the other three do under g3h.
- A and B fight alike. B leaves Sable 1-2 s shorter.

**docs/56's bar**, points, 90 % CI:

| Read | careful | first-card | clumsy | standing (reported) |
|---|---|---|---|---|
| A vs today, six heroes | -0.64 (-0.87 to -0.42) pass | +0.05 (-0.27 to +0.37) pass | **-1.16 (-1.65 to -0.68) FAIL** | +2.96 (+2.61 to +3.31) |
| B vs today, six heroes | -0.51 (-0.73 to -0.29) pass | +0.16 (-0.16 to +0.47) pass | -0.57 (-1.07 to -0.10) pass | +2.96 (+2.61 to +3.31) |
| A vs g3h, the docs/69 three | -1.05 (-1.32 to -0.80) FAIL | -1.38 (-1.72 to -1.05) FAIL | -3.60 (-4.22 to -3.00) FAIL | -1.13 |
| B vs g3h, the docs/69 three | -0.78 (-1.02 to -0.55) pass | -1.17 (-1.48 to -0.85) FAIL | -2.43 (-3.05 to -1.85) FAIL | -1.13 |
| A vs today, the docs/69 three | -0.93 (-1.20 to -0.68) pass | -0.92 (-1.25 to -0.58) pass | -3.50 (-4.13 to -2.88) FAIL | +0.25 |
| B vs today, the docs/69 three | -0.67 (-0.92 to -0.42) pass | -0.70 (-1.03 to -0.37) pass | -2.33 (-2.97 to -1.72) FAIL | +0.25 |

**What the rows mean:**
- docs/56's verdict is the first two rows, the change against the game today on every hero.
- **B passes every gated cohort. A fails clumsy.**
- The other rows say where the cost lands: on the three heroes the share touches, beyond what g3h's easing gives back.

**By hero, against today** (points, 90 % CI):

| Hero | A careful | A first-card | A clumsy | B careful | B first-card | B clumsy |
|---|---|---|---|---|---|---|
| Orr | +0.1 (+0.0 to +0.1) | +0.0 (-0.2 to +0.2) | -0.4 (-1.4 to +0.4) | +0.1 (+0.0 to +0.1) | -0.2 (-0.4 to +0.0) | +0.3 (-0.5 to +1.1) |
| Tess | +0.1 (+0.0 to +0.1) | +0.4 (+0.0 to +0.7) | -3.8 (-5.1 to -2.5) | +0.1 (+0.0 to +0.1) | +0.4 (+0.0 to +0.7) | -2.9 (-4.2 to -1.7) |
| Sable | **-2.9 (-3.6 to -2.1)** | **-3.1 (-4.0 to -2.2)** | **-6.2 (-7.4 to -5.1)** | **-2.1 (-2.9 to -1.4)** | **-2.2 (-3.1 to -1.4)** | **-4.3 (-5.5 to -3.3)** |

- **Sable pays most of either share.** It is the deepest cut (0.44 / 0.57), and it has no margin: today Sable completes
  1,929 / 1,304 / 699 of 2,000 careful / first-card / clumsy climbs, the lowest of the three.
- Orr's cut costs nothing measurable; Orr completes nearly every climb.
- Tess pays only in the clumsy cohort.
- B costs less than A in every cell. Its cut on the signature is shallower (Sable's Bow takes 23-29 % of the boss under B, against
  18-24 % under A and 33-41 % under g3h), and Sable's skills carry the rest.

**The pit's deaths**, of the 48,000 climbs (all six heroes; A and B carry g3h's runs for the other three):

| Read | Pit deaths | in a gate fight | The docs/69 three in a gate fight: pit / all killers (Orr, Tess, Sable) |
|---|---|---|---|
| today | 2,148 | 1,298 | 51 / 117, 172 / 431, 192 / 828 |
| g3h | 2,396 | 1,589 | 61 / 115, 233 / 406, 247 / 767 |
| A | 2,460 | 1,649 | 54 / 116, 257 / 481, 290 / 1,099 |
| B | 2,440 | 1,626 | 56 / 110, 251 / 459, 271 / 1,035 |

- **g3h adds 291 deaths to the pit inside gate fights (+22 %)**, nearly all in the clumsy cohort's floor-1 fight (829 -> 1,079).
  This is docs/77's note: a longer fight means more of the pit.
- **The shares add 37-60 more**, mostly Sable's and Tess's clumsy floor-1 fights. Sable's gate deaths from every killer rise from
  767 under g3h to 1,035-1,099.

## 7. How much the result depends on floors 4-5's frame

Nine (5.3) and the Astronomer (5.3, blows and weapons x0.45) are section 1's translation of docs/71's starting-share ratio. They
were not fitted, and the read says the translation overshoots:
- every hero's floor-5 careful fight is 59-79 s under g3h;
- the three heroes the band was built on sit at 76-79 s, against 52-54 s today;
- floor 4 is 66-71 s for them.

So a fit would lower both shares. The rough model (T0 11.6 / 7.9 s) would put the six heroes' pooled careful floor 4-5 fights at
about 55 s with health about x1.37 on floor 4 and x1.19 on floor 5, against the x1.51 / x1.56 read. Not read.

**What does not depend on the frame:**
- **The candidates' sizes.** Each hero's share is set on its shortest careful floor, which is floor 2 for all three. Floors 1-3
  stand on docs/70's fitted g3h.
- **The clumsy verdicts**, which are floors 1-3's. Of the clumsy climbs that do not complete, 4,737 of 4,899 under g3h end on
  floors 1-3. Under A and B, the docs/69 three's clumsy losses beyond g3h are 201 and 136 climbs on floors 1-3, against 16 and 11
  on floors 4-5.
- **The standing easing**, which comes from floors 1-3 (section 5).

**What does depend on it:**
- **Every floor-4 and floor-5 fight length.** The floor-5 overshoot is the frame's, not the candidates'.
- **Most of the careful cost.**
  - Under g3h, careful deaths on floors 4-5 rise from 65 to 112 of 12,000 climbs. The improvement on floors 1-3 (184 -> 151)
    nearly cancels it.
  - Under A, the docs/69 three's careful deaths on floors 4-5 go from 15 (g3h) to 55, and on floors 1-3 from 52 to 75. Under B
    they go from 15 to 41, and from 52 to 73.
  - So 55-63 % of the careful deaths A and B add over g3h are on floors 4-5. A fitted, gentler frame would remove much of that.
- Part of the first-card cost. Its deaths on floors 4-5 rise from 27 to 47-48 for the three.

## 8. Recommendation for the lead

1. **Do not take A.** It fails the clumsy cohort on the exploration seeds (-1.16, CI to -1.65), and it does everything B does at a
   higher cost to Sable.
2. **B is the candidate.**
   - It brings Orr, Tess and Sable into the band on floors 1-3 alongside the other three.
   - It passes docs/56's bar on every gated cohort for the six heroes together.
   - But its clumsy lower bound (-1.07) is only 0.4 points inside -1.5. docs/56 section 10 warns that a whole-Descent change
     wants its candidate a little inside the bar, and B is barely there.
   - Its cost is concentrated on Sable (clumsy -4.3, careful -2.1). The lead should weigh that as a design cost to the hero who
     completes least, not only as a bar verdict.
3. **Fit floors 4-5's g3h frame before the confirmation.**
   - As translated, it puts every hero's floor-5 fight at 67-79 s, so docs/77's goal (45-65 s) fails there for all six.
   - It also adds about half of B's careful cost.
   - B's shares are set on floor 2 and need no re-sizing after the fit, but they should be re-read once on 1-2000 with the
     fitted frame (50 minutes single-threaded) before the block.
4. **Then confirm once on 32001-35200** (3,200 seeds, docs/56 rule 1; next fresh block in docs/56 section 10): today, `aa-f1`, g3h
   (fitted) and B. One candidate is read.
   - One process or parts, any thread count: the rows are the same (section 4).
   - `WHOLE_CONFIRM` names each part's own block, for example `WHOLE_FIRST=32001 WHOLE_SEEDS=500 WHOLE_CONFIRM=32001-32500`.
   - Record the block in docs/56 section 10.
5. **If the lead does not want Sable to pay:**
   - Orr and Tess are already at the band's edge under g3h alone, so B on Sable only is the obvious next design.
   - It would need its own written reason and would count against this round's two candidates (docs/56 rule 4). Not read here.
