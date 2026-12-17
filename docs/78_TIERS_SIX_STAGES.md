# 78 - The difficulty tiers over six stages (2026-12-15)

docs/73 task 30. docs/54 section 21 fitted the tiers (Tempered x1.08 / x1.02, Inferno x1.15 / x1.10, Abyssal x1.20 / x1.14 enemy health and
damage) to four floors.

**The method.** `DifficultyTiersResearch` with `TIER_CLIMB=five` reads them on the six-stage climb, with task 29's levers: floors 4 and 5
placed with their own crowds, Choirmaster Nine and the Starved Astronomer at their gates, and the finale as floor 6.
- Each tier is played by its matched set (+5, +9, +9 with good efsun) against the same cohort ungeared on Forged, on the same seeds.
- Both shipped heroes, the clumsy, careful and first-card cohorts, typical hands, seeds 1-1000.
- The bar is docs/56's: the change at least **-1.0** points, and the 90 % CI's lower bound at least **-1.5**
  (`Tools/BalanceRule/paired_bootstrap.py`).

## 1. The shipped tiers on five floors (seeds 1-1000, 2,000 runs a cohort)

| Comparison | Cohort | Change | Points | 90 % CI (points) | SD per 400 seeds (completions) | First half / second half |
|---|---|---|---|---|---|---|
| Tempered with the +5 set vs Forged ungeared | clumsy | +65 | +3.25 | +1.50 to +5.00 | 13.4 | +21 / +44 |
| Tempered with the +5 set vs Forged ungeared | careful | +17 | +0.85 | +0.05 to +1.70 | 6.4 | +11 / +6 |
| Tempered with the +5 set vs Forged ungeared | first-card | +60 | +3.00 | +1.85 to +4.10 | 8.8 | +19 / +41 |
| Inferno with the +9 set vs Forged ungeared | clumsy | +65 | +3.25 | +1.55 to +5.00 | 13.3 | +48 / +17 |
| Inferno with the +9 set vs Forged ungeared | careful | +27 | +1.35 | +0.60 to +2.15 | 6.0 | +12 / +15 |
| Inferno with the +9 set vs Forged ungeared | first-card | +63 | +3.15 | +1.95 to +4.30 | 9.1 | +26 / +37 |
| Abyssal with the +9 set and good efsun vs Forged ungeared | clumsy | +106 | +5.30 | +3.45 to +7.15 | 14.0 | +52 / +54 |
| Abyssal with the +9 set and good efsun vs Forged ungeared | careful | +32 | +1.60 | +0.85 to +2.40 | 6.0 | +18 / +14 |
| Abyssal with the +9 set and good efsun vs Forged ungeared | first-card | +68 | +3.40 | +2.25 to +4.55 | 8.8 | +30 / +38 |

**All three tiers pass the bar, every cohort.** Every CI lies wholly above zero, so by docs/56 rule 3 all nine are easings: the matched set
plays its tier more easily than an ungeared player plays Forged.

The easings are **a little larger than on four floors**, read on the same seeds, two code versions (f826cf46 and 2e2ec8d9) (corrected 2026-12-17, docs/73 task 46). The first version
compared docs/54's confirmation (seeds 5201-8400, Tempered clumsy +2.6, Abyssal clumsy +2.9) with these, so most of the gap was the
seeds. Today's four-floor climb (`TIER_CLIMB` unset), seeds 1-1000, both heroes, typical hands, re-read on 2026-12-17 (lead-task-46 at
2e2ec8d9, 54 minutes):

| Tier (gear) | Cohort | Four floors: points (90 % CI) | Five floors (the table above) | Five minus four |
|---|---|---|---|---|
| Tempered (+5) | clumsy | +2.95 (+1.20 to +4.70) | +3.25 | +0.30 |
| Tempered (+5) | careful | +0.40 (-0.25 to +1.10) | +0.85 | +0.45 |
| Tempered (+5) | first-card | +2.80 (+1.65 to +3.90) | +3.00 | +0.20 |
| Inferno (+9) | clumsy | +2.80 (+1.05 to +4.55) | +3.25 | +0.45 |
| Inferno (+9) | careful | +0.35 (-0.30 to +1.00) | +1.35 | +1.00 |
| Inferno (+9) | first-card | +2.35 (+1.20 to +3.50) | +3.15 | +0.80 |
| Abyssal (+9g) | clumsy | +5.00 (+3.20 to +6.85) | +5.30 | +0.30 |
| Abyssal (+9g) | careful | +0.60 (-0.05 to +1.25) | +1.60 | +1.00 |
| Abyssal (+9g) | first-card | +2.50 (+1.40 to +3.60) | +3.40 | +0.90 |

- Five floors ease more in all nine cells, by 0.2 to 1.0 points: most for careful and first-card, least for clumsy.
- Each gap is inside the two reads' CIs, so no single cell proves it; nine of nine in one direction is the evidence. The two extra floors
  give gear more fights to tell in.
- Abyssal clumsy's +5.3 is not new to five floors: on four floors these seeds give +5.0.
- The five-floor table was read on f826cf46's code. What changed since (resume, the profile's write check, the loot ledger) is outside the
  fights, but five floors were not read again on today's code.

**The bosses** on five floors are in the PR's tables (`difficulty-tiers.md`), including Nine on floor 4 and the Astronomer on floor 5.
- Their P50s move by at most a second or two between tiers.
- The floor-1 Warden stays at 43-46 s, at or just under the band's floor (45-65 s), as task 29 found for the whole climb.

## 2. Steeper multipliers, tried (seeds 1-400, proposed only where they help)

To bring the easings back to four floors' size, each tier was tried a step steeper:
- Tempered x1.14 / x1.06;
- Inferno x1.22 / x1.14;
- Abyssal x1.30 / x1.20.

| Comparison | Cohort | Change | Points | 90 % CI (points) | SD per 400 seeds (completions) | First half / second half |
|---|---|---|---|---|---|---|
| Tier candidate `abyssal@1.30/1.20` vs Forged ungeared | clumsy | -31 | -3.88 | -6.75 to -1.00 | 13.9 | -12 / -19 |
| Tier candidate `abyssal@1.30/1.20` vs Forged ungeared | careful | -37 | -4.62 | -6.25 to -3.00 | 8.1 | -16 / -21 |
| Tier candidate `abyssal@1.30/1.20` vs Forged ungeared | first-card | -75 | -9.38 | -11.62 to -7.25 | 10.7 | -36 / -39 |
| Tier candidate `inferno@1.22/1.14` vs Forged ungeared | clumsy | -37 | -4.62 | -7.38 to -1.88 | 13.6 | -19 / -18 |
| Tier candidate `inferno@1.22/1.14` vs Forged ungeared | careful | -13 | -1.62 | -3.12 to -0.25 | 7.0 | -4 / -9 |
| Tier candidate `inferno@1.22/1.14` vs Forged ungeared | first-card | -44 | -5.50 | -7.62 to -3.50 | 9.9 | -25 / -19 |
| Tier candidate `tempered@1.14/1.06` vs Forged ungeared | clumsy | -32 | -4.00 | -6.62 to -1.38 | 12.9 | -17 / -15 |
| Tier candidate `tempered@1.14/1.06` vs Forged ungeared | careful | -24 | -3.00 | -4.62 to -1.50 | 7.7 | -12 / -12 |
| Tier candidate `tempered@1.14/1.06` vs Forged ungeared | first-card | -37 | -4.62 | -6.62 to -2.62 | 9.9 | -24 / -13 |

**All nine candidates fail the bar** (-1.6 to -9.4 points). The steps overshoot. One step in health is worth far more than the easing it was
meant to take back, because a five-floor climb compounds it over six fights.

## 3. What is proposed

**Keep the shipped multipliers.** They meet the bar on five floors as on four, with easings a little larger (0.2-1.0 points on the same seeds, two code versions: f826cf46 and 2e2ec8d9). If the lead wants the easings trimmed, the
step to try is about a quarter of the one above (Abyssal about x1.22 / x1.16, Tempered about x1.10 / x1.03). That was not tried here; it
would be read on 1-400 and confirmed on a block the lead assigns.

## For the lead
- **No multiplier is changed.** `DifficultyTier`'s constants stand.
- **The research gained `TIER_CLIMB=five`.** Today's output stays byte-identical (checked on 3 seeds against main's binary).
