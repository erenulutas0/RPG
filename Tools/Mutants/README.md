# Mutants (docs/73 tasks 39, 45, 55, 67 and 70)

A mutation tool of our own, no package. On a copy of the repository (never the worktree) it changes one operator, constant
or boolean in a pure rule's file, builds `Tools/CombatChecks` (or another test project), runs the tests that cover the folder, and reports what still
passes: the mutants no test kills.

    dotnet run --project Tools/Mutants -c Release -- --source E:/Cryptforge-server --work E:/server-tmp/mutants
        --folder Assets/_Project/Scripts/Arena --filter "FullyQualifiedName~Arena|FullyQualifiedName~Duel"
        [--max 60] [--seed 39] [--out E:/server-tmp/mutants-arena.md] [--skip "FootworkRule.cs;*Pilot.cs"] [--fresh]
        [--project Server/tests/Cryptforge.Server.Tests.csproj] [--first "<quick tests>"] [--shard 1/4] [--again report.md]
        [--new "<tests written since>"]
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

**The project** (docs/73 task 67) is `Tools/CombatChecks` by default, the server's tests or `Tools/TelemetryReport`'s; each has its own parts in the
work copy (`Suite.Of`). The files it may mutate are those the test project and the projects it references compile, so a
server run also reaches the arena's core.

**Going faster.** The baseline is built by `dotnet build`, whose log gives each project's compiler line; a mutant then runs
that line for its own project, and for the projects after it only when the compiler's reference assembly changed (a public
constant is copied into its callers). The tests are run by NUnit itself in a process that stays for the next mutant (the
tool's DLL copied beside the test DLL, `Fast.cs`): only the projects' own assemblies are read again. A server mutant's quick
tests cost 1-2 processor-seconds in place of the 12 of a `dotnet build` and a `dotnet test`.

`--first` names quick tests: a mutant they kill is never put to the slower `--filter`. `--new` names the tests written since: they are put to what the filter leaves, so
one run says how many survived before them and how many still do. A mutant's tests stop at their first failure. `--shard
2/4` with its own `--work` is one of four runs side by side: all draw the same sample and deal it out. `--again report.md`
tries only the survivors of an earlier report. Everything the tool starts runs at idle priority, in one build process and
on a compiler server of its own, so other builds go first. The baseline's build is used again by the next run on the same
copy while no source file has changed. Mutants are tried in the order drawn and `--out` is written after each, so a run
stopped early has still measured a sample. When the whole filter is dear, run the quick tests and `--new` alone first, then
`--again` that report with the whole filter: only what both leave pays for it.

**A baseline** must run at least one test (a filter that selects nothing passes too). A mutant's tests are stopped at five
times the baseline's processor time, never under a minute, or at ten times its time on the clock (ten minutes at least). The
first is what tells a loop without an end from a slow turn: an idle process on a full machine may wait minutes for a second.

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
| `DuelCore.cs:567` (845 on today's main), the Ward's `return false` to `return true` | **Killed** by `MutantsArenaTests.ACarefulWardWaitsUntilTheSideIsHurt` (added after task 41; see below). The mutant spends a careful side's Cinder Ward whenever its clock comes round, warded or not. On the shipped table (v2) Ilya was always under 70 % by then in the tried seeds, which is why it survived; on v3 it shows: Ilya against Bastion, seed 1, round 1, tick 643, a careful Ward at 562,092 of 799,200 (70.3 %). Main is right; nothing to fix. |
| `AnvilTable.cs:26` (task 39's kill) | **Now a parity check:** `MutantsProgressionTests.TheAnvilsTablesAreTheEconomyModels` reads `Tools/Economy/gear_economy.py`'s `BASE_CHANCE`, `PITY_STEP`, `PITY_CEILING`, `GOLD`, `MATERIAL`, `SALVAGE_GOLD`, `SALVAGE_EMBER`, `SEAL_BONUS`, `SEALS_PER_STRIKE` and `HAMMER_MAX_LEVEL` from the model's source and compares each with `AnvilTable`. A change on either side alone fails it (tried: a material amount, a melt-down's gold, the model's +9 gold). The CI workflow's sparse checkout now holds `Tools/Economy`. |

### The Ward's test (added after task 41)

`MutantsArenaTests.ACarefulWardWaitsUntilTheSideIsHurt`, as task 45 wrote it, now over v2, v3 and v4 and asserting a careful
Ward on each table. The mutant is `DuelCore.cs:845` today (`Use`, the `Ward` case, `return false` -> `return true`). It
passes on main and fails on the mutant (`Failed: 1`: v3, `hero_bastion`, seed 1, round 1, tick 643, a careful Ward at
562,092 of 799,200). Run table by table on the mutant, only v3 catches it: v2 and v4 pass even over 200 seeds, every foe
and both of the foe's policies. On those two tables every careful Ward the mutant raises comes when the side is already
under 70 %, as on main. The test still holds the rule on all three.

## Task 55: Localisation/, Analytics/, Monetisation/, Core/'s pure rules (2026-12-17)

Seed 55, a sample of 60 a folder, the filter wide (below). Stopped by the lead when the week's budget ran out: Analytics at 57
of its 60, Core at 38. Every kill below was checked by hand on a copy (the mutant applied, `Failed: 1` on its test, the rest
passing). Six were first checked by reading only, because the stop cut their runs short. The loose ends (below) ran them:
`RunTelemetry.cs:1714` and `:1762` (1817 and 1865 today) and `RewardOfferCoordinator.cs:183`, `:272` and `:277` fail on
their mutants as stated. `ProfileGear.cs:310:101` (326 today) did **not**: its column is the `1` of
`highest == int.MaxValue ? 1`, which `TheNextUidFollowsTheHighestRestored` (uid 5) never reaches, so it survived its test.
`AUidAtTheTopOfTheRangeStartsTheNextAtOne` now kills it. The line numbers in the tables are task 55's. The tests are `Tools/CombatChecks/Mutants{Localisation,Analytics,Monetisation,Core}Tests.cs`. "Open" is a survivor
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
| `SessionClock.cs:154:75` | `0` -> `1` | Killed: AReturnWithoutATripReportsNothing |
| `TelemetryLog.cs:41:35` | `<` -> `<=` | Killed: ABufferOfOneEventHoldsTheNewest |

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
| `FlatJson.cs:335:49` | `1` -> `2` | Killed: ALoneMinusIsNoNumberAndOneDigitAfterItIs (the mutant reads a lone `-` as text and refuses `-5`) |
| `FlatJson.cs:338:108` | `\|\|` -> `&&` | Killed: AFractionIsReadPastAndTheRestStillReads (the mutant stops at a fraction's digits and loses the file) |
| `FlatJson.cs:339:51` | `>=` -> `>` | Killed: AFractionIsReadPastAndTheRestStillReads (`1.09`) |
| `FlatJson.cs:339:68` | `<=` -> `<` | Killed: AFractionIsReadPastAndTheRestStillReads (`1.09`) |
| `FlatJson.cs:352:50` | `\|\|` -> `&&` | Killed: AMisspeltWordIsNoValue (the mutant reads `ture` as true) |
| `IStoreEntitlements.cs:39:72` | `0` -> `1` | Killed: AFailedQueryListsNoProduct |
| `RewardOfferRule.cs:54:26` | `>` -> `>=` | Equivalent: at int.MaxValue both give int.MaxValue |
| `SmallSaveFile.cs:57:59` | `\|\|` -> `&&` | Killed: AnyOneCopyAloneMeansTheFileWasWritten (a first write leaves the file alone, which the mutant reads as never written) |
| `RewardOfferCoordinator.cs:320:24` | `true` -> `false` | **Fixed:** `ReportLeftOffer` said "True when a line was written" but returned true with no telemetry sink, when nothing is written. It now returns false there; the record is still cleared and the ledger written. The one caller (MonetisationRuntime) ignores the answer, so no behaviour changed. AnOfferLeftOpenIsForgottenWithoutASinkAndWritesNothing kills `false` -> `true` |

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
| `ProfileGear.cs:310:101` | `1` -> `2` | Killed: AUidAtTheTopOfTheRangeStartsTheNextAtOne (not TheNextUidFollowsTheHighestRestored, which kills `highest + 1` -> `+ 2`) |
| `ProfileGear.cs:350:110` | `>` -> `=` | Equivalent: an empty array gives no lines, and the lines' own count check (> 0) drops it |
| `PlayerProfile.cs:274:26` | `<` -> `<=` | Killed: AGearOperationThatCostsNoGoldIsPaid (`TrySpendGold(0)`; the mutant throws) |
| `ProfileSkills.cs:45:75` | `3` -> `4` | Killed: SkillThreesToastIsShownOnce (the mutant reads skill 3's toast as never shown, so its first-run toast would show every run) |

### The arena (v3: ArenaRules, DuelCore, ArenaDefinitions, ArenaKinds), survivors only

Stopped at 8 of 1,257 sampled 60 (1 killed, 2 did not build). Task 41 was changing DuelCore, so task 55 added no test. The
loose ends killed all five with tests in `MutantsArenaTests`, each run on its mutant (`Failed: 1`). Lines are task 55's
(`ArenaDefinitions.cs:98` is 102 today and `ArenaRules.cs:194` is 201):

| Survivor | Change | Verdict |
|---|---|---|
| `ArenaDefinitions.cs:37:32` | `\|\|` -> `&&` | Killed: AHeroWithANegativeReachOrPlateIsRefused (the mutant refused one only when both are negative) |
| `ArenaDefinitions.cs:41:24` | `<=` -> `<` | Killed: AHeroOfNoHealthIsRefused |
| `ArenaDefinitions.cs:98:49` | `0` -> `1` | Killed: AWeaponThatStrikesEveryTickIsAWeapon (`intervalTicks <= 1`: the mutant refused an interval of 1) |
| `ArenaKinds.cs:118:19` | `11` -> `12` | Killed: TheArenasStatsAreTheGearsByNameAndNumber. `ArenaBuildTests.TheGearTablesAreTheGamesOwn` compares the tables index by index and passes on the mutant. With the mutant, `TryParse("healing")` gives a value that is not `ArenaStat.Healing` |
| `ArenaRules.cs:194:48` | `>` -> `>=` | Killed: TheRankedLevelMayBeTheGearTablesTop (`WithRanked(9, ...)`) |

## Task 67: Server/src/Rules (2026-12-22)

A random 51 of the folder's 611 mutants (seed 67), 48 built. The machine was full all night and the tool only takes what is
left, so the other 560 are **not measured**. `--filter` was the server's quick pure tests (36, two processor-seconds),
`--new` the tests written for this task: `Server/tests/MutantsLadderTests.cs` and `MutantsWireTests.cs` (27).

| File | Built | Killed by the quick tests | Killed only by the new tests | Survive |
|---|---|---|---|---|
| `AbuseSignals.cs` | 2 | 0 | 2 | 0 |
| `Accounts.cs` | 8 | 0 | 8 | 0 |
| `CoreIdentity.cs` | 3 | 3 | 0 | 0 |
| `EventLogCodec.cs` | 10 | 6 | 3 | 1 |
| `Glicko2.cs` | 12 | 8 | 3 | 1 |
| `Leagues.cs` | 10 | 3 | 6 | 1 |
| `RankedBuilds.cs` | 1 | 0 | 0 | 1 |
| `VersionGate.cs` | 2 | 1 | 1 | 0 |
| **All** | **48** | **21** | **23** | **4** |

The quick tests are not all the older ones: the host's tests may hold some of the 23. Eleven of them were
put to 95 older tests, the host's among them: three were killed and eight survived. Not tried on them: the season played end
to end and the runs of 1,000 and 2,000 fights, too dear for an idle process; so eight is the most, not the least.

The four that survive change nothing (read, not run):

| Survivor | Change | Why |
|---|---|---|
| `EventLogCodec.cs:93:22` | `1` -> `2` | The round before the first is -2 in place of -1: every round of a duel is above both |
| `Glicko2.cs:66:36` | `-` -> `+` | The Illinois loop no longer stops early and runs its 100 steps to the same volatility |
| `Leagues.cs:76:42` | `1000` -> `1001` | A week's share past the whole gives a rival 0.1 % more of a target under 1,000: the same whole number |
| `RankedBuilds.cs:26:35` | `\|\|` -> `&&` | A weapon that is missing or unknown is not one the hero carries, which the last check refuses with the same words |

## Task 70: what was measured and what was only written (2026-12-22)

**Tools/TelemetryReport**, a random 83 of 183 mutants (seed 67), 72 built: 30 killed by `ClosedTestReportTests`, 28 more by
the new `MutantsReportTests`, 14 left. Tests were then added for ten of the 14 and
kill all ten (run again). Left: `Program.cs` (three; the command line's output file, no test starts the program) and `TelemetryReader.cs:57:163`
(`>` -> `>=` between two equal days, the same day).

**Written without a mutant run**, from reading the rules and their edges: `Tools/CombatChecks/MutantsAchievementTests.cs`
(37 cases: docs/76's table number by number, the engine's edges) and `MutantsResumeTests.cs` (11: a damaged checkpoint is refused at
each number's edge, the last allowed value is not, the ledger banks once). **Not begun:** Core's sample up to 60, Analytics'
last 3, the arena's v4, Progression's core. A CombatChecks mutant compiles 576 files, so it wants a machine with room.
