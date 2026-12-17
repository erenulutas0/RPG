# 82 - The boss band, by hero (2026-12-17)

docs/73 task 47. docs/77's lead note: the Vanguard, Ilya and Nix fight the gate bosses at 44-54 s (careful P50) on floors 2-5, while the three
docs/69 heroes fight every gate boss in 34-43 s. The task: read docs/70's g3h on the whole climb against today, and if g3h alone does
not bring the docs/69 heroes into the band, at most two per-hero gate-boss shares.

> **Status: stopped before the reads, on the lead's word (the weekly budget).** The levers, the research words and the tests are built
> and committed. The design reasons for both candidates are written (section 3). **Not read:** g3h on seeds 1-2000 (stopped after its
> first cell; no file written), either candidate, the default batch's byte gate for this commit, the full `dotnet test`. Nothing
> below is a verdict on g3h or on a candidate.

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

**Not read:**
- g3h on seeds 1-2000. It was stopped after its first cell, so no file was written.
- Either candidate.
- The bar's CIs, the fights under g3h and the pit's deaths beside them: all wait on those reads.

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

**Sizing, for both** (`E:/lead-tmp/t47/size.py`, not run on g3h):
- A fight is an overhead T0 plus the health over the rate the boss loses it.
- T0 per floor comes from today against g3h: T0 = (r T_today - T_g3h) / (r - 1), with r the shares' ratio.
- The share s on a part φ of the boss's damage gives T(s) = T0 + (T_g3h - T0) / (1 - φ (1 - s)).
- Each hero's s brings its shortest careful floor to 48 s under g3h.

## 4. To finish (the lead's commands)

On the exploration seeds, from `Tools/CombatChecks` (about 5.4 hours for g3h at 6 threads on a busy machine, about 2.7 per candidate):

    WHOLE_SEEDS=2000 WHOLE_LEVER=g3h+clock-ahead WHOLE_TAG=g3h- FOUNDRY_PARALLEL=6 FOUNDRY_OUT=<dir>/g3h \
      dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~WholeClimbResearch.TheWholeClimb"
    python E:/lead-tmp/t47/size.py E:/server-tmp/whole29/whole-climb.csv <dir>/g3h/g3h-whole-climb.csv 48
    WHOLE_HEROES=hero_bastion,hero_voltwright,hero_beaconkeeper WHOLE_LEVER="g3h+clock-ahead+sig=orr:S,tess:S,sable:S" ...  (and own=)
    python E:/lead-tmp/t47/band.py today=E:/server-tmp/whole29/whole-climb.csv g3h=<g3h csv> A=<A csv> B=<B csv> fill:A=g3h fill:B=g3h

`band.py` prints:
- completion by hero and cohort;
- docs/56's bar per cohort: the heroes together, and each hero alone, 90 % CI from 10,000 resamples of seeds;
- the gate fights by hero, cohort and floor;
- the pit's deaths, in the gate fights and elsewhere;
- what took the gate boss.

**The confirmation**, once a candidate is chosen: the fresh block **32001-35200**. That is 3,200 seeds, since the change is on from
floor 1 (docs/56 rule 1). It is the next fresh block in docs/56 section 10, the block docs/71 10.6 also earmarks for the whole climb.
Read today, `aa-f1`, `g3h` and at most two candidates, each once, with `WHOLE_CONFIRM=32001-35200`. Record the block in docs/56
section 10.
