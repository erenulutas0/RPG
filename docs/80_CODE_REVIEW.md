# 80 - A review of the game's code (2026-12-15)

docs/73 task 34: bugs a player would meet, not style. Five sections, one PR each. This branch holds section (c). Sections (a) and (b) are
in their own PRs, and the lead joins the page as they merge.

## (c) Combat's rules

**No rule gives the player a wrong number on the phone.** The rules below were read end to end. They clamp, guard against re-entry and a
second death, and match the simulation:
- damage, armour, ward and guard, crits;
- splash, pulse, splinter and kill burst;
- burn, bleed, slow and heat;
- cooldowns, cards, tomes, overlevels and evolutions;
- relics, the Warden's slam, the pit and the altars.

The two findings are the class the repository already met (FloorDanger, the stamina budget). A float product cast to an int is rounded at
double precision by the Unity Editor's Mono, and at float precision by the phone's IL2CPP and by .NET. The Editor and the phone then
disagree on the same seed.

| # | Where | What would be seen | How sure | How checked | Fix |
|---|---|---|---|---|---|
| c1 | `Combat/HordeDirector.cs` `HordeRule.EffectiveTarget`, both overloads | The horde's target crowd one enemy apart between the Editor and the phone. Examples: the horde state at 7 kills in 10 spawns is 14 on the phone, 13 in the Editor; the boss room at 5 in 6 is 9 against 8. FloorDanger's own target had the cast; its boss branch returns this one | Likely: modelled float32 against double over kills and spawns 0-80 | `HordeDirectorTests` pins the phone's 14 and 9 | `(int)(float)(...)`, as FloorDanger |
| c2 | `Combat/WeaponRuntime.cs` `RollsCritical` | One Precision tome (0.04) gives a threshold of 400 on the phone and 399 in the Editor. A draw of exactly 399 crits on one and not the other. From then on the bleed, the splinter and the Riftblade's crit-gated features follow different strikes. 96 reachable crit sums differ this way | Likely: every sum of up to 8 picks computed both ways | `CombatStateTests.ACritChancesThresholdIsTheFloatsProduct` pins 400, 1200, 600 and 1100 | `CritThreshold(chance) => (int)(float)(chance * 10000)` |

**The tests cannot fail on .NET, and that is said plainly.** On .NET the product is already a float, so they pass before and after the
fix. They pin the phone's value, and in Unity's Editor they fail until the fix is in. Unity is not run here, so the lead's EditMode run is
the first time they fail-then-pass.

**What ships does not move.** On .NET and IL2CPP the cast is a no-op. The gate (docs/69 12.4) is byte-identical; see the PR.

**Looked at and left out, each refuted:**
- The simulation's burn tick without `isTick`: the Mirror guard filters by source, so the two behave alike.
- The bleed's wound: both sides use `BleedRule.WoundOf`.
- The Sigil's heat and the Bloom's bark: both sides use the same bodies.
- `FloorScaling.Gold`'s double rounding: the same on every platform, and no shipped modifier meets a .5 edge.
- The horde's experience shares: never at a .5 edge.
- Second Wind and a lethal hit: plausibly meant.
- `SetMaximum`'s comment against its trim: no caller lowers the maximum.
- Skills 2 and 3's gear cooldown: CombatSetup shortens them.
- The slam clock keeping a boss's tuning: re-tuned for each boss.
- Every card, tome, relic and weapon number checked against Strings.txt matches.

**What was read.**
- In full: the rules named above, ModifiableStat, StatModifier, UpgradeService, HeroStats, EvolutionRule, Overlevel, WeaponCard,
  RelicRuntime, ForgeService and RunState.
- Skimmed: FloorDanger, HordeDirector's rule part, GearStats, the Beaconkeeper's kit, Targeting, WardenSlamService, and the simulation's
  burn, bleed, Mirror, Bloom, Sigil, pit and slam paths.
- Not read:
  - the floors 3-5 rules: Astronomer, Choirmaster, Bell, Bell Thrall, Husher, Lens Stalker, Void Moth, Regent, Myrr, Thornling, Pollen;
  - HallSurge, Outworks beyond its casts, the open phase and open map, AshTide, Swarm;
  - PackMotion, the hero's stamina, dash and jump, Ember Mines, the Searing Lance;
  - the controllers.
