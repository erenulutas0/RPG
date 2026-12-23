# 89 - The trial of the day (2026-12-22)

A reason to open the game today (docs/04, "Return hooks"): one changed run a day, the same for everybody, with one goal, one small
reward and a stamp. Offline; the phone's date decides. **State:** built behind `development/daily.txt` (off: nothing of it is made).
To turn it on for everybody: `DevelopmentStart.Daily()` returns `true`. No Unity test has run on it (the licence has lapsed).

## 1. The day

`TrialCalendar.For(day)` gives the kind, the goal and the run's seed from the local date alone. The eight kinds come in shuffled
blocks of eight: each once a block, none two days running, its two goals in turn. A change of any date's trial needs a new
`TrialCalendar.Version`. Every try of a day plays the same seed, on map 1, tier Forged; going on past the gate is a normal climb.

> Read on 2026-12-23 in the game with docs/82's softer gate bosses and floor 1's pit at half its harm (261b035c). The clumsy meet the goals more
> often than in the first read (Glass Hammer's clear 64 to 85 %, level 28 80 to 93 %); the careful and first-card stay within 7 points.

| Kind | What it does | Goals | Met in one try, % (careful / first card / clumsy) |
|---|---|---|---|
| Glass Hammer | damage +50 %, health -30 % | clear; 15 foes by skill | 99/90/85; 83/89/89 |
| Ember Guest | Ilya; area +25 % | clear; 600 foes | 100/100/100; 100/100/100 |
| Iron Shell | armour +50, walk -15 % | clear with 50 % health; 20 by skill | 97/87/77; 79/92/95 |
| Early Curse | map 2's Cursed Gold on map 1, health +10 % | 200 gold; clear | 96/89/70; 92/86/68 |
| Wide Fire | Ilya; area +40 %, attack speed -15 % | 700 foes; clear with 50 % | 100/100/100; 99/98/87 |
| Swift Feet | walk +30 %, health -10 % | 2 foes by the pit; level 25 | 80/91/88; 100/94/87 |
| Borrowed Blades | Daggers for the Sword; crit +20 %, armour +25 | 2 elites; 600 foes | 100/97/97; 100/96/94 |
| Lucky Day | Ilya; luck +40, foes 10 % tougher | a chest; level 28 | 83/85/84; 100/99/93 |

Hero and weapon are lent for the run; the player's own choice, gear, skills and relic stay. 100 runs a cell (seeds 101-200), no gear,
no relic, a typical human's hands (docs/82); a plain Vanguard clears map 1 in 95/86/73, a plain Ilya in 100/100/97. The pilots do not
play for the goal, so a person should do better. **The next 400 days on their own seeds:** every one is met by at least one of the three
pilots in one try, 300 by all three. The climb as `TRIAL_FLOORS=4` plays it, 60 runs, careful / first card: plain Vanguard 58/49
completed, the Vanguard's trials 53-59 / 41-59; plain Ilya 60/58, hers 59-60 / 57-59. Iron Shell is the one clearly easier than a
plain climb. Measure again: `DailyTrialResearch` (explicit, `Tools/CombatChecks`).

The twist is stat lines put on once after the gear (`TrialTwist.Apply`), one body the scene and the simulation both call; the curse
is map 2's own modifier (`EncounterController.FirstFloorModifier`). No new combat rule.

## 2. The reward

**60 gold a day**, once, for the goal: 12 % of a careful run's 513 and 18 % of a clumsy one's 329 (docs/79), so a second normal run is
always worth more than the trial's bonus. It goes straight to the profile as the goal is met, whatever happens to the run after, and
the video's half does not touch it. **Stamps** only grow: gifts at 3, 7, 15, 30, 60 and 100 stamps (100, 150, 250, 400, 500, 500 gold),
none a careful run's worth. The stamps' metal follows the gifts: iron, brass from the third, quicksilver from the 15th, ember gold
from the 30th. No streak, no countdown, no paid try; a missed day leaves no gap on the page.

## 3. The clock

A date with a stamp never pays again; every other date is open. Nothing else is remembered of the clock, so nothing can lock.

| Case | What happens |
|---|---|
| Set back | the old days have their stamps: 0 gold |
| Set forward | that day can be earned early, by playing it; it pays nothing when it comes; the days between stay open |
| Set forward and put right | the honest days go on paying |
| Fell back to 1970 | a trial like any other; then the real date's |
| Flight west or east | the repeated date pays nothing; a skipped one is a missed day |
| Midnight in a run | the run keeps the trial it began with and stamps that day |

What stays possible: someone who sets the clock forward day by day earns each date by winning its run. A normal run pays more.

## 4. What is saved

`trials.json` (`TrialStore`, in the manner of `AchievementStore`: sealed, versioned, a backup; a file nobody can read is set aside as
`trials.unreadable.json`; a newer build's is left alone and no trial is offered). The profile's version is as it was. "Delete my data"
takes both. The stamp is written with what it owes before the profile is paid, and the debt is struck out after: a kill between the
two files pays once, at the next launch. A lost or damaged file loses stamps, and a day could then pay again. A suspended climb
(docs/75) keeps its trial in the checkpoint (`ClimbStateData.trial`) and goes on with it, days later too.

## 5. What counts

A trial's run is a run: gold, loot, cleared maps, tiers, unlocks and achievements count as always, since its foes and maps are the real
ones. Clearing map 1 with the lent Ilya unlocks her, as carrying the Staff does. Achievements of a lent hero are kept and seen once she is
unlocked. `run_start` carries `trial` (the kind) on such runs only, so docs/77's cohorts can leave them out.

## 6. On the screens

- **Map choice** (`MapChoiceView.Trial`): one card under the title; a tap starts the trial. The panel is 204 units taller: whole on a
  1080x2340 phone, at nine tenths on a 16:9 one. Its button opens the stamps (`TrialStampsView`).
- **HUD** (`TrialHudView`): a small line left of the clock. **Result** (`RunResultView.Trial`): a second line under the run's numbers.
  Beside the portrait (docs/90) the longest one breaks in two, so the numbers' box is 108 units tall on a trial's run.
- **Near goals** (docs/88): a hero not unlocked yet and a lent weapon are left out of the skills and strikes they name.
- The numbers are in `TrialLayout`, the words in `TrialWords` (`daily.*`).

## 7. Weak points

- Seen in no Unity: `DailyTrialFlowTests` is compiled only.
- The same seed each try means the same offers and drops each try. That is the point of a shared day, but a lucky one can be repeated.
- A new player meets the card on the first day. If that is too much, show it after the first cleared map.
