# Mutants (docs/73 tasks 39 and 45)

A mutation tool of our own, no package. On a copy of the repository (never the worktree) it changes one operator, constant
or boolean in a pure rule's file, builds `Tools/CombatChecks`, runs the tests that cover the folder, and reports what still
passes: the mutants no test kills.

    dotnet run --project Tools/Mutants -c Release -- --source E:/Cryptforge-server --work E:/server-tmp/mutants
        --folder Assets/_Project/Scripts/Arena --filter "FullyQualifiedName~Arena|FullyQualifiedName~Duel"
        [--max 60] [--seed 39] [--out E:/server-tmp/mutants-arena.md] [--fresh]
    dotnet test Tools/Mutants/Tests -c Release

**Options** come in any order, as `--name value` or `--name=value`; `--fresh` is a switch and takes nothing after it. An
unknown name, a missing value, a stray word or an option given twice stops the tool before it touches anything.

**The work copy** holds the parts the CI workflow checks out (`Copy.Parts`; `Tools/Economy` joined them for the Anvil's
parity test). Every run checks it against the source file by file, length then SHA-256: a file that differs is copied
again, one the source no longer has is deleted, and the run prints the counts. So a copy left behind by an older run, or a
file a killed run left mutated, is mended before the baseline build. `--fresh` deletes the copy first. While a mutant is
in place its file's original bytes are held: they go back after the mutant's test, on Ctrl+C and on the process's exit.

**The files it mutates** are the folder's files that `CombatChecks.csproj` compiles: its `<Compile Include>` items, files or
patterns with `*`, `?` and `**`, less their `Exclude` and the `<Compile Remove>` items, in the project's order.

**The filter** matters: a mutant survives every test the filter leaves out. Task 39's run read `UpgradeService.cs:514` as a
survivor with a Progression filter, while `DescentSeedTests` (compiled, not in the filter) would have killed it.

## The survivors marked "one more look" (task 45, 2026-12-17)

Each was applied by hand on a copy of main and the tests run against it.

| Survivor | Verdict |
|---|---|
| `BellThrallRule.cs:196`, `WasInside = false` to `true` after a ring | **Killed** by `MutantsCombatTests.AGoneRingLeavesNothingBehind` (`Failed: 1` on the mutant). No caller reads `WasInside` outside a ring today (the simulation reads it on `Rang`, just set), so the mutant changed nothing a player sees; the test holds the property to its word. |
| `UpgradeService.cs:514`, `i < width` to `i <= width` | **Killed** by `MutantsProgressionTests.AnOfferIsNoWiderThanThePoolsWidth`. **Not a bug:** main has `<`. The mutant would offer, outside category mode, the card one past `UpgradePool.WidthAt`: the sixth authored card in a Descent below level 12. In category mode (the foundry as it ships) the width is the whole pool and the two are the same rule. |
| `DuelCore.cs:567` (832 on today's main), the Ward's `return false` to `return true` | **Not equivalent; a test proposed below, not added** (task 41 is changing the arena's core). The mutant spends a careful side's Cinder Ward whenever its clock comes round, warded or not. On the shipped table (v2) Ilya was always under 70 % by then in the tried seeds, which is why it survived; on v3 it shows: Ilya against Bastion, seed 1, round 1, tick 643, a careful Ward at 562,092 of 799,200 (70.3 %). Main is right; nothing to fix. |
| `AnvilTable.cs:26` (task 39's kill) | **Now a parity check:** `MutantsProgressionTests.TheAnvilsTablesAreTheEconomyModels` reads `Tools/Economy/gear_economy.py`'s `BASE_CHANCE`, `PITY_STEP`, `PITY_CEILING`, `GOLD`, `MATERIAL`, `SALVAGE_GOLD`, `SALVAGE_EMBER`, `SEAL_BONUS`, `SEALS_PER_STRIKE` and `HAMMER_MAX_LEVEL` from the model's source and compares each with `AnvilTable`. A change on either side alone fails it (tried: a material amount, a melt-down's gold, the model's +9 gold). The CI workflow's sparse checkout now holds `Tools/Economy`. |

### The proposed test for the Ward (for `MutantsArenaTests`, after task 41)

It passes on main and fails on the mutant (`Failed: 1`). It needs `using System.Linq;`.

    // DuelCore.cs:832 (Use, the Ward): a careful side raises its Cinder Ward only when hurt - under
    // DuelRules.CarefulHealthPermille of its arena health, read from the log as DuelReplay reads it - and never at a
    // higher share as its clock comes round. Every table that deals the Ward, every foe, both of the foe's policies.
    [Test]
    public void ACarefulWardWaitsUntilTheSideIsHurt()
    {
        int wards = 0;
        foreach (ArenaRules rules in new[] { ArenaRules.Current, ArenaRules.SixHeroes, ArenaRules.SharedWeapons })
        {
            ArenaFighter Fighter(ArenaHero hero, ArenaPolicy policy) => ArenaResolver.Resolve(ArenaBuild.Ranked(hero.Id,
                hero.StartingWeaponId, hero.SkillIds, policy, rules.RankedPool(hero).Take(rules.RankedLines), rules.Version), rules);
            foreach (ArenaHero warded in rules.Heroes.Where(h => h.SkillIds.Contains(ArenaRules.CinderWard)))
            foreach (ArenaHero foe in rules.Heroes)
            {
                for (int seed = 1; seed <= 10; seed++)
                {
                    var log = new DuelLog();
                    DuelCore.BestOfThree(Fighter(warded, ArenaPolicy.Careful), Fighter(foe, (ArenaPolicy)(seed % 2)), seed, log);
                    long max = 0, health = 0;
                    foreach (DuelEvent e in log.Events)
                    {
                        if (e.Kind == DuelEventKind.RoundStart && e.Side == 0)
                            max = health = e.Value;
                        if (e.Side == 1 && (e.Kind == DuelEventKind.Strike || e.Kind == DuelEventKind.Hit ||
                                            e.Kind == DuelEventKind.Burn || e.Kind == DuelEventKind.Bleed))
                            health -= e.Value;
                        if (e.Kind == DuelEventKind.Skill && e.Side == 0 && e.Effect == ArenaEffect.CinderWard)
                        {
                            Assert.That(health * 1000, Is.LessThan(max * DuelRules.CarefulHealthPermille),
                                $"v{rules.Version}, {foe.Id}, seed {seed}, round {e.Round}, tick {e.Tick}: a careful Ward at {health} of {max}");
                            wards++;
                        }
                    }
                }
            }
        }
        Assert.That(wards, Is.GreaterThan(0), "the careful Ward is raised");
    }
