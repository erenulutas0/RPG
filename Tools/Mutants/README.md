# Mutants (docs/73 tasks 39, 45 and 55)

A mutation tool of our own, no package. On a copy of the repository (never the worktree) it changes one operator, constant
or boolean in a pure rule's file, builds `Tools/CombatChecks`, runs the tests that cover the folder, and reports what still
passes: the mutants no test kills.

    dotnet run --project Tools/Mutants -c Release -- --source E:/Cryptforge-server --work E:/server-tmp/mutants
        --folder Assets/_Project/Scripts/Arena --filter "FullyQualifiedName~Arena|FullyQualifiedName~Duel"
        [--max 60] [--seed 39] [--out E:/server-tmp/mutants-arena.md] [--skip "FootworkRule.cs;*Pilot.cs"] [--fresh]
    dotnet test Tools/Mutants/Tests -c Release

**Options** come in any order, as `--name value` or `--name=value`; `--fresh` is a switch and takes nothing after it. An
unknown name, a missing value, a stray word or an option given twice stops the tool before it touches anything.

**The work copy** holds the parts the CI workflow checks out (`Copy.Parts`; `Tools/Economy` joined them for the Anvil's
parity test). Every run checks it against the source file by file, length then SHA-256: a file that differs is copied
again, one the source no longer has is deleted, and the run prints the counts. So a copy left behind by an older run, or a
file a killed run left mutated, is mended before the baseline build. `--fresh` deletes the copy first. While a mutant is
in place its file's original bytes are held: they go back after the mutant's test, on Ctrl+C and on the process's exit.

**The files it mutates** are the folder's files that `CombatChecks.csproj` compiles: its `<Compile Include>` items, files or
patterns with `*`, `?` and `**`, less their `Exclude` and the `<Compile Remove>` items, in the project's order. `--skip`
leaves out the files it names (file names, `;`-separated, with `*` and `?`): task 55 left out `Core/`'s development
autopilot, which only the long simulations measure.

**The filter** matters: a mutant survives every test the filter leaves out. Task 39's run read `UpgradeService.cs:514` as a
survivor with a Progression filter, while `DescentSeedTests` (compiled, not in the filter) would have killed it. Task 55
named the covering classes one by one - every class whose file names the folder's types - and dropped by `Name!~` only the
few tests that take tens of seconds (the arena's byte-by-byte save cases take ten minutes each).

**The work folder's name** matters too. NUnit's adapter reads `FullyQualifiedName~word` as a match on a test's full name or
on any suite above it, and the assembly's suite is named by the test DLL's full path: a filter word that stands in that path
(case counts) selects every test, and its `!~` drops every test, so the baseline and every mutant pass on no test at all. A
copy at `E:/lead-tmp/m55/Localisation` ran 218 tests for a Localisation filter of 18. The tool now refuses such a filter
before it starts (`Filter.WordsInPath`); `Name~` and the other properties hold no path.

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

## Task 55: Localisation/, Analytics/, Monetisation/, Core/'s pure rules (2026-12-17)

Seed 55, a sample of 60 a folder, the filter wide (below). Stopped by the lead when the week's budget ran out: Analytics at 57
of its 60, Core at 38. Every kill below was checked by hand on a copy (the mutant applied, `Failed: 1` on its test, the rest
passing) but six whose check the stop cut short - `RunTelemetry.cs:1714` and `:1762`, `RewardOfferCoordinator.cs:183`, `:272`
and `:277`, `ProfileGear.cs:310`: their tests pass on main and fail on the mutant by reading, not yet by a run. The tests are `Tools/CombatChecks/Mutants{Localisation,Analytics,Monetisation,Core}Tests.cs`. "Open" is a survivor
not yet looked at closely: it needs a test or a word, not a fix. `||` is written `\|\|` in the tables.

### Localisation/: 60 of 397 mutants, 59 built, 40 killed, 19 survived

Filter: every class whose file names Loc, LocTable, LocFormat, RichText, ContentKeys or LocText (11 classes), less the 39 s climb cut.

| Survivor | Change | Verdict |
|---|---|---|
| `ContentKeys.cs:23:24` | `false` -> `true` | Equivalent: the first gap is read only once a letter is in, and the slug is still "room." then (Length > 5 fails) |
| `ContentKeys.cs:35:29` | `&&` -> `\|\|` | Killed: ACapitalInsideAWordJoinsItInARoomsKey |
| `Loc.cs:189:32` | `1` -> `2` | Killed: TurkishLowerCaseKeepsTagsWhole |
| `Loc.cs:205:30` | `\|\|` -> `&&` | Killed: AFallbackWithNoWarnSaysNothing (the mutant throws on a Turkish fallback with no Warn) |
| `LocFormat.cs:29:66` | `0` -> `1` | Killed: APlaceholderKeepsAOneLetterFormat |
| `LocFormat.cs:38:39` | `<` -> `<=` | Killed: ATemplateThatStartsWithAnOpenBraceIsMalformed |
| `LocFormat.cs:43:63` | `16` -> `17` | Equivalent: a StringBuilder's starting capacity |
| `LocFormat.cs:115:42` | `0` -> `1` | Equivalent: a colon at 0 leaves an empty name, refused by IsName either way |
| `LocFormat.cs:147:37` | `\|\|` -> `&&` | Killed: AnIndexedPlaceholderWithOnlyNamedValuesIsNotFilled (the mutant throws) |
| `LocFormat.cs:175:67` | `>` -> `=` | Equivalent: an empty format and null are the same "G" for every IFormattable the game writes |
| `LocTable.cs:155:31` | `2` -> `3` | Killed: AnEmptyQuotedCellIsEmpty |
| `RichText.cs:22:47` | `>=` -> ` >` | Killed: TheMaterialTagIsATag |
| `RichText.cs:30:26` | `<` -> `<=` | Killed: ATagCutAtTheTextsEndIsNoTag (the mutant reads past the end) |
| `RichText.cs:48:31` | `<` -> `<=` | Equivalent: TagLength is 0 at the text's end |
| `RichText.cs:60:46` | `==` -> `!=` | Killed: TheTagChecksNameTheFault |
| `RichText.cs:60:49` | `0` -> `1` | Killed: TheTagChecksNameTheFault |
| `RichText.cs:69:31` | `1` -> `2` | Equivalent: TryTags reads the tag's '>' again, which starts no tag |
| `RichText.cs:83:68` | `<=` -> `<` | Killed: TheTagChecksNameTheFault |
| `RichText.cs:103:20` | `false` -> `true` | Killed: AnUnlistedNameIsNoTag |

### Analytics/: 57 of 793 mutants, 53 built, 39 killed, 14 survived

Filter: every class whose file names the folder's types (17 classes), less the arena's byte-by-byte save cases.

| Survivor | Change | Verdict |
|---|---|---|
| `FileTelemetryStore.cs:239:28` | `false` -> `true` | Equivalent: a missing file is opened empty, and the torn line's newline is written only after length > 0 |
| `FileTelemetryStore.cs:279:119` | `1` -> `2` | Equivalent: every write is flushed (Write), so the buffer's size changes nothing |
| `LifetimeCountersStore.cs:196:51` | `0` -> `1` | Killed: ACountTheFileLeavesOutReadsAsNone |
| `RunTelemetry.cs:266:46` | `>` -> `=` | Equivalent: a start floor of 1 is 1 either way |
| `RunTelemetry.cs:901:22` | `>` -> `=` | Equivalent: adding 0 gold |
| `RunTelemetry.cs:970:56` | `0` -> `1` | Killed: ARefusalWritesACooldownUnderASecond |
| `RunTelemetry.cs:1219:25` | `false` -> `true` | Killed: ANewRoomClosesTheWaveTheRoomBeforeLeftOpen |
| `RunTelemetry.cs:1551:26` | `0` -> `1` | Killed: ALineOfTheStartingWeaponNamesIt |
| `RunTelemetry.cs:1677:26` | `0` -> `1` | Killed: EveryKindTheRunBankedIsLogged |
| `RunTelemetry.cs:1714:89` | `0` -> `1` | Killed: AStrikeWithoutMaterialWritesACountOfNone |
| `RunTelemetry.cs:1753:27` | `\|\|` -> `&&` | Equivalent: unsubscribed before _disposed is set, and the Anvil raises LineAdded only with an owned piece |
| `RunTelemetry.cs:1762:35` | `==` -> `!=` | Killed: AMeltedPieceIsLogged |
| `SessionClock.cs:154:75` | `0` -> `1` | Open: a return without a trip would report an ended length of 1; a test would state it |
| `TelemetryLog.cs:41:35` | `<` -> `<=` | Open: a buffer of one event would be refused |

### Monetisation/: 60 of 447 mutants, 58 built, 39 killed, 19 survived

Filter: every class whose file names the folder's types (9 classes), less the arena's byte-by-byte save cases.

| Survivor | Change | Verdict |
|---|---|---|
| `AdCounters.cs:25:69` | `/` -> `*` | Killed: TheShowRateIsTheShowsOverTheMatches |
| `EntitlementCache.cs:48:26` | `0` -> `1` | Killed: AProductSwappedForAnotherIsAChange |
| `EntitlementCache.cs:159:58` | `0` -> `1` | Killed: ACacheWithoutItsVersionIsNotRead |
| `EntitlementService.cs:157:28` | `false` -> `true` | Killed: APurchaseNotCompletedRaisesNoChange |
| `EntitlementService.cs:161:34` | `&&` -> `\|\|` | Equivalent: an id added outside a query is cleared at the next query's start before it is read, and a second one is skipped by ids.Contains |
| `FakeStoreEntitlements.cs:67:25` | `0` -> `1` | Killed: TheFakeStoreHoldsAProductOnce |
| `RewardLedgerStore.cs:65:53` | `>` -> `=` | Equivalent: SmallSaveFile never leaves two copies of one revision (every save bumps it; the backup is the one before) |
| `RewardOfferCoordinator.cs:183:27` | `0` -> `1` | Killed: ARunWithNoGoldOpensItsOfferAsNoGold |
| `RewardOfferCoordinator.cs:272:43` | `0` -> `1` | Killed: AClosedScreenKeepsTheNewestRunsAndForgetsItsOwn |
| `RewardOfferCoordinator.cs:277:23` | `0` -> `1` | Killed: AClosedScreenKeepsTheNewestRunsAndForgetsItsOwn |
| `FlatJson.cs:335:49`, `:338:108`, `:339:51`, `:339:68`, `:352:50` | number and word edges | Open: the reader's edges (a lone `-`, a fraction read past, a word cut at the end) - no file the game writes has them |
| `IStoreEntitlements.cs:39:72` | `0` -> `1` | Open: a failed query would list one empty product |
| `RewardOfferRule.cs:54:26` | `>` -> `>=` | Equivalent: at int.MaxValue both give int.MaxValue |
| `SmallSaveFile.cs:57:59` | `\|\|` -> `&&` | Open: a folder with only the file would read as never written |
| `RewardOfferCoordinator.cs:320:24` | `true` -> `false` | **Comment and code disagree** (proposed, not applied): `ReportLeftOffer` says "True when a line was written", yet returns true with no telemetry sink, when nothing is written. The one caller (MonetisationRuntime) ignores the answer: nothing a player sees. Either return false there or reword the comment |

### Core/: 38 of 543 mutants, 38 built, 23 killed, 15 survived

Filter: every class whose file names the profile, the run state, the climb state or the arena build (46 classes), less ten tests of 5-40 s; the development autopilot left out by `--skip`.

| Survivor | Change | Verdict |
|---|---|---|
| `ArenaProfileBuild.cs:72:23` | `==` -> `!=` | Killed: TheArenaFightsWithAWeaponOnlyWhenTheProfileHasIt |
| `ClimbStateData.cs:56:51` | `0` -> `1` | Killed: ANewClimbStateHoldsNoElement |
| `ClimbStateData.cs:81:54` | `0` -> `1` | Killed: ANewClimbStateHoldsNoElement |
| `ClimbStateData.cs:139:48` | `0` -> `1` | Killed: ANewClimbStateHoldsNoElement |
| `PlayerProfile.cs:29:40` | `1` -> `2` | Killed outside the filter: NewHeroRuleTests.TheNewHeroesUnlockByTheirFeats |
| `PlayerProfile.cs:33:46` | `3` -> `4` | Killed outside the filter: NewHeroRuleTests.TheNewHeroesUnlockByTheirFeats, WordsReviewTests.TheNumbersATextStatesAreTheRules |
| `PlayerProfile.cs:193:27` | `0` -> `1` | Killed: OneMaterialAddedIsInTheBagAndNoneChangesNothing |
| `PlayerProfile.cs:225:74` | `<` -> `<=` | Killed: ALootDepositReadsNoKindPastTheGames |
| `ProfileGear.cs:114:30` | `0` -> `1` | Killed: TheAnvilsDrawIndexWrapsToZero |
| `ProfileGear.cs:122:79` | `0` -> `1` | Killed: ADroppedItemStartsAtLevelZeroWithNoPity |
| `ProfileGear.cs:166:24` | `<` -> `<=` | Killed: SpendingNoBoosterChangesNothing |
| `ProfileGear.cs:310:101` | `1` -> `2` | Killed: TheNextUidFollowsTheHighestRestored |
| `ProfileGear.cs:350:110` | `>` -> `=` | Equivalent: an empty array gives no lines, and the lines' own count check (> 0) drops it |
| `PlayerProfile.cs:274:26` | `<` -> `<=` | Open |
| `ProfileSkills.cs:45:75` | `3` -> `4` | Open, worth a test: the mutant reads skill 3's toast as never shown, so its first-run toast would show every run |

### The arena (v3: ArenaRules, DuelCore, ArenaDefinitions, ArenaKinds), survivors only

Stopped at 8 of 1,257 sampled 60 (1 killed, 2 did not build). Task 41 is changing DuelCore, so no test was added:

| Survivor | Change | Note |
|---|---|---|
| `ArenaDefinitions.cs:37:32` | `\|\|` -> `&&` | A hero's negative reach or plate is refused only when both are negative: no table passes one |
| `ArenaDefinitions.cs:41:24` | `<=` -> `<` | A hero of 0 health is let through: no table has one |
| `ArenaDefinitions.cs:98:49` | `0` -> `1` | A weapon's validation: no table passes such a value |
| `ArenaKinds.cs:118:19` | `11` -> `12` | An enum value (`Healing`) moved: nothing the tests cover stores it by number |
| `ArenaRules.cs:194:48` | `>` -> `>=` | The ranked level at the gear table's top is refused: no table sets it |
