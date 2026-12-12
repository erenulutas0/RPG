# 72 - The new floors' own enemies: the Husher, the Bell Thrall, the Void Moth, the Lens Stalker (design, 2026-12-13)

Floors 4 and 5 (docs/66, docs/71; behind `development/floors-4-5.txt`) play the Gardens' creatures: the Pollen Wraith, the
Grunt and the Runner in the horde, the Cinder Bloom at the elite post. This gives each floor two of its own, from the
research (`docs/research/2026-12-06_yeni_haritalar_arastirma_TR.md` 3.1 and 4.1, docs/44's names). The owner's art for the
four is delivered (`ArtDirection/2026-12-12/new-floor-enemies-01`, 114 sprites; measured: the contract holds).

## 0. The short version

| | Floor | Takes the place of | What it does | What the player does |
|---|---|---|---|---|
| **Husher** | 4, horde | one Grunt at a time | stops by a pillar and puts out its shadow while he lives | kill him, or take another pillar |
| **Bell Thrall** | 4, elite (Clapper Post) | the Cinder Bloom | rings a ring of sound from 1.5 to 5 units round him | step in close, or stay far out |
| **Void Moth** | 5, horde and halls | the Pollen Wraith | flies straight over ledges | do not count on a ledge |
| **Lens Stalker** | 5, elite (Telescope Post) | the Cinder Bloom | burns the hero's spot from afar, leaps away once when reached | keep moving, climb to it |

**The bar (docs/56):** the climb's completion against today's floors 4-5 on the same seeds - careful, first-card and clumsy
at least -1.0 point, the 90 % bound at least -1.5; standing no easing past +1.0. The four are there for variety, not for
more difficulty: where a number is in doubt the gentler one starts.

## 1. What binds all four

- **One body for both sides.** Every rule is pure, in `Assets/_Project/Scripts/Combat/`, its float products in never-inlined
  bodies; the scene's service and the simulation step the same clocks (docs/21's lesson).
- **Nothing changes off floors 4 and 5.** Floors 1-3 and the finale, and a run without the switch, are the runs they were; the
  default batch stays byte-identical.
- **Every blow is told beforehand** for at least 1.0 s and can be walked out of at the hero's own pace from anywhere in it.
- **A clock holds whenever the encounter holds**: an open choice, the boss's reveal, the pause.
- **The hero pays a share of its maximum health** (as the Warden's slam, the bell), so the numbers hold at any level; the
  elites' weapons stay ordinary weapons, at the floor's tier.
- A jump does what it does against the Warden's slam today: nothing new is invented here.

## 2. The Bell Thrall (`BellThrallRule`, `BellThrallClock`)

He walks to the hero and rings. While the bell is drawn back and while the ring runs he is rooted and his weapon is held.

| | Start | Sweep |
|---|---|---|
| First ring after he walks in | 2.5 s | 2-4 |
| Period, from one ring's start of warning to the next's | 5 s | 4-7 |
| Warning (`ring-0`) | 1.0 s | 1.0-1.3 |
| The ring (`ring-1`): from, to, in | 1.5 to 5 units in 0.8 s | 4-5.5 |
| The hero pays | 12 % of maximum, once a ring | 7-12 % |
| He begins a warning only with the hero within | 7 units | - |
| Maul | the Bloom's: 2.16 every 1.8 s at reach 1.2 | - |
| Health | fitted: the elite fight's P50 within 15 % of the Bloom's on that floor, per cohort careful and standing | |
| Walk, gold, experience | 1.2, 20, 10 (the Bloom's) | |

**The hit.** At the ring's start a hero within the inner radius is read as inside and that ring never touches him. Any other
hero is struck on the first step on which the front has reached him (his distance at most the front), or goes free when the
ring ends at its outer radius before reaching him. The front is `inner + (outer - inner) * t / seconds`. The escape from the
worst spot: from 3.25 units either way, 1.75 units in 1.0 s, under half the hero's pace. Pillars do not stop it (it starts past
them as often as not); it is drawn as a ring on the floor, pale as the great bell's, its warning the two circles.

**With the great bell**: they may overlap. The pilot and the player answer whichever lands first. Measure how often both
strike within 1 s; over 0.1 a fight for the careful pilot, the Thrall holds his warning while the great bell swings.

## 3. The Husher (`HusherRule`, `HusherClock`)

One at a time, on the Choir only, never at the gate (Nine hushes his own pillar).

| | Start | Sweep |
|---|---|---|
| The first | 30 s into the floor's clock | 20-60 |
| The next | 20 s after the last one fell or left | 15-30 |
| He walks in as | the horde's next Grunt (role 1): its place, its tier, its health and reward; `HusherRule.IsDue` read at the spawn | health x0.6-1.5 |
| He stops | with the hero within 9 units and a pillar within 3.5 units of him (its face) | 2.5-5 |
| The hush (`hush-0`) | 0.8 s standing there, then the pillar's shadow is out (`hush-1`) | |
| It comes back | when he falls or leaves, or when he walks on: the hero is past 12 units | |
| His weapon | the Grunt's at half its damage, held while he hushes | |

The hushed pillar is the one nearest him as he stops (`BellHall`'s pillars, ties to the lower index) and stays it. To the
great bell that pillar gives no shadow, by the very path Nine's hush takes (`BellRule.ShelteringPillar(hall, x, y, skip)`,
`BellClock`'s reads). A pillar put out **after the great bell has begun to swing** counts only from the next toll: a hero
already standing in its shadow is never betrayed (the rule, not the view, holds this).

Not enough pillars to worry about: the Choir has several; with one out, the walk to the next must still fit inside the
warning from every spot the careful pilot stands on. The validator's R-rows for Nine's hush (docs/71 11.3) already prove it
for any one pillar; say so or re-run them.

## 4. The Void Moth (`VoidMothRule`)

The Pollen Wraith's body on floor 5 - in the horde's role 0, the three halls - with wings.

| | Start | Sweep |
|---|---|---|
| Health, damage, interval, reward | the Wraith's (15, 0.6, 1.5 s, 0 gold, 1 experience) | |
| Reach | 1.2 (the Wraith's 1.5) | |
| Walk | 2.4 | 2.2-2.6 |
| It flies | straight at its point round the hero: no pathfinding, no ledge, stair or solid cell stops it; it still keeps the pack's spacing and stops inside the map | |

`PackMotion.SetFlying(index, bool)` is the one change: a flying enemy's step skips the map's pursuit and its segment test.
A fresh enemy in the place walks again (Replace). It also skips the leash (nothing cuts it off). The boss's escort at The Dome
and the elite post's two small ones become moths as well if the bar holds with them (measure that as its own option).

## 5. The Lens Stalker (`LensStalkerRule`, `LensStalkerClock`)

| | Start | Sweep |
|---|---|---|
| He walks | toward the hero until within 7 units, then stands; on again past 9 | 6-8 |
| The spot | every 4.5 s, the first 2 s after he walks in, with the hero within 11 units: a circle of radius 1.2 where the hero stands, burning 1.0 s later | period 4-6, warning 1.0-1.2 |
| The hero pays | 10 % of maximum if inside when it burns | 7-12 % |
| While he focuses | rooted; his weapon held | |
| The leap | once, the first time the hero stands within 3 units of him and he is not focusing: 0.35 s crouched (`leap-0`), 0.45 s in the air (`leap-1`) | |
| ... to | the point 6 units from the hero, of 16 bearings, that he can stand on (the map's own test, with the pack's margin), on the highest level, then farthest from the hero, then the lowest bearing index; none: he stays and the leap is spent | 5-7 |
| Weapon (the kick) | the Bloom's maul at reach 1.2 | |
| Health | fitted as the Thrall's; start at 0.75 of his | |

In the air he can be struck as ever; his next spot waits 1.5 s after he lands. `PackMotion` gains the move itself
(`Place(index, x, y)`, refused on a spot the map does not let him stand on), stepped along the straight line by the clock's
share of the flight, so both sides stand him at the same points. The burning spot is the Astronomer's sun spot in small
(docs/71 3): the same circle, the same gold; the two never meet on a floor's clock because the post is done before the gate.

## 6. What the simulation must read

Against today's floors 4-5 (the placed, tiered climb with both bosses and the raised finale: what `floors-4-5.txt` plays),
paired by seed, four cohorts, typical hands, the release roster's two heroes:

1. Explore on seeds 1-200, each creature alone, then all four; then the chosen set on 1-2000 by docs/56's bar.
2. By creature: rings, spots and kicks a fight and how many struck, by cohort; the frame-perfect careful pilot's strikes by
   ring and spot (target at most 0.1 a fight); elite fight P50 beside the Bloom's; Hushers a floor, the seconds a pillar was
   out, how they ended; the great bell's strikes on the hero beside the baseline's; moth kills and their harm beside the
   Wraith's; floor times.
3. The rule felt: the clumsy pilot struck by the ring and the spot at least 0.5 a fight.
4. The default batch and the placed climb without the lever byte-identical.

The pilots answer as players would, with the habits and reactions the new floors' pilots have (`NewFloorHabits`): the ring by
the nearer way out, in or away, the spot by a side step, a hushed pillar by never choosing it.

## 7. The scene (after the simulation)

Definitions, prefabs on the Mirror Sentry's and the Pollen Wraith's pattern, the painted sets, `NewFloorEnemyService` stepping
the clocks at the point of the frame `GloamService` steps the Bloom's, the ring's, the spot's and the hushed pillar's views, the
two floor assets. Section 9 will say what was built.
