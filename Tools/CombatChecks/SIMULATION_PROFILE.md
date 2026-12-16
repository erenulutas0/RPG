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

1. **`FoundryPursuit.Target` (42 %).** Every walking body calls it every sub-step. On each call it tests a straight line to its
   target and then a `FoundryMap.Segment` line of sight to each graph point that could still beat the best so far. The cost
   table is rebuilt whenever the hero moves 0.25 u, which at 3.5 u/s is about every fourth frame. Bodies in a pack stand
   close together and ask the same question each frame. Two ideas:
   - keep the last `(chosen, x, y)` per body and reuse the choice while the body has not crossed a cell;
   - precompute, per map cell, which graph points are visible.

   Either must give the same target bit for bit. The second is exact if the cell test is the same `Segment` call.
2. **`FoundryMap.Segment` (14 %, plus most of item 1's cost).** A line against the map's shapes. A coarse grid of the blocked
   cells, used to answer "free" before the exact test, keeps the answer exact and skips most of the work.
3. **`PackMotion`'s rest (5 %).** `OrderLiving` recomputes each body's distance at every comparison of its insertion sort.
   Computing it once per body gives the same order with fewer multiplications.

Nothing in `Tests/Support` comes near these. The largest piece there, `Pilot`, is 7 %.
