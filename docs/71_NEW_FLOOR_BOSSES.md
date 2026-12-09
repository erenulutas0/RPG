# 71 - The new floors' gate bosses: Choirmaster Nine and the Starved Astronomer (design, 2026-12-09)

> **Sahibe (Türkçe kısa not):** Koro'nun boss'u **Koro Şefi Dokuz** çanı kendisi çalar: dokuz vuruşluk bir sayaç, iki
> "vuruş" halkası, dokuzuncu vuruşta çan dalgası (sütun gölgesine geç); %50'de her çanda bir sütunu susturur. Gözlemevi'nin
> boss'u **Aç Gökbilimci** etrafında saat ibresi gibi dönen bir ışın ve ayağının dibine "güneş noktası" atar; %50'de külü
> orta terasın tepesine kadar çağırır, dövüş üst terasa sıkışır. İkisi de yalnızca kendi katında olabilir. Sayılar başlangıç;
> simülasyon (tohum 1-2000) ölçecek. En önemli üç soru bölüm 8'de.

A proposal for the lead's review (the owner delegated gameplay calls; docs/64's way). It designs the gate bosses docs/66
left for "later" - **Choirmaster Nine** for the Choir of Gears (floor 4) and **the Starved Astronomer** for the Ashen
Observatory (floor 5) - as buildable, measurable fights. **Nothing is built.** Every number is a starting value for the
simulation to fit on docs/56's exploration seeds 1-2000; nothing here spends a confirmation block.

Sources: docs/66 (the floors as built: M0-M2, `BellRule` at the fitted 2.0 s / 16 s / 12 u/s / 7 %, `AshTideRule` at O1's
numbers, section 8.10's questions, M3), the research report `docs/research/2026-12-06_yeni_haritalar_arastirma_TR.md`
(the bosses' first sketches; its ChatGPT section 5), docs/44 section 1.8 (the lines), `WardenRule`, `RegentRule`,
`MyrrRule` and docs/64 (the house's gate fight: one clock, one mark, a feet rule, a 50 % phase), docs/70 sections 7, 14
and 15 (the band: careful fights 45-65 s with human hands; g3h's shares), docs/57 (skills), docs/56 (the balance rule),
docs/53 (arrival levels), `ClimbScaling` (the tiers), docs/HANDOFF_2026-12-08.md (rules).

---

## 0. The short version

| | Forge Warden (1) | Glass Regent (2) | Rootmother Myrr (3) | **Choirmaster Nine (4)** | **The Starved Astronomer (5)** |
|---|---|---|---|---|---|
| The read | A circle at the hero, r 2.2 | A lane through the hero | A snare that creeps after the hero | **A nine-beat count on the bell; the ninth beat is the bell's wave** | **A beam that turns round him like a clock hand** |
| The dodge | Run out of the circle | Sidestep the lane | Keep walking | **Be behind a pillar on the ninth beat** (and out of his downbeat ring between) | **Stay ahead of the beam or beyond it; cross it while it is dark** (and out of his sun spot) |
| The floor's rule in his fight | - | - | - | **He conducts the floor's bell**: its clock is his count; the chapels give no shelter while he stands | **He calls the floor's ash tide** at 50 %: it rises to the north terrace and holds there |
| Phase two (50 %) | faster marks, horde thickens | the same | the same (saplings dropped) | **faster count; each toll he hushes the pillar nearest the hero for the next** | **the tide called; the beam faster and reversing each turn; faster spots** |
| Cost per landing (authored; the floor's blow scale on top) | 20 % | 10 % | 10 % + planted 1 s | downbeat **10 %**, toll **14 %** | sun spot **10 %**, beam **12 %**, the ash's 6 %/s while it holds |
| Clock | 6 s / 4 s, 1.1 s | 6 / 4, 1.7 s | 6 / 4, 1.2 s | **beat 1.25 s / 1.0 s**; downbeats on beats 2 and 4 (1.1 s); breath 2.5 / 2.0 s | spot **6 / 4 s, 1.2 s**; beam **14 s / 11 s a turn** |
| Lines (docs/44 1.8) | | | | "We remember differently." / "On the ninth beat—kneel." / "There were... ten of us." | "Do not look at the sun." / "The lens has found you." / "It was bright... before we fed it." |
| Starting share (today's frame ; g3h's frame) | 10 ; 15 | 11 ; 13.5 | 4.7 ; 7.2 | **3.1 ; 4.7** | **2.0 ; 3.1** |

**The recommendation in one paragraph.** Make each boss the floor's own rule in a person. Nine owns the bell: the floor's
16 s clock stops while he stands and the bell tolls on his count instead, so the toll you learned on the floor becomes his
big attack, with his small downbeat rings between to keep the hero walking, and in phase two he silences one pillar a toll
so the hero must read which shadow is gone. The Astronomer owns the light and the ash: a turning beam the hero walks ahead
of, a sun spot on the Warden's clock, and at half health he calls the ash up to the north terrace, so the second half is
fought on a 12-deep strip where the slowed hero can no longer outwalk his beam. Reuse the house's bodies - the Warden's
clock and circle, the Regent's lane test and feet rule, the bell's `Reach`/`Strikes`/`Pay`, the ash's `InAsh`/`TickDamage`/
`Pace` - and add four small pure classes. Fit each share in the simulation against the Warden stand-in at the same gate,
the band 45-65 s, every cohort inside docs/56's bar; build behind `development/new-floor.txt`, the default batch
byte-identical.

## 1. What binds both designs

| Lesson (measured) | Where | What it binds here |
|---|---|---|
| A gate fight is one clock with one mark, a hold window, a 50 % phase | `WardenRule`, `RegentRule`, `MyrrRule` | Each boss keeps a Warden-clock mark (Nine's downbeat, the Astronomer's sun spot); the floor's rule is the second verb, not a third clock |
| A telegraph is read in 0.8-1.2 s on a phone; longer for a positional read | `WardenRule.Telegraph`, `RegentRule.Telegraph` 1.7 | Marks 1.1-1.2 s; the toll's breath 2.0-2.5 s (the floor's fitted warning is 2.0 s); the called tide 3.0 s |
| **A stillness read charges the clumsy cohort as much as the standing one** | docs/52 (the Pollen Wraith), docs/64 section 2 | **Nine's ninth beat is the bell (go to a shadow), not the research's "kneel" (stand still anywhere)** - "kneel" stays his bark |
| A ring at the hero's feet costs the clumsy cohort through the dodge, not the damage | docs/52 (the Thornling), docs/64 | At most two marks per count (Nine), one per beat of the Warden's clock (the Astronomer): about 11 a fight, the Warden's count - not the research's eight rings a count |
| The hold window made a hero at a long-telegraph boss's side safe | docs/50, `RegentRule.FeetReach` | Both bosses' feet rule from the start (1.5) |
| No unavoidable damage | docs/66 C1's R4, O1's T1-T3 | Every toll has a reachable shadow in its race (validator row); the beam never turns while the sun spot burns; the called ash only drains once it holds |
| The share fixes the level, the heroes' spread is their own | docs/70 sections 7, 14, 15 | One share a boss, read for all six heroes; Nix at the top edge and the Beaconkeeper at the bottom are expected |
| A boss's extra fight seconds cost the clumsy cohort through the horde | docs/63 17, docs/70 7 | Blow and weapon scaled with the share (the cost-neutral fight) |
| Parity: one non-inlined body per shared product; `(int)((float)(a * b) + .5f)` | docs/21, docs/66 4 | The beam's angle is a table, not live trig (section 3.6) |

---

## 2. Choirmaster Nine (the Choir of Gears, floor 4)

### 2.1 Fantasy and read

*Dokuz tanığın tek sese eritildiği koro makinesi* (docs/44 1.8): nine witnesses of the same night, melted into one organ of
bronze and walnut, still disagreeing. He is the bell's conductor: nine lights on his chest count the beats, and on the ninth
the Choir's bell answers him. His death line names the hero as the tenth witness ("There were... ten of us.").

**The read in one line:** *count to nine, then be behind a pillar.*

### 2.2 How he uses the floor's rule (why this fight cannot happen on the court)

1. **He conducts the bell.** From his reveal to his fall the floor's own bell clock (`BellClock` on its 16 s period) is
   suspended; the bell tolls on his ninth beat instead, with the floor's own swing (the dais glows, the ring swells), the
   floor's own wave (12 units a second from the bell's centre), and the floor's own shadows. The hero has learnt the toll on
   the way to the gate; at the gate it becomes the boss's attack, on a count the hero can see.
2. **There is no outside while he conducts.** On the floor the chapels, the gate's alcove and the entry passage are out of
   the wave (`BellReach.Outside`). In his fight a walker the wave would read `Outside` is struck when the front passes the
   octagon's corner (`BellHall.EndRadius`, 23.27): only the pillars' shadows shelter. Without this a hero fights him from a
   chapel's floor and never meets the toll.
3. **The toll strikes him too.** The bell's `BossShare` (0.05 of his maximum, C1's) when the front passes him in the open:
   the floor's verb - *draw the crowd in, then step behind a pillar* - applied to the boss. Through the breath he stands
   still with both arms raised (2.4), so a hero who leaves him in the open lane and shelters makes the bell work for it.
4. **Phase two silences pillars** (2.3): the shadows are the floor's geometry; his phase two takes one away a toll, so the
   hero must cross the hall - and drag him and the crowd - to another.

The court has no bell, no pillars and no shadows: none of the four can be played there.

### 2.3 Moves

**The count** (his clock, no damage of its own). A beat every **1.25 s** (phase two **1.0 s**); nine beats a count. The
lights on his chest and nine ticks on a ring round the bell's dais (world space, radius 6.0, readable at phone size) light
one a beat. The count restarts at each toll. A count is 11.25 s (9.0 s in phase two).

| Move | Beat | Telegraph | Shape | Damage (authored, x the floor's blow scale) | Counterplay (one thumb) |
|---|---|---|---|---|---|
| **The Downbeat** (x2 a count) | marked on beats 2 and 4 (t 2.5 s and 5.0 s after a toll; 2.0 / 4.0 s in phase two) | **1.1 s** (the Warden's) | a ring of sound, **r 2.0**, at the hero's spot as it is marked (the Warden's circle) | **10 %** of the hero's maximum | walk out: 2.0 + the pilots' 0.6 margin is 2.6 units, 0.74 s at 3.5 u/s, inside the 1.1 s after a 0.25 s reaction |
| **The Breath** | beats 7-8 (from t 8.75 s; 7.0 s in phase two) | the floor's swing, **2.5 s** (2.0 s in phase two, the fitted `WarningSeconds`) | the dais glows, the ring swells (BellView's), his ninth light swells, he raises both arms and stands still | none | walk to a lit (un-hushed) shadow |
| **The Toll** ("On the ninth beat—kneel.") | beat 9 (t 11.25 s; 9.0 s) | the breath above, then the wave's run (1.25 s to the strips' nearest node) | the floor's wave: `BellRule.Reach` on the floor's hall, **Outside read as Struck** (2.2), the hushed pillar's shadow read as Struck (phase two) | **14 %** to the hero; the floor's 0.40 to every enemy; 0.05 to Nine in the open | be in a shadow when the front passes; the shadow nearest any hall spot is within the race (2.7) |
| **The Hush** (phase two) | chosen as each toll's wave ends | the whole next count, 9.0 s: the pillar's shadow drawn hollow (grey, its silver edge gone), a small brass mute on the pillar | the pillar whose shadow is nearest the hero as the wave ends (`ChoirmasterRule.HushedPillar`) | its shadow shelters nothing next toll | go to another pillar; the next one's strip is 10-15 units away, 3-4 s at the hero's walk, read 9 s ahead |
| **The Baton** (his weapon) | always, through the weapon's own interval | - | melee, reach 1.7 | 5.5 every 1.8 s (the Grafting Hook's), x the floor's tier and weapon scale | held (no swing) from each downbeat's mark to 1.5 s after its blow, and from the breath to 1.5 s after the toll - **but never for a hero within 1.5 of him as the mark or the breath begins** (his feet, the Regent's rule) |

**Phase two (50 % of his health)** - "We remember differently" (his spawn line, said again at the threshold): the beat
quickens to 1.0 s, the breath to 2.0 s, the downbeats to beats 2 and 4 of the shorter count, the hush begins, and the floor's
horde thickens round him (`EnrageBehaviour`, inherited, as every gate boss).

**A count, phase one** (t from a toll): 0-1.94 the wave runs to the corner (no mark) - 2.5 downbeat 1 marked, 3.6 it lands -
5.0 downbeat 2 marked, 6.1 it lands, his baton held to 7.6 - 6.1-8.75 a free kite of 2.65 s - 8.75 the breath - 11.25 the
toll. Phase two: 2.0 / 3.1, 4.0 / 5.1, the breath at 7.0, the toll at 9.0.

**Why this shape.**
- **The ninth beat is the bell, not "kneel".** The research's ninth beat cost a moving hero 25 % and a still one nothing.
  That is a stillness meter, which docs/52 measured costing the clumsy cohort as much as the standing one, and with one
  thumb it is solved by lifting the thumb. The bell's shadow is a positional read the floor has already taught, it is
  shared with the crowd (the toll takes 40 % of every enemy struck), and "kneel" survives as his telegraph bark: the hero
  kneels behind a pillar.
- **Two downbeats a count, not eight.** Eight 6 % rings a count is the Thornling's ring every 2.5 s that docs/52 found
  costing the clumsy cohort through the dodge. Two a count give about 11 marks a 55 s fight, the Warden's 11, and keep the
  verbs apart: walk between the downbeats, stop in a shadow for the toll.
- **No downbeat in the breath or the wave.** The breath and the wave are the toll's; a ring under a hero standing in a
  shadow would ask it to leave its shelter. So no two of his attacks overlap in time: fairness by construction.
- **The count is visible twice** (his chest, the dais's ring): the phone's view is 9 x 28 and he may be off it; the dais
  is the hall's centre and the toll's source.
- **The hush, not the miscount.** The research's phase two let him toll on beat 7 "but the lights tell the truth". On a
  phone with the sound off the lights are the whole read and a lie in the rhythm is noise; the hush uses the floor's own
  geometry, is told 9 s ahead, and makes the hero move the fight. The miscount is question 3.
- **He stands still through the breath**: the vulnerability window the Warden has after its blow, placed where the hero is
  busy sheltering - a ranged hero punishes it, a melee one chooses between the window and the shadow.

### 2.4 Numbers to start from

| Number | Start | Sweep | Note |
|---|---|---|---|
| Health share (`_foundryGateHealthShare`) | **3.1** today's frame ; **4.7** g3h's | 2.4-4.0 ; 3.6-6.0 | Floor 4's gate boss health factor is `ClimbScaling.Health(4)` 2.744 x `Boss(4)` 1.3225 = **3.629**; 300 x 3.1 x 3.629 = 3,375 (Myrr's 3,178 x 1.06); 300 x 4.7 x 3.629 = 5,117 (Myrr's g3h 4,869 x 1.05) |
| Blow scale (`_foundryGateBlowScale`) | 1.0 ; **0.45** | 0.35-1.0 | g3h's three are 0.40 / 0.36 / 0.46 |
| Weapon scale (`_foundryGateWeaponScale`) | 1.0 ; **0.45** | 0.35-1.0 | the baton's 5.5 x floor 4's damage tier (2.524) x the run's difficulty x this |
| Body | 300 authored, walk **0.8** (the Warden 1.0, Myrr 0.9) | 0.7-1.0 | slow: the hero leaves him in the open at the breath |
| Beat | 1.25 s ; phase two 1.0 s | 1.0-1.5 ; 0.85-1.25 | count 11.25 / 9.0 s |
| Downbeat | r 2.0, 1.1 s, 10 %, beats 2 and 4 | r 1.6-2.2; 0.9-1.2 s; 6-14 % | the Warden's circle and telegraph |
| Breath | 2 beats, at least `BellRule.WarningSeconds` (2.0) | - | 2.5 s / 2.0 s |
| Toll share (hero) | **14 %** | 7-20 % | the floor's bell is 7 % as a hazard; here it is the boss's attack |
| Toll on Nine | 0.05 of his maximum (`BellRule.BossShare`) | 0-0.08 | about 2.5 of 5 tolls a fight strike him: ~12 % of his health, inside the share's fit |
| Toll on enemies | 0.40 (the floor's) | - | - |
| Hush | 1 pillar a toll, phase two only | 0-2 | 2 is a harder variant, read only |
| Feet | 1.5 (`RegentRule.FeetReach`) | - | - |
| Escort | 2 Cinder Mites (the Regent's and Myrr's wave) | 0-2 | Bell Thralls later, as the floor's elite |
| Target | careful fight with human hands **45-65 s** (P50), every hero | - | expected ~5 tolls and ~11 downbeats a fight |

Harm a second, every landing taken (today's frame): (2 x 10 + 14) % per 11.25 s = 3.0 % a second, phase two 3.8 %;
the Warden's 20 % per 6 s is 3.3 %. A careful hero takes almost none of it; the standing one meets the downbeats.

### 2.5 Pure rule vs scene

| Piece | Pure (CombatChecks and EditMode) | Scene | Simulation |
|---|---|---|---|
| The count | **new `ChoirmasterRule`** (constants, sweeps, `ChoirmasterLevers` as `BellLevers`) and **`NineCount`** (beats, the downbeats' marks and blows, the breath, the toll; `Advance(dt, phaseTwo)` returning a step as `WardenSlamClock` does; frozen by the reveal) | `NineService` (or a branch of `WardenSlamService`, as Myrr's) | `DescentSimulation.Nine.cs` steps the same `NineCount` at the point of the frame `StepNewFloor` steps the bell |
| The downbeat's hit | the Warden's circle through `MyrrRule.InSnare` (r 2.0), the pay `WardenRule.BlowShare(ChoirmasterRule.DownbeatShare, blowScale)` | `WardenSlamView`'s ring | the same bodies |
| The toll | **`BellClock.Ring()`** (new: a toll now, the same front and per-walker memory, `Strikes`); **`ChoirmasterRule.TollReach(BellReach, hushed)`**, one body: `Outside` -> `Struck` once the front passes `EndRadius`; a shadow of the hushed pillar -> `Struck`; **`BellRule.ShelteringPillar(hall, x, y)`** (new, additive: the pillar index whose shadow holds the point, or -1); pay `BellRule.Pay(max, WardenRule.BlowShare(TollShare, blowScale))` | `BellService` in conductor mode (its clock suspended, `Ring()` on the count) | `StepNewFloor`'s bell branch reads the count |
| The hush | **`ChoirmasterRule.HushedPillar(hall, x, y)`**: the pillar whose shadow strip is nearest (ties to the lower index) | `BellView` draws it hollow; a brass mute sprite on the pillar | the pilot's shelter goal excludes it |
| The baton's hold | `MyrrRule.HoldsHook`, `AtHerFeet` with `ChoirmasterRule.FeetReach` | the boss's `WeaponRuntime` | the same |
| The lines | - | `BossBarkView` (docs/64 13) | - |

Every product the scene and the simulation share goes through one of these bodies, never inlined; nothing is rounded to
an int.

### 2.6 What the simulation must model and measure

**Model.** Floor 4 on the Choir at floor 4's tier (B0's placement, section 5); Nine at the gate in the Warden stand-in's
place behind `FoundryLevers.NewFloorBoss` (`None` = the stand-in; `Own`). The pilots' habits (`NewFloorHabits`, its own
dice): **careful / standing** - shelter every toll from the breath's reaction, in the nearest un-hushed shadow node it
reaches before the front (M2's goal, `Outside` nodes excluded in his fight), hold still until the front passes; dodge the
downbeat as the Warden's mark. **first-card** - 3 breaths in 4; reads the hush only at the breath (so it may find its
pillar hollow and run on). **clumsy** - half the breaths, 0.5 s late; never reads the hush. **auto-farmer** - never.

**Readings** (per fight, every run): tolls; the hero struck / sheltered / caught by the hush / no un-hushed shelter in its
race; downbeats marked and landed; the tolls that struck Nine and the health they took; the baton's landings (at his feet
or not); the fight's length; the killing blow (toll, downbeat, baton, horde).

**Rows that must pass** (seeds 1-2000, typical hands; heroes: the Vanguard, Ilya and Nix on today's roster, all six
reported; paired by seed against the Warden stand-in at the same gate):

| Row | Target |
|---|---|
| Careful fight, P50 with human hands | **45-65 s** for each hero; at least half of the Vanguard's and Ilya's fights inside |
| Climb completion against the stand-in, clumsy / careful / first-card | point **>= -1.0**, 90 % CI lower bound **>= -1.5** (docs/56's bar, read as an exploration target) |
| Standing cohort against the stand-in | **no easing past +1.0** (his feet); reported |
| Unavoidable tolls (frame-perfect careful: no un-hushed shelter in its race) | **<= 0.05 a fight** |
| The rule felt | careful shelters **>= 90 %** of tolls; first-card struck **>= 1** a fight; clumsy dies to his moves more than careful |
| Tolls striking Nine | reported (expected 2-3 a fight; if over 3.5 the 0.05 comes down) |
| Floor 4's length P50 against the court's floor 4 | reported |

**Validator rows** (`ChoirOfGearsValidator`, new): **R4-breath** - every hall cell's race to a shadow at the 2.5 s and
2.0 s breath (C1's R4 at 2.0 s: 4 cells past it, all on the dais's rim); **R4-hush** - the same with each of the eight
pillars hushed in turn: the cells with no other shadow in the race, by pillar (reported; above 20 cells for any pillar, the
phase-two breath goes back to 2.5 s).

**Byte-identical.** Without `FoundryLevers.NewFloorBoss` (and without B0's placement lever) the default batch is as
shipped: docs/62 12.6's command on 2 and 4 floors and P0a's Outworks probe, 15 of 17 files byte-identical, the two
`foundry-batch.md` differing only in date and `Wall s` (docs/65 2.5). In the scene: without `development/new-floor.txt`
nothing changes; with it and no boss word, the stand-in plays as M1 built (2.8).

### 2.7 Lines (EN docs/44's; TR drafts for docs/60)

| Moment | English | Turkish (draft) |
|---|---|---|
| Spawn; again at 50 % | We remember differently. | Biz farklı hatırlıyoruz. |
| Telegraph (the first breath of each phase) | On the ninth beat—kneel. | Dokuzuncu vuruşta—diz çök. |
| Death | There were... ten of us. | Biz... on kişiydik. |

### 2.8 Build steps (one agent each)

| Step | Work | Needs | Done when | Size |
|---|---|---|---|---|
| **N1** rule + simulation | `ChoirmasterRule`, `NineCount`, `BellClock.Ring`, `BellRule.ShelteringPillar`, `TollReach`, `HushedPillar`; their tests; `DescentSimulation.Nine.cs`; the habits; the validator's R4-breath and R4-hush; the probe `NewFloorBossesResearch` (`nine:share=...` words, as docs/64's); the share fitted on seeds 1-200, the rows read on 1-2000 | B0 | CombatChecks green; the rows table; the gate byte-identical | 3-4 agent-days |
| **N2** scene greybox | Nine as a prefab variant of the Warden's (Myrr's way), a greybox look (a tall dark block with nine dots); `NineService`; `BellService`'s conductor mode; `BellView`'s count ring and hollow shadow; the downbeat through `WardenSlamView`; barks; telemetry `nine_toll` (toll, hero struck / sheltered / hushed / outside, boss struck, health); `development/new-floor.txt` = `choir` plays Nine, `choir warden` the stand-in; PlayMode flows | N1, M1 | the owner plays him on the S23 | 3 agent-days |
| **N3** art | Blender, `Tools/ArtReview/BuildBlenderChoirmaster.py` (Myrr's route: script-built toon model, rigged; idle, walk, downbeat, breath-and-toll, death; both facings), the count's and the hush's sprites | the owner's sheet (2.9) | review sheets in `ArtDirection/` (untracked) | 3 agent-days |

### 2.9 Art: ChatGPT prompts for the owner

*Bu iki istemden beğendiğin 1-2 görseli `dokuz_A1.png`, `dokuz_B1.png` gibi adlarla gönder. "No text" yazmazsa tekrar iste.*

**A. Choirmaster Nine, design sheet** (replaces the research's D: the count and the bell, not the kneel)

```
Boss design sheet for a 2D top-down action roguelite, painted style matching a dark fantasy foundry world, light from the
upper left, plain dark background, tall portrait frame. CHOIRMASTER NINE: a towering choir machine made from nine
witnesses melted into one voice. A tall body of dark bronze (#6B4E2E) and walnut like a church organ, NINE brass throats
(pipes) fanned around its head, a face of nine mismatched ivory masks (#CFC6B4) fused into one, each mouth slightly open;
long thin conductor arms holding an iron baton. Nine small round lights run down its chest: eight glow pale amber-white,
the ninth swells brighter. Show it three times at the same scale: walking with the baton low; both arms raised high,
perfectly still, the ninth light blazing (the breath before the bell); bringing the baton down. Clear silhouette readable
at 120 pixels tall. No text, no letters, no numbers.
```

**B. Nine's fight, from the game camera**

```
A close game scene, painted low-poly 3D, fixed top-down camera at about 45 degrees, light from the upper left, tall
portrait frame: the inside of an octagonal stone hall of bells and gears, warm dark stone floor (#3A3531) with thin ivory
inlay lines. At the centre a huge dark-bronze bell on a round dais; a ring of nine small lit ticks circles the dais, seven
of them lit. Ivory-grey pillars with dark bronze bands stand in a ring; behind each pillar a narrow dark-indigo shadow
(#262A52) with a thin silver edge (#C9D0E8) runs to the wall; one pillar wears a small brass mute and its shadow is grey
and hollow. A pearl-white ring of sound (#ECE8F5) runs out from the bell across the floor, broken where the shadows are.
A tall organ-like boss with nine brass pipes round its head stands in the open with both arms raised; a tiny hero kneels
inside one indigo shadow. Readable at phone size; walkways dark and clear. No text, no UI.
```

---

## 3. The Starved Astronomer (the Ashen Observatory, floor 5)

### 3.1 Fantasy and read

*Motor hesaplarındaki felaketi gizlemiş gözlemci* (docs/44 1.8): the astronomer who proved the Engine's ash was darkening
the sky and wrote zero where tomorrow should have been (codex C25). Gaunt, his eyes bound in ash-grey cloth, a great brass
telescope grown out of his back; he feeds on the last sunlight and calls the ash that starves him.

**The read in one line:** *walk ahead of the light; at half his health, climb above the ash.*

### 3.2 How he uses the floor's rule (why this fight cannot happen on the court)

1. **He calls the tide** (phase two, "the Starving Tide"): the floor's ash rises over the whole middle terrace and holds,
   so the second half is fought on the north terrace (42 x 12, less the dome) and its three stairways' tops. The floor's
   read - *a dashed line shows where the ash will stop* - is his telegraph.
2. **The ash slows the hero under his beam's tip.** In the ash the hero walks 2.1 units a second (`HeroPaceShare` 0.6).
   His beam's tip moves 3.4 units a second in phase two: a hero pushed into the ash cannot outwalk it there. The tide line
   becomes a wall the beam pins the hero against - the beam and the tide are one fight.
3. **The floor's band tides run through phase one.** He walks out after the gate opens (the floor's clock past its length),
   so every tide reaches the last minute's band (y 23); the stairways' bottoms and the middle terrace's south band come and
   go under the ash as the fight drifts.

The court has no terraces, no tide and no dome; the beam alone could play there, the fight could not.

### 3.3 Moves

| Move | Clock | Telegraph | Shape | Damage (authored, x the floor's blow scale) | Counterplay (one thumb) |
|---|---|---|---|---|---|
| **The Lens Sweep** | always (from the end of the reveal), one turn every **14 s** (phase two **11 s**) of turning time; it starts pointing away from the hero | a pale wedge of **25 degrees** ahead of the beam (1.0 s at 14 s a turn; **35 degrees**, 1.07 s, at 11 s) | a beam from his lens, **reach 6.0, 1.4 wide** (the Regent's lane: `RegentRule.InLane` from him through the beam's unit point) | **12 %**, once a pass (the walker's memory of the pass, `BellClock.Strikes`' way) | stay ahead of it (its tip moves 2.7 u/s, the hero 3.5), step beyond 6.6, or cross it while it is dark (below) |
| **The Lens Has Found You** (sun spot) | the Warden's clock: **6 s / 4 s** | **1.2 s** (Myrr's) | a circle of focused light, **r 1.6**, at the hero's spot | **10 %** | walk out (1.6 + 0.6 is 2.2 units, 0.63 s) |
| **The focus** (rule of the two) | while the spot's telegraph runs | - | the beam goes **dark and still** (the lens holds one light at a time) and resumes where it stopped after the spot burns | none | the dark beam can be crossed: step out of the spot *across* it to its safe side |
| **The reversal** (phase two) | every full turn | the lens's ring flares **1.0 s**, the beam still | the beam turns back the other way | - | turn your circle with it |
| **The Starving Tide** (phase two, once) | at 50 %, held until his fall | **3.0 s**: the floor's dashed line jumps to the called line and turns ember, the lens tilts down to the basin | the floor's ash rises from wherever its front stands at **2.5 u/s** to **y 35** (the middle terrace's top, a unit under the north break), the whole hall's width; holds; ebbs at 4 u/s after his fall | **slows while it rises, drains only once it holds**: the floor's 6 % a second, 0.5 s ticks (`AshExposure`) | climb a stairway onto the north terrace; set off by the rise and it never catches you (2.5 u/s is under the hero's 2.96 northward on the worst diagonal to a stairway) |
| **The Sextant** (his weapon) | its interval | - | melee, reach 1.7 | 5 every 1.8 s (the Glass Rod's), x the tier and weapon scale | held from the spot's mark to 1.5 s after its burn, never for a hero within 1.5 of him as the mark goes down (his feet) |

**Phase two (50 %)** - the tide is called, the beam turns faster and reverses each turn, the spots come every 4 s, the
horde thickens (`EnrageBehaviour`). He has no bark at the threshold in docs/44: the lens tilting down and the ember line are
the read (a line for the owner's pen is question 6).

**Why this shape.**
- **The beam is his signature** (the research's "none of the other four comes rotating"); a clock hand reads at a glance,
  and its wedge is a telegraph that is always on screen. **It reuses the Regent's lane test** as its hit (a lane from him
  through a point on the circle), so it adds a clock, not geometry.
- **Reach 6.0, not the dome's edge.** The research's beam crossed a 10 x 22 dome. In the hall a full-floor beam covers
  every point each turn and the only dodge is to outrun its tip; at 6.0 the tip moves 2.7 u/s at 14 s a turn and 3.4 at
  11 s (the hero 3.5), so a dry hero can always stay ahead, and a slowed one (2.1) only within 4.7 of him in phase one and
  3.7 in phase two: the tide makes it bite (3.2).
- **The beam goes dark while the spot is aimed.** Two attacks never land in the same second, and the dark beam is the
  window a hero who is being chased by it crosses through - a skill read, not a coincidence.
- **The spot is the Warden's mark** (one ring a beat, the house's count, docs/52's lesson), and his feet rule is the
  Regent's from the start.
- **The called ash slows before it drains.** O1's T2 bounds the floor's tides at half the hero's health for the worst walk
  out; a line at y 35 from the basin's south-west corner is about 30 units, 14 s in the ash, 85 % with a draining rise -
  the floor's "it pushes, it does not kill" broken. Draining only once it holds keeps the push and bounds the bite (3.6's
  validator row).
- **The tide holds to his fall** (the research's "the arena narrows", Hades' Tisiphone): one change the player reads once,
  rather than a third clock on his floor. A rising-and-ebbing call is question 4.

### 3.4 Numbers to start from

| Number | Start | Sweep | Note |
|---|---|---|---|
| Health share | **2.0** today's frame ; **3.1** g3h's | 1.5-2.6 ; 2.4-4.0 | floor 5's factor `Health(5)` 3.8416 x `Boss(5)` 1.5209 = **5.843**; 300 x 2.0 x 5.843 = 3,506 (Myrr's x 1.10); 300 x 3.1 x 5.843 = 5,434 (Myrr's g3h x 1.12) |
| Blow scale ; weapon scale | 1.0 ; 1.0 today, **0.45 ; 0.45** g3h | 0.35-1.0 | the sextant's 5 x floor 5's damage tier (3.534) x difficulty x this |
| Body | 300 authored, walk **0.9** | 0.8-1.0 | |
| Beam reach ; width | 6.0 ; 1.4 | 5.0-7.0 ; 1.0-1.6 | the lane's half-width 0.7 |
| Beam turn | 14 s ; 11 s | 11-18 ; 9-14 | turning time only: with the focus's pauses (1.2 s of each 6 s / 4 s beat) a turn takes about 17.5 s / 16.7 s with the flare; about 3 passes of a given bearing a 55 s fight |
| Wedge | 25 ; 35 degrees | 20-40 | about 1.0 s ahead |
| Beam share | 12 % | 8-15 % | once a pass |
| Reversal flare | 1.0 s | 0.8-1.2 | phase two |
| Sun spot | r 1.6, 1.2 s, 10 %, 6 / 4 s | r 1.4-2.0; 1.0-1.4 s; 8-14 % | |
| Called tide | warning 3.0 s, rise 2.5 u/s, line y 35, drain on hold | 2-4 s; 2-3 u/s; y 31-35 | the floor's drain, tick and slow |
| Feet | 1.5 | - | |
| Escort | 2 Cinder Mites | 0-2 | Void Moths later |
| Target | careful **45-65 s** with human hands | - | expected ~11 spots, ~3 beam passes |

Harm a second, every landing taken (today's frame): the spot 1.7 % (2.5 % in phase two), the beam about 0.7 %, the ash
6 % a second only for a hero who stays in it. Lighter on the mark than the Warden; the beam and the ash ask for the walk.

### 3.5 Pure rule vs scene

| Piece | Pure | Scene | Simulation |
|---|---|---|---|
| The beam | **new `AstronomerRule`** (constants, `AstronomerLevers`) and **`LensSweep`** (the angle as an integer of tenths of a degree, the direction, paused while focusing, the phase-two reversal and its flare, each walker's pass memory); the beam's direction from **`AstronomerRule.BeamUnit(tenths)`**, a table of 3,600 float unit vectors built once by one body (3.6); the hit **`RegentRule.InLane`** | `LensSweepView` (a quad and a wedge, the Regent's lane colours turned gold, `#FFE8A3`) | `DescentSimulation.Astronomer.cs` |
| The sun spot | `WardenSlamClock.Tune(6, 4, 1.2)`; `MyrrRule.InSnare` (r 1.6); `WardenRule.BlowShare` | `WardenSlamView`'s circle, gold | the same |
| The called tide | **new `CalledTide`**: called at a clock, the warning, the front from the floor's front at the call (`AshTide.FrontY`) rising to the line, `Holds`; **`CalledTide.InAsh(x, y)`** one body: the floor's `AshTide.InAsh` or south of the called front on the hall; the drain only while it holds (`AshTideRule.TickDamage` through the hero's one `AshExposure`), the slow always (`AshTideRule.Pace`) | `AshTideService` and `AshTideView` take the called front and the ember line | `StepNewFloor`'s ash branch |
| The sextant's hold | `MyrrRule.HoldsHook`, `AtHerFeet` | `WeaponRuntime` | the same |

### 3.6 What the simulation must model and measure

**Model.** Floor 5 on the Observatory at floor 5's tier (B0); the Astronomer at the gate behind `NewFloorBoss`. Habits:
**careful / standing** - when the wedge will reach its bearing within reach + 0.6: inside 4.5 of him, walk on round him in
the beam's direction; farther, step out past 6.6; while the beam is dark, cross it if it is behind the beam's back by the
shorter way; the spot as the Warden's mark; at the call's warning, walk to the nearest stairway top north of the line.
**first-card** - the beam 3 passes in 4, the call at once. **clumsy** - half the passes, 0.5 s late; the call 1.0 s late;
leaves the ash after 1 s in it (M2's). **auto-farmer** - never.

**Readings**: beam passes of the hero's bearing, strikes, strikes in the ash; spots marked and landed; the call's moment,
the hero's walk out, seconds in the called ash, its ticks and their health; the floor's band tides during the fight;
landings within 1 s of each other from two of his sources; the killing blow; the fight's length.

**Rows that must pass** (as 2.6, against the Warden stand-in at floor 5's gate):

| Row | Target |
|---|---|
| Careful fight P50, human hands | **45-65 s** each hero |
| Climb completion vs the stand-in, clumsy / careful / first-card | **>= -1.0**, bound **>= -1.5** |
| Standing vs the stand-in | no easing past +1.0; reported |
| Unavoidable hits (frame-perfect careful): beam strikes; two of his landings within 1 s | **<= 0.1 a fight; 0** |
| The careful pilot in the called ash | **<= 1 s** P50 a fight; ash deaths in his fight **<= 1 %** of runs |
| The rule felt | first-card struck by the beam **>= 0.5** a fight; clumsy dies to him more than careful |

**Validator rows** (`AshenObservatoryValidator`, new): **T2-called** - for the called line, the worst walk out at the
slowed pace from a hero caught as the rise begins, with the drain off until the hold: **<= 50 %** of health (expected about
25 %); **T5** - the north terrace's dry floor in phase two (walker nodes north of the line, less the dome and the
telescopes) and the widest circle of radius 4.5 it holds round any point: a hero can circle him there.

**Parity of the beam.** Mono and .NET may differ in the last bit of `Math.Cos`. The beam's direction is never computed in
the frame: `BeamUnit` reads a table of 3,600 unit vectors (one per tenth of a degree) that one non-inlined body builds once,
`(float)Math.Cos` / `Sin` of the angle in doubles; a test pins the table's checksum in CombatChecks and in EditMode (the
same number or the build fails). The angle steps by integer tenths (`(int)((float)(rate * dt) + .5f)` carried in an
int with its remainder), so both sides walk the same angles.

**Byte-identical.** As 2.6.

### 3.7 Lines

| Moment | English | Turkish (draft) |
|---|---|---|
| Spawn | Do not look at the sun. | Güneşe bakma. |
| Telegraph (the first spot of each phase) | The lens has found you. | Mercek seni buldu. |
| Death | It was bright... before we fed it. | Parlaktı... biz onu beslemeden önce. |

### 3.8 Build steps

| Step | Work | Needs | Done when | Size |
|---|---|---|---|---|
| **A1** rule + simulation | `AstronomerRule`, `LensSweep`, `BeamUnit`'s table, `CalledTide`; tests (the sweep, the focus, the reversal, the pass memory, the table's checksum, the tide's rise, hold, drain-on-hold); `DescentSimulation.Astronomer.cs`; habits; validator T2-called and T5; the probe's `astro:` words; fit and rows | B0 | as N1 | 4 agent-days |
| **A2** scene greybox | prefab variant of the Warden's; `AstronomerService`; `LensSweepView`; the gold sun spot; the called line and its ember in `AshTideView`; barks; telemetry `lens_pass`, `called_tide`; `new-floor.txt` = `observatory` (his), `observatory warden` (stand-in); PlayMode flows; a frame allocates nothing | A1, M1 | the owner plays him on the S23 | 3 agent-days |
| **A3** art | Blender `BuildBlenderAstronomer.py` (idle, walk, focus, turn-the-wheel, death; both facings), the beam and lens-flare sprites | the owner's sheet (3.9) | review sheets | 3 agent-days |

### 3.9 Art: ChatGPT prompts for the owner

*Beğendiğin 1-2 görseli `gokbilimci_A1.png`, `gokbilimci_B1.png` gibi gönder.*

**A. The Starved Astronomer, design sheet**

```
Boss design sheet for a 2D top-down action roguelite, painted style matching a dark fantasy foundry world, light from the
upper left, plain dark background, tall portrait frame. THE STARVED ASTRONOMER: a gaunt, very tall astronomer fused to a
giant brass-and-copper telescope (#9A5B3C) that grows out of his back like a spine and rises over his head, its great lens
facing forward; his robe is a faded star chart with most of its stars burned out; long thin hands, one turning a brass
wheel at the lens; his eyes are bound with ash-grey cloth, a white-gold glow (#FFE8A3) leaking through. Show him three
times at the same scale: walking; the lens tilted down, ash-grey dust falling from his hem; the lens blazing white-gold,
focusing a small bright spot on the ground ahead. Clear silhouette readable at 120 pixels tall. No text, no letters,
no numbers.
```

**B. His fight, from the game camera**

```
A close game scene, painted low-poly 3D, fixed top-down camera at about 45 degrees, light from the upper left, tall
portrait frame: the top terrace of a dark observatory hall, blue-black basalt floor (#23222E) with thin silver star-chart
lines (#8E95B0), a closed round dome behind. A gaunt astronomer with a brass telescope on his back stands in the middle; a
narrow white-gold beam of light (#FFE8A3) runs from his lens across the floor like a clock hand, with a faint pale slice of
light just ahead of it. Below the terrace's edge a tide of mauve-grey ash (#6E6672) full of tiny silver sparks has risen
to a thin ember dashed line; stone stairs climb out of it. A tiny hero walks ahead of the beam. No orange in the ash
except the dashed line. Readable at phone size. No text, no UI.
```

---

## 4. Shared between the two

**The lever and the switch.** `FoundryLevers.NewFloorBoss` (`None` the Warden stand-in, the default; `Own`), read only on a
floor that plays a new map; the scene's `development/new-floor.txt` second word (`warden` keeps the stand-in). Neither
changes anything without the floor's own lever or file, so the default batch's gate is the floors' own (docs/66 8.8).

**The probe** (`Tools/CombatChecks/NewFloorBossesResearch.cs`, explicit, refuses a seed past 2000): `stand-in` and each
variant on the same seeds; words `nine:share=4.7:blow=0.45:beat=1.25:toll=0.14:hush=1`,
`astro:share=3.1:reach=6:turn=14:spot=0.1:line=35`; `NEW_HEROES=all`; writes the rows tables of 2.6 and 3.6, a CSV a run,
paired-bootstrap columns (`Tools/BalanceRule/paired_bootstrap.py`).

**Telemetry** (the scene, both): `boss_move` (boss, move, phase, hit or dodged, the hero's health) beside `nine_toll`,
`lens_pass`, `called_tide`; `run_end.killed_by` names the move.

**Skills (docs/57) against these moves.** Every landing pays through the hero's `ApplyDamage` as the slam and the bell do,
so Iron Resolve, Molten Guard and the plate take their share and Cinder Ward (20 % of maximum, 2 s) absorbs a toll whole -
a press at the breath is a real choice. Shield Rush (4 units) and Phase Dash reach a shadow or cross a beam; whether a dash
is struck by the beam it crosses is the lane test on the frame's position, as the Regent's lane is today. Gate bosses are
not dazed and take half a slow (docs/57 3.0): Nine's count and the Astronomer's beam do not slow down.

**Size, both bosses**: B0 1-2 agent-days, N1 + A1 7-8, N2 + A2 6, art 6 + the owner's sheets; about 21 agent-days, inside
the research's estimate (~8 + 3 art a boss).

## 5. Placement as floors 4 and 5 (M3)

**Order: the Choir at floor 4, the Observatory at floor 5** (docs/44 1.6's order; the research's question 2). The bell's
read is one verb and is taught by the floor before its boss uses it; the Observatory adds the beam and the squeeze and
belongs where the climb is hardest. Docs/66 8.6 found both floors harder than the court for the standing and first-card
players (the maps themselves, 8.4), which suits the top of the climb.

**The climb.** Floors 1-3 on the court as shipped, floor 4 the Choir, floor 5 the Observatory, then the Final Swarm
(docs/44 1.6: the finale moves to the new top). Six stages; the map choice offers five starts, each opening when reached
(docs/53). Arrival levels by docs/53's method (the careful P50 a floor carries down): floor 2 31, floor 3 44; floors 4 and 5
are B0's to measure (extrapolated ~55 and ~65, less with `progression.txt`'s cap off). The floors' gates at 3:00
(`_foundryGateNotBeforeSeconds` 180, the Gardens') - the ash's last minute counts back from it (M2's floor length).

**Length.** The pilots play a floor in 4:10-4:40 (docs/66 8.6); a five-floor climb plus the finale is about 25 minutes
simulated; the owner plays a floor in 7-9 minutes (docs/HANDOFF 8), so 40-50 minutes from floor 1 - past docs/44's 5-15
minute session, which is why every gate offers its exit and the map choice offers deeper starts (a session from floor 4 is
about 15-20 minutes for a human). Suspend and resume between floors (docs/44 1.6) is the long-form answer, not built.

**The Final Swarm follows floor 5** at its own tier: moved from floor 4's height to floor 6's, `ClimbScaling` raises its
crowd by 1.4^2 = 1.96 in health and damage. Either it keeps floor 4's scaling (an asset field, `_climbScaled` off for the
finale with a fixed tier), or it is re-read at floor 6 - B0 measures both and the lead picks; the finale's own docs/36 numbers
were tuned at the top of four floors.

**B0, the placement lever (first, one agent).** `FoundryLevers.NewFloorsPlaced`: the six-stage climb in the simulation
(floors 4 and 5 on `FoundryFloor.Layout` at their tiers, the rooms and elites of the Gardens' pattern, the finale after),
the Warden stand-in at both new gates at a share that puts its careful fight in the band (the baseline both bosses read
against, as the Warden at floor 3 was Myrr's), arrival levels, the climb's completion and length by cohort. Default off,
the gate byte-identical. The scene's placement (floor assets `Floor_ChoirOfGears`, `Floor_AshenObservatory`, the map
choice to five, the descent onto an open map) is M3's own scene step after the owner's yes, and its confirmation read
(whole-climb change: 3,200 seeds on the next fresh block, 32001 on, recorded in docs/56 10) comes last, with the bosses in.

## 6. Risks

1. **Nine's own toll shortens his fight by luring** (about 12 % of his health at 2-3 strikes a fight); the fight's spread
   grows with the player's skill at it. Reported; the 0.05 is a lever (0-0.08).
2. **The hush and the 2.0 s breath can leave no shadow in reach** near the dais's rim (C1's R4: 4 cells at 2.0 s, before any
   hush). R4-hush measures it; the fallback is a 2.5 s breath in phase two.
3. **A busy screen on the Choir**: the wave, the downbeat ring, the count's ticks, the hollow shadow, the horde - on a 9 x
   28 view. The device read is the owner's; the count's ticks can go if the chest's lights read.
4. **The beam's trig parity** (3.6): the table and its pinned checksum are the guard; without them the scene and the
   simulation can strike a walker on different frames.
5. **The beam ignores walls** (the dome, the telescopes, the armillaries): cheap and exact, but it reads wrong where it
   crosses the dome's porch. Occlusion is a later lever on `OpenMap`'s solid cells if the owner minds.
6. **Phase two's squeeze** puts the horde, the beam and the hero on 42 x 12 less the dome: crowding deaths for the
   standing and clumsy cohorts may exceed the bar; the line's sweep (y 31-35) widens the strip.
7. **The tiers and the hero's power at floors 4-5 are guesses** until B0: a gate share is not portable across floors
   (floor 3's 4.7 at x2.254 fights as long as floor 2's 11 at x1.4); expect the fit to move both shares by a quarter.
8. **The clumsy cohort's long fights** (docs/70 14: P50 49-73 s under g3h) grow with every extra verb; its row is the bar.
9. **The pilots are not humans** (floors in 4:30 against 7-9 minutes; footwork at the boss's edge, docs/70 15).
10. **Two frames of shares** (today's and g3h's): if g3h does not ship, the bosses ship at today's frame; the probe reads
    both.
11. **Agent-written PlayMode flows were never run by their agent** (the handoff's lesson): N2 and A2 need the lead's run.

## 7. What is not designed here

The floors' enemies (the Husher, the Bell Thrall, the Void Moth, the Lens Stalker - the research's), floor art, the six-hero
balance, the finale's retune, ranks and codex entries (drafts welcome: Nine's "The Tenth Voice", the Astronomer's C25 is
written), and the Crown of Dawn (docs/44's F6).

## 8. Questions for the owner (for the lead to translate)

1. **Nine's ninth beat: the bell, not "kneel".** The research had the ninth beat punish any hero who moved. We measured that
   kind of "stand still" check hurting careless players as much as players who never move, and on one thumb it is solved by
   lifting the thumb. Recommended: the ninth beat is the floor's bell wave and the answer is a pillar's shadow; "On the
   ninth beat—kneel." stays as his line. Agree?
2. **No safe chapels in his fight.** On the floor the chapels are out of the bell's wave. In Nine's fight we propose they
   ring too, so the only shelter is a pillar's shadow (otherwise a player can fight him from a chapel and never meet his
   bell). Agree?
3. **Nine's phase two: the hushed pillar or the miscount?** Recommended: each toll he silences the pillar nearest you for
   the next toll (shown 9 s ahead). The research's alternative: he sometimes tolls on beat 7, and only his chest lights
   tell the truth - stronger as a story, weaker on a phone with the sound off.
4. **The Astronomer's phase two: a permanent squeeze?** Recommended: at half health the ash rises over the middle terrace
   and stays until he falls, so the end of the fight is on the top terrace. Alternative: the ash rises and falls on his
   own clock (more back-and-forth, one more thing to read).
5. **Order and the climb.** Choir as floor 4, Observatory as floor 5, the Final Swarm after them (six stages; about 40-50
   minutes from floor 1 for a human, 15-20 from floor 4). Agree, and should the finale keep today's difficulty or grow with
   its new height?
6. **Looks and a line.** The ChatGPT prompts in 2.9 and 3.9; and docs/44 gives the Astronomer no line for his half-health
   moment - would you like one (a draft: "Then let it be dark.")?
7. **The bell strikes Nine too** (5 % of his health each toll that finds him in the open): luring him into the open and
   sheltering yourself shortens his fight. Keep it, or make him immune to his own bell?
