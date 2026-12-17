# Where the Descent simulation spends its time (docs/73 task 26, 2026-12-15)

Task 26 asked for a faster `DescentSimulation`. It allowed changes only to `Assets/_Project/Tests/Support/` and
`Tools/CombatChecks/`, and required the output to stay byte-identical. That is not reachable: **about four fifths of the
time is in shipped scripts outside those files**. Even if the rest cost nothing, the run would be at most about 1.25 times
faster. This page shows where the time goes, so that a change to those scripts can be its own PR, with the gate's read before
and after (docs/73 6.1).

## How it was measured

No profiler is installed, and none may be downloaded. So a throwaway copy of the sources in `E:/server-tmp/prof` had
`Stopwatch` timers added around each call in `Frame`, `Encounter`, `TickHorde` and `PackMotion.Step`. The run was
`NewFloorsPlacedResearch.TheSixStageClimb` (the six-stage climb, `PLACED_VARIANTS=kept`, both shipped heroes, four cohorts,
20 seeds, `FOUNDRY_PARALLEL=1`): 9.96 million frames. The timers add about a tenth. The shares below are of the
instrumented frame time.

| Where | Share of a frame | Calls |
|---|---|---|
| `Frame` (all) | 100 % | 9.96 M |
| `Encounter` | 83 % | 9.86 M |
| `TickHorde` | 75 % | 9.74 M |
| **`PackMotion.Step`** (`Scripts/Combat`) | **71 %** | 9.29 M |
| - `FoundryPursuit.Target` (`Scripts/Art`), per body walked | **42 %** | 78.0 M |
| - `FoundryMap.Segment` (`Scripts/Art`), the body's step against the map | **14 %** | 77.9 M |
| - `PackMotion.Blocker` (the bodies in the way) | 4 % | 77.9 M |
| - `PackMotion.OrderLiving` | 1 % | 12.4 M |
| `Pilot` (the autopilot) | 7 % | 9.96 M |
| `MovePack` | 4 % | 9.86 M |
| The drops' pick-up | 2 % | 9.74 M |
| Every other step of `Frame` together | under 10 % | |

Uninstrumented, the same run takes 89-92 s on one thread: about 109,000 frames a second. Measured on the same machine at
`FOUNDRY_PARALLEL=6` with the binary of `origin/main` (`739bdd79`):

| Batch | Wall | Runs |
|---|---|---|
| Default batch, 2 floors (docs/69 12.4's command) | 149 s | 2,800 floor-1 runs plus the cohorts' 1,600 climbs |
| Default batch, 4 floors | 210 s | as above, deeper |
| P0a's Outworks probe | 94 s | 800 |
| Six-stage climb, 200 seeds, `shipped,kept` | 344 s | 3,200 climbs, 12,914 floors: about 9.3 climbs a second |

## What would make it faster (for the lead: shipped code, one PR each, the gate read before and after)

**Corrected by docs/73 task 48 (2026-12-17):** the two ideas of item 1 and the grid of item 2, as first written here, are
not exact. The struck text says why; section "What task 48 did" below has the exact forms and their measurements.

1. **`FoundryPursuit.Target` (42 %).** Every walking body calls it every sub-step. On each call it tests a straight line to its
   target and then a `FoundryMap.Segment` line of sight to each graph point that could still beat the best so far. The cost
   table is rebuilt whenever the hero moves 0.25 u, which at 3.5 u/s is about every fourth frame. Bodies in a pack stand
   close together and ask the same question each frame. Two ideas, **neither exact**:
   - ~~keep the last `(chosen, x, y)` per body and reuse the choice while the body has not crossed a cell~~. The choice is
     the graph point with the least distance from the body plus the point's cost, among those a 0.6 square swept from
     the body's exact position can reach. Two positions inside one cell have different distances, and near the pit's or
     an island's corner different lines of sight, so they can choose different points;
   - ~~precompute, per map cell, which graph points are visible~~. Not exact either, even with the same `Segment` call:
     `Segment` sweeps the square from the body's exact position, and the answer from one point of a cell is not the answer
     from every point in it.
2. **`FoundryMap.Segment` (14 %, plus most of item 1's cost).** A line against the map's shapes. ~~A coarse grid of the
   blocked cells, used to answer "free" before the exact test, keeps the answer exact~~: nothing proves it. `Segment`'s
   answer is a float walk over the rooms' intervals, with a 1e-6 allowance at each seam and the court's corner cuts; a grid
   that answers "free" in its place would have to agree with that walk's rounding at every seam it crosses. The exact form
   runs the other way round: skip only the slab tests that provably answer "no" (below).
3. **`PackMotion`'s rest (5 %).** `OrderLiving` recomputes each body's distance at every comparison of its insertion sort.
   Computing it once per body gives the same order in .NET and on the phone (IL2CPP). In the Editor's Mono a distance kept
   in an array is a float, while the comparison it replaces may be made in wider arithmetic, so a near-tie could be ordered
   differently there. Not done: it is 1 %.

Nothing in `Tests/Support` comes near these. The largest piece there, `Pilot`, is 7 %.

## What task 48 did (docs/73 section 7, 2026-12-17)

One shipped file changed, `Scripts/Art/FoundryMap.cs`, with a test beside it. No float expression was moved or regrouped:
each change only skips work whose answer is already known, so .NET, the phone and the Editor's Mono each give the answers
they gave before.

1. **A broad phase in `Segment`.** `Segment` sweeps a square: a slab test against each island, then a line from each of the
   square's four corners through every room and the bridge (`Line`, an interval walk). Now the square's bounds are
   compared with each box first:
   - an island, or a room, or the bridge, that the bounds miss by `BroadRelief` (0.01) or more is skipped: its slabs would
     answer "no";
   - a square that lies `BroadRelief` inside one room (with, for the court's four rooms, its corner cuts) or inside the
     bridge passes all four lines at once (`Whole`): that box's slabs would answer "yes" and leave the walk's entry at 0
     and its exit at 1, so its first pass reaches 1 and every line answers true.

   Why this is exact: when both ends of a line lie 0.01 or more beyond a slab, the entry `Slab` computes lies past 1, or its
   exit below 0, by 0.01 over the line's length - at least 2.4e-6 inside `BroadBound` (1,024 units) - and rounding moves
   them by under 2e-7, in floats or in Mono's wider arithmetic. When both ends lie 0.01 or more inside, the entry and the
   exit stay where they were by the same bound. The bounds the broad phase reads are those of the very values the slabs
   start from and run to, up to a few ulps. Coordinates past `BroadBound` and margins outside 0 to 1,024 skip nothing.
   `FoundryMapTests.TheBroadPhaseNeverChangesAnAnswer` asks 40,000 queries with the broad phase on and off: long lines,
   steps, points, and lines along every room's, island's, corner cut's and the bridge's edges within 0.03 of where it
   decides, the channel open and shut. It finds no difference; a relief of -0.005, or a `Whole` that forgets the corner
   cuts, fails it at once.

   The task asked for the islands; the rooms take the same proof and are where the work was. Counted in throwaway copies,
   before and after (the reports of these runs are byte-identical too):

   | | Six-stage climb, 10 seeds, `kept`, one thread | Default batch, 20 seeds, 2 floors |
   |---|---|---|
   | `Segment` calls | 81.8 M | 164.7 M |
   | Squares passed whole, no slab at all | 49.2 M of the 70.0 M past the islands (70 %) | 107.5 M of 147.4 M (73 %) |
   | `Line` walks | 259.3 M before, 62.4 M after | 556.2 M before, 126.0 M after |
   | Room tests in those walks | 2,205 M before, 298 M after (-86 %) | 4,646 M before, 578 M after (-88 %) |
   | Island tests reaching the slabs | 522 M before, 30 M after (-94 %) | 1,096 M before, 47 M after (-96 %) |

   A `Segment` alone, timed over 100,000 queries like the game's (steps, short and long lines on the floor; best of nine,
   three runs each): 440-530 ns of CPU before, 156 ns after.

2. **The cheapest test first.** `Segment`'s tests are pure, so they now run islands, channel, then the four lines. Only the
   scene's Outworks opens the channel, so the simulation is unchanged by this; the scene skips the lines where the channel
   blocks.
3. **Not done, measured: the hero-visibility row memoised per thread.** It would be exact, but it would almost never be
   used. A pack rebuilds its cost row only when the hero has moved 0.25 since that pack's own last rebuild: on 0.8 % of
   `Target`'s calls in the six-stage climb and 0.6 % in the default batch (87.6 % and 90.7 % of the calls see their point
   straight and return after one `Segment`). Only 1.1 % of the rebuilds are at the hero position of the thread's previous
   rebuild (1.2 % against its last four). The rebuilds' 36 `Segment`s each are 6-8 % of all `Segment` calls, and a memo
   would save about a hundredth of that.
4. **Not done, other reasons.** `PackMotion.Blocks` testing the spacing before `IsAlive`: the order is free in .NET, but it
   keeps the float `apart` alive across an interface call, and whether the Editor's Mono then stores it narrower cannot
   be shown from here; it is about 1 %. `Target` testing `_cost[i] >= best` before the square root: exact (a distance is
   never negative), but it saves a few tenths of a second a run. `Slab` forced inline: free in .NET, but Mono would then
   keep its arguments wide, which could change the Editor's answers.

### The gate before and after

docs/69 12.4's reports, from a binary built at `origin/main` (`0dc0a7b4`) and one built at this change, each with its own
`FOUNDRY_OUT` (`E:/lead-tmp/t48/run.sh`, a copy of the worker's `E:/server-tmp/perf/run.sh`; `compare.sh`):

| Report | Before / after |
|---|---|
| 2 floors: `foundry-batch.csv` (1,096,948 bytes), `foundry-batch-floor2.csv` (137,739), `foundry-cohorts-floor2.csv` (533,288), `foundry-cohorts.md` (8,116), `foundry-gate.md` (11,947) | byte-identical |
| 4 floors: the same five (`foundry-cohorts.md` 18,918 bytes there), `foundry-cohorts-floor3.csv` (501,424), `foundry-finale.csv` (361,145), `foundry-finale.md` (8,036) | byte-identical |
| P0a: `outworks-p0a.csv` (111,946) and `outworks-p0a.md` (7,554) | byte-identical |
| Six-stage climb, `shipped,kept`, 200 seeds: `placed-climb.csv` (1,054,465) | byte-identical |
| `foundry-batch.md` (2 and 4 floors), `placed-climb.md` | identical but the date line, the batch table's `Wall s` column and the climb's minutes |

The batch and P0a reports are from this commit's binary. The six-stage climb's run with this commit's binary was stopped
for time; the climb above is from the same code one step earlier, which differed only in how the test reaches the full
test (a static switch, since replaced by `SegmentInFull` because `ClimbCheckpointTests.TheGamesMutableStaticsAreKnown`
refuses a new mutable static). The ten-seed six-stage climb and the 20-seed default batch of the counting copies are
byte-identical to their before-runs as well.

### Times

The machine was shared with other agents' runs the whole time, so the before and after binaries ran side by side, each
step at the gate's `FOUNDRY_PARALLEL=6`; a monitor read each test host's processor time every two seconds. Two paired
repeats were run before the lead stopped the work (the first with the static-switch build of the same code); medians of
two are their means, so both are given:

| Step | Wall s before | Wall s after | CPU s before | CPU s after | After / before (CPU) |
|---|---|---|---|---|---|
| Default batch, 2 floors | 605, 474 | 324, 271 | 1,106, 1,085 | -, 555 | 0.51 |
| Default batch, 4 floors | 753, 713 | 406, 382 | 1,569, 1,572 | 786, 796 | 0.50 |
| P0a's Outworks probe | 284 | 140, 156 | 553 | 300, 296 | 0.54 |
| Six-stage climb, 200 seeds | 1,098 (not paired) | 773 | - | 1,476 | - |

About twice as fast in processor time, and 1.8-1.9 times in wall time beside the same load. A probe of one thread each
(ten seeds, `kept`) puts `FoundryPursuit.Target` at 43 % of the run before and 42 % after, the step's own `Segment` at 15 %
before and 7 % after: what is left in `Target` is mostly its long lines of sight to the graph's points, which cross rooms
and so get no whole-square pass.
