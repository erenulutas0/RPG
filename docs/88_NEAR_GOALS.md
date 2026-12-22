# 88 - Near goals on the result screen

docs/04 ("One more run"): after a run the player sees how close the next good thing is. Built 2026-12-22, unseen in Unity,
behind `development/goals.txt` (any text but `off`). Without the file nothing is made and the forge hint stands. To give it to
every player: `DevelopmentStart.Goals()` answers true.

## The rule (`Progression/NearGoals.cs`)

Pure, in whole numbers. `All` lists what the profile can still win and the player can work at now; `Best` picks three.

| Goal | Listed when | Bar |
|---|---|---|
| Difficulty tier | every map of the tier below is open | floors cleared of the Ascent, with this run's rooms |
| Hero | its floor is the next one or already cleared | the same; with a feat, half this run's way and half its tally, from zero each run |
| Skill of the run's hero | its floor is next, then at its price; skill 3 after skill 2 | floors, then gold |
| Map | the next one, on the chosen tier first | floors |
| Relic | the cheapest not owned | gold |
| Anvil strike | the weapon and each piece worn; none while a reroll waits | the shorter of gold and material |
| Achievement | `achievements.txt` on; under way, not hidden, not another hero's | best run |

Three, one of a kind. What this run won comes first, then the nearest. First pass: at most two that spend the same gold, at
most one of them affordable, a floor to clear asked once. A second pass fills an empty row with whatever is nearest. Ties: the
order of `GoalKind`, then the catalogue's. A player with everything gets no card and keeps the hint.

"Before" is the profile as the scene starts, held in memory: no save, no new file. A resumed climb (docs/75) takes back what its
earlier floors banked and opened.

One known gap: a run that opens skills 2 and 3 at once names skill 2 only (the third cannot be forged before it).

## The card (`UI/RunResultView.Goals.cs`, `UI/GoalLayout.cs`)

It takes the forge hint's place, above the buttons, and grows the surface. Heights in canvas units, three rows:

| Shape | Card | Grows by |
|---|---|---|
| Full | 378 | 211 |
| Small (one line a row) | 264 | 97 |
| Bare (small, no heading) | 220 | 53 |
| Bare, two rows | 156 | 0 |

The largest that fits is taken, after 106 kept for the achievements' line when the run earned any. On the shortest safe area
(1760): Full alone or with that line, Small with the offer, Bare with both. At 1760 the achievements' badges become their line.
Whatever makes the surface taller before `ShowGoals` is counted, so the card gives way to it.

The dark part of a bar is what was there before the run, the bright part what it added. Bars move on unscaled time; the buttons'
half second is untouched. A won row stands on a gold plate, swells once, and the run's painted ring and sparks play on it. The
card catches no tap. Nothing expires, nothing is lost by staying away, nothing points at the store.

## The map choice

Not built there: the screen is full, and three rows shrink every card by a fifth
(`ArtDirection/2026-12-22/next/goals/harita-ekrani.png`). Its locked cards already say what opens them.

## Tests

`NearGoalTests` (EditMode and CombatChecks): the cases above, 6000 random profiles, both languages, the card's shapes.
`NearGoalFlowTests` (PlayMode) is compiled only. `AllSwitchesFlowTests` now runs with this switch too. First Unity run: the
pictures in the wells, the celebration, and the small rows' legibility on a phone.
