# Mutants (docs/73 tasks 39, 45, 55, 67 and 70)

A mutation tool of our own, no package. On a copy of the repository (never the worktree) it changes one operator, constant
or boolean in a pure rule's file, builds `Tools/CombatChecks` (or another test project), runs the tests that cover the folder, and reports what still
passes: the mutants no test kills.

    dotnet run --project Tools/Mutants -c Release -- --source E:/Cryptforge-server --work E:/server-tmp/mutants
        --folder Assets/_Project/Scripts/Arena --filter "FullyQualifiedName~Arena|FullyQualifiedName~Duel"
        [--max 60] [--seed 39] [--out E:/server-tmp/mutants-arena.md] [--skip "FootworkRule.cs;*Pilot.cs"] [--fresh]
        [--project Server/tests/Cryptforge.Server.Tests.csproj] [--first "<quick tests>"] [--shard 1/4] [--again report.md]
        [--new "<tests written since>"] [--priority below] [--lines "660-705;789-813"]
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
server run also reaches the arena's core. A part may be one file: the report's copy holds `docs/76` and `docs/83`, which it
embeds, beside the game's achievement rules it compiles and the phones' sample pulls (`Tools/CombatChecks/DeviceSamples`)
two of its tests read (task 90: with its own folder alone the baseline no longer built). `SuiteTests` checks that every
suite's copy holds what its projects compile and embed; what a test reads at run time shows in the baseline.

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

`--priority below` runs at below-normal in place of idle: on a machine that is never idle an idle run gets next to nothing. `--lines`
keeps the mutants on those lines alone, of every file the run takes (name one file with `--skip`).

**A slim source** is quicker still for the arena: it is an assembly of its own, so a folder with `Scripts/Arena`, `GearStat.cs` and a
`Tools/CombatChecks/CombatChecks.csproj` of the arena's test files alone can be the `--source` (some 20 files to compile in place of 576).
Put what survives there to the whole project with `--again`.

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

**DuelCore.cs** (the arena's v4: the bleed, the turned blow, the ember, the daze and the pin, the mines), 276 of its 820
mutants, seed 70, 243 of them among the 283 on lines 553-680, 775-802, 862-890, 955-1015, 1058-1085, 1110-1118 and 1152-1230. The first
74 were put to the older tests alone (the arena's filter on the whole project): 59 killed, 15 survived. The other 202 met the older arena
tests of a slim source with the growing `Tools/CombatChecks/MutantsDuelTests.cs` (23 cases) beside them, most of them in a scratch runner that
compiles in memory; its tests ran first, so its kills there do not say that the older tests would have missed them.

| | Mutants |
|---|---|
| Killed (81 of them by `MutantsDuelTests` first; 21 of those had survived an earlier run) | 240 |
| Survive and change nothing on any table (read, not run) | 36 |

Eight that survived before, each with the test that failed on it:

| Survivor | Change | Killed by |
|---|---|---|
| `365:27` | `<=` -> `<` | TwoSidesDownOnOneTickAreADraw |
| `587:49` | `0` -> `1` | ARhythmOfOneIsEveryStrike (no table has such a weapon) |
| `593:52` | `0` -> `1` | TheFlurrysLastTickKeepsTheStridesStrike |
| `640:25` | `0` -> `1` | ANinthMineTakesTheOldestsPlace |
| `659:37` | `true` -> `false` | AMineSteppedOntoBurstsOnceTheFoeHasStoodOffIt (a research option) |
| `785:75` | `0` -> `1` | ABleedsPaymentIsNoCrit |
| `794:32` | `0` -> `1` | AWoundKeepsTheClockAtEveryPayment: the bleed's clock was held only while two or more payments were left |
| `914:32` | `false` -> `true` | EverySkillIsUsedToItsReachAndNoFurther |

Fifteen more, run again at the end: `MutantsDuelTests` alone (23 cases, passing on the good code) kills all fifteen. Thirteen had survived;
`657:56` and `996:29` had only run out of a starved runner's time, which says nothing. The run names no test, so the last column is the
test written for the mutant:

| Mutant | Change | Test written for it |
|---|---|---|
| `597:109`, `662:92` | `0` -> `1` | APlainBlowIsNoCrit |
| `657:56`, `665:39` | `<=` -> `<`, `>=` -> `>` | AMineBurstsAtItsEdgeAndLiesItsTime |
| `996:29`, `1008:34` | `0` -> `1` | AOneTickDazeAndSlowAreKept |
| `1064:55`, `1074:61` | `0` -> `1` | ATurnHoldsThroughItsLastTick |
| `1070:30` | `<=` -> `<` | APaymentOfNothingIsNoEvent |
| `1083:42` | `0` -> `1` | APlateOfOnePointKeepsItsShare |
| `1177:33`, `1186:48`, `1212:31`, `1212:53` | `0` -> `1` | ADazeASlowAndAWardLastToTheirLastTick |
| `1195:33` | `false` -> `true` | AShieldRushLeapsToItsReachOnce: no fight of the older tests ever leapt |

The 36 that change nothing: a timer let below zero where every reader asks `> 0` (`564:40`, `1202:30`, `1208:29`, `1212:29`, `1214:31`,
`1216:31`, `1218:29`, `1220:33`, `1222:32`, `1224:34`, `1228:29`); a blow's slot, which nothing reads, or its stacks and rhythm where only a
burn's or a strike's are read (`597:73`, `597:112`, `662:69`, `785:67`, `785:78`, `785:88`); a value set again before it is read
(`1051:31`, `1159:31`, `1188:38`, `1189:41`, `1209:34`); a comparison with nothing at stake at the equal value (`557:25`, `828:44`,
`971:30`, `996:27`, `1002:77`, `1008:32`, `1083:40`, `1184:36`, `1186:46`); and what no table reaches (`603:73` a mark without a passive, `871:52`
a dash of one tick, `956:28` a seventeenth blow, which throws either way, `996:44` two equal dazes in one tick, `1144:75` a rhythm that is
no crit).

**ArenaRules.cs and ArenaResolver.cs**, all 406 mutants, all built. The older tests were a slim source's: the arena's own, less
`ArenaLadderTests`, `ArenaLocalTableTests`, the parts of `ArenaBuildTests` that need the profile, and the offers' cards; those left out may
hold some of the 66. New: `Tools/CombatChecks/MutantsArenaRulesTests.cs` (27 cases).

| | Mutants |
|---|---|
| Killed by the older tests | 340 |
| Survived them, killed by `MutantsArenaRulesTests` (run on each) | 60 |
| Survive and change nothing (read) | 6 |

Most of the 60 were the edges of a table's bounds (`Seal`), the offers' chance and worths, and version 5's numbers: its hash was the one
without a pin, and has one now. `ArenaRules.cs:666:57` gave a table with the flat burn the same hash as the one without it.

The six: `ArenaRules.cs:494:31` and `494:33` (level powers: 1000 - 500 is 500 either way, and `Seal` holds the table's start at 500);
`ArenaRules.cs:543:31` (`InRankedPool` refuses the stat past the last); `ArenaResolver.cs:99:26` (the stat skipped is Damage, which is
always read); `ArenaResolver.cs:120:65` and `126:31` (a hero has exactly three skills, so past three every one of its own is taken).

**Written without a mutant run**, from reading the rules and their edges: `Tools/CombatChecks/MutantsAchievementTests.cs`
(37 cases: docs/76's table number by number, the engine's edges) and `MutantsResumeTests.cs` (11: a damaged checkpoint is refused at
each number's edge, the last allowed value is not, the ledger banks once). **Not begun:** the other 544 mutants of `DuelCore.cs`,
Core's sample up to 60, Analytics' last 3, Progression's core. A CombatChecks mutant compiles 576 files, so it wants a machine with room.

## Task 90 (LIST-6): all of Server/src/Rules (2026-12-24)

Every mutant, not a sample: 611 (seed 67), the rules' own test classes as the filter. 585 built, 512 killed, 73 survived.

| File | Killed | Survived | No build | Of the survivors, killed by `MutantsRules90Tests` |
|---|---|---|---|---|
| `AbuseSignals.cs` | 22 | 2 | 1 | 0 (an ordered pair of equal ids) |
| `Accounts.cs` | 37 | 0 | 7 | - |
| `CoreIdentity.cs` | 24 | 7 | 0 | 0 (the identity's sample duels and the development duel) |
| `EventLogCodec.cs` | 155 | 13 | 5 | 5 (the count, the third side, the first wide event, inflating one byte) |
| `Glicko2.cs` | 106 | 22 | 0 | 1 (a new player is the paper's); the solver's 20 reach the same root, `Expected` has no caller |
| `Leagues.cs` | 103 | 8 | 12 | 2 (one league up, not below the lowest) |
| `Matchmaking.cs` | 10 | 3 | 1 | 0 (the count of tries) |
| `RankedBuilds.cs` | 8 | 7 | 0 | 4 (another hero's skill or weapon, an unknown line) |
| `SaveBackup.cs`, `ServerRules.cs` | 16 | 0 | 0 | - |
| `Storage.cs` | 0 | 3 | 0 | 0 (record defaults every caller sets) |
| `Tickets.cs` | 0 | 4 | 0 | 4 (five a day, never below none, the next midnight) |
| `VersionGate.cs` | 29 | 4 | 0 | 1; `HandshakeTests` (outside the filter) kill three more, the fourth is equivalent |

Each mutant a test is said to kill was applied by hand and the test failed on it. The equivalent survivors, with why, are
in the head of `Server/tests/MutantsRules90Tests.cs`. A later run should add `HandshakeTests`, `DefenceTicketTests`,
`OfferTests`, `LeagueTests`, `HostTests`, `StoreTests` and `SupportTests` to the filter.

## Task 90: Tools/TelemetryReport (2026-12-24)

The report had grown to 657 mutants (task 70 sampled 83 of 183). First the tool could not run it at all: the report's copy
held its own folder, the report now compiles the game's achievement rules and embeds docs/76, docs/83 and the strings, and
two tests read the phones' sample pulls (`Copy.ReportParts`). Then 200 of 657 (seed 90, main fb3e1c234): 185 built, 87
killed, **98 survived**, 74 of them in `Dashboard.cs`'s drawing. `Tools/TelemetryReport/Tests/MutantsReport90Tests.cs`
(16 tests) kills the 30 that matter, each applied by hand: the tiles' shares as count over whole (and one of one, none of
one), runs started counted from their own lines, the typical run as the middle one, the length chart drawn, every session
counted once, a run left open before the next counted never closed (one interrupted is not), the funnel's start, first
death and first climb, a run of no active time, a phone with no line read no phone and its torn line a warning, a dropped
lines notice without a count, the usage line and exit code, the seventh day known on the day of the pull, a run's play
time, the simulated column's minutes, and the Wilson interval on both sides of the simulated range. A read-only review
found two "equivalents" that were not; both are killed. The rest are named in the file's head: the page's look and script,
equivalents (two only for today's files). **Not begun:** the report's other 457.

## Task 124 (LIST-7): the whole of DuelCore.cs (2026-12-25)

Task 70 had run 278 of its mutants; this time all **822** were run (seed 70), with the duel's own test classes as the filter and `MutantsDuelTests` first.

| | Mutants |
|---|---|
| Killed by the tests as they were (one by running out of time) | 685 |
| Survived | 137 |
| Of those, killed by 30 new cases in `Tools/CombatChecks/MutantsDuelTests.cs` | 52 |
| Left | 85 |

What the tests did not hold, and do now: a blow for exactly the health left puts a side down, on either side, and one point left stands on; two who cannot
hurt each other are a drawn round and five of them a drawn match, no sixth; at the limit the larger share of health wins; a boon already dealt gives
way to the next free one; every blow beside the weapon's own (Retort, the arcs, the kindle, the mark, the mines, the skills) is its own in the credits and
breaks on a ward as a strike, while a bleed's payment and a field's tick do not; what the plate prevents is never Molten Guard's; Retort banks as the rules
say; a zone and a glyph end at their edge, the last point included; the glyph's slow ends one step after it; its heat is its own; a slow that has run
out slows no more; a mark and a dash hold through their last tick; boots of speed walk faster.

**The 85 that are left**, read one by one:

- 22 where both ways give the same: a test for zero before adding zero, or a value set again before anybody reads it;
- 22 on something nothing reads: the slot of a blow (nine), the stacks of a blow that is no burn (nine), the rhythm of a burn or a bleed, an empty first blow;
- 15 clocks that count on below zero, or one past full, where every reader asks "above zero" or "at least full";
- 10 at a limit no shipped number comes near: sixteen blows a tick, 90 % armour, a dash of one tick, a glyph pressed while the last one stands, a mark on a
  hero without a passive, an unknown kind of skill, a side with one thousandth of a point at the time limit;
- 7 below what is rounded away: a thousandth of a point, a millionth of a unit;
- 5 on which way to step when both stand on the very same millionth of a unit, or exactly at the reach;
- 4 that a new hero could show: a striding hero that steps back and closes in one tick (no kiting weapon has the Stride), and which of two equal dazes gives
  its name to the event. Whoever adds such a hero adds the test.
