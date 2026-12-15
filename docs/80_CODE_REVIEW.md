# 80 - A review of the game's code (2026-12-15)

docs/73 task 34: bugs a player would meet, not style. Five sections, one PR each. This branch holds section (d); sections (a), (b) and (c) are
their own PRs, and the lead joins the page as they merge.

## (d) Core's services: where the scene and the simulation could part ways

### d1. The new floors' rule clock ran ahead of the scene's (sure on the code; its size below)

**The scene.** The bell, the ash tide, the Husher's due time and the Astronomer's called tide step on the floor's horde clock
(`EncounterController.FloorClockSeconds`, the horde director's `Seconds`):
- `BellService.StepFrame` and `AshTideService.StepFrame` run only while `encounter.IsHordeActive`.
- That clock stands still in the Forge, the descent's delay, the walk out of the gate, an open choice and the boss's reveal.

**The simulation.** `DescentSimulation.NewFloors.cs` `StepNewFloor` added a step to `_ruleClock` on every frame but the run's end, death, a
choice and the reveal. So it also ran through the Forge, the descent and the walk out of the gate. It disagreed even with the simulation's own
horde clock, which does stop there.

**What follows.**
- On floors 4 and 5, which are entered by a descent and have a Forge, the simulation's bell tolled about one second early after the descent, and
  about two after the Forge. A whole 2 s warning window.
- The ash's last minute no longer met the gate.
- The bell could still toll and strike, and the ash drain, during the walk out of the gate.
- Every placed-floor reading of the bell and the ash (tolls, struck, taken, tides, the Husher's spawns, and the deaths they cause) describes a
  slightly harsher floor than the scene plays.

**Fix, behind a lever.** `FoundryLevers.RuleClockFollowsHorde`, off by default: with it, the rule clock steps only on the frames the horde's clock
steps. It is a lever, not a change of the default, because turning it on moves the six-stage climb's numbers (the gate's `six` reading). docs/73
6.1 says what ships must not move without the lead. The size, lever off against on, is in the PR.

**Tests** (`Tools/CombatChecks/CodeReviewCoreTests.cs`):
- `TheBellsClockIsTheHordesWithTheLever` failed before the guard: rule 16.02 s against horde 15.03 s at the Choir's first toll, the descent's
  second. It passes after: within three frames.
- The two frames left are the horde's clock stepping on a frame or two the rule does not. This is not chased further.
- `WithoutTheLeverTheRuleClockRunsAhead` pins today's default, so taking the lever is a decision someone sees.

### d2. Four services have no script order against the weapons (possible, low)

AltarService, PitEruptionService, BellService and AshTideService carry no `DefaultExecutionOrder`. They share order 0 with AttackController,
where Unity leaves the order open. The simulation always steps them after the weapons.

On a frame where a pit or bell kill and a weapon's strike meet, the scene may apply them the other way round. An altar's choice freezes time
only from the next frame, so strikes land either way.

`TheScenesScriptOrderIsTheSimulations` pins these against -40/-39/-38 only, and not Bell or AshTide at all. This is scene-only code, which
`Tools/CombatChecks` does not compile, so **not fixed**. Giving them an order after AttackController, and an EditMode pin, is the lead's.

### Looked at and left out, each refuted
- **The ash's floor length:** 0 reads as the horde's target in the scene and as endless in the simulation. Unreachable: the placed floors set
  180 s.
- **OpenMapPilot's `(int)(x * Unit + .5f)`:** constants only, folded at compile time, the same everywhere.
- **DevelopmentAutopilot's copies of the pilot's constants:** equal, and pinned in `FoundrySimulationSceneValueTests`.
- **Myrr's plant timing:** both clocks pass through the reveal, neither through a choice.
- **The checkpoint's order** (secure gold, leave, clear mines, descend), **the floor-clear sweep**, **the pit's, altar's and Warden's guards**,
  **the Regent's and Myrr's levers**: equal on both sides.

### What was read
- **In full:** AltarService, PitEruptionService, MirrorGuardService, GloamService, RunState, RunPause, RunSeeds, WardenSlamService, and the code
  of BellService, AshTideService and NewFloorEnemyService.
- **Skimmed:**
  - scene: CombatSetup, DevelopmentAutopilot, OpenMapPilot, EncounterController's Update and TickHorde;
  - simulation: Foundry's frame, descent, horde, Forge and gate, and the new floors' and their enemies' steps.
- **Not read:** the profile and gear services, the perf probes, the footwork rules, the Outworks pilot, and the simulation's hero, weapon,
  finale and open-map partials.
