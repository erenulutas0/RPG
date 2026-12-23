# 119 - What keeps them (2026-12-24)

LIST-6 task 92. Read-only research. No account was opened, no form filled, nothing downloaded except three public PDFs that a
page fetch stored by itself (their text read with an installed library; nothing in them run). The game is called Cryptforge here, as in every search.
Repository docs are cited as `docs/NN §section`. They were read at origin/main 1671b2da.

**In one paragraph.** The 2025-2026 numbers that are measured over many games are all-genre numbers. The median mobile game keeps
about 22 of 100 players on day 1, 4 on day 7 and under 1 on day 30. A top-decile game keeps about 40, 11-12 and 4. Turkey is weaker
than the global average: Adjust's H1 2026 cut is D1 20 %, D7 6 %, D30 1 %. No 2025-2026 retention number for survivor-likes or
roguelites could be found. No runs-a-day benchmark could be found anywhere. The game's own targets (docs/59 §5: D1 30-35 %, D7 10-12 %,
D30 4-6 %) are about the top decile for D7 and D30. Inside the game, the two features built for return (near goals, docs/88, and the
trial of the day, docs/89) are **off for players** today. A careful new player first sees the result screen, the anvil and those
features only when the first climb ends, which is about **37 minutes** in.

---

## 1. Benchmarks

Quality key:
- **Many games:** measured by a vendor over many games.
- **Many games, relayed:** the same kind of number, read in a secondary article and not in the vendor's own text.
- **Single game:** one game's own data, or a tracker's estimate of one game.
- **Claimed:** stated without data.
- **Guessed:** derived on this page.

The sample is in the quality cell.

### 1.1 All genres, 2025-2026 (the solid base)

| Metric | Value | Genre / cut | Source | Date | Quality |
|---|---|---|---|---|---|
| D1 retention | P50 "around 22%"; P75 "just above 30%"; P90 "around 40%"; P99 64-68 % | all genres, mobile, global, iOS+Android together | [GameAnalytics 2026 benchmarks](https://www.gameanalytics.com/reports/2026-mobile-pc-gaming-benchmarks) | page updated 2026-08-24; data Jan-Dec 2025 | Many games: 16,000+ mobile games with at least 1,000 MAU |
| D7 retention | P50 "just under 4%"; P75 6-7 %; P90 11-12 %; P99 above 25 % | same | same | same | same |
| D30 retention | P50 0.68-0.79 %; P75 1.6-1.8 %; P90 ~4 % (from a summary of the same report); P99 13-15 % | same | same; P90 from [a summary of the report](https://investgame.net/wp-content/uploads/2026/01/2026-01-20-Mobile_retention_benchmarks_2026.pdf) | 2026 | same (P90: many games, relayed) |
| Session length | P50 3.1-3.5 min; P75 ~5.2; P90 "just over 8"; P99 above 22 | same | GameAnalytics 2026 | same | same |
| Sessions a day | P50 3.8-3.9; P75 5.3-5.7; P90 ~9.6; P99 above 12 | same | same | same | same |
| Playtime a day | P50 ~12 min; P75 22-24; P90 40-42; P99 above 94 | same | same | same | same |
| D1 / D7 / D30 | **P50 22.20 / 4.06 / 0.92 %; P90 36.36 / 11.31 / 4.05 %** | **Europe** | GameAnalytics 2026, regional table | same | same. The report does not say which region Turkey is counted in |
| D1 / D7 / D30 | **P50 21.90 / 3.74 / 0.79 %; P90 37.62 / 9.55 / 3.08 %** | **Middle East** | same | same | same |
| Session / sessions a day / playtime | Europe P50 3.34 min, 4.22 a day, 12.78 min a day (P90 8.95 min, 7.48, 43.14 min); Middle East P50 2.92 min, 4.63, 12.43 min (P90 6.26, 8.05, 40.31) | Europe, Middle East | same | same | same |
| Sessions a day | "6-7" for midcore, the highest of any genre | midcore | [GameAnalytics 2025 report, summarised](https://gamedevreports.substack.com/p/gameanalytics-mobile-gaming-benchmarks) | 2025-02-17; data 2024 | Many games, relayed: 11,600 apps, 16 genres |
| D1, top quarter | Android 25-27 % against iOS 31-33 % | by platform | same | same | same. The game is Android-only, so compare with the lower band |
| D1 retention | **27 %** for all games; **action 19 %** (18 % in 2024); **hybrid casual 27 %**, hyper casual 27 % | genre, global | [Adjust Gaming App Insights 2026 (PDF)](https://a.storyblok.com/f/47007/x/20551740ee/gaming-app-insights-report-2026.pdf), pp. 22-23 | data Jan 2024 - Jan 2026 | Many games: Adjust's top 5,000 apps mixed with its whole dataset |
| D1 retention | Europe 21 %, MENA 20 % (Turkey is shown only in a chart) | region | same | same | same. Every region is under the "global" 27 %, so the global figure must come from a different mix; the report does not explain this |
| Session length | action **43.8 min**, the longest genre; Turkey 32.64 min; Europe ~27.15 min | genre, region | same, pp. 18-19 | same | same. **Not comparable with GameAnalytics:** the two vendors' session lengths differ about ten-fold, so they cannot be measuring the same thing. Neither definition was in what I read |
| Sessions a user on day 0 | 1.65 global; Europe 1.69 | all | same, pp. 20-21 | same | same |
| D1 / D7 / D14 / D30 | 27 / 13 / 8 / 5 % | all games, global | [PPC Land on Adjust Mobile App Trends 2026](https://ppc.land/adjusts-2026-mobile-app-report-finance-sessions-up-21-gaming-cpi-jumps-30/) | 2026-02-22; data 2025 | Many games, relayed. These are averages, much higher than GameAnalytics' medians. Adjust measures apps that pay for attribution. That this pulls the numbers up is my reading, not stated |

### 1.2 Turkey (the first market)

| Metric | Value | Cut | Source | Date | Quality |
|---|---|---|---|---|---|
| D1 / D7 / D14 / D30 | **20 / 6 / 3 / 1 %** (global 27 / 13 / - / 5; MENAT D1 21 %) | Turkey, all games | [PPC Land on Adjust's "Türkiye 2026" spotlight](https://ppc.land/turkish-shopping-app-sessions-gain-4-against-0-3-globally-adjust-finds/) | 2026-10-04; data H1 2026 | Many games, relayed. The report itself went to subscribers only |
| D1 / D7 / D14 / D30 | 19 / 5 / 3 / 1 % (global 26 / 12 / - / 5) | Turkey, all games | [GameDev Reports on Adjust, Türkiye 2025](https://gamedevreports.substack.com/p/adjust-the-mobile-market-of-turkiye) | 2025-11-05; data H1 2025 | Many games, relayed: 5,000 partner apps |
| Session length | 33.69 min (32.61 in 2025); **action 47.44 min**; MMORPG 96.81 min | Turkey, H1 2026 | PPC Land, Türkiye 2026 | 2026-10-04 | Many games, relayed (Adjust's session definition, see above) |
| Where play goes | action gives **33 % of gaming sessions from 10 % of installs**; mid-core gives **12 % of installs and 51 % of sessions**; RPG's D1 rose from 16 % to 19 % | Turkey | same | same | same |

### 1.3 The genre: no 2025-2026 numbers found, so older ones are used

| Metric | Value | Genre / cut | Source | Date | Quality |
|---|---|---|---|---|---|
| D1 retention | Survivor.io "mid-40% range". The text does not name the day; the context suggests D1 | survivor-like, one game | [Naavik deep dive](https://naavik.co/deep-dives/survivorio-archeros-footsteps/), data from data.ai | 2022-10-20 | Single game: a tracker's estimate. **Old.** The "genre's leaders hold about 45 of 100 the next day" in docs/97 §1 probably rests on this 2022 number. That is my inference |
| D1 / D30 | Archero D1 "nearly 80%" at launch, D30 "around 10%" | roguelite action, one game | same | 2022-10-20 | Single game, old |
| Run length | Survivor.io: "a normal round lasts up to 15 minutes", a boss about every 5 minutes | survivor-like | same | 2022-10-20 | Claimed (an analyst's description) |
| D1 / D7 / D30 | action 29.77 / 7.64 / 2.14 %; RPG 30.54 / 9.85 / 3.48 %; strategy 25.39 / 8.06 / 3.12 % | genre, platform not stated | [Mistplay page citing AppsFlyer Q3 2022](https://business.mistplay.com/resources/mobile-game-retention-benchmarks) | page 2023-10-03; data Q3 2022 | Many games, relayed, **old**. The page's own period labels disagree with each other |
| Demo median playtime | 22 min for one bullet-heaven demo; "38+ minutes" claimed as normal for Steam games | PC (Steam), not mobile | [How To Market A Game](https://howtomarketagame.com/2026/05/19/2026-state-of-bullet-heavens-how-vital-shell-succeeded/) | 2026-05-19 | Single game (the 22 min); claimed (the 38) |

### 1.4 Runs a day, and what the game itself assumes

| Metric | Value | Cut | Source | Date | Quality |
|---|---|---|---|---|---|
| Runs a day | **No public benchmark found** for any genre | - | - | - | - |
| A person's climb | floors of about 7.5 min (pilots' 4:23 × 1.7); the whole climb about **37 min** | this game, simulated | docs/77 §1 lengths table and §2 item 5; the ×1.7 is docs/71 §5's | 2026-12-15 | The game's own simulation. Pilots, not people |
| Implied runs a day | at GameAnalytics' median 12 min a day: **~1.6 floors a day**, about a third of a climb; at P90 (40-42 min): about one full climb a day | this game × all-genre playtime | derived from the two rows above | - | Guessed |
| The economy's day | docs/79 paces gear at "an hour of play a day" (docs/58's calendar). That is 5 times the median player's 12 minutes and above the top decile's 40-42 | this game | docs/79 header | 2026-12-15 | The game's assumption. At median playtime, "a week without a +1" (docs/79 §3) becomes about a month (guessed) |
| Targets | D1 30-35 %, D7 10-12 %, D30 4-6 %; sessions of 6-10 min, 2-4 a day | this game | docs/59 §5 | 2026 | Our own targets, set beforehand |

**What it says.**
- Our D7 and D30 targets are top-decile numbers by GameAnalytics (P90 D7 11-12 %, D30 ~4 %). The D1 target (30-35 %) is top quarter.
- For Turkey, Adjust's average game is already below GameAnalytics' global median on D7 and D30.
- Midcore plays more sessions a day (6-7, 2024 data), and in Turkey action and mid-core get a much larger share of the sessions than of the installs. Fewer players come, but those who stay play a lot.
- A full climb (about 37 min) is 4-5 times GameAnalytics' P90 session (about 8-9 min). A floor (about 7.5 min) is one session.

---

## 2. Our first 30 minutes

**Today's switches.**
- The first-run hints, achievements, the resume offer and floors 4-5 with the four new heroes ship to players (docs/95 "Goes to players";
  `docs/HANDOFF_REPORTS.md`, entry of 2026-12-23 03:23).
- **Near goals and the trial of the day do not.** They stay behind `goals.txt` and `daily.txt` (docs/88 header; docs/89 header, "State").
- **There is no real-money purchase in the closed test.** The first build ships without the ad, purchase and analytics SDKs (docs/95 (22)),
  so "first purchase" below means the first gold spend.

Times are a person's, derived from the pilots' P50 × 1.7 (docs/77 §1 and §2). The pilots predate docs/82's softer gate bosses, whose fights
are now meant to last 45-61 s (docs/96, step 3 row), so each floor is a few seconds longer.

| Minute | What a new player meets | Where it is written |
|---|---|---|
| **0-1** | The first launch goes **straight into combat**; the map choice is skipped on the first launch | docs/19 (decision log: "first launch still drops straight into combat"); docs/10 "Onboarding" ("the first launch's skipped choice") |
| | The hero is the Vanguard. The testers' text calls Ilya "the second hero", opened by clearing the Foundry | `docs/store/closed-test-testers.md` §4 item 5 (an inference from that text) |
| | One hint line: "Drag to walk: attacks are automatic" | docs/83 §8 (`first_run.move`); docs/10 "Onboarding" |
| | **Not written anywhere I read:** how many seconds pass before the first level-up card | - |
| **5** | Still on floor 1 of the Tower. A floor takes the pilots 4:23 at P50, a person about 7.5 min | docs/77 §1 lengths; §2 bands |
| | Floor 1 has seven rooms, including an extra elite before the gate. The gate holds until 3:30 of the floor's clock | docs/10 header (`FoundryExtraElites`, `FoundryGateNotBeforeSeconds`) |
| | The skill hint appears the first time skill 1 would help ("tap when enemies surround you") | docs/83 §8; docs/57 (2026-12-22 note) |
| | Floor 1's killers in the pilots: the pit first (1,417 deaths), then horde Grunts (1,267), the Forge Warden (637) and its slam (509) | docs/77 §1 killers table |
| | The pit's spill on floor 1 now does half the harm. For clumsy pilots, floor-1 pit deaths fell from 10.8 % to 2.8 % of climbs | docs/77 §4 note of 2026-12-23 and §4.3 |
| | The Forge Warden comes at about minute 5-7 (derived) | docs/77 §1 (boss P50 inside the floor's 4:23) |
| **10** | **Careful player:** floor 1 is cleared at about minute 7.5. At the gate the stop panel offers Extract ("At risk: nothing") or Climb on ("At risk: what you earn from here (half if you fall)") | docs/83 §8 (`first_run.risk_*`); docs/10 (`extract_choice`) |
| | Most new players will climb on, into floor 2 (its pit, its own horde, the Glass Regent) | docs/77 §1 killers (floor 2); docs/95 row (3, 4, 5) |
| | **First death, clumsy player:** before the pit change, 29.4 % of clumsy climbs ended on floor 1 | docs/77 §1 deaths table |
| | Now, with the softer pit and gate bosses, clumsy pilots finish 73 of 100 climbs (59 before). No per-floor table for that game was in what I read | docs/95 (20) |
| | The Vanguard, the first hero, is among the three least forgiving heroes for clumsy hands (36.4 % completion before the pit change, 49.9 % with it) | docs/77 §1 completion table, §4.3 |
| | **The first result screen** comes only when the run ends, by death or by Extract. Today it shows the forge hint and one first-run pointer: "Best next step: another run" / an item "ready to equip" / "Your gold can forge this now" / "...can upgrade this now" | docs/88 header; docs/83 §8 (`first_run.next_*`); docs/10 "Onboarding" (`after_run` steps retry, equip, relic, skill, strike) |
| | **First purchase:** one run's gold buys the first strike. "One +3" takes 1 run at P50 for every cohort | docs/79 runs table |
| | With `goals.txt` on, the near-goals card would replace the forge hint: three rows (what this run won first, then the nearest hero, skill, map, relic, anvil strike or achievement), with bars showing before and after the run. "Nothing expires ... nothing points at the store" | docs/88 "The rule", "The card" |
| **30** | **Careful player:** still in the first climb. Floors 1-4 take about 28 min, so at minute 30 they are early on floor 5 (the crowds of docs/72, the Starved Astronomer). The result screen, the anvil and any near goals are still ahead; the climb ends at about minute 37 | docs/77 §1 lengths, §2 item 5 |
| | If the player closes the game after a gate, the next launch offers to go on from that floor's start | docs/95 (10); docs/96 "Sahibin bakacakları" 2 (not yet seen on a phone) |
| | **Clumsy player:** two or three runs in. They have seen the result screen and most likely bought a first strike | docs/79 (clumsy run 17.7 pilot minutes after the softer game, header note) |
| | Ilya opens once map 1 is cleared | docs/89 §5; `docs/store/closed-test-testers.md` §4 item 5 |
| | **The trial of the day** (if `daily.txt` were on) is a card under the map choice's title. A tap starts the day's run on map 1, tier Forged, with the same seed on every try. 60 gold once for the goal; stamps with gifts at 3, 7, 15, 30, 60 and 100; no streak, no countdown | docs/89 §1, §2, §6 |
| | A new player would meet the trial card "on the first day". Since the first launch skips the map choice, the first sight of it would be after the first run (my inference) | docs/89 §7 |
| | Goals are met in one try by 68-100 % of pilots, depending on the trial | docs/89 §1 table |

**Three things the first 30 minutes show.**
1. **For a good player the meta loop comes late.** docs/04 ("First 5 minutes") wants a "meaningful reward" and the "return loop visible" by
   minute 3-5. A careful player sees the first result, the anvil and the goals at about minute 37.
2. **The first hero is a hard one.** The Vanguard has no crowd weapon of his own, and without the Gravity Anvil his first-card pilots lose
   about 37 points of completion (docs/77 §4.4). The first death will most often come on floor 1 or 2, from the pit or the horde.
3. **The return hooks exist but are switched off.** The near goals (docs/88) and the trial of the day (docs/89) are built and tested in
   code. The first-run hints have not yet been seen on a phone (docs/96 step 4).

---

## 3. Ten proposals to keep players

### 3.1 First: how the closed test sees numbers at all

**What reaches the owner.**
- Nothing leaves the phone. The game writes `telemetry/events.jsonl` locally (docs/10 header). The closed-test build has no analytics
  SDK (docs/95 (22)), and the store forms answer "no data collected" (`docs/store/README.md`).
- `Tools/TelemetryReport` already prints, from pulled phone folders:
  - D1, D7 and D30 on Istanbul days;
  - play-session length and sessions a day, against 6-10 min and 2-4 a day;
  - each phone's first run, step by step;
  - deaths by floor and killer;
  - achievements by the first-open day.

  Its README warns that a phone keeps about three files of 256 KB: "pull the testers early and often".

**Three ways to get the lines.**
- (a) An adb pull from the testers the owner can meet. Ask each tester first.
- (b) The feedback form. It already asks "Would you open it again tomorrow?" (`closed-test-testers.md` §5, question 13).
- (c) A user-started "copy my test numbers" line in the settings: about ten counts the tester pastes into the form.

  Proposal (c) is new and **must be checked against the "no data collected" answer** before it is built. I did not check whether data a
  user sends by hand counts as collected.

**Play Console.** I could not confirm from Google's help pages that it shows retention for a closed track.

**What 12-20 testers can and cannot show.**
- One tester is 8.3 points at 12 (docs/59 §5). 6 of 12 coming back means anything from **25 % to 75 %** (Wilson 95 %); 10 of 20 means 30-70 %.
- Split into two groups of 8, a test has an 80 % chance of seeing a difference only when it is about **10 % against 80 %**. With groups of 10
  it is 84 % for the same gap, and only 43 % for 30 % against 80 % (computed here, Fisher's exact test).
- **So no A/B test of retention in the closed test.** For each proposal: set a target before the test, read **per-run and per-tester
  timings**, which give many observations, and treat D1/D7 only as a smoke alarm.
- D30 cannot be read in a 14-day test at all.
- The testers are invited and are asked to play "at least two runs on the first day" (`closed-test-testers.md` §4). Their D1 and
  second-run rate are therefore inflated and must not be compared with the benchmarks in section 1 (docs/04, "Do not compare
  incentivized testers").

### 3.2 The ten, ranked by effect for the cost

| # | Proposal | Why | Cost | How to measure in the closed test (target set beforehand) |
|---|---|---|---|---|
| 1 | **Switch near goals on for the closed test** (`DevelopmentStart.Goals()` true, docs/88), after one look at a phone | **Effect high.** It is docs/04's "one more run" mechanism, built and tested in code. docs/04's diagnostic names "goals become unclear" as the cause of good D1 and poor D7. Today the result screen shows only the forge hint | S | Share of result screens followed by a new `run_start` in the same play session: **≥ 60 %**. Median seconds from `run_end` to the next `run_start`: **≤ 20 s**. Both are per-run, so there are tens to hundreds of observations, but there is no control group, so they show the level, not the cause. Form question 11 ("where did you stop") should not name the result screen |
| 2 | **Make the first death teach one thing and show what was kept.** Name the killer, with one line for the top three floor-1 killers: the pit's glow, the horde Grunt, the Warden's slam (docs/77 §1). Show the gold kept ("half if you fall", docs/83 §8). One large "Again" button | **Effect high on D1.** The pit was the top killer of floor 1. docs/04 says time from death to the next fight "should be short". `first_death` already logs the floor, the active seconds and the cause (docs/10) | S-M | After `first_death`, the share whose next `run_start` comes within 5 min: **≥ 80 % of testers**. Run 2's pit deaths fewer than run 1's. Form question 7 ("where and why did you last fall") names the right cause in **≥ 2 of 3** answers. With 12 testers this is 12 first deaths: only a result like 4 of 12 or 11 of 12 says something |
| 3 | **Point the first gate at the anvil.** On the install's first run only, the stop panel says what Extract's gold buys now (e.g. "Extract: strike your weapon now"). The player still chooses | **Effect high.** A careful player otherwise first reaches the result, the anvil and the goals at about minute 37 (section 2). docs/04 wants the return loop visible by minute 5. One run's gold already buys the first strike (docs/79) | S | Minutes from `first_open` to `first_basma` (docs/10): **median ≤ 15 min**. Share of testers with `first_basma` in their first play session: **≥ 75 %**. Share choosing Extract at run 1's first gate (`extract_choice`): reported, no target. Timings per tester work with 12 testers; a share does not, except at the extremes |
| 4 | **Switch the trial of the day on, shown only after the first cleared map** (docs/89 §7's own fallback) | **Effect medium-high on D1-D7.** It is the only "reason to open the game today" that is built. It has no streak and no loss for staying away (docs/89 §2), and it pays 60 gold, less than a second normal run | S | Trial days a tester (`run_start.trial`, docs/89 §5): **median ≥ 4 of 14** among testers who come back at all. Share of active days with a trial run: **≥ 40 %**. Stamps a tester at day 14. D1/D7 only as a smoke alarm: 12 testers cannot say the trial caused a return, only whether it was used |
| 5 | **Give the starting hero a fairer first climb.** Lift the Ember Mines for the three heroes with no crowd weapon (docs/77 §4.4's own recommendation), or mark the crowd weapon card "recommended" on the first runs. Read it first under docs/56's rule | **Effect high for new players.** The Vanguard is the first hero, and without the Anvil his first-card pilots finish about 37 points less (docs/77 §4.4). His clumsy completion was 36.4 % (49.9 % with the softer pit) | M | First the simulation: floor-1 deaths of the clumsy and first-card Vanguard (`WholeClimbResearch`). Then the test: share of runs 1-3 that end on floor 1 (`run_end`, `first_death.floor_index`): **≤ 25 %**. The test cannot measure this finely (12-60 runs); the simulation is the evidence, and the phones only catch something gone wrong |
| 6 | **Say that a gate saves.** On Descend: "Saved here: you can close the game and go on later" (resume ships, docs/95 (10)) | **Effect medium.** A climb (about 37 min) is far longer than GameAnalytics' P90 session (about 8-9 min). A floor (about 7.5 min) fits the game's own 6-10 min target (docs/59 §5) | S | `play_session` length: **median 6-10 min**. Sessions a day: **2-4**. Both are printed by `Tools/TelemetryReport`, with many sessions per tester. Share of climbs killed after a gate that are resumed (`run_interrupted` followed by `run_resume`): **≥ 70 %**. The testers' text already explains resume, which helps this number |
| 7 | **Measure, then tune, the first minute:** the first level-up card within 30 s, and the floor-1 boss by about minute 5 | **Effect medium.** docs/04's first-5-minutes rule (first upgrade at 15-60 s, elite or boss at 3-5 min). None of the docs read states our time to the first level-up | S | `upgrade_selected` active seconds on `lifetime_run` 1: **median ≤ 30 s**; `boss_start` of floor 1: **median ≤ 7 min**. These are timings, so a median of 12 is meaningful. A tuning change is an XP threshold or the gate hold (docs/10's 3:30) |
| 8 | **Make 2-3 achievements fall in the first session.** Choose which of the 45 winnable ones are first-hour ones | **Effect low-medium.** Achievements ship (docs/95 (13)). The near-goals card already makes room for their line (docs/88 "The card") | S | Achievements earned on the first-open day: **median ≥ 2 per tester**. `Tools/TelemetryReport` prints them with counts against docs/76 §4's simulated players |
| 9 | **No week without a +1.** Give the surplus materials a use, or put a cheaper step before the long gold waits | **Effect medium on D7-D30.** P50 players go 23-39 runs without a level on five floors (docs/79 §3); at median playtime that is about a month (guessed, section 1.4). "Gold is the only thing a player ever waits for" (docs/79 §2) | M | Runs between `currency_spent` events per tester: **no tester with ≥ 10 runs goes more than 5 runs without a spend**. **Honest limit:** most testers will not reach the wall in 14 days, so the test can barely see it. docs/79's model is the evidence |
| 10 | **One opt-in reminder a day, only for the trial.** A local notification with no SDK, offered after the first stamp, off unless chosen | **Effect uncertain.** docs/04 allows return hooks but warns: "Do not attempt to 'fix retention' with notifications if the first session is weak". So it comes last, after 1-9. It needs the Android 13+ notification permission and a re-check of the store forms | M | Share who opt in; return days of those who did against those who did not. **Cannot be read with 12-20 testers:** the groups choose themselves and are tiny. Ship it only if 1-9 are done and the form asks for it |

**Order of work.**
- 1, 4 and 6 are a switch or a line each, and could go into the first closed-test build. Each one changes what the testers see, so it
  needs the owner's decision.
- 2, 3 and 7 are small builds.
- 5 and 9 need a balance or economy read first.
- 10 waits.

---

## 4. What could not be found

- **Genre retention for 2025-2026.**
  - No D1/D7/D30 for survivor-likes, roguelites or mobile "bullet heaven" from any 2025-2026 source.
  - GameAnalytics 2026 says "genre-level benchmarks are unavailable in this report".
  - Adjust 2026 gives a D1 by genre only: action 19 %, hybrid casual 27 %. Its D7 and D30 are given for all games only.
  - The only genre numbers are from 2022: Survivor.io and Archero via Naavik and data.ai, and AppsFlyer's genre table via Mistplay.
- **Runs a day.** No benchmark in any source, for any genre.
- **Sensor Tower, State of Gaming 2026.**
  - Its retention by segment is only in charts. The PDF was too large to fetch, and the summaries give no figures.
  - "Top 25 casual games' D7 averaged 14.9 % in December 2025" and "midcore leads every window" appeared only in search summaries, not on
    a page I could read. They are not used above.
- **Liftoff.** The 2025 Casual Gaming Apps Report is behind a form, which was not filled. No 2026 gaming report with retention was found.
- **AppsFlyer.** No 2025-2026 retention table by genre was found.
- **data.ai.** No 2025-2026 report under that name was found.
- **Unity Gaming Report 2025.** It is a developer survey (e.g. most developers say playtime is rising). It has no measured session length.
- **Turkey in GameAnalytics.** The report does not say whether Turkey is counted in "Europe" or the "Middle East". Turkey cuts come from
  Adjust only, through secondary articles. The Türkiye 2026 report itself went to subscribers.
- **Session definitions.** Neither GameAnalytics' nor Adjust's definition was in the pages read. Their session lengths differ about
  ten-fold (3-4 min against 30-47 min).
- **Developer postmortems.** No mobile survivor-like postmortem with retention numbers was found. The only one in the genre is a PC Steam
  demo's median playtime.
- **Play Console.** Whether it shows retention or active users for a closed track was not confirmed in Google's help pages.
- **Numbers in the repository that I could not trace.**
  - docs/59 §5 quotes "GameAnalytics' October 2026 medians" (D1 20.8 %, D7 3.8 %, D30 0.9 %; top quarter 28.3 / 6.9 / 2.0 %). The report
    I found covers the calendar year 2025 and gives about 22 %, under 4 % and 0.68-0.79 %.
  - docs/97 §1's "the genre's leaders hold about 45 of 100 the next day" matches only the 2022 Survivor.io estimate.
- **In our own docs.**
  - The time to the first level-up card.
  - A per-floor death table for today's game (after docs/82 and the softer pit). docs/77 §1's table is of the game before them.
  - Whether the testers' Vanguard is the only hero of a fresh profile, which I inferred from the testers' text.

---

## Özet

- Sektör numaraları ve 2025 verileri (GameAnalytics, bütün türler): ortanca oyunda 100 kişiden ertesi gün 22'si, 7. gün 4'ü, 30. gün 1'den azı dönüyor. En iyi %10'da bu sayılar 40, 11-12 ve 4.
- Türkiye'de durum daha zayıf: Adjust'ın 2026 ilk yarı verisinde ertesi gün %20, 7. gün %6, 30. gün %1.
- Bizim hedefimiz (D1 %30-35, D7 %10-12, D30 %4-6) en iyi %10 düzeyinde.
- Bu türe (survivor-like) özel 2025-2026 sayısı bulamadım; yalnızca 2022'den Survivor.io'nun ertesi gün yaklaşık %45'i var. Günde kaç sefer oynandığına dair hiçbir kaynakta sayı yok.
- Bizde bir kat bir insan için yaklaşık 7,5 dakika, bütün tırmanış yaklaşık 37 dakika. İyi oynayan yeni oyuncu sonuç ekranını, örsü ve hedefleri ancak 37. dakikada görüyor.
- Geri getiren iki özellik (yakın hedefler ve günün sınavı) yapıldı ama oyunculara kapalı.
- En ucuz ve en etkili üç adım: yakın hedefleri açmak, ilk ölüm ekranında ne olduğunu ve neyin kaldığını göstermek, ilk kapıda örse yönlendirmek.
- 12-20 testçiyle dönüş oranı ölçülemez; 12 kişiden 6'sı dönerse gerçek oran %25 ile %75 arasında herhangi bir yer olabilir. Hedefleri önceden yazalım ve ölçmek için kişi başı süreleri kullanalım.
- Testte veri telefondan çıkmıyor. Telefonlardan erken ve sık çekmek, ya da testçinin kendi gönderdiği bir özet gerekiyor; ikincisi önce "veri toplanmıyor" beyanına karşı kontrol edilmeli.
