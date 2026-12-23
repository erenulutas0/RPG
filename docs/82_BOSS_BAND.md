# 82 - The boss band, by hero (2026-12-17)

docs/73 task 47. docs/77's lead note: the Vanguard, Ilya and Nix fight the gate bosses at 44-54 s (careful P50) on floors 2-5, while the three
docs/69 heroes fight every gate boss in 34-43 s. The task: read docs/70's g3h on the whole climb against today, and if g3h alone does
not bring the docs/69 heroes into the band, at most two per-hero gate-boss shares.

> **Status: confirmed on the fresh seeds 32001-35200 and in the game (2026-12-23, section 9.8).** All six heroes' careful fights with all
> five gate bosses last 45-61 s, and no cohort pays for it. What follows is how it was found (2026-12-22, section 9).
> Floors 4-5's g3h frame is fitted: Nine's health share 4.4, the Astronomer's 3.7. On it, **candidate C** (g3h for everyone, and a
> gate-boss share of 0.75 on Sable alone) puts all six heroes' careful fights at 45-61 s on all five floors and passes docs/56 on
> every cohort. Candidate B passes too, at a higher cost to Tess and Sable. **The candidate to confirm is C** (section 9.5: the
> commands, the cost, and a paragraph for the owner) **together with floor 1's softer pit: section 9.6.**
> **C and the softer pit are what the game plays since section 9.7.**
> The first round (2026-12-17) is sections 1-8. Its candidate A failed the clumsy cohort. Section 8's advice is replaced by 9.5.

## 1. What is built

**In the simulation (`Tests/Support`; research only when this was written, since section 9.7 Sable's two are the game's):**
- Each docs/69 hero's kit has two new shares, 1 as built (Sable's 0.75 since section 9.7):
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
- `TheSharesAreOneAsBuilt` (since section 9.7 `TheBeaconkeepersSharesAreTheGamesAndTheOthersAreOne`).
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

## 9. The fit of floors 4-5 and the second round (2026-12-22)

### 9.1 Written before the reads

**The tools.** `Tools/BossBand/`: `read_parts.py` (the read in parts), `size.py`, `band.py`. They give sections 4-6's
numbers from the same CSVs (checked: the same tables, `band.py` with the deaths by floor added).

**The words.** `nine=S:H` and `astro=S:H` after `g3h` set one new floor's gate: the health share S, and the harm H on its blow and
its own weapon against today's.

**The fit's rule.**
- The health: with B on the docs/69 three, all six careful P50s inside 45-65 s on floors 4 and 5, with room at both edges. Of
  the shares that do so, the smaller one, since a longer fight costs careful deaths there (section 7).
- The harm: docs/70 section 7's rule for floors 1-3, 0.7 over the health's ratio. It is what 0.45 was for x1.5.

**The candidates of this round, two:**
- **B**, `own=orr:0.77,tess:0.68,sable:0.57`, as sized in section 6 (its sizing stands on floor 2, which the fit does not touch).
- **C**, `own=sable:0.75`: a share only for the hero whose fight is out of the band.
  - The reason: g3h alone already puts Orr and Tess inside (45.5-48.2 s on floors 1-3), and docs/70 section 14 took a P50 of
    45-46 s as in the band. B cuts both all the same, to stand at 48 s, and Tess's clumsy players pay 2.9 points for it.
  - So C leaves both as g3h leaves them, and brings Sable to where they stand: 45.5 s on the shortest floor (Tess's own),
    not 48. `size.py --target 45.5` gives Sable 0.754.
  - It should cost Sable about half of what B does, Tess and Orr nothing.
  - What it gives up: the three stay at the band's lower edge, about half of their fights inside.

### 9.2 The fit

**The runs before are still valid.** This code gives docs/77's rows for seeds 1-20 (`clock-ahead`, careful, six heroes) and section
5's g3h rows for seeds 1-40 (clumsy, six heroes): 360 climbs, every column the same. So today and g3h stay the reads of sections 2
and 4.

Careful P50 s (share inside 45-65 s), seeds 1-300, floor 4 then floor 5:

| Frame (health over today's) | Vanguard | Ilya | Nix | Orr | Tess | Sable |
|---|---|---|---|---|---|---|
| today, 3.5 | 49.9 (58 %) | 48.5 (55 %) | 52.7 (61 %) | 38.9 (26 %) | 38.7 (29 %) | 35.1 (12 %) |
| g3h, 5.3 (x1.51) | 68.8 (41 %) | 66.3 (43 %) | 69.7 (35 %) | 55.1 (64 %) | 53.5 (54 %) | 48.4 (56 %) |
| 4.6 (x1.31) | 62.0 (53 %) | 59.9 (54 %) | 63.2 (48 %) | 50.1 (61 %) | 48.1 (50 %) | 44.4 (43 %) |
| **4.4 (x1.26)**, B on the three | 58.8 (59 %) | 57.7 (58 %) | 61.7 (53 %) | 51.8 (64 %) | 50.6 (51 %) | 50.5 (58 %) |
| | | | | | | |
| today, 3.4 | 55.7 (52 %) | 54.2 (53 %) | 52.8 (51 %) | 41.7 (36 %) | 43.2 (44 %) | 41.1 (32 %) |
| g3h, 5.3 (x1.56) | 80.9 (21 %) | 80.4 (19 %) | 78.6 (25 %) | 63.4 (44 %) | 64.1 (43 %) | 61.3 (45 %) |
| 3.9 (x1.15) | 62.4 (47 %) | 60.2 (49 %) | 59.9 (48 %) | 47.6 (48 %) | 50.1 (47 %) | 46.8 (51 %) |
| **3.7 (x1.09)**, B on the three | 59.4 (48 %) | 59.1 (51 %) | 57.2 (51 %) | 50.2 (56 %) | 52.8 (47 %) | 53.7 (51 %) |

**Taken: Nine 4.4 with harm 0.56, the Astronomer 3.7 with harm 0.64** (`nine=4.4:0.56+astro=3.7:0.64`), chosen on seeds 1-300 from
two probes. With B every P50 stands at 50.2-61.7 s, the six together at 55.2 and 55.4 s. 4.6 and 3.9 also fit the band, but
stand nearer its top.

### 9.3 The reads

Seeds 1-2000, typical hands, four cohorts, the rule clock ahead (`clock-ahead`) so that they pair with docs/77's today:
- `fit`, the fitted g3h: six heroes, 48,000 climbs.
- B on it: the docs/69 three, 24,000. C on it: Sable, 8,000. The heroes a share does not touch are `fit`'s runs.
- No climb threw. On floors 1-3, `fit` and the new B are the first round's g3h and B in every floor and fight time, as they must
  be: the frame starts on floor 4.
- The candidates were fixed before the reads (9.1). A look at `fit` and B on seeds 1-500, to try the tables, changed nothing.

**B's sizing does not change.** `size.py` on `fit` gives 0.765 / 0.682 / 0.568 against 0.77 / 0.68 / 0.57.

**The careful gate fights**, P50 s (share inside 45-65 s), `fit` ; B ; C where they differ:

| Hero | floor 1 | floor 2 | floor 3 | floor 4 | floor 5 |
|---|---|---|---|---|---|
| Vanguard | 55.2 (75 %) | 52.7 (78 %) | 56.0 (69 %) | 58.4 (60 %) | 58.1 (52 %) |
| Ilya | 51.4 (68 %) | 52.0 (66 %) | 54.7 (70 %) | 56.9 (59 %) | 58.1 (52 %) |
| Nix | 52.9 (67 %) | 50.9 (68 %) | 57.8 (63 %) | 61.4 (53 %) | 55.9 (52 %) |
| Orr, `fit` and C | 46.6 (55 %) | 45.6 (52 %) | 47.5 (59 %) | 47.2 (54 %) | 45.6 (50 %) |
| Orr, B | 49.7 (64 %) | 48.4 (62 %) | 50.3 (66 %) | 50.4 (62 %) | 49.2 (54 %) |
| Tess, `fit` and C | 47.6 (59 %) | 45.5 (52 %) | 48.2 (57 %) | 45.5 (48 %) | 46.1 (43 %) |
| Tess, B | 51.1 (67 %) | 48.7 (62 %) | 51.5 (64 %) | 49.8 (52 %) | 52.2 (48 %) |
| Sable, `fit` | 43.9 (41 %) | 42.8 (39 %) | 43.7 (43 %) | 41.3 (34 %) | 43.2 (40 %) |
| Sable, B | 51.1 (70 %) | 49.2 (67 %) | 51.0 (64 %) | 50.0 (57 %) | 53.1 (53 %) |
| Sable, C | 47.3 (59 %) | 46.5 (55 %) | 47.4 (56 %) | 45.2 (48 %) | 48.5 (49 %) |

- The frame did its work: the Vanguard, Ilya and Nix stand at 56-61 s on floors 4-5, against 66-79 s under the first frame.
- Under `fit` alone Sable is out on every floor. Under B and under C all thirty P50s are in the band.
- C's three stand at its lower edge: six of their fifteen P50s are under 46.5 s, and Sable's floor 4 is 45.2 s (90 % CI
  44.7-45.8). B's lowest is 48.4 s.

**docs/56's bar against today, six heroes** (points, 90 % CI from 10,000 resamples of seeds):

| Read | careful | first-card | clumsy | standing (reported) |
|---|---|---|---|---|
| `fit` | +0.38 (+0.20 to +0.57) easing | +1.15 (+0.83 to +1.46) easing | +0.88 (+0.41 to +1.36) easing | +4.12 (+3.74 to +4.51) |
| B | +0.10 (-0.09 to +0.28) pass | +0.62 (+0.30 to +0.94) easing | -0.22 (-0.71 to +0.25) pass | +3.66 (+3.29 to +4.03) |
| **C** | +0.27 (+0.09 to +0.46) easing | +0.83 (+0.51 to +1.15) easing | +0.42 (-0.06 to +0.89) pass | +3.85 (+3.48 to +4.23) |

**The docs/69 three alone**, against today:

| Read | careful | first-card | clumsy |
|---|---|---|---|
| `fit` | +0.25 (+0.05 to +0.45) | +0.58 (+0.28 to +0.88) | +0.17 (-0.43 to +0.77) |
| B | -0.32 (-0.53 to -0.10) | -0.47 (-0.80 to -0.13) | **-2.05 (-2.68 to -1.45), under the bar** |
| **C** | +0.03 (-0.17 to +0.23) | -0.05 (-0.38 to +0.28) | -0.77 (-1.37 to -0.17), inside it |

**By hero, against today**:

| Hero | careful | first-card | clumsy | standing |
|---|---|---|---|---|
| Vanguard (all three reads) | +1.4 (+0.8 to +1.9) | +2.2 (+1.2 to +3.3) | +2.5 (+1.1 to +3.9) | +7.5 (+6.4 to +8.6) |
| Ilya (all three) | +0.1 (-0.1 to +0.2) | +1.7 (+1.1 to +2.2) | +2.4 (+1.1 to +3.6) | +4.8 (+4.0 to +5.6) |
| Nix (all three) | +0.1 (-0.5 to +0.9) | +1.2 (+0.1 to +2.3) | -0.1 (-1.2 to +1.1) | +7.4 (+6.3 to +8.5) |
| Orr, `fit` and C | +0.1 (+0.0 to +0.1) | +0.1 (-0.1 to +0.3) | +0.2 (-0.7 to +1.1) | +0.1 (+0.0 to +0.2) |
| Orr, B | +0.1 (+0.0 to +0.1) | -0.1 (-0.3 to +0.1) | +0.2 (-0.6 to +1.1) | +0.0 (-0.1 to +0.1) |
| Tess, `fit` and C | -0.1 (-0.2 to +0.1) | +0.5 (+0.2 to +0.9) | -0.2 (-1.5 to +0.9) | +1.3 (+0.9 to +1.8) |
| Tess, B | +0.1 (+0.0 to +0.1) | +0.4 (+0.0 to +0.7) | **-2.8 (-4.0 to -1.5)** | +1.2 (+0.8 to +1.8) |
| Sable, `fit` | +0.8 (+0.2 to +1.3) | +1.1 (+0.3 to +1.9) | +0.5 (-0.5 to +1.7) | +3.7 (+2.8 to +4.7) |
| Sable, B | **-1.1 (-1.7 to -0.4)** | **-1.7 (-2.5 to -0.8)** | **-3.6 (-4.8 to -2.6)** | +1.1 (+0.1 to +1.9) |
| Sable, C | +0.1 (-0.5 to +0.7) | -0.8 (-1.7 to +0.1) | **-2.2 (-3.4 to -1.2)** | +2.1 (+1.1 to +2.9) |

**Deaths on floors 4-5**, all six heroes, of 12,000 climbs a cohort (careful / first-card / clumsy): today 65 / 155 / 161; the first
g3h frame 112 / 159 / 161; `fit` 52 / 108 / 133; B 65 / 122 / 130; C 55 / 113 / 137. The fit takes back what the first frame cost.

**The pit.** The fit changes nothing: the pit kills on floors 1-3. Its deaths inside gate fights are 1,298 today, 1,589 under
`fit`, 1,626 under B and 1,610 under C, nearly all clumsy. That is g3h's cost, not a candidate's, and the completions above
already include it.

### 9.4 With the game's own clock

The reads above keep the rule clock ahead, to pair with docs/77. The shipped rule clock follows the horde (docs/71 section 18), and
the confirmation reads that. C with it, careful, seeds 1-500, six heroes (3,000 climbs): floors 1-3 the same; floors 4-5's P50s move
by -0.6 to +0.7 s; 2,952 climbs complete against 2,953. Every P50 stays in the band (45.4-61.9 s). Only the careful cohort was read
this way.

### 9.5 The candidate, its confirmation and its cost

**Confirm C**: `g3h+nine=4.4:0.56+astro=3.7:0.64+own=sable:0.75`.
- It meets the goal (every hero's careful P50 inside 45-65 s on every floor) with one hero's share, where B needs three.
- It passes with more room than B: the clumsy lower bound is -0.06 against -0.71, and the bar's is -1.5.
- It stays inside the bar on the docs/69 three alone, where B does not.
- **What B has over C** is the fights' place in the band: 48-53 s for the three instead of 45-49 s. If the lead wants that more than
  Tess's and Sable's clumsy completions, B passes the bar too. One of the two is confirmed, not both.
- **In doubt**: C's P50s near 45 s can read just under it on fresh seeds. That is a band miss of tenths of a second, not a balance
  fail. docs/56 decides on the completions; the band is reported.

**The commands** (docs/56 rule 1: 32001-35200, once; not run, the block is untouched). Three reads of 76,800 climbs: today, the A/A
and C. The fitted g3h alone is not read again: for five of the heroes C is that read.

    dotnet build Tools/CombatChecks -c Release -p:NuGetAudit=false -o <bin>
    python Tools/BossBand/read_parts.py <bin>/CombatChecks.dll <out>/today none --first 32001 --last 35200 --part 400 --confirm
    python Tools/BossBand/read_parts.py <bin>/CombatChecks.dll <out>/aa aa-f1 --first 32001 --last 35200 --part 400 --confirm
    python Tools/BossBand/read_parts.py <bin>/CombatChecks.dll <out>/C "g3h+nine=4.4:0.56+astro=3.7:0.64+own=sable:0.75" --first 32001 \
      --last 35200 --part 400 --confirm
    python Tools/BossBand/band.py today=<out>/today/whole-climb.csv aa=<out>/aa/whole-climb.csv C=<out>/C/whole-climb.csv

- Time: 230,400 climbs. Tonight's pace on a shared machine (80,000 in 4 hours) makes it 11-12 hours; docs/77's 9 threads on a free
  one, 6-7 (`--processes 9`). A stopped read goes on with the same command. Add `--normal N` where other work runs beside it.
- Pass: the `C` table's careful, first-card and clumsy rows, point at least -1.0 and lower bound at least -1.5.
- Then record the block in docs/56 section 10, whatever the verdict.

**What it costs whom**, against today:
- **Sable's clumsy players**: 2.2 points (699 -> 654 of 2,000 climbs). Sable's first-card players: 0.8, within noise. Careful: nothing.
- **Nobody else** loses anything measurable. The Vanguard and Ilya gain 2.4-2.5 points clumsy, the Vanguard 1.4 careful.
- **The hero who stands still gains 3.9 points** over the six heroes, from the bosses' softer blows. docs/70 section 14 already
  reported this for g3h. It is the largest effect, and a design question rather than a cost.
- **Everybody's fights are longer** by about 3-13 s a gate (careful P50s), and the clumsy die in the pit inside them more often.

**To ship it** after a pass, still to build:
- the five floors' gate knobs (Nine: share 4.4, blow 0.56, baton 2.5 x 0.56 = 1.4; the Astronomer: 3.7, 0.64, 0.64; floors 1-3 as
  docs/70 section 7);
- Sable's 0.75 in the scene, on the Bow and skills 1-3 against gate bosses. Today it is a research share in the simulation only.

**For the owner (Turkish):**

> Kat sonu patron dövüşleri üç kahramanda (Orr, Tess, Sable) fazla kısa sürüyor: 34-43 saniye. Hedefimiz 45-65 saniye. Önerim şu:
> patronların canı artsın ama daha hafif vursunlar; Sable'ın kendi yayı ve becerileri de patronlara dörtte bir daha az hasar versin.
> Simülasyonda bununla altı kahramanın dikkatli oyuncudaki tipik dövüşü beş katta da 45-61 saniye oluyor. Bedelini en çok Sable'ı
> dikkatsiz oynayan ödüyor: 100 denemede yaklaşık 35 yerine 33 kez bitiriyor. Diğer kahramanlarda ölçülebilir bir kayıp yok;
> yerinde duran oyuncu ise biraz rahatlıyor. Oyunda henüz hiçbir şey değişmedi. Sırada, daha önce kullanılmamış denemelerle tek
> seferlik bir doğrulama var (6-12 saat). Geçerse oyuna eklemeyi öneriyorum.

### 9.6 C and floor 1's softer pit together: the lead's read, and the one candidate to confirm (2026-12-22, 06:20-06:45)

docs/77 section 4 found that floor 1's pit at half its harm (0.1 -> 0.05) helps the clumsy a great deal. It moves the same players as C:
C's longer floor-1 boss fight raises their pit deaths, the softer pit lowers them. Two confirmations one after the other would need two
blocks and two nights, so the pair was read together first, on the research seeds, with `clock-ahead` as the reads it is paired with.

| Against today, points (90 % CI) | C | the pit alone | **both** |
|---|---|---|---|
| clumsy, six heroes, seeds 1-2000 | +0.42 (-0.07 to +0.90) | +11.50 (+10.93 to +12.08) | **+13.51 (+12.88 to +14.13)** |
| of them Sable | -2.25 (-3.35 to -1.20) | +16.20 (+14.75 to +17.70) | **+14.60 (+13.05 to +16.20)** |
| first-card, seeds 1-400 | (+0.83 on 1-2000) | +1.33 (+0.96 to +1.75) | **+2.54 (+1.75 to +3.29)** |
| careful, seeds 1-400 | (+0.28 on 1-2000) | +0.08 (-0.12 to +0.29) | **+0.58 (+0.12 to +1.04)** |

- **C's one cost is gone:** Sable's clumsy players finish 49.5 % of their climbs, 35.0 % today, 32.7 % with C alone.
- **The band holds:** the careful P50s of all 30 gate fights are 45.7-62.3 s (seeds 1-400).
- **Clumsy deaths on floor 1 fall from 29.4 % to 14.1 %.** That is a softer first floor for a beginner, wanted, but a design choice:
  the owner is asked.
- Not read with both: the standing cohort (C alone gives it +3.85, the pit alone +0.75).

**This replaces 9.5's third read.** Confirm the pair, once, on 32001-35200: `today` and `aa` as in 9.5, and

    python Tools/BossBand/read_parts.py <bin>/CombatChecks.dll <out>/both \
      "g3h+nine=4.4:0.56+astro=3.7:0.64+own=sable:0.75+pit1=harm:0.05" --first 32001 --last 35200 --part 400 --confirm

Pass as in 9.5. If the owner wants only one of the two, confirm that one instead: the block is read once.

### 9.7 In the game (2026-12-23)

The owner said yes to both (docs/95, decision 20), if the confirmation passes. The change was built beside the read and merged when it had
passed (section 9.8).

**What changed, and where**

| What | Before | Now | Where |
|---|---|---|---|
| Floor 1's Forge Warden: health share, blow, hammer | 10, 0.85, 0.85 | 15, 0.4, 0.4 | `Floor_EmberHalls.asset` |
| Floor 2's Glass Regent | 11, 7/11, 7/11 | 13.5, 0.36, 0.36 | `Floor_QuicksilverVaults.asset` |
| Floor 3's Myrr | 4.7, 1, 1 | 7.2, 0.46, 0.46 | `Floor_GloamGardens.asset` |
| Floor 4's Nine | 3.5, 1, baton 2.5 | 4.4, 0.56, baton 1.4 | `Floor_ChoirOfGears.asset` |
| Floor 5's Astronomer | 3.4, 1, sextant 1.5 | 3.7, 0.64, sextant 0.64 | `Floor_AshenObservatory.asset` |
| Floor 1's pit, of the hero's maximum | 0.1 | 0.05 (floors 2 and 3 keep 0.1, the glow stays 1.5 s) | `PitEruptionRule.FloorOne` |
| Sable's Bow on a gate boss | 1 | 0.75 | `BeaconkeeperRule.SignatureBossShare`, handed over in `BeaconkeeperKit.TakeUp` |
| Signal Flare, its splash, Piercing Volley, Scatter Shot on a gate boss | 1 | 0.75 | `BeaconkeeperRule.SkillsBossShare`, through `OnGateBoss` in `AbilityController` |

- The simulation carries the same floor numbers (`DescentSimulation`'s `FloorOneGateShare` and its neighbours), and the tests hold them to
  the assets. Sable's two shares are written once, in `BeaconkeeperRule`: the scene and the simulation both read them there.
- **The Astronomer's sextant is 0.64, not 0.64 of 1.5.** The lever sets the number itself, and that is what sections 9.2-9.6 read. The 1.5
  gave back what the moths ease (docs/72 section 8.11); it is gone from the game with this change.
- **The scene did not know the gate boss for skill 1** in a run without skills 2 and 3, so Signal Flare would have dealt all of its damage
  there. `CombatSetup.StartHeroKit` hands it over now.
- The arena and its server keep their own sealed tables. Nothing there moves.

**The words of `WHOLE_LEVER` now**
- `none` is this game. It used to be the game before it.
- `gates-before` is the game before: the five gates, the pit at 0.1 and Sable's shares at 1. Every read of docs/77 and of sections 1-9.6
  stood on it. It comes first, and the old word follows: the old `g3h` is `gates-before+g3h`, the old `own=tess:0.8` is
  `gates-before+own=tess:0.8`. The rule clock is still `clock-ahead`'s.
- A word that names a number still sets that number, whatever the game's own is (`nine=S:H` scales the 2.5 baton, as before).

**The same game, shown.** Rows of `whole-climb.csv`, byte for byte:
- `none` on this code against 9.6's words on main's code (`9d199f8a`), six heroes, careful, first-card, clumsy and standing, seeds 1-40:
  **960 of 960 climbs the same** (one MD5 for both files).
- `gates-before` on this code against `none` on main's code, seeds 1-10, on the Vanguard and Sable (four cohorts) and Ilya (careful,
  standing): 100 of 100 the same. The other parts were not read.
- 9.6's words after `gates-before` on this code against the same words on main's, seeds 1-10, on the Vanguard (careful, first-card,
  standing) and Sable (careful, clumsy): 50 of 50 the same.
- The comparison can fail: on seeds 1-10 all 240 climbs of the new game differ from the game before.

This is the simulation. In the scene the same numbers are held by tests that need Unity: `SableGateShareFlowTests` (new: the Bow, Signal
Flare and its splash, Piercing Volley, Scatter Shot, each on a gate boss and on a common enemy) and the ones that read the floors'
assets.

**From here on `none` is the confirmed game**, so 9.5's and 9.6's commands no longer read "today" with `none`: on this code "today" is
`gates-before`. The confirmation itself ran on the code before the change, where the old words hold. **To take one half back**: the pit is
the one line `PitEruptionRule.FloorOneHeroShare` (0.1 is as before); the rest is the bosses.

**Known and open**
- A kept climb opens only in a build of the same version name (`Application.version`; another build's checkpoint is dropped). Between two
  builds of one name it keeps the Bow's old share until it ends: the save carries each weapon's own share.
- The skill texts of Signal Flare, Piercing Volley and Scatter Shot give their damage without saying that a gate boss takes three quarters
  of it. Neither do Sable's role line ("The Bow hunts elites and bosses") and the Forge Bow's card. No text was changed: new wording
  waits for the owner's yes.

### 9.8 Confirmed on 32001-35200 (2026-12-23)

Three reads of 57,600 climbs each (six heroes; careful, first-card and clumsy; 3,200 seeds; typical hands) on 829f5209, the main line before
the change: `none`, the A/A `aa-f1` and 9.6's words. One candidate, read once. **It passes.**

| Cohort | Before | Now | Change, points (90 % CI) | The A/A | 9.6 expected |
|---|---|---|---|---|---|
| careful | 97.3 % | 97.8 % | **+0.54** (+0.38 to +0.71) | +0.10 (-0.10 to +0.31) | +0.58 |
| first-card | 84.8 % | 86.7 % | **+1.90** (+1.64 to +2.16) | -0.20 (-0.54 to +0.13) | +2.54 |
| clumsy | 58.8 % | 72.8 % | **+13.94** (+13.42 to +14.45) | -0.67 (-1.22 to -0.14) | +13.51 |

- **The bar:** the point at least -1.0 and the lower bound at least -1.5. All three are easings, which pass and are reported (docs/56 rule 3).
- **No hero pays.** Alone against before, careful -0.0 (Ilya) to +1.4 (Nix), first-card +0.1 (Orr) to +3.9 (Nix), clumsy +5.1 (Orr) to
  +17.9 (the Vanguard). Sable's clumsy players, C's one cost, finish 50.9 % of their climbs, 35.6 % before.
- **The band holds:** the careful P50s of all 30 gate fights are 45.3-60.6 s. Before, 10 of the 30 were in 45-65 s (34.4-54.8 s).
- **A beginner's first floor:** 13.5 % of clumsy climbs end on floor 1, 28.8 % before. The pit ends 1,674 of the 19,200 clumsy climbs, 3,046
  before.
- **A won climb** takes the careful 22.4 minutes, 21.7 before.
- **The easing is the size the owner was asked about** (decision 20: "58 to 72 of a hundred"), so docs/57's 60 % limit for the clumsy cohort
  gives way to it (docs/57 section 13.8).

**Outside the band, not gated** (section 9's goal names the careful cohort):
- first-card, seven of the 30 P50s, 43.0-44.6 s: Orr on floors 3-5, Tess and Sable on floors 3 and 4 (32.2-40.7 before);
- clumsy, six of the 30: Nine against Nix, Orr, Tess and Sable, 37.8-44.3 s (32.5-36.5 before), the Astronomer against Orr, 43.7 (40.7), and
  Myrr against Ilya, 65.3 (53.6).

**Left out:** the standing cohort, which 9.6's command had. docs/56 does not gate it. On seeds 1-2000 C alone gives it +3.85 points and the
pit alone +0.75; the pair was not read for it.

**The merged code is the confirmed game.** Seeds 32001-32040 again on 261b035c (six heroes, the three cohorts, 720 climbs), rows of
`whole-climb.csv` compared: `none` against this read's third file, 720 of 720 the same; `gates-before` against its first, 720 of 720; the two
games against each other, 7 of 720.
