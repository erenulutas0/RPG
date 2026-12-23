# 79 - The economy over five floors (2026-12-15)

docs/73 task 31.

**The incomes.** Measured on the same binary, 100 seeds a hero (Vanguard, Ilya), five cohorts, typical hands, with `GearEconomyResearch`:
- today's climb (floors 1-3 and the finale): `ECONOMY_CLIMB=today`, kept as `Tools/Economy/income-today-2026-12-15.csv`;
- the six-stage climb with everything built on (floors 4 and 5 placed with their own crowds and bosses, the finale as floor 6):
  `ECONOMY_CLIMB=five`, kept as `income-five-floors-2026-12-15.csv`.

Then `gear_economy.py --five`. Every table below is that script's output: 1,000 players a cell, docs/58's calendar (an hour of play a day),
four items, boosters, a quarter of gold to efsun.

    python Tools/Economy/gear_economy.py --income Tools/Economy/income-today-2026-12-15.csv --five Tools/Economy/income-five-floors-2026-12-15.csv --players 1000

**Floors 4 and 5 drop no material of their own** (`GearCurrency.TryMaterialOfFloor`). They do drop seals, boosters and items as any floor
does (`LootRule`), and the model reads them so.

**A fix found on the way.** Today's floor-3 boss is Rootmother Myrr, and `GearEconomyResearch` did not count it as a boss (`bosses_f3` was 0
since Myrr shipped). It does now. So today's income, re-measured here, pays floor 3's boss drops; the 2026-11-16 file predates Myrr.

> **Read again on 2026-12-23**, with docs/82's softer gate bosses and floor 1's pit at half its harm (`income-five-floors-2026-12-23.csv`,
> beside the same read on the game before them, seeds 1-100). **The pace holds: gold an hour moves by 2-3 %** (careful 1,896 to 1,841, first-card
> 1,907 to 1,855, clumsy 1,874 to 1,837). The clumsy win more often and stay longer: 542 gold a run (425) in 17.7 minutes (13.6), so set +9
> takes them 124 runs in place of 160 and the same 36 days. The auto-farmer, who presses nothing, now earns 1,571 an hour (1,301), still 15 %
> under a player. The tables below are the first read.

## Income a run and an hour (mean, Forged)

| Cohort | Climb | Completed | Minutes a run | Gold a run | Gold an hour | Ember | Quicksilver | Spore | Deep | Forge Seal | Hammer | Items |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| careful | today | 97 % | 14.0 | 513 | 2208 | 3.94 | 2.93 | 2.91 | 0.00 | 0.43 | 0.116 | 1.51 |
| careful | five floors | 96 % | 21.9 | 691 | 1897 | 3.94 | 2.93 | 2.91 | 0.00 | 0.67 | 0.193 | 2.08 |
| first-card | today | 85 % | 12.9 | 479 | 2226 | 3.83 | 2.69 | 2.57 | 0.00 | 0.41 | 0.107 | 1.37 |
| first-card | five floors | 84 % | 19.8 | 631 | 1916 | 3.82 | 2.69 | 2.57 | 0.00 | 0.60 | 0.178 | 1.87 |
| clumsy | today | 54 % | 9.5 | 329 | 2081 | 2.85 | 1.70 | 1.64 | 0.00 | 0.28 | 0.072 | 0.91 |
| clumsy | five floors | 50 % | 13.5 | 423 | 1876 | 2.86 | 1.70 | 1.65 | 0.00 | 0.40 | 0.114 | 1.20 |

## Runs and days to each milestone (P50 runs (days at an hour a day); four items, boosters, a quarter of gold to efsun, no video)

| Cohort | Climb | One +3 | One +6 | One +9 | Set +9 | Set +9, P90 runs |
|---|---|---|---|---|---|---|
| careful | today | 1 (0.2 d) | 4 (0.9 d) | 31 (7.1 d) | 131 (30.3 d) | 172 |
| careful | five floors | 1 (0.4 d) | 3 (1.1 d) | 23 (8.2 d) | 97 (35.3 d) | 127 |
| first-card | today | 1 (0.2 d) | 4 (0.9 d) | 33 (7.1 d) | 140 (30.2 d) | 185 |
| first-card | five floors | 1 (0.4 d) | 3 (1.1 d) | 25 (8.2 d) | 107 (35.0 d) | 142 |
| clumsy | today | 1 (0.2 d) | 6 (0.9 d) | 49 (7.6 d) | 204 (32.2 d) | 271 |
| clumsy | five floors | 1 (0.4 d) | 5 (1.1 d) | 38 (8.4 d) | 160 (35.9 d) | 213 |

## What the next strike waits for, run by run until set +9 (share of runs after the anvil; P50 player)

| Cohort | Climb | Gold | Ember | Quicksilver | Spore | Deep | Longest stretch without a level, runs P50 / P90 | Left over at set +9 (mean): Ember / Quicksilver / Spore |
|---|---|---|---|---|---|---|---|---|
| careful | today | 100 % | 0 % | 0 % | 0 % | 0 % | 31 / 51 | 482 / 366 / 280 |
| careful | five floors | 100 % | 0 % | 0 % | 0 % | 0 % | 23 / 38 | 348 / 265 / 180 |
| first-card | today | 100 % | 0 % | 0 % | 0 % | 0 % | 33 / 57 | 505 / 359 / 258 |
| first-card | five floors | 100 % | 0 % | 0 % | 0 % | 0 % | 25 / 43 | 374 / 267 / 170 |
| clumsy | today | 100 % | 0 % | 0 % | 0 % | 0 % | 50 / 84 | 553 / 327 / 232 |
| clumsy | five floors | 100 % | 0 % | 0 % | 0 % | 0 % | 39 / 64 | 421 / 249 / 157 |

## The x1.50 gold video: how much sooner a player who takes every one gets there (P50)

| Cohort | Climb | One +6 | One +9 | Set +9 |
|---|---|---|---|---|
| careful | today | 25 % (1 run, 0.2 h) | 32 % (10 runs, 2.0 h) | 33 % (43 runs, 9.2 h) |
| careful | five floors | 0 % (0 runs, -0.0 h) | 30 % (7 runs, 2.5 h) | 33 % (32 runs, 11.1 h) |
| first-card | today | 25 % (1 run, 0.1 h) | 30 % (10 runs, 2.0 h) | 33 % (46 runs, 9.1 h) |
| first-card | five floors | 0 % (0 runs, -0.0 h) | 32 % (8 runs, 2.4 h) | 34 % (36 runs, 11.0 h) |
| clumsy | today | 33 % (2 runs, 0.2 h) | 31 % (15 runs, 2.1 h) | 33 % (67 runs, 9.4 h) |
| clumsy | five floors | 20 % (1 run, 0.1 h) | 32 % (12 runs, 2.4 h) | 32 % (52 runs, 10.8 h) |

## What it says

1. **Five floors are slower in days, faster in runs.**
   - A five-floor run pays about 35 % more gold (691 against 513 careful), plus more seals, hammers and items.
   - It takes about 57 % longer (21.9 minutes against 14.0), so gold an hour falls about 14 % (1,897 against 2,208).
   - Set +9 comes in fewer runs (97 against 131 careful) but more days (35 against 30).
   - Floors 4 and 5 pay about 103 gold each against floor 1's 178: deeper is not richer.
2. **Gold is the only thing a player ever waits for.** After the anvil, 99-100 % of runs wait on gold, never on a material, on both climbs.
   At set +9 a player holds hundreds of each material it cannot spend: careful on five floors keeps 348 Ember, 265 Quicksilver and 180
   Spore.
3. **Nothing to buy, and the long waits.**
   - After set +9 only efsun is left to buy, and the materials have no use.
   - Before it, the longest stretch without a level is 23-39 runs P50 on five floors and 31-50 today (P90 38-64 and 51-84). That is over a
     week at an hour a day: docs/58's "a week without a +1".
4. **The x1.5 gold video** brings set +9 about a third sooner on both climbs (32-34 % of the runs). Each video's absolute worth grows with
   the run's gold: 11 hours saved to set +9 on five floors against 9 today, careful.

## Should floors 4 and 5 have a material of their own? (proposed; names are the owner's)

**Measured:** `--deep-material` gives floors 4 and 5 a material (2 a clear, 1 an elite, as floors 1-3), and makes it pay for the +9 strike in
the Spore's place:
- five floors: nothing changes (set +9 in 97 runs either way), because gold, not materials, sets the pace;
- today's climb: +9 can never be reached, because there are no floors 4-5 to drop it. Every player stalls at +8.

**So, as a pacing tool, a deep material does nothing**, and as a key it walls off +9 for everyone who cannot reach floor 4. A third or more
of the clumsy cohort never does: 37 % of clumsy Vanguards reach it.

**What it could pay for instead, all proposals:**
- **A sink for the surplus.** Efsun lines, the Binding Rune's fifth line, or a cosmetic, rather than a basma step. Then reaching floors 4-5
  buys something the player otherwise cannot get, without walling the core path.
- **If floors 4-5 should pay more than floor 1,** that is a gold question: their per-floor gold (103 against floor 1's 178) is the lever, or
  the gold costs of +7 to +9.
- **The surplus of the existing materials** suggests their drop counts, or the materials' costs at +4 to +9, are loose. Tightening them
  would make a material, not only gold, the next thing to wait for, which is what a material is for.

## For the lead
- **The model's default output and `--video` output are unchanged** (checked: byte-identical against main's script on the same income).
- **The re-measured today income** differs from 2026-11-16 by Myrr's boss drops and by every change to the game since. docs/54's tables still
  read the old file.
